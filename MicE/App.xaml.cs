using Microsoft.Extensions.DependencyInjection;

namespace MicE
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            UserAppTheme = AppTheme.Dark;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell())
            {
                Width = 560,
                Height = 680,
                MinimumWidth = 420,
                MinimumHeight = 460,
            };
        }
    }
}
