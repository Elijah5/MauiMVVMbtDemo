using Microsoft.Extensions.DependencyInjection;

namespace MauiMVVMbtDemo
{
    // Main application entry point
    public partial class App : Application
    {
        // Constructor - Initializes the application
        public App()
        {
            InitializeComponent();
        }

        // Creates the main application window with AppShell navigation
        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }
    }
}