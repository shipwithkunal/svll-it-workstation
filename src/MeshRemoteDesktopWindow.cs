// =============================================================================
// SVLL IT Workstation v1.1 — Inbuilt AegisMesh Remote Desktop Window
// Hardware-accelerated WPF Remote Desktop Viewer for Admin Command Center.
// Direct LAN & WAN Mesh control: 60 FPS streaming, mouse & keyboard injection,
// dual-mode P2P connector, live ping diagnostic radar, and RDP 1-click fallback.
// =============================================================================

using System;
using System.Collections.Generic;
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
    private ComboBox _cmbMonitor = null!;

    private bool _isStreaming = false;
    private long _quality = 50;
    private int _targetWidth = 1366;
    private int _monitorIndex = 0;
    private bool _updatingMonitorList = false;

    private int _frameCount = 0;
    private DateTime _lastFpsCalc = DateTime.Now;
    private DateTime _lastFrameRequest = DateTime.Now;
    private DateTime _lastIdleHudUpdate = DateTime.MinValue;
    private Point _lastSentMouse = new Point(-1, -1);
    private DateTime _lastMouseSentTime = DateTime.MinValue;

    // Direct P2P LAN connection state
    private TcpClient? _directTcpClient;
    private StreamWriter? _directWriter;
    private readonly SemaphoreSlim _directWriteLock = new(1, 1);
    private readonly SemaphoreSlim _frameAckSignal = new(0, 1);
    private bool _usingDirectSocket = false;
    private CancellationTokenSource? _streamCts;
    private DateTime _lastRemoteInputUtc = DateTime.UtcNow;
    private DispatcherTimer? _sessionIdleTimer;

    // Coalesced decode pipeline (latest-frame-wins, drops backlog frames cleanly)
    private int _forceKeyframePending = 1;
    private volatile bool _hasInitialFrame = false;
    private readonly object _frameSlotLock = new();
    private (int w, int h, string b64)? _latestEncodedFrame;
    private (BitmapImage? bmp, byte[]? bgra, int bgraW, int bgraH, int w, int h, long msLatency)? _latestDecodedFrame;
    private byte[]? _bgraScratch;
    private byte[]? _bgraSpare;
    private WriteableBitmap? _reusableScreenBitmap;
    private bool _isDecodingFrame = false;
    private int _uiRenderQueued = 0;

    public MeshRemoteDesktopWindow(string targetHost, string targetIp, string targetUser)
    {
        _targetHost = targetHost;
        _targetIp = !string.IsNullOrEmpty(targetIp) ? targetIp : targetHost;
        _targetUser = targetUser;

        Title = $"⚡ NEON Remote Desktop — {_targetHost} ({_targetIp}) — User: {_targetUser}";
        Width = 1360;
        Height = 860;
        MinWidth = 960;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(9, 14, 26)); // Cyber Dark Obsidian

        BuildLayout();

        // Track remote viewer input to auto-lock after 15 minutes of inactivity
        PreviewMouseMove += (_, _) => RecordRemoteActivity();
        PreviewMouseDown += (_, _) => RecordRemoteActivity();
        PreviewMouseWheel += (_, _) => RecordRemoteActivity();
        PreviewKeyDown += (_, _) => RecordRemoteActivity();

        // Subscribe to incoming NEON frames, monitors, clipboard & hardware inventory
        SvllMeshListener.Instance.ScreenFrameStatusReceived += OnScreenFrameStatusReceived;
        SvllMeshListener.Instance.MonitorsListReceived += OnMonitorsListReceived;
        SvllMeshListener.Instance.ClipboardReceived += OnClipboardReceived;
        SvllMeshListener.Instance.InventoryReceived += OnInventoryReceived;

        Loaded += async (s, e) =>
        {
            _isStreaming = true;
            _hasInitialFrame = false;
            Interlocked.Exchange(ref _forceKeyframePending, 1);
            _streamCts = new CancellationTokenSource();
            _lastRemoteInputUtc = DateTime.UtcNow;
            StartIdleAutoLockTimer();
            await SvllMeshListener.Instance.SetSessionBannerAsync(_targetHost, true, Environment.UserName);
            StartStreamingEngine();
            StartPreFlightDiagnosticProbe();
        };

        Closing += async (s, e) =>
        {
            _isStreaming = false;
            try { _sessionIdleTimer?.Stop(); } catch { }
            _streamCts?.Cancel();
            SvllMeshListener.Instance.ScreenFrameStatusReceived -= OnScreenFrameStatusReceived;
            SvllMeshListener.Instance.MonitorsListReceived -= OnMonitorsListReceived;
            SvllMeshListener.Instance.ClipboardReceived -= OnClipboardReceived;
            SvllMeshListener.Instance.InventoryReceived -= OnInventoryReceived;
            lock (_frameSlotLock)
            {
                _latestEncodedFrame = null;
                _latestDecodedFrame = null;
            }
            await SvllMeshListener.Instance.SetSessionBannerAsync(_targetHost, false, Environment.UserName);
            CloseDirectSocket();
        };
    }

    private void RecordRemoteActivity()
    {
        _lastRemoteInputUtc = DateTime.UtcNow;
        AdminAuthService.Instance.RecordActivity(_lastRemoteInputUtc);
    }

    private void StartIdleAutoLockTimer()
    {
        _sessionIdleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _sessionIdleTimer.Tick += (_, _) =>
        {
            if (DateTime.UtcNow - _lastRemoteInputUtc >= AdminAuthService.Instance.InactivityAutoLockTimeout)
            {
                _sessionIdleTimer?.Stop();
                AdminAuthService.Instance.LockAdmin();
                Close();
            }
        };
        _sessionIdleTimer.Start();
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
            Text = "🟢 LIVE NEON AGENT v2.0",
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

        // Monitor Selector (NEON Multi-Monitor Support)
        _cmbMonitor = new ComboBox
        {
            Height = 34,
            FontSize = 11.5,
            Padding = new Thickness(10, 3, 26, 3),
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _cmbMonitor.Items.Add(new ComboBoxItem { Content = "🖥️ Display 1 (Primary)", Tag = 0 });
        _cmbMonitor.Items.Add(new ComboBoxItem { Content = "🖥️ All Monitors", Tag = -1 });
        _cmbMonitor.SelectedIndex = 0;
        _cmbMonitor.SelectionChanged += (s, e) =>
        {
            if (_updatingMonitorList) return;
            if (_cmbMonitor.SelectedItem is ComboBoxItem cbi && cbi.Tag is int idx)
            {
                _monitorIndex = idx;
                Interlocked.Exchange(ref _forceKeyframePending, 1);
            }
        };
        right.Children.Add(_cmbMonitor);

        // Quality Presets
        _cmbQuality = new ComboBox
        {
            Height = 34,
            FontSize = 11.5,
            Padding = new Thickness(10, 3, 26, 3),
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _cmbQuality.Items.Add("⚡ Turbo Balanced (Low CPU, 1366px)");
        _cmbQuality.Items.Add("🎯 High Fidelity (78% HD, 1920px)");
        _cmbQuality.Items.Add("📺 Crisp Compact (42% Quality)");
        _cmbQuality.Items.Add("💾 Ultra Low Bandwidth (30% Quality)");
        _cmbQuality.SelectedIndex = 0;
        _cmbQuality.SelectionChanged += (s, e) =>
        {
            (_quality, _targetWidth) = _cmbQuality.SelectedIndex switch
            {
                0 => (50L, 1366),
                1 => (78L, 1920),
                2 => (42L, 1280),
                _ => (30L, 1024)
            };
            Interlocked.Exchange(ref _forceKeyframePending, 1);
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
            Text = "🛰️ NEON Agent Pre-Flight Operations HUD",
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

        // Row 2: NEON Agent Socket
        var t2 = new TextBlock { Text = "🛰️ Port 5055 (NEON Agent):", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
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
            Content = "🔄 Retry NEON",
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

        sp.Children.Add(MakeActionChip("📋 Push Clipboard", async () =>
        {
            try
            {
                string txt = Clipboard.ContainsText() ? Clipboard.GetText() : "";
                if (string.IsNullOrEmpty(txt))
                {
                    MessageBox.Show("Local Windows clipboard has no text to send.", "NEON Clipboard", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (_usingDirectSocket && _directWriter != null)
                {
                    await WriteDirectLineAsync(JsonSerializer.Serialize(new { action = "clipboard_set", text = txt }));
                }
                else
                {
                    await SvllMeshListener.Instance.SetRemoteClipboardAsync(_targetHost, txt);
                }
                MessageBox.Show($"Sent {txt.Length} characters to {_targetHost}'s clipboard.", "NEON Clipboard", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Clipboard send error: {ex.Message}", "NEON Clipboard", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }));

        sp.Children.Add(MakeActionChip("📥 Pull Clipboard", async () =>
        {
            if (_usingDirectSocket && _directWriter != null)
                await WriteDirectLineAsync(JsonSerializer.Serialize(new { action = "clipboard_get", reqId = Guid.NewGuid().ToString("N") }));
            else
                await SvllMeshListener.Instance.RequestClipboardAsync(_targetHost);
        }));

        sp.Children.Add(MakeActionChip("🧬 System Info", async () =>
        {
            if (_usingDirectSocket && _directWriter != null)
                await WriteDirectLineAsync(JsonSerializer.Serialize(new { action = "neon_inventory" }));
            else
                await SvllMeshListener.Instance.RequestInventoryAsync(_targetHost);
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
            _lblStreamMode.Text = "🟢 LIVE NEON AGENT (INBUILT)";
            _ = SvllMeshListener.Instance.RequestMonitorsAsync(_targetHost);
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
            var token = _streamCts?.Token ?? CancellationToken.None;
            while (_isStreaming && !_usingDirectSocket && !token.IsCancellationRequested)
            {
                try
                {
                    // Drain stale ack signal before sending next request
                    while (_frameAckSignal.CurrentCount > 0) _frameAckSignal.Wait(0);

                    bool force = Interlocked.Exchange(ref _forceKeyframePending, 0) == 1 || !_hasInitialFrame;
                    _lastFrameRequest = DateTime.Now;
                    await SvllMeshListener.Instance.RequestScreenFrameAsync(_targetHost, _quality, _targetWidth, force, _monitorIndex);

                    // Wait for frame ack (or 900ms watchdog timeout on WAN loss) to prevent stalls & queue bloat
                    await _frameAckSignal.WaitAsync(900, token);
                    await Task.Delay(1, token);
                }
                catch (OperationCanceledException) { break; }
                catch { try { await Task.Delay(50, token); } catch { break; } }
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
                tcp.NoDelay = true;
                tcp.SendBufferSize = 262144;
                tcp.ReceiveBufferSize = 262144;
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

                    _ = Dispatcher.BeginInvoke(() =>
                    {
                        _lblStreamMode.Text = "🟢 NEON DIRECT LAN P2P (60 FPS)";
                    });

                    var token = _streamCts?.Token ?? CancellationToken.None;
                    await WriteDirectLineAsync(JsonSerializer.Serialize(new { action = "monitors_list" }));

                    // Ack-driven frame request loop (no TCP queue congestion)
                    _ = Task.Run(async () =>
                    {
                        while (_isStreaming && _usingDirectSocket && tcp.Connected && !token.IsCancellationRequested)
                        {
                            try
                            {
                                while (_frameAckSignal.CurrentCount > 0) _frameAckSignal.Wait(0);
                                bool force = Interlocked.Exchange(ref _forceKeyframePending, 0) == 1 || !_hasInitialFrame;
                                _lastFrameRequest = DateTime.Now;
                                string req = JsonSerializer.Serialize(new
                                {
                                    action = "screen_frame",
                                    quality = _quality,
                                    maxTargetWidth = _targetWidth,
                                    force = force,
                                    monitorIndex = _monitorIndex
                                });
                                await WriteDirectLineAsync(req);
                                await _frameAckSignal.WaitAsync(900, token);
                                await Task.Delay(1, token);
                            }
                            catch { break; }
                        }
                    }, token);

                    // Read frames & NEON control replies with cancellation
                    while (_isStreaming && tcp.Connected && !token.IsCancellationRequested)
                    {
                        string? line = await reader.ReadLineAsync(token);
                        if (line == null) break;
                        try
                        {
                            using var doc = JsonDocument.Parse(line);
                            var root = doc.RootElement;
                            if (root.TryGetProperty("type", out var tElem))
                            {
                                string msgType = tElem.GetString() ?? "";
                                if (msgType == "screen_frame_reply")
                                {
                                    int w = root.TryGetProperty("width", out var wElem) ? wElem.GetInt32() : 1920;
                                    int h = root.TryGetProperty("height", out var hElem) ? hElem.GetInt32() : 1080;
                                    string b64 = root.TryGetProperty("data", out var dElem) ? dElem.GetString() ?? "" : "";
                                    HandleIncomingScreenFrame(w, h, b64, unchanged: false);
                                }
                                else if (msgType == "screen_frame_unchanged")
                                {
                                    int w = root.TryGetProperty("width", out var wElem) ? wElem.GetInt32() : 1920;
                                    int h = root.TryGetProperty("height", out var hElem) ? hElem.GetInt32() : 1080;
                                    HandleIncomingScreenFrame(w, h, "", unchanged: true);
                                }
                                else if (msgType == "monitors_list_reply")
                                {
                                    HandleMonitorsUpdated(SvllMeshListener.ParseMonitorList(root));
                                }
                                else if (msgType == "clipboard_reply")
                                {
                                    string clipText = root.TryGetProperty("text", out var cElem) ? cElem.GetString() ?? "" : "";
                                    ShowRemoteClipboard(clipText);
                                }
                                else if (msgType == "neon_inventory_reply")
                                {
                                    ShowRemoteInventory(root.GetRawText());
                                }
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

    private void UpdateProbeLabel(TextBlock lbl, string text, Color color)
    {
        if (!_isStreaming) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (!_isStreaming) return;
            lbl.Text = text;
            lbl.Foreground = new SolidColorBrush(color);
        });
    }

    private void StartPreFlightDiagnosticProbe()
    {
        var token = _streamCts?.Token ?? CancellationToken.None;
        Task.Run(async () =>
        {
            string hostOrIp = !string.IsNullOrEmpty(_targetIp) ? _targetIp : _targetHost;

            while (_isStreaming && !token.IsCancellationRequested)
            {
                bool hudVisible = false;
                try
                {
                    hudVisible = await Dispatcher.InvokeAsync(() => _hudOverlay.Visibility == Visibility.Visible, DispatcherPriority.Background, token);
                }
                catch { break; }
                if (!hudVisible) break;

                // 1. Probe ICMP Ping
                try
                {
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(hostOrIp, 1800);
                    if (reply.Status == IPStatus.Success)
                        UpdateProbeLabel(_lblHudPing, $"Reply in {reply.RoundtripTime} ms 🟢 (Host Awake & Online)", Color.FromRgb(52, 211, 153));
                    else
                        UpdateProbeLabel(_lblHudPing, $"{reply.Status} 🔴 (Host Asleep / Offline)", Color.FromRgb(248, 113, 113));
                }
                catch (Exception ex)
                {
                    UpdateProbeLabel(_lblHudPing, $"Ping Failed: {ex.Message}", Color.FromRgb(248, 113, 113));
                }

                if (!_isStreaming || token.IsCancellationRequested) break;

                // 2. Probe Port 3389 (Windows RDP)
                try
                {
                    using var rdpProbe = new TcpClient();
                    using var ctsRdp = CancellationTokenSource.CreateLinkedTokenSource(token);
                    ctsRdp.CancelAfter(1200);
                    await rdpProbe.ConnectAsync(hostOrIp, 3389, ctsRdp.Token);
                    UpdateProbeLabel(_lblHudRdpPort, "Port 3389 Open 🟢 (Instant RDP Ready)", Color.FromRgb(52, 211, 153));
                }
                catch
                {
                    UpdateProbeLabel(_lblHudRdpPort, "Port 3389 Unreachable", Color.FromRgb(148, 163, 184));
                }

                if (!_isStreaming || token.IsCancellationRequested) break;

                // 3. Probe Port 5055 (AegisMesh)
                try
                {
                    var c = SvllMeshListener.Instance.GetClient(_targetHost);
                    if (c != null && c.Socket != null && c.Socket.Connected)
                    {
                        UpdateProbeLabel(_lblHudMeshPort, "Active Socket on Listener Port 5055 🟢", Color.FromRgb(52, 211, 153));
                    }
                    else
                    {
                        using var meshProbe = new TcpClient();
                        using var ctsMesh = CancellationTokenSource.CreateLinkedTokenSource(token);
                        ctsMesh.CancelAfter(1200);
                        await meshProbe.ConnectAsync(hostOrIp, 5055, ctsMesh.Token);
                        UpdateProbeLabel(_lblHudMeshPort, "Direct Port 5055 Available 🟢", Color.FromRgb(52, 211, 153));
                    }
                }
                catch
                {
                    UpdateProbeLabel(_lblHudMeshPort, "Awaiting Agent Connection", Color.FromRgb(251, 191, 36));
                }

                try { await Task.Delay(2500, token); }
                catch (OperationCanceledException) { break; }
            }
        }, token);
    }

    private void OnMonitorsListReceived(string host, List<NeonMonitorInfo> monitors)
    {
        if (!_isStreaming || _usingDirectSocket || !host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase))
            return;
        HandleMonitorsUpdated(monitors);
    }

    private void HandleMonitorsUpdated(List<NeonMonitorInfo> monitors)
    {
        if (monitors == null || monitors.Count == 0) return;
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (!_isStreaming) return;
            _updatingMonitorList = true;
            try
            {
                int prevIdx = _monitorIndex;
                _cmbMonitor.Items.Clear();
                foreach (var m in monitors)
                {
                    string tagText = m.IsPrimary ? $"Display {m.Index + 1} (Primary {m.Width}x{m.Height})" : $"Display {m.Index + 1} ({m.Width}x{m.Height})";
                    _cmbMonitor.Items.Add(new ComboBoxItem { Content = $"🖥️ {tagText}", Tag = m.Index });
                }
                if (monitors.Count > 1)
                {
                    _cmbMonitor.Items.Add(new ComboBoxItem { Content = "🖥️ All Monitors (Virtual)", Tag = -1 });
                }
                for (int i = 0; i < _cmbMonitor.Items.Count; i++)
                {
                    if (_cmbMonitor.Items[i] is ComboBoxItem cbi && cbi.Tag is int idx && idx == prevIdx)
                    {
                        _cmbMonitor.SelectedIndex = i;
                        return;
                    }
                }
                if (_cmbMonitor.Items.Count > 0) _cmbMonitor.SelectedIndex = 0;
            }
            finally
            {
                _updatingMonitorList = false;
            }
        });
    }

    private void OnClipboardReceived(string host, string clipText)
    {
        if (!_isStreaming || _usingDirectSocket || !host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase))
            return;
        ShowRemoteClipboard(clipText);
    }

    private void ShowRemoteClipboard(string clipText)
    {
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (!_isStreaming) return;
            if (string.IsNullOrEmpty(clipText))
            {
                MessageBox.Show($"Remote clipboard on {_targetHost} is empty (no text).", "NEON Clipboard", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try { Clipboard.SetText(clipText); } catch { }
            string preview = clipText.Length > 350 ? clipText.Substring(0, 350) + "..." : clipText;
            MessageBox.Show($"Copied remote clipboard ({clipText.Length} chars) to your local clipboard:\n\n{preview}", "NEON Clipboard", MessageBoxButton.OK, MessageBoxImage.Information);
        });
    }

    private void OnInventoryReceived(string host, string rawJson)
    {
        if (!_isStreaming || _usingDirectSocket || !host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase))
            return;
        ShowRemoteInventory(rawJson);
    }

    private void ShowRemoteInventory(string rawJson)
    {
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (!_isStreaming) return;
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                var r = doc.RootElement;
                string eng = r.TryGetProperty("agentEngine", out var eEl) ? eEl.GetString() ?? "NEON" : "NEON";
                string os = r.TryGetProperty("os", out var oEl) ? oEl.GetString() ?? "" : "";
                int cores = r.TryGetProperty("cpuCores", out var cEl) ? cEl.GetInt32() : 0;
                double cpu = r.TryGetProperty("cpuLoad", out var clEl) ? clEl.GetDouble() : 0;
                double ram = r.TryGetProperty("ramUsage", out var rmEl) ? rmEl.GetDouble() : 0;
                long up = r.TryGetProperty("uptimeSeconds", out var uEl) ? uEl.GetInt64() : 0;
                bool ac = r.TryGetProperty("acOnline", out var aEl) && aEl.GetBoolean();
                int bat = r.TryGetProperty("batteryPercent", out var bEl) ? bEl.GetInt32() : -1;

                var sb = new StringBuilder();
                sb.AppendLine($"Host: {_targetHost} ({_targetIp}) • Engine: {eng}");
                sb.AppendLine($"OS: {os}");
                sb.AppendLine($"CPU: {cores} cores @ {cpu:0.0}% • RAM Usage: {ram:0.0}%");
                sb.AppendLine($"Uptime: {TimeSpan.FromSeconds(up):dd\\d\\ hh\\h\\ mm\\m} • Power: {(ac ? "AC" : "Battery")}{(bat >= 0 ? $" ({bat}%)" : "")}");

                if (r.TryGetProperty("disks", out var dArr) && dArr.ValueKind == JsonValueKind.Array)
                {
                    sb.AppendLine("\nFixed Disks:");
                    foreach (var d in dArr.EnumerateArray())
                        sb.AppendLine($"  • {d.GetProperty("name").GetString()} ({d.GetProperty("label").GetString()}): {d.GetProperty("freeGb").GetDouble()} GB free / {d.GetProperty("totalGb").GetDouble()} GB");
                }
                if (r.TryGetProperty("nics", out var nArr) && nArr.ValueKind == JsonValueKind.Array)
                {
                    sb.AppendLine("\nActive Network Adapters:");
                    foreach (var n in nArr.EnumerateArray())
                        sb.AppendLine($"  • {n.GetProperty("name").GetString()} [{n.GetProperty("type").GetString()}]: {n.GetProperty("ipv4").GetString()} ({n.GetProperty("speedMbps").GetInt64()} Mbps)");
                }

                MessageBox.Show(sb.ToString(), $"NEON Endpoint Inventory — {_targetHost}", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not parse NEON inventory: {ex.Message}", "NEON Inventory", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        });
    }

    private void OnScreenFrameStatusReceived(string host, int w, int h, string b64Data, bool unchanged)
    {
        if (!_isStreaming || _usingDirectSocket || !host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase))
            return;

        HandleIncomingScreenFrame(w, h, b64Data, unchanged);
    }

    private void HandleIncomingScreenFrame(int w, int h, string b64Data, bool unchanged)
    {
        try
        {
            long msLatency = Math.Max(1, (long)(DateTime.Now - _lastFrameRequest).TotalMilliseconds);

            // Signal ack gate immediately so next frame request can pipeline cleanly
            try { if (_frameAckSignal.CurrentCount == 0) _frameAckSignal.Release(); } catch { }

            if (unchanged || string.IsNullOrEmpty(b64Data))
            {
                if (!_hasInitialFrame)
                    Interlocked.Exchange(ref _forceKeyframePending, 1);

                var nowUtc = DateTime.UtcNow;
                if ((nowUtc - _lastIdleHudUpdate).TotalMilliseconds >= 500)
                {
                    _lastIdleHudUpdate = nowUtc;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                    {
                        if (!_isStreaming) return;
                        _lblLatency.Text = $"📶 {msLatency} ms (Idle)";
                        var now = DateTime.Now;
                        if ((now - _lastFpsCalc).TotalSeconds >= 1.0)
                        {
                            _lblFps.Text = $"⚡ {_frameCount} FPS";
                            _frameCount = 0;
                            _lastFpsCalc = now;
                        }
                    });
                }
                return;
            }

            // Coalesce into a single latest-frame slot so socket ReadLineAsync never stalls
            bool shouldStartWorker = false;
            lock (_frameSlotLock)
            {
                _latestEncodedFrame = (w, h, b64Data);
                if (!_isDecodingFrame)
                {
                    _isDecodingFrame = true;
                    shouldStartWorker = true;
                }
            }

            if (shouldStartWorker)
            {
                _ = Task.Run(() => DrainDecodeFrameLoop(msLatency));
            }
        }
        catch { }
    }

    private void DrainDecodeFrameLoop(long latestLatencyMs)
    {
        long currentLatencyMs = latestLatencyMs;
        while (_isStreaming)
        {
            (int w, int h, string b64) next;
            lock (_frameSlotLock)
            {
                if (!_latestEncodedFrame.HasValue)
                {
                    _isDecodingFrame = false;
                    return;
                }
                next = _latestEncodedFrame.Value;
                _latestEncodedFrame = null;
            }

            try
            {
                byte[] bytes = Convert.FromBase64String(next.b64);

                if (SvllNativeCore.TryDecodeJpegToBgra(bytes, ref _bgraScratch, out int decW, out int decH, out int reqBytes))
                {
                    // Swap pre-allocated spare buffer so UI WritePixels runs zero-allocation & race-free
                    byte[]? spare = Interlocked.Exchange(ref _bgraSpare, null);
                    if (spare == null || spare.Length < reqBytes)
                    {
                        spare = new byte[reqBytes];
                    }
                    Buffer.BlockCopy(_bgraScratch!, 0, spare, 0, reqBytes);

                    byte[]? displaced = null;
                    lock (_frameSlotLock)
                    {
                        if (_latestDecodedFrame.HasValue && _latestDecodedFrame.Value.bgra != null)
                        {
                            displaced = _latestDecodedFrame.Value.bgra;
                        }
                        _latestDecodedFrame = (null, spare, decW, decH, next.w, next.h, currentLatencyMs);
                    }
                    if (displaced != null)
                    {
                        Interlocked.Exchange(ref _bgraSpare, displaced);
                    }
                }
                else
                {
                    using var ms = new MemoryStream(bytes);
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();

                    lock (_frameSlotLock)
                    {
                        _latestDecodedFrame = (bmp, null, 0, 0, next.w, next.h, currentLatencyMs);
                    }
                }

                if (Interlocked.CompareExchange(ref _uiRenderQueued, 1, 0) == 0)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
                    {
                        Interlocked.Exchange(ref _uiRenderQueued, 0);
                        if (!_isStreaming) return;

                        (BitmapImage? bmp, byte[]? bgra, int bgraW, int bgraH, int w, int h, long msLatency)? frameToShow;
                        lock (_frameSlotLock)
                        {
                            frameToShow = _latestDecodedFrame;
                            _latestDecodedFrame = null;
                        }

                        if (!frameToShow.HasValue) return;
                        var f = frameToShow.Value;

                        if (f.bgra != null && f.bgraW > 0 && f.bgraH > 0)
                        {
                            if (_reusableScreenBitmap == null ||
                                _reusableScreenBitmap.PixelWidth != f.bgraW ||
                                _reusableScreenBitmap.PixelHeight != f.bgraH)
                            {
                                _reusableScreenBitmap = new WriteableBitmap(f.bgraW, f.bgraH, 96, 96, PixelFormats.Bgra32, null);
                            }
                            _reusableScreenBitmap.WritePixels(new Int32Rect(0, 0, f.bgraW, f.bgraH), f.bgra, f.bgraW * 4, 0);
                            Interlocked.Exchange(ref _bgraSpare, f.bgra);
                            if (!ReferenceEquals(_screenImage.Source, _reusableScreenBitmap))
                            {
                                _screenImage.Source = _reusableScreenBitmap;
                            }
                        }
                        else if (f.bmp != null)
                        {
                            _screenImage.Source = f.bmp;
                        }
                        _hasInitialFrame = true;

                        if (_hudOverlay.Visibility != Visibility.Collapsed)
                            _hudOverlay.Visibility = Visibility.Collapsed;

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

                        _lblLatency.Text = $"📶 {f.msLatency} ms";
                        _lblResolution.Text = $"📐 {f.w}x{f.h}";
                    });
                }
            }
            catch { }

            currentLatencyMs = Math.Max(1, (long)(DateTime.Now - _lastFrameRequest).TotalMilliseconds);
        }

        lock (_frameSlotLock)
        {
            _isDecodingFrame = false;
        }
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

        // Skip sub-pixel / duplicate move packets to save TCP & input thread overhead
        if (Math.Abs(coords.Value.normX - _lastSentMouse.X) < 0.0015 &&
            Math.Abs(coords.Value.normY - _lastSentMouse.Y) < 0.0015)
            return;

        // Cap move cadence cleanly around ~60 Hz
        var now = DateTime.UtcNow;
        if ((now - _lastMouseSentTime).TotalMilliseconds < 16) return;
        _lastMouseSentTime = now;
        _lastSentMouse = new Point(coords.Value.normX, coords.Value.normY);

        SendRemoteMouse("move", coords.Value.normX, coords.Value.normY);
    }

    private void HandleMouseDown(MouseButtonEventArgs e)
    {
        _screenImage.Focus();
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
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(key);
        _ = SendRemoteKeyAsync(vk, "down");
        e.Handled = true;
    }

    private void HandleKeyUp(object sender, KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        ushort vk = (ushort)KeyInterop.VirtualKeyFromKey(key);
        _ = SendRemoteKeyAsync(vk, "up");
        e.Handled = true;
    }

    private async Task WriteDirectLineAsync(string json)
    {
        if (_directWriter == null) return;
        await _directWriteLock.WaitAsync();
        try
        {
            await _directWriter.WriteLineAsync(json);
        }
        catch { }
        finally
        {
            _directWriteLock.Release();
        }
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
                    delta = delta,
                    monitorIndex = _monitorIndex
                });
                _ = WriteDirectLineAsync(json);
            }
            catch { }
        }
        else
        {
            _ = SvllMeshListener.Instance.SendMouseEventAsync(_targetHost, evType, normX, normY, btn, delta, _monitorIndex);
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
                await WriteDirectLineAsync(json);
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
                await WriteDirectLineAsync(json);
            }
            catch { }
        }
        else
        {
            await SvllMeshListener.Instance.ExecuteQuickFixAsync(_targetHost, fixType);
        }
    }
}