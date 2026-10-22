namespace MicE.Lib;

public sealed class MicCleanerOptions
{
    /// <summary>Windows input device number. -1 = Windows default microphone.</summary>
    public int InputDeviceNumber { get; set; } = -1;

    /// <summary>Output device whose name contains this text (default matches VB-Cable).</summary>
    public string OutputDeviceNameContains { get; set; } = "CABLE Input";

    /// <summary>Audio buffered before playback starts. Prevents underruns (stutter).</summary>
    public int PrebufferMs { get; set; } = 150;

    /// <summary>If buffered audio exceeds this (mic/cable clock drift), the buffer is dropped.</summary>
    public int MaxBufferMs { get; set; } = 400;

    public int InputBufferMs { get; set; } = 40;
}