using MicE.Lib;

namespace MicE;

public partial class MainPage : ContentPage
{
    readonly MicCleaner cleaner = new();
    readonly IDispatcherTimer timer;
    readonly IDispatcherTimer graphTimer;
    readonly AudioWaveformDrawable waveform = new();

    public MainPage()
    {
        InitializeComponent();
        NoiseMode.SelectedIndex = 0;
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += (_, _) => RefreshDiagnostics();
        AudioGraph.Drawable = waveform;
        graphTimer = Dispatcher.CreateTimer();
        graphTimer.Interval = TimeSpan.FromMilliseconds(33);
        graphTimer.Tick += (_, _) => RefreshGraph();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (cleaner.IsRunning)
        {
            timer.Start();
            graphTimer.Start();
        }
        RefreshGraph();
    }

    protected override void OnDisappearing()
    {
        timer.Stop();
        graphTimer.Stop();
        base.OnDisappearing();
    }

    void OnGainChanged(object? sender, ValueChangedEventArgs e)
    {
        cleaner.Gain = MathF.Pow(10, (float)e.NewValue);
        GainLabel.Text = $"{cleaner.Gain:F1}×";
    }

    void OnResetGainClicked(object? sender, EventArgs e) => GainSlider.Value = 0;

    void OnNoiseModeChanged(object? sender, EventArgs e)
    {
        if (sender is not Picker picker || picker.SelectedIndex < 0)
            return;

        cleaner.NoiseMode = picker.SelectedIndex switch
        {
            0 => NoiseReductionMode.Enhanced,
            1 => NoiseReductionMode.Standard,
            _ => NoiseReductionMode.Off
        };
    }

    void OnStartClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;
        try
        {
            if (cleaner.IsRunning)
                cleaner.Stop();
            else
                cleaner.Start();
        }
        catch (Exception ex)
        {
            ErrorLabel.Text = ex.Message;
            ErrorLabel.IsVisible = true;
        }

        if (cleaner.IsRunning)
        {
            timer.Start();
            graphTimer.Start();
        }
        else
        {
            timer.Stop();
            graphTimer.Stop();
        }

        UpdateSession();
        RefreshDiagnostics();
        RefreshGraph();
    }

    void RefreshGraph()
    {
        int count = cleaner.CopyWaveform(waveform.Points);
        bool running = cleaner.IsRunning;
        GraphStatus.Text = running ? "Live" : "Idle";
        if (running && count > 0)
        {
            float input = 0;
            float output = 0;
            // Read the latest 100 ms so the level readouts remain legible between frames.
            for (int i = waveform.Points.Length - Math.Min(count, 10); i < waveform.Points.Length; i++)
            {
                input = Math.Max(input, waveform.Points[i].InputPeak);
                output = Math.Max(output, waveform.Points[i].OutputPeak);
            }
            InputLevel.Text = FormatLevel(input);
            OutputLevel.Text = FormatLevel(output);
        }
        else
        {
            InputLevel.Text = OutputLevel.Text = "— dBFS";
        }
        AudioGraph.Invalidate();
    }

    static string FormatLevel(float peak) => peak > 0 ? $"{20 * MathF.Log10(peak):F0} dBFS" : "−∞ dBFS";

    void UpdateSession()
    {
        bool running = cleaner.IsRunning;
        StartBtn.Text = running ? "Stop" : "Start";
        StartBtn.ImageSource = running ? "lucide_square.png" : "lucide_play.png";
        SemanticProperties.SetDescription(StartBtn, running ? "Stop microphone cleaning" : "Start microphone cleaning");
    }

    void RefreshDiagnostics()
    {
        if (!cleaner.IsRunning)
        {
            FrameValue.Text = BufferValue.Text = DriftValue.Text = "—";
            return;
        }

        var stats = cleaner.GetStats();
        FrameValue.Text = $"{stats.MaxFrameMs:F2} ms";
        BufferValue.Text = $"{stats.BufferedMs:F0} ms";
        DriftValue.Text = stats.Clears.ToString();
    }
}
