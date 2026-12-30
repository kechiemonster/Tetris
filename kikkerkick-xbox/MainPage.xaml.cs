using System;
using System.Globalization;
using System.IO;
using System.Text;
using Windows.Gaming.Input;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Kikkerkick
{
    public sealed partial class MainPage : Page
    {
        // Gereserveerde hostnaam, zoals Microsoft aanraadt voor
        // SetVirtualHostNameToFolderMapping (bijv. assets.example).
        private const string VirtualHost = "kikkerkick.example";

        private readonly DispatcherTimer _timer;
        private bool _ready;
        private bool _sendingPad;
        private bool _webStarted;
        private bool _backHooked;
        private bool _navHooked;

        public MainPage()
        {
            this.InitializeComponent();
            ConfigureWebViewEnvironment();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _timer.Tick += Timer_Tick;
            this.Loaded += MainPage_Loaded;
            this.Unloaded += MainPage_Unloaded;
            HookBackRequested();
        }

        private static void ConfigureWebViewEnvironment()
        {
            // WinUI 2 heeft alleen de parameterloze initializer. Deze
            // variabelen moeten vóór EnsureCoreWebView2Async staan.
            Environment.SetEnvironmentVariable(
                "WEBVIEW2_USER_DATA_FOLDER",
                ApplicationData.Current.LocalFolder.Path);
            Environment.SetEnvironmentVariable(
                "WEBVIEW2_DEFAULT_BACKGROUND_COLOR",
                "FF0C2422");
            // Xbox-controllerklikken tellen in Chromium vaak niet als
            // user gesture. Zonder deze vlag blijft Web Audio stil tot
            // een echte muisklik, die er op de Xbox niet is.
            Environment.SetEnvironmentVariable(
                "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
                "--autoplay-policy=no-user-gesture-required");
        }

        private void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            // B is boost in the game. Never let it leave the app.
            e.Handled = true;
        }

        private void HookBackRequested()
        {
            if (_backHooked) return;
            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            _backHooked = true;
        }

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            if (_backHooked)
            {
                SystemNavigationManager.GetForCurrentView().BackRequested -= OnBackRequested;
                _backHooked = false;
            }
            if (_navHooked)
            {
                GameView.NavigationCompleted -= GameView_NavigationCompleted;
                _navHooked = false;
            }
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            HookBackRequested();
            if (_webStarted)
            {
                _timer.Start();
                return;
            }

            try
            {
                await GameView.EnsureCoreWebView2Async();

                string webFolder = Path.Combine(
                    Windows.ApplicationModel.Package.Current.InstalledLocation.Path,
                    "Web");
                if (!Directory.Exists(webFolder) ||
                    !File.Exists(Path.Combine(webFolder, "index.html")) ||
                    !File.Exists(Path.Combine(webFolder, "kikkersim.wasm")))
                {
                    StatusText.Text = "Spelbestanden ontbreken in het pakket.";
                    return;
                }

                GameView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    webFolder,
                    CoreWebView2HostResourceAccessKind.Allow);
                GameView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                GameView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                GameView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                GameView.CoreWebView2.Settings.IsZoomControlEnabled = false;
                GameView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;

                await GameView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(
                    AudioResumeScript);

                if (!_navHooked)
                {
                    GameView.NavigationCompleted += GameView_NavigationCompleted;
                    _navHooked = true;
                }
                GameView.CoreWebView2.Navigate("https://" + VirtualHost + "/index.html");
                GameView.Focus(FocusState.Programmatic);
                _webStarted = true;
                _timer.Start();
            }
            catch (Exception ex)
            {
                StatusText.Text = "WebView2 startte niet: " + ex.Message;
            }
        }

        private const string AudioResumeScript =
            "(function(){try{" +
            "if(window.__kkAudioWrapped)return;window.__kkAudioWrapped=true;" +
            "var Orig=window.AudioContext||window.webkitAudioContext;if(!Orig)return;" +
            "var list=[];" +
            "window.__kkResumeAudio=function(){for(var i=0;i<list.length;i++){try{if(list[i].state==='suspended')list[i].resume();}catch(e){}}};" +
            "function Wrapped(opts){var ctx=opts?new Orig(opts):new Orig();list.push(ctx);try{ctx.resume();}catch(e){}return ctx;}" +
            "Wrapped.prototype=Orig.prototype;" +
            "window.AudioContext=Wrapped;window.webkitAudioContext=Wrapped;" +
            "}catch(e){}})();";

        private async void GameView_NavigationCompleted(
            Microsoft.UI.Xaml.Controls.WebView2 sender,
            CoreWebView2NavigationCompletedEventArgs args)
        {
            StatusText.Visibility = Visibility.Collapsed;
            _ready = args.IsSuccess;
            if (!args.IsSuccess)
            {
                StatusText.Visibility = Visibility.Visible;
                StatusText.Text = "Het spel kon niet laden.";
                return;
            }

            GameView.Focus(FocusState.Programmatic);
            try
            {
                await GameView.ExecuteScriptAsync(
                    "window.__kkResumeAudio && window.__kkResumeAudio();");
            }
            catch
            {
            }
        }

        private async void Timer_Tick(object sender, object e)
        {
            if (!_ready || _sendingPad || GameView.CoreWebView2 == null) return;
            _sendingPad = true;
            try
            {
                string json = ReadPadJson();
                await GameView.ExecuteScriptAsync(
                    "window.kikkerPad = " + json + ";" +
                    "window.__kkResumeAudio && window.__kkResumeAudio();");
            }
            catch
            {
                // The page may still be starting.
            }
            finally
            {
                _sendingPad = false;
            }
        }

        private static string ReadPadJson()
        {
            try
            {
                if (Gamepad.Gamepads.Count == 0) return "null";
                GamepadReading r = Gamepad.Gamepads[0].GetCurrentReading();
                return FormatPadJson(r);
            }
            catch
            {
                return "null";
            }
        }

        private static string FormatPadJson(GamepadReading r)
        {
            var sb = new StringBuilder();
            sb.Append("{\"id\":\"Xbox Controller\",\"index\":0,\"connected\":true,\"mapping\":\"standard\",\"axes\":[");
            sb.Append(F(r.LeftThumbstickX)).Append(',');
            sb.Append(F(-r.LeftThumbstickY)).Append(',');
            sb.Append(F(r.RightThumbstickX)).Append(',');
            sb.Append(F(-r.RightThumbstickY)).Append("],\"buttons\":[");
            AppendButton(sb, r.Buttons, GamepadButtons.A); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.B); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.X); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.Y); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.LeftShoulder); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.RightShoulder); sb.Append(',');
            AppendTrigger(sb, r.LeftTrigger); sb.Append(',');
            AppendTrigger(sb, r.RightTrigger); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.View); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.Menu); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.LeftThumbstick); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.RightThumbstick); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.DPadUp); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.DPadDown); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.DPadLeft); sb.Append(',');
            AppendButton(sb, r.Buttons, GamepadButtons.DPadRight);
            sb.Append("],\"timestamp\":");
            sb.Append(F(r.Timestamp / 10000.0));
            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendButton(StringBuilder sb, GamepadButtons buttons, GamepadButtons flag)
        {
            bool down = (buttons & flag) == flag;
            sb.Append(down ? "{\"pressed\":true,\"value\":1}" : "{\"pressed\":false,\"value\":0}");
        }

        private static void AppendTrigger(StringBuilder sb, double value)
        {
            string v = F(value);
            sb.Append(value > 0.5 ? "{\"pressed\":true,\"value\":" + v + "}" : "{\"pressed\":false,\"value\":" + v + "}");
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
