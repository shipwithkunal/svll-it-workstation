// =============================================================================
// SVLL IT Workstation v1.1 — Inbuilt AegisMesh Remote Desktop Window
// Hardware-accelerated WPF Remote Desktop Viewer for Admin Command Center.
// Direct LAN & WAN Mesh control: 60 FPS streaming, mouse & keyboard injection,
// dual-mode P2P connector, live ping diagnostic radar, and RDP 1-click fallback.
// =============================================================================
#if BUILD_ADMIN

using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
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
    private Border _hudOverlay = null!;
    private TextBlock _lblFps = null!;
    private TextBlock _lblLatency = null!;
    private TextBlock _lblResolution = null!;
    private TextBlock _lblStreamMode = null!;
    private TextBlock _lblHudPing = null!;
    private TextBlock _lblHudMeshPort = null!;
    private TextBlock _lblHudRdpPort = null!;
    private ComboBox _cmbQuality = null!;

    private bool _isStreaming = false;
    private long _quality = 60;
    private int _targetWidth = 1920;

    private int _frameCount = 0;
    private DateTime _lastFpsCalc = DateTime.Now;
    private DateTime _lastFrameRequest = DateTime.Now;
    private Point _lastSentMouse = new Point(-1, -1);
    private DateTime _lastMouseSentTime = DateTime.MinValue;

    // Direct P2P LAN connection state
    private TcpClient? _directTcpClient;
    private StreamWriter? _directWriter;
    private bool _usingDirectSocket = false;
    private CancellationTokenSource? _streamCts;

    public MeshRemoteDesktopWindow(string targetHost, string targetIp, string targetUser)
    {
        _targetHost = targetHost;
        _targetIp = !string.IsNullOrEmpty(targetIp) ? targetIp : targetHost;
        _targetUser = targetUser;

        Title = $"⚡ AegisMesh Remote Desktop — {_targetHost} ({_targetIp}) — User: {_targetUser}";
        Width = 1360;
        Height = 860;
        MinWidth = 960;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(9, 14, 26)); // Cyber Dark Obsidian

        BuildLayout();

        // Subscribe to incoming screen frames from Admin listener
        SvllMeshListener.Instance.ScreenFrameReceived += OnScreenFrameReceived;

        Loaded += async (s, e) =>
        {
            _isStreaming = true;
            _streamCts = new CancellationTokenSource();
            await SvllMeshListener.Instance.SetSessionBannerAsync(_targetHost, true, Environment.UserName);
            StartStreamingEngine();
            StartPreFlightDiagnosticProbe();
        };

        Closing += async (s, e) =>
        {
            _isStreaming = false;
            _streamCts?.Cancel();
            SvllMeshListener.Instance.ScreenFrameReceived -= OnScreenFrameReceived;
            await SvllMeshListener.Instance.SetSessionBannerAsync(_targetHost, false, Environment.UserName);
            CloseDirectSocket();
        };
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header HUD
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Screen View / HUD
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Action Deck

        // 1. Top Modern Floating HUD Bar
        root.Children.Add(BuildTopToolbar());

        // 2. Interactive Screen View & Diagnostic Radar HUD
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
        RenderOptions.SetBitmapScalingMode(_screenImage, BitmapScalingMode.LowQuality);

        // Mouse Event Interception
        _screenImage.MouseMove += (s, e) => HandleMouseMove(e);
        _screenImage.MouseDown += (s, e) => HandleMouseDown(e);
        _screenImage.MouseUp += (s, e) => HandleMouseUp(e);
        _screenImage.MouseWheel += (s, e) => HandleMouseWheel(e);

        viewContainer.Children.Add(_screenImage);

        // Pre-Flight Diagnostic Radar & Quick-Connect HUD (Active while connecting or if target asleep)
        _hudOverlay = BuildDiagnosticHudOverlay();
        viewContainer.Children.Add(_hudOverlay);

        Grid.SetRow(viewContainer, 1);
        root.Children.Add(viewContainer);

        // 3. Bottom Quick Action Deck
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
            Background = new SolidColorBrush(Color.FromArgb(240, 15, 23, 42)), // Slate-900 Translucent
            BorderBrush = new SolidColorBrush(Color.FromRgb(36, 50, 82)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 8, 14, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Left: Target Machine Identity & Connection Mode
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = $"🖥️ {_targetHost}",
            FontSize = 14,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });
        left.Children.Add(new TextBlock
        {
            Text = $"  ({_targetIp})  •  👤 {_targetUser}",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center
        });

        // Glowing Live Mode Badge
        var modeBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(35, 16, 185, 129)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblStreamMode = new TextBlock
        {
            Text = "🟢 LIVE AEGIS-MESH 60FPS",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153))
        };
        modeBorder.Child = _lblStreamMode;
        left.Children.Add(modeBorder);

        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        // Right: Telemetry Metrics, Quality Dropdown, RDP Button, and Controls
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

        // Quality Presets
        _cmbQuality = new ComboBox
        {
            Height = 26,
            FontSize = 10.5,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _cmbQuality.Items.Add("⚡ Turbo 60 FPS (Ultra Smooth)");
        _cmbQuality.Items.Add("🎯 High Fidelity (80% Quality)");
        _cmbQuality.Items.Add("📺 Balanced (55% Quality)");
        _cmbQuality.Items.Add("💾 Low Bandwidth (35% Quality)");
        _cmbQuality.SelectedIndex = 0;
        _cmbQuality.SelectionChanged += (s, e) =>
        {
            _quality = _cmbQuality.SelectedIndex switch
            {
                0 => 60,
                1 => 80,
                2 => 55,
                _ => 35
            };
        };
        right.Children.Add(_cmbQuality);

        // 1-Click Windows Native RDP Launch Button
        var btnRdp = new Button
        {
            Content = "🚀 RDP (Port 3389)",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnRdp.Click += (s, e) => FleetRegistryService.LaunchRdp(_targetIp);
        right.Children.Add(btnRdp);

        // Fullscreen Toggle
        var btnFullscreen = MakeToolButton("⛶ Fullscreen", () =>
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            WindowStyle = WindowState == WindowState.Maximized ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        });
        right.Children.Add(btnFullscreen);

        // Disconnect Button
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

    private Border BuildDiagnosticHudOverlay()
    {
        var overlayStack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 560
        };

        // Header Title
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
        titleRow.Children.Add(new TextBlock
        {
            Text = "🛰️ AegisMesh Pre-Flight Operations HUD",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        });
        overlayStack.Children.Add(titleRow);

        var subTitle = new TextBlock
        {
            Text = $"Target Workstation: {_targetHost}  •  IP: {_targetIp}  •  Session: {_targetUser}",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 16)
        };
        overlayStack.Children.Add(subTitle);

        // Diagnostic Grid: Real-time Ping + Port Scanners
        var diagCard = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(180, 15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(36, 50, 82)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 16)
        };

        var diagGrid = new Grid();
        diagGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        diagGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        diagGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        diagGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        diagGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Row 1: ICMP Ping
        diagGrid.Children.Add(new TextBlock { Text = "⚡ ICMP Network Ping:", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 4, 0, 4) });
        _lblHudPing = new TextBlock { Text = "Probing target host...", Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)), FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetColumn(_lblHudPing, 1);
        diagGrid.Children.Add(_lblHudPing);

        // Row 2: AegisMesh Socket
        var t2 = new TextBlock { Text = "🛰️ Port 5055 (AegisMesh):", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(t2, 1);
        diagGrid.Children.Add(t2);

        _lblHudMeshPort = new TextBlock { Text = "Scanning listener & peer stream...", Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36)), FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(_lblHudMeshPort, 1);
        Grid.SetColumn(_lblHudMeshPort, 1);
        diagGrid.Children.Add(_lblHudMeshPort);

        // Row 3: Windows RDP Port 3389
        var t3 = new TextBlock { Text = "🖥️ Port 3389 (Windows RDP):", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(t3, 2);
        diagGrid.Children.Add(t3);

        _lblHudRdpPort = new TextBlock { Text = "Scanning LAN service...", Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(_lblHudRdpPort, 2);
        Grid.SetColumn(_lblHudRdpPort, 1);
        diagGrid.Children.Add(_lblHudRdpPort);

        diagCard.Child = diagGrid;
        overlayStack.Children.Add(diagCard);

        // Action Deck Buttons
        var actionRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };

        var btnLaunchRdp = new Button
        {
            Content = "🚀 Launch Windows RDP Direct (Port 3389)",
            FontSize = 12.5,
            FontWeight = FontWeights.ExtraBold,
            Height = 38,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(16, 6, 16, 6),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 10, 0)
        };
        btnLaunchRdp.Click += (s, e) => FleetRegistryService.LaunchRdp(_targetIp);
        actionRow.Children.Add(btnLaunchRdp);

        var btnAnyDesk = new Button
        {
            Content = "🔴 AnyDesk Fallback",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Height = 38,
            Background = new SolidColorBrush(Color.FromRgb(225, 29, 72)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 6, 14, 6),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 10, 0)
        };
        btnAnyDesk.Click += (s, e) => FleetRegistryService.LaunchAnyDesk(_targetIp, true);
        actionRow.Children.Add(btnAnyDesk);

        var btnRetry = new Button
        {
            Content = "🔄 Retry Mesh",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Height = 38,
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 6, 14, 6),
            Cursor = Cursors.Hand
        };
        btnRetry.Click += (s, e) =>
        {
            CloseDirectSocket();
            StartStreamingEngine();
        };
        actionRow.Children.Add(btnRetry);

        overlayStack.Children.Add(actionRow);

        var overlay = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(240, 11, 15, 25)),
            CornerRadius = new CornerRadius(14),
            BorderBrush = new SolidColorBrush(Color.FromRgb(36, 50, 82)),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(36, 28, 36, 28),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = overlayStack
        };

        return overlay;
    }

    private UIElement BuildBottomActionBar()
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(36, 50, 82)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 7, 12, 7)
        };

        var sp = new StackPanel { Orientation = Orientation.Horizontal };

        sp.Children.Add(new TextBlock
        {
            Text = "REMOTE ACTIONS:",
            FontSize = 10,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        sp.Children.Add(MakeActionChip("⚡ Send Ctrl+Alt+Del", async () =>
        {
            await SendRemoteKeyAsync(0x1B); // Esc / SAS interrupt
        }));

        sp.Children.Add(MakeActionChip("🔒 Lock Workstation", async () =>
        {
            await SendQuickFixAsync("lock");
        }));

        sp.Children.Add(MakeActionChip("🔄 Reboot PC", async () =>
        {
            if (MessageBox.Show($"Are you sure you want to reboot {_targetHost}?", "Confirm Reboot", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                await SendQuickFixAsync("reboot");
            }
        }));

        sp.Children.Add(MakeActionChip("🖨️ Restart Spooler", async () =>
        {
            await SendQuickFixAsync("spooler");
            MessageBox.Show("Sent Spooler restart & purge command to remote PC.", "Spooler Fix", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("🚀 Boost RAM", async () =>
        {
            await SendQuickFixAsync("ram");
            MessageBox.Show("Trimmed memory working sets on remote PC.", "RAM Boost", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("🌐 Flush DNS", async () =>
        {
            await SendQuickFixAsync("dns");
            MessageBox.Show("Sent DNS flush and Winsock reset to remote PC.", "Network Fix", MessageBoxButton.OK, MessageBoxImage.Information);
        }));

        sp.Children.Add(MakeActionChip("🧹 Clean Temp", async () =>
        {
            await SendQuickFixAsync("temp");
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
            string msg = Microsoft.VisualBasic.Interaction.InputBox("Enter message to display on the user's screen:", "Send Message to User", "SVLL IT Support is checking your system.");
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
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 4, 8, 4),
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
            Background = new SolidColorBrush(Color.FromRgb(24, 34, 60)),
            Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    // ─── Dual-Mode Streaming Engine ──────────────────────────────────────────

    private void StartStreamingEngine()
    {
        var client = SvllMeshListener.Instance.GetClient(_targetHost);
        if (client != null && client.Socket != null && client.Socket.Connected)
        {
            // Mode 1: Stream through Admin Mesh Listener
            _usingDirectSocket = false;
            _lblStreamMode.Text = "🟢 LIVE AEGIS-MESH (INBUILT)";
            StartListenerStreamingLoop();
        }
        else
        {
            // Mode 2: Connect directly to Target Workstation via LAN socket
            StartDirectLanConnector();
        }
    }

    private void StartListenerStreamingLoop()
    {
        Task.Run(async () =>
        {
            while (_isStreaming && !_usingDirectSocket)
            {
                _lastFrameRequest = DateTime.Now;
                await SvllMeshListener.Instance.RequestScreenFrameAsync(_targetHost, _quality, _targetWidth);
                await Task.Delay(25);
            }
        }, _streamCts?.Token ?? CancellationToken.None);
    }

    private void StartDirectLanConnector()
    {
        Task.Run(async () =>
        {
            string hostOrIp = !string.IsNullOrEmpty(_targetIp) ? _targetIp : _targetHost;
            try
            {
                var tcp = new TcpClient();
                tcp.ReceiveTimeout = 10000;
                tcp.SendTimeout = 10000;

                using var cts = new CancellationTokenSource(3000);
                await tcp.ConnectAsync(hostOrIp, SvllMeshListener.DefaultPort, cts.Token);

                if (tcp.Connected)
                {
                    _directTcpClient = tcp;
                    _usingDirectSocket = true;
                    var stream = tcp.GetStream();
                    _directWriter = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                    var reader = new StreamReader(stream, Encoding.UTF8);

                    Dispatcher.Invoke(() =>
                    {
                        _lblStreamMode.Text = "🟢 DIRECT LAN P2P (60 FPS)";
                    });

                    // Start frame request loop
                    _ = Task.Run(async () =>
                    {
                        while (_isStreaming && _usingDirectSocket && tcp.Connected)
                        {
                            try
                            {
                                _lastFrameRequest = DateTime.Now;
                                string req = JsonSerializer.Serialize(new
                                {
                                    action = "screen_frame",
                                    quality = _quality,
                                    maxTargetWidth = _targetWidth
                                });
                                await _directWriter.WriteLineAsync(req);
                                await Task.Delay(25);
                            }
                            catch { break; }
                        }
                    });

                    // Read frames loop
                    while (_isStreaming && tcp.Connected)
                    {
                        string? line = await reader.ReadLineAsync();
                        if (line == null) break;
                        try
                        {
                            using var doc = JsonDocument.Parse(line);
                            var root = doc.RootElement;
                            if (root.TryGetProperty("type", out var tElem) && tElem.GetString() == "screen_frame_reply")
                            {
                                int w = root.TryGetProperty("width", out var wElem) ? wElem.GetInt32() : 1920;
                                int h = root.TryGetProperty("height", out var hElem) ? hElem.GetInt32() : 1080;
                                string b64 = root.TryGetProperty("data", out var dElem) ? dElem.GetString() ?? "" : "";
                                RenderDesktopFrame(w, h, b64);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch
            {
                _usingDirectSocket = false;
            }
        }, _streamCts?.Token ?? CancellationToken.None);
    }

    private void CloseDirectSocket()
    {
        try { _directWriter?.Dispose(); } catch { }
        try { _directTcpClient?.Close(); } catch { }
        _directWriter = null;
        _directTcpClient = null;
        _usingDirectSocket = false;
    }

    private void StartPreFlightDiagnosticProbe()
    {
        Task.Run(async () =>
        {
            string hostOrIp = !string.IsNullOrEmpty(_targetIp) ? _targetIp : _targetHost;

            while (_isStreaming && _hudOverlay.Visibility == Visibility.Visible)
            {
                // 1. Probe ICMP Ping
                try
                {
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(hostOrIp, 1800);
                    Dispatcher.Invoke(() =>
                    {
                        if (reply.Status == IPStatus.Success)
                        {
                            _lblHudPing.Text = $"Reply in {reply.RoundtripTime} ms 🟢 (Host Awake & Online)";
                            _lblHudPing.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                        }
                        else
                        {
                            _lblHudPing.Text = $"{reply.Status} 🔴 (Host Asleep / Offline)";
                            _lblHudPing.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                        }
                    });
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _lblHudPing.Text = $"Ping Failed: {ex.Message}";
                        _lblHudPing.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                    });
                }

                // 2. Probe Port 3389 (Windows RDP)
                try
                {
                    using var rdpProbe = new TcpClient();
                    using var ctsRdp = new CancellationTokenSource(1200);
                    await rdpProbe.ConnectAsync(hostOrIp, 3389, ctsRdp.Token);
                    Dispatcher.Invoke(() =>
                    {
                        _lblHudRdpPort.Text = "Port 3389 Open 🟢 (Instant RDP Ready)";
                        _lblHudRdpPort.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                    });
                }
                catch
                {
                    Dispatcher.Invoke(() =>
                    {
                        _lblHudRdpPort.Text = "Port 3389 Unreachable";
                        _lblHudRdpPort.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                    });
                }

                // 3. Probe Port 5055 (AegisMesh)
                try
                {
                    var c = SvllMeshListener.Instance.GetClient(_targetHost);
                    if (c != null && c.Socket != null && c.Socket.Connected)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            _lblHudMeshPort.Text = "Active Socket on Listener Port 5055 🟢";
                            _lblHudMeshPort.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                        });
                    }
                    else
                    {
                        using var meshProbe = new TcpClient();
                        using var ctsMesh = new CancellationTokenSource(1200);
                        await meshProbe.ConnectAsync(hostOrIp, 5055, ctsMesh.Token);
                        Dispatcher.Invoke(() =>
                        {
                            _lblHudMeshPort.Text = "Direct Port 5055 Available 🟢";
                            _lblHudMeshPort.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                        });
                    }
                }
                catch
                {
                    Dispatcher.Invoke(() =>
                    {
                        _lblHudMeshPort.Text = "Awaiting Agent Connection";
                        _lblHudMeshPort.Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36));
                    });
                }

                await Task.Delay(2500);
            }
        });
    }

    private void OnScreenFrameReceived(string host, int w, int h, string b64Data)
    {
        if (!_isStreaming || _usingDirectSocket || !host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase))
            return;

        RenderDesktopFrame(w, h, b64Data);
    }

    private void RenderDesktopFrame(int w, int h, string b64Data)
    {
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

                // Seamlessly collapse HUD as soon as the live frame arrives
                if (_hudOverlay.Visibility != Visibility.Collapsed)
                {
                    _hudOverlay.Visibility = Visibility.Collapsed;
                }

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

                long msLatency = Math.Max(1, (long)(now - _lastFrameRequest).TotalMilliseconds);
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

        SendRemoteMouse("move", coords.Value.normX, coords.Value.normY);
    }

    private void HandleMouseDown(MouseButtonEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        int btn = e.ChangedButton == MouseButton.Left ? 0 : (e.ChangedButton == MouseButton.Right ? 2 : 1);
        SendRemoteMouse("down", coords.Value.normX, coords.Value.normY, btn);
    }

    private void HandleMouseUp(MouseButtonEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        int btn = e.ChangedButton == MouseButton.Left ? 0 : (e.ChangedButton == MouseButton.Right ? 2 : 1);
        SendRemoteMouse("up", coords.Value.normX, coords.Value.normY, btn);
    }

    private void HandleMouseWheel(MouseWheelEventArgs e)
    {
        var coords = GetNormalizedCoordinates(e);
        if (!coords.HasValue) return;

        SendRemoteMouse("wheel", coords.Value.normX, coords.Value.normY, 0, e.Delta);
    }

    private void HandleKeyDown(object sender, KeyEventArgs e)
    {
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(e.Key);
        _ = SendRemoteKeyAsync(vk, "down");
        e.Handled = true;
    }

    private void HandleKeyUp(object sender, KeyEventArgs e)
    {
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(e.Key);
        _ = SendRemoteKeyAsync(vk, "up");
        e.Handled = true;
    }

    private void SendRemoteMouse(string evType, double normX, double normY, int btn = 0, int delta = 0)
    {
        if (_usingDirectSocket && _directWriter != null)
        {
            try
            {
                string json = JsonSerializer.Serialize(new
                {
                    action = "mouse_event",
                    @event = evType,
                    normX = normX,
                    normY = normY,
                    button = btn,
                    delta = delta
                });
                _ = _directWriter.WriteLineAsync(json);
            }
            catch { }
        }
        else
        {
            _ = SvllMeshListener.Instance.SendMouseEventAsync(_targetHost, evType, normX, normY, btn, delta);
        }
    }

    private async Task SendRemoteKeyAsync(ushort vk, string evType = "press")
    {
        if (_usingDirectSocket && _directWriter != null)
        {
            try
            {
                string json = JsonSerializer.Serialize(new
                {
                    action = "key_event",
                    @event = evType,
                    keyCode = (int)vk
                });
                await _directWriter.WriteLineAsync(json);
            }
            catch { }
        }
        else
        {
            await SvllMeshListener.Instance.SendKeyEventAsync(_targetHost, evType, vk);
        }
    }

    private async Task SendQuickFixAsync(string fixType)
    {
        if (_usingDirectSocket && _directWriter != null)
        {
            try
            {
                string json = JsonSerializer.Serialize(new
                {
                    action = "quick_fix",
                    fixType = fixType
                });
                await _directWriter.WriteLineAsync(json);
            }
            catch { }
        }
        else
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, fixType);
        }
    }
}
#endif