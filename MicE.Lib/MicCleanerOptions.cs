namespace MicE.Lib;

public sealed class MicCleanerOptions
{
    /// <summary>Windows input device number. -1 = Windows default microphone.</summary>
    public int InputDeviceNumber { get; set; } = -1;

    /// <summary>Output device whose name contains this text (default matches VB-Cable).</summary>
    public string OutputDeviceNameContains { get; set; } = "CABLE Input";

    /// <summary>Audio buffered before playback starts. Prevents underruns (stutter).</summary>
    public int PrebufferMs { get; set; } = 100;

    /// <summary>Queued audio is trimmed a frame at a time above this limit to correct clock drift.</summary>
    public int MaxBufferMs { get; set; } = 180;

    public int InputBufferMs { get; set; } = 20;

    public int InputBufferCount { get; set; } = 4;

    /// <summary>Requested output latency. The extra headroom helps prevent underruns.</summary>
    public int OutputLatencyMs { get; set; } = 80;

    public int OutputBufferCount { get; set; } = 4;

    /// <summary>Capacity of the managed audio buffer.</summary>
    public int BufferCapacityMs { get; set; } = 2000;
}
