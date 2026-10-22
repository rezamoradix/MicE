using System.Diagnostics;
using NAudio.Wave;

namespace MicE.Lib;

public readonly record struct MicStats(double MaxFrameMs, double BufferedMs, int Clears);

/// <summary>
/// Live noise suppression: microphone -> RNNoise -> gain -> virtual cable.
/// Windows only (NAudio / WinMM).
/// </summary>
public sealed class MicCleaner : IDisposable
{
    const int Rate = 48000;   // RNNoise needs 48 kHz mono
    const int Frame = 480;    // 10 ms

    readonly MicCleanerOptions options;
    readonly object sync = new();
    readonly short[] inShorts = new short[Frame];
    readonly float[] inF = new float[Frame];
    readonly float[] outF = new float[Frame];
    readonly byte[] outBytes = new byte[Frame * 2];
    readonly Stopwatch sw = new();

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

    /// <summary>Skip noise removal (for testing). Can be changed while running.</summary>
    public volatile bool Bypass;

    public bool IsRunning { get; private set; }

    public void Start()
    {
        lock (sync)
        {
            if (IsRunning) return;

            int outDev = -1;
            for (int i = 0; i < WaveOut.DeviceCount; i++)
                if (WaveOut.GetCapabilities(i).ProductName.Contains(options.OutputDeviceNameContains, StringComparison.OrdinalIgnoreCase))
                    outDev = i;
            if (outDev < 0)
                throw new InvalidOperationException(
                    $"Output device containing \"{options.OutputDeviceNameContains}\" not found. Install VB-Cable and reboot.");

            var fmt = new WaveFormat(Rate, 16, 1);
            buffer = new BufferedWaveProvider(fmt) { DiscardOnBufferOverflow = true };
            waveOut = new WaveOutEvent { DeviceNumber = outDev };
            waveOut.Init(buffer);

            state = RNNoise.rnnoise_create(IntPtr.Zero);   // DllNotFoundException if rnnoise.dll is missing
            n = 0; started = false; maxFrameMs = 0; clears = 0;

            waveIn = new WaveIn
            {
                DeviceNumber = options.InputDeviceNumber,
                WaveFormat = fmt,
                BufferMilliseconds = options.InputBufferMs,
                NumberOfBuffers = 4
            };
            waveIn.DataAvailable += OnData;
            waveIn.StartRecording();
            IsRunning = true;
        }
    }

    public void Stop()
    {
        lock (sync)
        {
            if (!IsRunning) return;
            IsRunning = false;
            waveIn!.DataAvailable -= OnData;
            waveIn.StopRecording();
            waveIn.Dispose();
            waveOut!.Stop();
            waveOut.Dispose();
            RNNoise.rnnoise_destroy(state);
            state = IntPtr.Zero;
            waveIn = null; waveOut = null; buffer = null;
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

    /// <summary>Human-readable version of <see cref="GetStats"/>.</summary>
    public string Status()
    {
        if (!IsRunning) return "Stopped";
        var s = GetStats();
        return $"frame {s.MaxFrameMs:F2} ms (keep well under 10) | buffered {s.BufferedMs:F0} ms | clears {s.Clears}";
    }

    void OnData(object? sender, WaveInEventArgs e)
    {
        lock (sync)
        {
            if (!IsRunning || buffer == null || waveOut == null) return;

            for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
            {
                inShorts[n++] = BitConverter.ToInt16(e.Buffer, i);
                if (n < Frame) continue;
                n = 0;

                sw.Restart();
                if (Bypass)
                {
                    for (int k = 0; k < Frame; k++) outF[k] = inShorts[k];
                }
                else
                {
                    for (int k = 0; k < Frame; k++) inF[k] = inShorts[k];   // RNNoise expects 16-bit-range floats
                    RNNoise.rnnoise_process_frame(state, outF, inF);
                }

                float gain = Gain;
                for (int k = 0; k < Frame; k++)
                {
                    float v = Math.Clamp(outF[k] * gain, short.MinValue, short.MaxValue);
                    BitConverter.TryWriteBytes(outBytes.AsSpan(k * 2), (short)v);
                }
                sw.Stop();
                if (sw.Elapsed.TotalMilliseconds > maxFrameMs) maxFrameMs = sw.Elapsed.TotalMilliseconds;

                buffer.AddSamples(outBytes, 0, outBytes.Length);
            }

            double buffered = buffer.BufferedDuration.TotalMilliseconds;
            if (!started && buffered >= options.PrebufferMs) { waveOut.Play(); started = true; }
            if (buffered > options.MaxBufferMs) { buffer.ClearBuffer(); clears++; }
        }
    }

    public void Dispose() => Stop();
}