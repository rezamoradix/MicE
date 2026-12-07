using System.Diagnostics;
using NAudio.Wave;

namespace MicE.Lib;

public readonly record struct MicStats(double MaxFrameMs, double BufferedMs, int Clears);

public enum NoiseReductionMode
{
    Enhanced,
    Standard,
    Off
}

/// <summary>
/// Live noise suppression: microphone -> RNNoise -> gain -> virtual cable.
/// Windows only (NAudio / WinMM).
/// </summary>
public sealed class MicCleaner : IDisposable
{
    const int Rate = VoiceProcessor.SampleRate;
    const int Frame = VoiceProcessor.FrameSize;

    /// <summary>Five seconds of waveform history, with one peak pair per 10 ms frame.</summary>
    public const int WaveformFrameCount = 5 * Rate / Frame;

    readonly MicCleanerOptions options;
    readonly object lifecycle = new();
    readonly object sync = new();
    readonly VoiceProcessor processor = new();
    readonly short[] inShorts = new short[Frame];
    readonly byte[] outBytes = new byte[Frame * 2];
    readonly byte[] driftDiscard = new byte[Frame * 2];
    readonly Stopwatch sw = new();
    readonly AudioWaveformHistory waveform = new(WaveformFrameCount);

    WaveIn? waveIn;
    WaveOut? waveOut;
    BufferedWaveProvider? buffer;
    IntPtr state;
    int n;
    bool started;
    double maxFrameMs;
    int clears;

    public MicCleaner(MicCleanerOptions? options = null) => this.options = options ?? new MicCleanerOptions();

    /// <summary>Gain applied after noise removal. Can be changed while running.</summary>
    public volatile float Gain = 1f;

    const int EnhancedFlag = 1;
    const int BypassFlag = 2;
    int noiseFlags = EnhancedFlag;

    /// <summary>Selects the noise processing applied to the next captured audio frame.</summary>
    public NoiseReductionMode NoiseMode
    {
        get
        {
            int flags = Volatile.Read(ref noiseFlags);
            if ((flags & BypassFlag) != 0) return NoiseReductionMode.Off;
            return (flags & EnhancedFlag) != 0 ? NoiseReductionMode.Enhanced : NoiseReductionMode.Standard;
        }
        set => Volatile.Write(ref noiseFlags, value switch
        {
            NoiseReductionMode.Enhanced => EnhancedFlag,
            NoiseReductionMode.Standard => 0,
            NoiseReductionMode.Off => BypassFlag,
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
    }

    public bool Bypass
    {
        get => (Volatile.Read(ref noiseFlags) & BypassFlag) != 0;
        set => SetNoiseFlag(BypassFlag, value);
    }

    public bool EnhancedNoiseReduction
    {
        get => (Volatile.Read(ref noiseFlags) & EnhancedFlag) != 0;
        set => SetNoiseFlag(EnhancedFlag, value);
    }

    void SetNoiseFlag(int flag, bool enabled)
    {
        if (enabled)
            Interlocked.Or(ref noiseFlags, flag);
        else
            Interlocked.And(ref noiseFlags, ~flag);
    }

    volatile bool isRunning;
    public bool IsRunning => isRunning;

    public void Start()
    {
        lock (lifecycle)
        {
            if (IsRunning) return;
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Live microphone cleaning requires Windows.");

            try
            {
                lock (sync)
                    StartCapture();
            }
            catch
            {
                Stop();
                throw;
            }
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    void StartCapture()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.InputBufferMs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.InputBufferCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.OutputBufferCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.OutputLatencyMs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.PrebufferMs);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxBufferMs, options.PrebufferMs);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.BufferCapacityMs, options.MaxBufferMs);

        int outDev = -1;
        for (int i = 0; i < WaveOut.DeviceCount; i++)
            if (WaveOut.GetCapabilities(i).ProductName.Contains(options.OutputDeviceNameContains, StringComparison.OrdinalIgnoreCase))
                outDev = i;
        if (outDev < 0)
            throw new InvalidOperationException(
                $"Output device containing \"{options.OutputDeviceNameContains}\" not found. Install VB-Cable and reboot.");

        var fmt = new WaveFormat(Rate, 16, 1);
        state = RNNoise.rnnoise_create(IntPtr.Zero);
        if (state == IntPtr.Zero)
            throw new InvalidOperationException("RNNoise could not initialize its noise reduction model.");

        buffer = new BufferedWaveProvider(fmt, TimeSpan.FromMilliseconds(options.BufferCapacityMs))
        {
            DiscardOnBufferOverflow = true
        };
        waveOut = new WaveOut
        {
            DeviceNumber = outDev,
            BufferMilliseconds = Math.Max(1, options.OutputLatencyMs / options.OutputBufferCount),
            NumberOfBuffers = options.OutputBufferCount
        };
        waveOut.Init(buffer);

        n = 0;
        started = false;
        maxFrameMs = 0;
        clears = 0;
        waveform.Clear();
        processor.Reset(Gain, NoiseMode);

        waveIn = new WaveIn
        {
            DeviceNumber = options.InputDeviceNumber,
            WaveFormat = fmt,
            BufferMilliseconds = options.InputBufferMs,
            NumberOfBuffers = options.InputBufferCount
        };
        waveIn.DataAvailable += OnData;
        isRunning = true;
        waveIn.StartRecording();
    }

    public void Stop()
    {
        if (!OperatingSystem.IsWindows()) return;

        lock (lifecycle)
        {
            WaveIn? input;
            WaveOut? output;
            IntPtr noiseState;
            lock (sync)
            {
                isRunning = false;
                input = waveIn;
                output = waveOut;
                noiseState = state;
                waveIn = null;
                waveOut = null;
                buffer = null;
                state = IntPtr.Zero;
                waveform.Clear();
            }

            // Device disposal can wait for callbacks, which need to acquire sync.
            try
            {
                if (input != null)
                {
                    input.DataAvailable -= OnData;
                    input.Dispose();
                }
            }
            finally
            {
                try
                {
                    output?.Dispose();
                }
                finally
                {
                    if (noiseState != IntPtr.Zero)
                        RNNoise.rnnoise_destroy(noiseState);
                }
            }
        }
    }

    /// <summary>Diagnostics since the last call (the max frame time resets).</summary>
    public MicStats GetStats()
    {
        lock (sync)
        {
            if (!IsRunning || buffer == null) return default;
            var s = new MicStats(maxFrameMs, buffer.BufferedDuration.TotalMilliseconds, clears);
            maxFrameMs = 0;
            return s;
        }
    }

    /// <summary>
    /// Copies recent input and post-gain output peaks in time order, right-aligned in
    /// the destination. Returns the number of captured points; unused entries are zero.
    /// Does not reset diagnostics or consume history.
    /// </summary>
    public int CopyWaveform(Span<AudioWaveformPoint> destination)
    {
        lock (sync)
            return waveform.CopyTo(destination);
    }

    /// <summary>Human-readable version of <see cref="GetStats"/>.</summary>
    public string Status()
    {
        if (!IsRunning) return "Stopped";
        var s = GetStats();
        return $"Frame {s.MaxFrameMs:F2} ms | buffered {s.BufferedMs:F0} ms | drift corrections {s.Clears}";
    }

    void OnData(object? sender, WaveInEventArgs e)
    {
        if (!OperatingSystem.IsWindows()) return;

        lock (sync)
        {
            if (!IsRunning || !ReferenceEquals(sender, waveIn) || buffer == null || waveOut == null) return;

            for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
            {
                inShorts[n++] = BitConverter.ToInt16(e.Buffer, i);
                if (n < Frame) continue;
                n = 0;

                sw.Restart();
                processor.Process(state, inShorts, outBytes, Gain, NoiseMode);
                sw.Stop();
                maxFrameMs = Math.Max(maxFrameMs, sw.Elapsed.TotalMilliseconds);
                waveform.Append(inShorts, outBytes);

                if (started && buffer.BufferedDuration.TotalMilliseconds >= options.MaxBufferMs)
                {
                    // Drop only one old frame to correct drift without emptying the playback queue.
                    buffer.Read(driftDiscard.AsSpan());
                    clears++;
                }
                buffer.AddSamples(outBytes, 0, outBytes.Length);
            }

            double buffered = buffer.BufferedDuration.TotalMilliseconds;
            if (!started && buffered >= options.PrebufferMs) { waveOut.Play(); started = true; }
        }
    }

    public void Dispose() => Stop();
}
