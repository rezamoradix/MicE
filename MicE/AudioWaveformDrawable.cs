using MicE.Lib;

namespace MicE;

internal sealed class AudioWaveformDrawable : IDrawable
{
    static readonly Color GridColor = Color.FromArgb("#242428");
    static readonly Color InputColor = Color.FromArgb("#777782");
    static readonly Color OutputColor = Color.FromArgb("#DEDEE6");

    internal AudioWaveformPoint[] Points { get; } = new AudioWaveformPoint[MicCleaner.WaveformFrameCount];

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float width = dirtyRect.Width;
        float height = dirtyRect.Height;
        if (width <= 0 || height <= 0) return;

        canvas.SaveState();
        canvas.ClipRectangle(0, 0, width, height);
        canvas.StrokeColor = GridColor;
        canvas.StrokeSize = 1;
        for (int second = 0; second <= 5; second++)
        {
            float x = second * width / 5;
            canvas.DrawLine(x, 0, x, height);
        }

        float laneHeight = height / 2;
        canvas.DrawLine(0, laneHeight / 2, width, laneHeight / 2);
        canvas.DrawLine(0, laneHeight, width, laneHeight);
        canvas.DrawLine(0, laneHeight * 1.5f, width, laneHeight * 1.5f);

        DrawLane(canvas, width, laneHeight / 2, laneHeight * 0.43f, true, InputColor);
        DrawLane(canvas, width, laneHeight * 1.5f, laneHeight * 0.43f, false, OutputColor);
        canvas.RestoreState();
    }

    void DrawLane(ICanvas canvas, float width, float center, float amplitude, bool input, Color color)
    {
        // Aggregate peaks per display column so narrow windows still show brief transients.
        int columns = Math.Min(Points.Length, Math.Max(1, (int)width));
        float step = width / columns;
        canvas.StrokeColor = color;
        canvas.StrokeSize = Math.Max(1, step * 0.8f);
        for (int column = 0; column < columns; column++)
        {
            int first = column * Points.Length / columns;
            int end = (column + 1) * Points.Length / columns;
            float peak = 0;
            for (int i = first; i < end; i++)
                peak = Math.Max(peak, input ? Points[i].InputPeak : Points[i].OutputPeak);

            float extent = Math.Clamp(peak, 0, 1) * amplitude;
            if (extent <= 0) continue;
            float x = (column + 0.5f) * step;
            canvas.DrawLine(x, center - extent, x, center + extent);
        }
    }
}
