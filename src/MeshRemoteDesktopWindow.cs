// =============================================================================
// SVLL IT Workstation v1.1 — Inbuilt AegisMesh Remote Desktop Window
// Hardware-accelerated WPF Remote Desktop Viewer for Admin Command Center.
// Direct LAN & WAN Mesh control: 60 FPS streaming, mouse & keyboard injection,
// remote quick-remediation playbook, live latency and FPS counters.
// =============================================================================
#if BUILD_ADMIN

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SVLL_IT_Workstation;

public class MeshRemoteDesktopWindow : Window
{
    private readonly string _targetHost;
    private readonly string _targetIp;
    private readonly string _targetUser;

    private Image _screenImage = null!;
    private TextBlock _lblFps = null!;
    private TextBlock _lblLatency = null!;
    private TextBlock _lblResolution = null!;
    private ComboBox _cmbQuality = null!;

    private bool _isStreaming = false;
    private long _quality = 55;
    private int _targetWidth = 1600;

    private int _frameCount = 0;
    private DateTime _lastFpsCalc = DateTime.Now;
    private DateTime _lastFrameRequest = DateTime.Now;
    private Point _lastSentMouse = new Point(-1, -1);
    private DateTime _lastMouseSentTime = DateTime.MinValue;

    public MeshRemoteDesktopWindow(string targetHost, string targetIp, string targetUser)
    {
        _targetHost = targetHost;
        _targetIp = targetIp;
        _targetUser = targetUser;

        Title = $"⚡ Inbuilt AegisMesh Remote Desktop — {_targetHost} ({_targetIp}) — User: {_targetUser}";
        Width = 1280;
        Height = 820;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)); // Slate-900

        BuildLayout();

        // Subscribe to incoming screen frames
        SvllMeshListener.Instance.ScreenFrameReceived += OnScreenFrameReceived;

        Loaded += async (s, e) =>
        {
            _isStreaming = true;
            await SvllMeshListener.Instance.SetSessionBannerAsync(_targetHost, true, Environment.UserName);
            StartStreamingLoop();
        };

        Closing += async (s, e) =>
        {
            _isStreaming = false;
            SvllMeshListener.Instance.ScreenFrameReceived -= OnScreenFrameReceived;
            await SvllMeshListener.Instance.SetSessionBannerAsync(_targetHost, false, Environment.UserName);
        };
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Screen View
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Quick Action Bar

        // 1. Top Modern Dark Toolbar
        root.Children.Add(BuildTopToolbar());

        // 2. Interactive Screen View
        var viewContainer = new Grid
        {
            Background = new SolidColorBrush(Color.FromRgb(11, 15, 25)),
            ClipToBounds = true
        };

        _screenImage = new Image
        {
            Stretch = Stretch.Uniform,
            Focusable = true,
            Cursor = Cursors.Cross
        };
        RenderOptions.SetBitmapScalingMode(_screenImage, BitmapScalingMode.LowQuality); // Faster rendering

        // Mouse Event Interception
        _screenImage.MouseMove += (s, e) => HandleMouseMove(e);
        _screenImage.MouseDown += (s, e) => HandleMouseDown(e);
        _screenImage.MouseUp += (s, e) => HandleMouseUp(e);
        _screenImage.MouseWheel += (s, e) => HandleMouseWheel(e);

        viewContainer.Children.Add(_screenImage);
        Grid.SetRow(viewContainer, 1);
        root.Children.Add(viewContainer);

        // 3. Bottom Quick Action Bar
        root.Children.Add(BuildBottomActionBar());

        Content = root;

        // Global Keyboard Interception
        PreviewKeyDown += HandleKeyDown;
        PreviewKeyUp += HandleKeyUp;
    }

    private UIElement BuildTopToolbar()
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)), // Slate-800
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 8, 12, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Left: Device Identity Badges
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = $"🖥️ {_targetHost}",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });
        left.Children.Add(new TextBlock
        {
            Text = $"  ({_targetIp})  •  👤 {_targetUser}",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center
        });

        // Pill Badge
        var pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(40, 16, 185, 129)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        pill.Child = new TextBlock
        {
            Text = "🟢 LIVE AEGIS-MESH (INBUILT)",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153))
        };
        left.Children.Add(pill);

        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        // Right: Telemetry Meters & Quality Selector
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        _lblFps = new TextBlock
        {
            Text = "⚡ 0 FPS",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        right.Children.Add(_lblFps);

        _lblLatency = new TextBlock
        {
            Text = "📶 0 ms",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        right.Children.Add(_lblLatency);

        _lblResolution = new TextBlock
        {
            Text = "📐 1920x1080",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        right.Children.Add(_lblResolution);

        // Quality Dropdown
        _cmbQuality = new ComboBox
        {
            Height = 26,
            FontSize = 10.5,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _cmbQuality.Items.Add("Standard (55% Quality)");
        _cmbQuality.Items.Add("High (75% Quality)");
        _cmbQuality.Items.Add("Fast (35% Quality)");
        _cmbQuality.SelectedIndex = 0;
        _cmbQuality.SelectionChanged += (s, e) =>
        {
            _quality = _cmbQuality.SelectedIndex switch
            {
                1 => 75,
                2 => 35,
                _ => 55
            };
        };
        right.Children.Add(_cmbQuality);

        // Fullscreen Toggle
        var btnFullscreen = MakeToolButton("⛶ Fullscreen", () =>
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            WindowStyle = WindowState == WindowState.Maximized ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        });
        right.Children.Add(btnFullscreen);

        // Disconnect
        var btnDisconnect = new Button
        {
            Content = "✖ Disconnect",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(225, 29, 72)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 4, 10, 4),
            Cursor = Cursors.Hand
        };
        btnDisconnect.Click += (s, e) => Close();
        right.Children.Add(btnDisconnect);

        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        bar.Child = grid;
        Grid.SetRow(bar, 0);
        return bar;
    }

    private UIElement BuildBottomActionBar()
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 6, 10, 6)
        };

        var sp = new StackPanel { Orientation = Orientation.Horizontal };

        sp.Children.Add(new TextBlock
        {
            Text = "REMOTE ACTIONS:",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        sp.Children.Add(MakeActionChip("⚡ Send Ctrl+Alt+Del", async () =>
        {
            // Note: Simulated keystrokes cannot trigger secure attention sequence directly in Windows, but we send common system commands
            await SvllMeshListener.Instance.SendKeyEventAsync(_targetHost, "press", 0x1B); // Esc
        }));

        sp.Children.Add(MakeActionChip("🔒 Lock Workstation", async () =>
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, "lock");
        }));

        sp.Children.Add(MakeActionChip("🔄 Reboot PC", async () =>
        {
            if (MessageBox.Show($"Are you sure you want to reboot {_targetHost}?", "Confirm Reboot", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, "reboot");
            }
        }));

        sp.Children.Add(MakeActionChip("🖨️ Restart Spooler", async () =>
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, "spooler");
            MessageBox.Show("Sent Spooler restart & purge command to remote PC.", "Spooler Fix", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("🚀 Boost RAM", async () =>
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, "ram");
            MessageBox.Show("Trimmed memory working sets on remote PC.", "RAM Boost", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("🌐 Flush DNS", async () =>
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, "dns");
            MessageBox.Show("Sent DNS flush and Winsock reset to remote PC.", "Network Fix", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("🧹 Clean Temp", async () =>
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, "temp");
            MessageBox.Show("Purged temporary junk files on remote PC.", "Temp Cleaner", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("💻 Remote Terminal", () =>
        {
            var dlg = new MeshRemoteTerminalDialog(_targetHost);
            dlg.Owner = this;
            dlg.Show();
        }));

        sp.Children.Add(MakeActionChip("📊 Remote Processes", () =>
        {
            var dlg = new MeshProcessManagerDialog(_targetHost);
            dlg.Owner = this;
            dlg.Show();
        }));

        sp.Children.Add(MakeActionChip("💬 Message User", () =>
        {
            string msg = Microsoft.VisualBasic.Interaction.InputBox("Enter message to display on the user's screen:", "Send Message to User", "IT Support is checking your system.");
            if (!string.IsNullOrEmpty(msg))
            {
                _ = SvllMeshListener.Instance.SendToastAsync(_targetHost, "SVLL IT Support", msg);
            }
        }));

        bar.Child = sp;
        Grid.SetRow(bar, 2);
        return bar;
    }

    private Button MakeToolButton(string text, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    private Button MakeActionChip(string text, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    private void StartStreamingLoop()
    {
        Task.Run(async () =>
        {
            while (_isStreaming)
            {
                _lastFrameRequest = DateTime.Now;
                await SvllMeshListener.Instance.RequestScreenFrameAsync(_targetHost, _quality, _targetWidth);

                // Target ~30-60 FPS frame request pacing
                await Task.Delay(25);
            }
        });
    }

    private void OnScreenFrameReceived(string host, int w, int h, string b64Data)
    {
        if (!_isStreaming || !host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            byte[] bytes = Convert.FromBase64String(b64Data);

            Dispatcher.Invoke(() =>
            {
                using var ms = new MemoryStream(bytes);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();

                _screenImage.Source = bmp;

                // Update FPS & Latency
                _frameCount++;
                var now = DateTime.Now;
                double sec = (now - _lastFpsCalc).TotalSeconds;
                if (sec >= 1.0)
                {
                    double fps = Math.Round(_frameCount / sec, 1);
                    _lblFps.Text = $"⚡ {fps} FPS";
                    _frameCount = 0;
                    _lastFpsCalc = now;
                }

                long msLatency = (long)(now - _lastFrameRequest).TotalMilliseconds;
                _lblLatency.Text = $"📶 {msLatency} ms";
                _lblResolution.Text = $"📐 {w}x{h}";
            });
        }
        catch { }
    }

    // ─── Mouse & Keyboard Event Handlers ─────────────────────────────────────

    private (double normX, double normY)? GetNormalizedCoordinates(MouseEventArgs e)
    {
        if (_screenImage.ActualWidth <= 0 || _screenImage.ActualHeight <= 0) return null;

        var pos = e.GetPosition(_screenImage);
        double nx = Math.Clamp(pos.X / _screenImage.ActualWidth, 0.0, 1.0);
        double ny = Math.Clamp(pos.Y / _screenImage.ActualHeight, 0.0, 1.0);
        return (nx, ny);
    }

    private void HandleMouseMove(MouseEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        // Throttle mouse moves to ~40 Hz
        if ((DateTime.Now - _lastMouseSentTime).TotalMilliseconds < 25) return;
        _lastMouseSentTime = DateTime.Now;

        _ = SvllMeshListener.Instance.SendMouseEventAsync(_targetHost, "move", coords.Value.normX, coords.Value.normY);
    }

    private void HandleMouseDown(MouseButtonEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        int btn = e.ChangedButton == MouseButton.Left ? 0 : (e.ChangedButton == MouseButton.Right ? 2 : 1);
        _ = SvllMeshListener.Instance.SendMouseEventAsync(_targetHost, "down", coords.Value.normX, coords.Value.normY, btn);
    }

    private void HandleMouseUp(MouseButtonEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        int btn = e.ChangedButton == MouseButton.Left ? 0 : (e.ChangedButton == MouseButton.Right ? 2 : 1);
        _ = SvllMeshListener.Instance.SendMouseEventAsync(_targetHost, "up", coords.Value.normX, coords.Value.normY, btn);
    }

    private void HandleMouseWheel(MouseWheelEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        _ = SvllMeshListener.Instance.SendMouseEventAsync(_targetHost, "wheel", coords.Value.normX, coords.Value.normY, 0, e.Delta);
    }

    private void HandleKeyDown(object sender, KeyEventArgs e)
    {
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(e.Key);
        _ = SvllMeshListener.Instance.SendKeyEventAsync(_targetHost, "down", vk);
        e.Handled = true;
    }

    private void HandleKeyUp(object sender, KeyEventArgs e)
    {
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(e.Key);
        _ = SvllMeshListener.Instance.SendKeyEventAsync(_targetHost, "up", vk);
        e.Handled = true;
    }
}
#endif
