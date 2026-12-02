using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DanmakuOverlayApp
{
    public sealed class OverlayWindow : Window
    {
        private readonly string pageUrl;

        private const int GwlExStyle = -20;
        private const int WsExTransparent = 0x00000020;
        private const int WsExNoActivate = 0x08000000;
        private const int WmHotKey = 0x0312;
        private const int WmNcLButtonDown = 0x00A1;
        private const int HtBottomRight = 17;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModNoRepeat = 0x4000;

        private readonly string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
        private readonly string statusPath;
        private readonly WebView2 webView;
        private readonly Border adjustTopBar;
        private readonly Border adjustBottomBar;
        private bool overlayMode = true;
        private double zoomFactor = 1.0;
        private HwndSource source;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int index);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam);

        public OverlayWindow(string pageUrl)
        {
            this.pageUrl = pageUrl;
            statusPath = Path.Combine(baseDirectory, "overlay-status.json");
            Title = "透明弹幕姬";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanResize;
            MinWidth = 180;
            MinHeight = 160;
            Width = 500;
            Height = 720;
            Left = Math.Max(SystemParameters.WorkArea.Left, SystemParameters.WorkArea.Right - Width - 40);
            Top = SystemParameters.WorkArea.Top + 60;
            RestoreGeometry();

            var root = new Grid { Background = Brushes.Transparent };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            adjustTopBar = CreateAdjustmentBar("拖动这里移动窗口    ·    Ctrl+Alt+D 恢复透明悬浮", 38);
            adjustTopBar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); }
                    catch (InvalidOperationException) { }
                }
            };
            Grid.SetRow(adjustTopBar, 0);
            root.Children.Add(adjustTopBar);

            webView = new WebView2
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Grid.SetRow(webView, 1);
            root.Children.Add(webView);

            adjustBottomBar = CreateAdjustmentBar("按住这里缩放窗口    ·    Ctrl+Alt+Q 关闭", 30);
            adjustBottomBar.Cursor = Cursors.SizeNWSE;
            adjustBottomBar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    SendMessage(new WindowInteropHelper(this).Handle, WmNcLButtonDown, new IntPtr(HtBottomRight), IntPtr.Zero);
                }
            };
            Grid.SetRow(adjustBottomBar, 2);
            root.Children.Add(adjustBottomBar);

            Content = root;
            SourceInitialized += OnSourceInitialized;
            StateChanged += OnWindowStateChanged;
            Closed += OnClosed;
            Loaded += async delegate { await InitializeWebViewAsync(); };
        }

        private static Border CreateAdjustmentBar(string text, double height)
        {
            var label = new TextBlock
            {
                Text = text,
                Foreground = Brushes.White,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            return new Border
            {
                Height = height,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 35, 35, 35)),
                Child = label,
                Visibility = Visibility.Collapsed
            };
        }

        private async Task InitializeWebViewAsync()
        {
            try
            {
                webView.CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(baseDirectory, "webview2-profile")
                };
                await webView.EnsureCoreWebView2Async();
                webView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
                webView.ZoomFactor = zoomFactor;
                webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                webView.Source = new Uri(pageUrl);
                WriteStatus("loading");
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(baseDirectory, "webview-error.log"), ex.ToString(), Encoding.UTF8);
                MessageBox.Show("透明弹幕容器初始化失败：\n" + ex.Message, "彗星号弹幕姬", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (source != null)
                source.AddHook(WindowMessageHook);

            bool toggleRegistered = RegisterHotKey(source.Handle, 1, ModControl | ModAlt | ModNoRepeat, 0x44);
            bool closeRegistered = RegisterHotKey(source.Handle, 2, ModControl | ModAlt | ModNoRepeat, 0x51);
            bool zoomInRegistered = RegisterHotKey(source.Handle, 3, ModControl | ModAlt | ModNoRepeat, 0x26);
            bool zoomOutRegistered = RegisterHotKey(source.Handle, 4, ModControl | ModAlt | ModNoRepeat, 0x28);
            bool resetRegistered = RegisterHotKey(source.Handle, 5, ModControl | 0x0004 | ModNoRepeat, 0x52);
            if (!toggleRegistered || !closeRegistered || !zoomInRegistered || !zoomOutRegistered || !resetRegistered)
                MessageBox.Show("部分快捷键注册失败，请检查 Ctrl+Alt+D/Q、Ctrl+Shift+R 或缩放方向键是否被其他程序占用。", "彗星号弹幕姬", MessageBoxButton.OK, MessageBoxImage.Warning);

            ApplyMode(true);
        }

        private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == WmHotKey)
            {
                int id = wParam.ToInt32();
                if (id == 1)
                {
                    ApplyMode(!overlayMode);
                    handled = true;
                }
                else if (id == 2)
                {
                    Close();
                    handled = true;
                }
                else if (id == 3)
                {
                    ChangeZoom(0.1);
                    handled = true;
                }
                else if (id == 4)
                {
                    ChangeZoom(-0.1);
                    handled = true;
                }
                else if (id == 5)
                {
                    ResetFloatingWindow();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void ChangeZoom(double change)
        {
            zoomFactor = Math.Max(0.5, Math.Min(2.5, Math.Round(zoomFactor + change, 2)));
            if (webView.CoreWebView2 != null)
                webView.ZoomFactor = zoomFactor;
            WriteStatus("ready");
        }

        private void ApplyMode(bool overlay)
        {
            overlayMode = overlay;
            IntPtr handle = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(handle, GwlExStyle);
            if (overlay)
                exStyle |= WsExTransparent | WsExNoActivate;
            else
                exStyle &= ~(WsExTransparent | WsExNoActivate);
            SetWindowLong(handle, GwlExStyle, exStyle);

            adjustTopBar.Visibility = overlay ? Visibility.Collapsed : Visibility.Visible;
            adjustBottomBar.Visibility = overlay ? Visibility.Collapsed : Visibility.Visible;
            WriteStatus("ready");
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                // 阻止 Windows 边缘吸附把透明弹幕窗口变成最大化的全屏窗口。
                WindowState = WindowState.Normal;
                WriteStatus("ready");
            }
        }

        private void ResetFloatingWindow()
        {
            WindowState = WindowState.Normal;
            var area = SystemParameters.WorkArea;
            Width = Math.Min(500, area.Width * 0.45);
            Height = Math.Min(720, area.Height - 80);
            Left = Math.Max(area.Left, area.Right - Width - 40);
            Top = area.Top + 40;
            ApplyMode(false);
        }

        private void OnClosed(object sender, EventArgs e)
        {
            if (source != null)
            {
                UnregisterHotKey(source.Handle, 1);
                UnregisterHotKey(source.Handle, 2);
                UnregisterHotKey(source.Handle, 3);
                UnregisterHotKey(source.Handle, 4);
                UnregisterHotKey(source.Handle, 5);
                source.RemoveHook(WindowMessageHook);
            }
            WriteStatus("closed");
        }

        private void RestoreGeometry()
        {
            try
            {
                if (!File.Exists(statusPath)) return;
                string json = File.ReadAllText(statusPath);
                Width = ReadJsonNumber(json, "width", Width);
                Height = ReadJsonNumber(json, "height", Height);
                Left = ReadJsonNumber(json, "x", Left);
                Top = ReadJsonNumber(json, "y", Top);
                zoomFactor = Math.Max(0.5, Math.Min(2.5, ReadJsonNumber(json, "zoomFactor", zoomFactor)));
            }
            catch { }
        }

        private static double ReadJsonNumber(string json, string name, double fallback)
        {
            Match match = Regex.Match(json, "\\\"" + Regex.Escape(name) + "\\\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)", RegexOptions.IgnoreCase);
            double value;
            return match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private void WriteStatus(string state)
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                int exStyle = handle == IntPtr.Zero ? 0 : GetWindowLong(handle, GwlExStyle);
                string json = string.Format(CultureInfo.InvariantCulture,
                    "{{\n  \"processId\": {0},\n  \"windowHandle\": {1},\n  \"mode\": \"{2}\",\n  \"renderer\": \"WebView2-per-pixel-alpha\",\n  \"borderless\": true,\n  \"topmost\": true,\n  \"clickThrough\": {3},\n  \"state\": \"{4}\",\n  \"x\": {5},\n  \"y\": {6},\n  \"width\": {7},\n  \"height\": {8},\n  \"updatedAt\": \"{9}\",\n  \"zoomFactor\": {10}\n}}",
                    Process.GetCurrentProcess().Id,
                    handle.ToInt64(),
                    overlayMode ? "overlay" : "adjust",
                    (exStyle & WsExTransparent) != 0 ? "true" : "false",
                    state,
                    Left, Top, Width, Height,
                    DateTime.Now.ToString("o"), zoomFactor);
                File.WriteAllText(statusPath, json, Encoding.UTF8);
            }
            catch { }
        }
    }

    public sealed class SetupWindow : Window
    {
        private readonly TextBox urlTextBox;
        private readonly TextBlock errorText;
        public string PageUrl { get; private set; }

        public SetupWindow()
        {
            Title = "透明弹幕姬 - 首次设置";
            Width = 640;
            Height = 270;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            Background = Brushes.White;

            var root = new Grid { Margin = new Thickness(24) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var title = new TextBlock
            {
                Text = "输入你的弹幕姬网址",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid.SetRow(title, 0);
            root.Children.Add(title);

            var description = new TextBlock
            {
                Text = "支持 http:// 或 https:// 链接。网址仅保存在本机，下次启动会自动使用。",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(90, 90, 90)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            };
            Grid.SetRow(description, 1);
            root.Children.Add(description);

            urlTextBox = new TextBox
            {
                Height = 38,
                Padding = new Thickness(8, 5, 8, 5),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 14
            };
            Grid.SetRow(urlTextBox, 2);
            root.Children.Add(urlTextBox);

            errorText = new TextBlock
            {
                Foreground = Brushes.Firebrick,
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(errorText, 3);
            root.Children.Add(errorText);

            var startButton = new Button
            {
                Content = "启动透明弹幕姬",
                Width = 150,
                Height = 36,
                Margin = new Thickness(0, 18, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                IsDefault = true
            };
            startButton.Click += delegate { AcceptUrl(); };
            Grid.SetRow(startButton, 4);
            root.Children.Add(startButton);

            Content = root;
            Loaded += delegate { urlTextBox.Focus(); };
        }

        private void AcceptUrl()
        {
            string url = urlTextBox.Text.Trim();
            if (!IsValidPageUrl(url))
            {
                errorText.Text = "请输入完整有效的网址，例如 https://example.com/...";
                errorText.Visibility = Visibility.Visible;
                urlTextBox.Focus();
                return;
            }

            PageUrl = url;
            DialogResult = true;
        }

        internal static bool IsValidPageUrl(string url)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(url) &&
                Uri.TryCreate(url, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                !string.IsNullOrEmpty(uri.Host);
        }
    }

    public static class Program
    {
        private static string GetUrlFilePath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "danmaku-url.txt");
        }

        private static string LoadSavedPageUrl()
        {
            try
            {
                string path = GetUrlFilePath();
                if (!File.Exists(path)) return null;
                string url = File.ReadAllText(path, Encoding.UTF8).Trim();
                return SetupWindow.IsValidPageUrl(url) ? url : null;
            }
            catch
            {
                return null;
            }
        }

        [STAThread]
        public static void Main()
        {
            bool isFirstInstance;
            using (var instanceMutex = new System.Threading.Mutex(true, @"Local\DanmakuOverlay.Universal.SingleInstance", out isFirstInstance))
            {
                if (!isFirstInstance)
                {
                    MessageBox.Show("弹幕姬已经在运行，无需重复启动。", "透明弹幕姬", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                try
                {
                    var application = new Application();
                    string pageUrl = LoadSavedPageUrl();
                    if (string.IsNullOrEmpty(pageUrl))
                    {
                        application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                        var setup = new SetupWindow();
                        if (setup.ShowDialog() != true)
                            return;
                        pageUrl = setup.PageUrl;
                        File.WriteAllText(GetUrlFilePath(), pageUrl, new UTF8Encoding(false));
                    }

                    application.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    application.Run(new OverlayWindow(pageUrl));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "webview-startup-error.log"), ex.ToString(), Encoding.UTF8);
                    MessageBox.Show("弹幕姬启动失败：\n" + ex.Message, "透明弹幕姬", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    GC.KeepAlive(instanceMutex);
                }
            }
        }
    }
}
