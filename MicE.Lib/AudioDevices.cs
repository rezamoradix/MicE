using NAudio.Wave;

namespace MicE.Lib;

public static class AudioDevices
{
    /// <summary>Input (microphone) names; the list index is the InputDeviceNumber.</summary>
    public static IReadOnlyList<string> Inputs()
    {
        var list = new List<string>();
        for (int i = 0; i < WaveIn.DeviceCount; i++)
            list.Add(WaveIn.GetCapabilities(i).ProductName);
        return list;
    }

    /// <summary>Output (playback) device names.</summary>
    public static IReadOnlyList<string> Outputs()
    {
        var list = new List<string>();
        for (int i = 0; i < WaveOut.DeviceCount; i++)
            list.Add(WaveOut.GetCapabilities(i).ProductName);
        return list;
    }
}