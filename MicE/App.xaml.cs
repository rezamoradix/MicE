using Microsoft.Extensions.DependencyInjection;

namespace MicE
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            const int Width = 500;
            const int Height = 500;

            return new Window(new AppShell())
            {
                Width = Width,
                Height = Height,
                MinimumWidth = Width,
                MinimumHeight = Height,
                MaximumWidth = Width,
                MaximumHeight = Height,
            };
        }
    }
}