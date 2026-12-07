using System.Buffers.Binary;

namespace MicE.Lib;

/// <summary>Normalized peak amplitudes for one 10 ms audio frame (1 = full scale).</summary>
public readonly record struct AudioWaveformPoint(float InputPeak, float OutputPeak);

// Access is serialized by MicCleaner's audio lock. No allocations on the capture thread.
internal sealed class AudioWaveformHistory(int capacity)
{
    readonly AudioWaveformPoint[] points = new AudioWaveformPoint[capacity];
    int next;
    int count;

    internal void Append(ReadOnlySpan<short> input, ReadOnlySpan<byte> output)
    {
        int inputPeak = 0;
        int outputPeak = 0;
        for (int i = 0; i < input.Length; i++)
        {
            inputPeak = Math.Max(inputPeak, Math.Abs((int)input[i]));
            outputPeak = Math.Max(outputPeak,
                Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(output[(i * 2)..])));
        }

        points[next] = new(inputPeak / 32768f, outputPeak / 32768f);
        next = (next + 1) % points.Length;
        count = Math.Min(count + 1, points.Length);
    }

    // Right-align the newest frames so newly started sessions grow from the right edge.
    internal int CopyTo(Span<AudioWaveformPoint> destination)
    {
        destination.Clear();
        int copied = Math.Min(count, destination.Length);
        int first = (next - copied + points.Length) % points.Length;
        for (int i = 0; i < copied; i++)
            destination[destination.Length - copied + i] = points[(first + i) % points.Length];
        return copied;
    }

    internal void Clear()
    {
        next = count = 0;
        Array.Clear(points);
    }
}
