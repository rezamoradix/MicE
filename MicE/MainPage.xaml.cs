using MicE.Lib;

namespace MicE;

public partial class MainPage : ContentPage
{
    readonly MicCleaner cleaner = new();
    readonly IDispatcherTimer timer;

    public MainPage()
    {
        InitializeComponent();
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += (_, _) => StatusLabel.Text = cleaner.Status();
    }

    void OnGainChanged(object? sender, ValueChangedEventArgs e)
    {
        cleaner.Gain = (float)e.NewValue;
        GainLabel.Text = $"Gain: {e.NewValue:F1}x";
    }

    void OnBypassToggled(object? sender, ToggledEventArgs e) => cleaner.Bypass = e.Value;

    void OnStartClicked(object? sender, EventArgs e)
    {
        try
        {
            if (!cleaner.IsRunning)
            {
                cleaner.Start();
                StartBtn.Text = "Stop";
                timer.Start();
            }
            else
            {
                cleaner.Stop();
                timer.Stop();
                StartBtn.Text = "Start";
                StatusLabel.Text = "Stopped";
            }
        }
        catch (Exception ex)
        {
            StatusLabel.Text = ex.Message;
        }
    }
}