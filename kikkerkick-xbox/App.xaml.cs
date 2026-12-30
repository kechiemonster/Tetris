using System;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Kikkerkick
{
    sealed partial class App : Application
    {
        public App()
        {
            this.InitializeComponent();
            // Xbox zet muismodus standaard aan. Voor een controllerspel
            // moet die uit, anders beweegt de stick een cursor over de WebView.
            this.RequiresPointerMode = ApplicationRequiresPointerMode.WhenRequested;
            this.Suspending += OnSuspending;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            Frame rootFrame = Window.Current.Content as Frame;
            if (rootFrame == null)
            {
                rootFrame = new Frame();
                rootFrame.NavigationFailed += OnNavigationFailed;
                Window.Current.Content = rootFrame;
            }

            if (e.PrelaunchActivated == false)
            {
                ApplyXboxView();

                if (rootFrame.Content == null)
                {
                    rootFrame.Navigate(typeof(MainPage), e.Arguments);
                }
                Window.Current.Activate();
            }
        }

        private static void ApplyXboxView()
        {
            try
            {
                // Teken tot de schermrand; de game houdt zelf TV-safe marges aan.
                ApplicationView.GetForCurrentView().SetDesiredBoundsMode(
                    ApplicationViewBoundsMode.UseCoreWindow);
            }
            catch
            {
            }

            try
            {
                // Xbox schaalt XAML standaard 200%. Uit, zodat de WebView
                // de echte 1920x1080-pixels van de tv gebruikt.
                ApplicationViewScaling.TrySetDisableLayoutScaling(true);
            }
            catch
            {
            }
        }

        private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("Failed to load Page " + e.SourcePageType.FullName);
        }

        private void OnSuspending(object sender, SuspendingEventArgs e)
        {
            e.SuspendingOperation.GetDeferral().Complete();
        }
    }
}
