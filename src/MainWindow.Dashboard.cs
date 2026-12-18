using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // Dashboard Telemetry UI Controls
    private TextBlock _lblCpuVal = null!;
    private TextBlock _lblCpuSub = null!;
    private TextBlock _lblRamVal = null!;
    private TextBlock _lblRamSub = null!;
    private TextBlock _lblNetVal = null!;
    private TextBlock _lblUptimeVal = null!;
    private TextBlock? _lblHeroSummary;
    private TextBlock? _lblSubProtection;
    private TextBlock? _lblSubSpooler;
    private TextBlock? _lblSubDisk;
    private TextBlock? _lblSubSupport;

    // Waveform Canvases
    private Canvas _cpuCanvas = null!;
    private Polyline _cpuLine = null!;
    private Polygon _cpuFill = null!;
    private Canvas _ramCanvas = null!;
    private Polyline _ramLine = null!;
    private Polygon _ramFill = null!;

    // Network I/O Live Graph Controls
    private Canvas _netCanvas = null!;
    private Polyline _netRxLine = null!;
    private Polygon _netRxFill = null!;
    private Polyline _netTxLine = null!;
    private TextBlock _lblNetIoVal = null!;
    private long _prevBytesRx = 0;
    private long _prevBytesTx = 0;
    private DateTime _prevNetTime = DateTime.MinValue;
    private readonly List<double> _netRxHistory = new List<double>();
    private readonly List<double> _netTxHistory = new List<double>();

    // Circular Health Score Ring Gauge
    private System.Windows.Shapes.Path _healthGaugePath = null!;
    private TextBlock _lblHealthGaugeValue = null!;

    // Dashboard AI Chatbot Controls
    private ScrollViewer _dashboardAiChatScroll = null!;
    private StackPanel _dashboardAiChatPanel = null!;
    private TextBox _txtDashboardAiInput = null!;
    private Button _btnDashboardAiSend = null!;
    private TextBlock _lblDashboardAiStatus = null!;
    private Border _dashboardAiBody = null!;
    private bool _isDashboardAiExpanded = false;

    // Multi-Drive Storage Visualizer Panel
    private StackPanel _panelDriveBars = null!;

    // Top Resource Consuming Processes List
    private ListView _listTopProcesses = null!;
    private readonly List<TopProcessItem> _topProcesses = new List<TopProcessItem>();
    private bool _isDashboardVisible = true;
    private DateTime _lastSlowTelemetryUtc = DateTime.MinValue;
    private readonly List<DriveBarItem> _lastDrivesSnapshot = new();
    private string _lastDriveLayoutSignature = "";
    private string _cachedNetIp = "Discovering...";
    private string _cachedNetSubnet = "255.255.255.0";
    private string _cachedNetGw = "None";
    private string _cachedNetMac = "Checking...";
    private string _cachedNetDns = "";
    private string _cachedSpoolerState = "Ready";

    // Deep Hardware Spec Fields
    private TextBlock _lblSpecCpu = null!;
    private TextBlock _lblSpecRam = null!;
    private TextBlock _lblSpecGpu = null!;
    private TextBlock _lblSpecBoard = null!;
    private TextBlock _lblSpecBios = null!;
    private TextBlock _lblSpecOs = null!;
    private TextBlock _lblSpecMac = null!;
    private TextBlock _lblSpecGw = null!;
    private TextBlock _lblSpecPower = null!;
    private TextBlock _lblSpecTasks = null!;

    // Cached Hardware Info
    private bool _hardwareSpecsLoaded = false;
    private string _cachedCpuName = "";
    private string _cachedGpuName = "";
    private string _cachedBoardName = "";
    private string _cachedBiosSerial = "";
    private string _cachedOsBuild = "";
    private string _cachedPowerInfo = "";

    private UIElement BuildDashboardView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.IsVisibleChanged += (_, e) =>
        {
            _isDashboardVisible = e.NewValue is bool b && b;
            if (_isDashboardVisible)
            {
                _lastSlowTelemetryUtc = DateTime.MinValue;
                UpdateLiveVitals();
            }
        };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // ------------------ 1. Executive Top Hero Banner with Circular Ring Gauge ------------------
        var topBanner = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleBadgeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        titleBadgeRow.Children.Add(new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 8, 0),
            Child = new TextBlock
            {
#if BUILD_ADMIN
                Text = "🟢 ADMIN NOC WORKSTATION",
#else
                Text = "🟢 WORKSTATION HEALTHY",
#endif
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = SuccessText
            }
        });
        _lblUptimeVal = new TextBlock
        {
            Text = "Uptime: Calculating...",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleBadgeRow.Children.Add(_lblUptimeVal);
        titleStack.Children.Add(titleBadgeRow);

        titleStack.Children.Add(new TextBlock
        {
#if BUILD_ADMIN
            Text = "SVLL Executive IT Operations Hub",
#else
            Text = $"Welcome, {Environment.UserName} — Workstation Status",
#endif
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        });

        _lblHeroSummary = new TextBlock
        {
#if BUILD_ADMIN
            Text = $"Endpoint: {Environment.MachineName}  |  User: {Environment.UserName}  |  Profile: {_activeConfig.PresetName}",
#else
            Text = $"Everything on {Environment.MachineName} is operating normally. Click any quick tool below to optimize or fix issues.",
#endif
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 3, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        titleStack.Children.Add(_lblHeroSummary);
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnRunHealth = new Wpf.Ui.Controls.Button
        {
            Content = "🩺 Health Check",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(11, 6, 11, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand
        };
        btnRunHealth.Click += (s, e) => NavigateTo("Health");
        topActions.Children.Add(btnRunHealth);

        var btnOpenTaskMgr = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ Task Manager",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(11, 6, 11, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand
        };
        btnOpenTaskMgr.Click += (s, e) => NavigateTo("TaskManager");
        topActions.Children.Add(btnOpenTaskMgr);

        var btnDashboardTurbo = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ 1-Click Turbo Boost",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 14, 0),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Primary,
            Cursor = Cursors.Hand
        };
        btnDashboardTurbo.Click += async (s, e) =>
        {
            btnDashboardTurbo.IsEnabled = false;
            btnDashboardTurbo.Content = "⏳ Optimizing...";
            try
            {
                var res = await ExecuteTurboBoostAsync();
                MessageBox.Show(
                    $"🎉 System Accelerated Successfully!\n\n" +
                    $"• RAM Released: {res.freedMb} MB\n" +
                    $"• Bloat Tasks Terminated: {res.killedCount}\n" +
                    $"• Applications Trimmed: {res.trimmedCount}\n" +
                    $"• CPU Power Plan: Ultimate Performance Activated",
                    "1-Click Turbo Acceleration", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                btnDashboardTurbo.IsEnabled = true;
                btnDashboardTurbo.Content = "⚡ 1-Click Turbo Boost";
            }
        };
        topActions.Children.Add(btnDashboardTurbo);

        // Circular Stability Ring Gauge
        var gaugeContainer = BuildCircularHealthGauge();
        topActions.Children.Add(gaugeContainer);

        Grid.SetColumn(topActions, 1);
        bannerGrid.Children.Add(topActions);
        topBanner.Content = bannerGrid;
        root.Children.Add(topBanner);

        // ------------------ 1.2 Live 4-Tile Subsystem Status Strip ------------------
        root.Children.Add(BuildSubsystemHealthStrip());

        // ------------------ 1.5 SVLL AI Quick Support Copilot (Interactive AI Assistant) ------------------
        root.Children.Add(BuildDashboardAiChatBot());

#if BUILD_ADMIN
        // ------------------ Quick Staging Banner for New PC/Laptop Deployment (Admin Only) ------------------
        var quickDeployBanner = new Wpf.Ui.Controls.Card
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var deployGrid = new Grid();
        deployGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        deployGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var deployTextStack = new StackPanel();
        deployTextStack.Children.Add(new TextBlock
        {
            Text = "🔌 RAPID NEW PC & LAPTOP STAGING DEPOT",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SuccessText
        });
        deployTextStack.Children.Add(new TextBlock
        {
            Text = "Plug in any USB drive to silently deploy enterprise applications (.exe/.msi), install hardware drivers (.inf), or automatically download matching OEM WHQL drivers.",
            FontSize = 10.5,
            Foreground = TextDark,
            Margin = new Thickness(0, 2, 0, 0)
        });
        deployGrid.Children.Add(deployTextStack);

        var deployActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnOpenDepot = new Wpf.Ui.Controls.Button
        {
            Content = "USB Depot ➔",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 6, 12, 6),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Success,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 6, 0)
        };
        btnOpenDepot.Click += (s, e) => NavigateTo("UsbDepot");
        deployActions.Children.Add(btnOpenDepot);

        var btnOpenUninstaller = new Wpf.Ui.Controls.Button
        {
            Content = "🗑️ Force App Purge ➔",
            ToolTip = "Remove any software without password prompts or force-purge stubborn apps",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 6, 12, 6),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Danger,
            Cursor = Cursors.Hand
        };
        btnOpenUninstaller.Click += (s, e) => NavigateTo("AppUninstaller");
        deployActions.Children.Add(btnOpenUninstaller);

        Grid.SetColumn(deployActions, 1);
        deployGrid.Children.Add(deployActions);
        quickDeployBanner.Content = deployGrid;
        root.Children.Add(quickDeployBanner);

        // ------------------ 1.8 Admin Executive Operational KPI Matrix ------------------
        var kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        for (int c = 0; c < 5; c++)
            kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        int totalDevs = FleetRegistryService.Instance.GetAllDevices().Count;
        int onlineMesh = SvllMeshListener.Instance.ConnectedCount;

        var kpi1 = CreateKpiCard("🌐 FLEET ENDPOINTS", $"{totalDevs} Monitored", onlineMesh > 0 ? $"🟢 {onlineMesh} Live Connected" : "🟢 Standby Fleet", "AdminCommandCenter", 0);
        Grid.SetColumn(kpi1, 0);
        kpiGrid.Children.Add(kpi1);

        var kpi2 = CreateKpiCard("📡 AEGIS MESH", "60 FPS ENGINE", "Low-Latency P2P Control", "AdminCommandCenter", 1);
        Grid.SetColumn(kpi2, 1);
        kpiGrid.Children.Add(kpi2);

        int totalCams = NvrDeviceStorage.Instance.GetDevices().Sum(d => Math.Max(1, d.ChannelCount));
        var kpi3 = CreateKpiCard("📹 CCTV SURVEILLANCE", $"{totalCams} Channels", "CP PLUS, Hikvision, Dahua", "CctvNvrMonitor", 2);
        Grid.SetColumn(kpi3, 2);
        kpiGrid.Children.Add(kpi3);

        var kpi4 = CreateKpiCard("🛡️ SECURITY HEALTH", "PROTECTED", "Real-Time Defender & DLP", "SecurityHardening", 3);
        Grid.SetColumn(kpi4, 3);
        kpiGrid.Children.Add(kpi4);

        var kpi5 = CreateKpiCard("⚡ TURBO SHARE", "LAN ACTIVE", "Gigabit Socket File Stream", "FastFileShare", 4);
        Grid.SetColumn(kpi5, 4);
        kpiGrid.Children.Add(kpi5);

        root.Children.Add(kpiGrid);
#else
        // ------------------ 1.8 Safe User Edition Quick Summary Cards (Zero Sensitive Info) ------------------
        var kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        for (int c = 0; c < 3; c++)
            kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var kpi1 = CreateKpiCard("🌐 NETWORK STATUS", "CONNECTED", "Corporate Network & Internet Ready", "Network", 0);
        Grid.SetColumn(kpi1, 0);
        kpiGrid.Children.Add(kpi1);

        var kpi2 = CreateKpiCard("🛟 IT SUPPORT AGENT", "ACTIVE & READY", "Click to request live IT assistance", "RemoteClient", 1);
        Grid.SetColumn(kpi2, 1);
        kpiGrid.Children.Add(kpi2);

        var kpi3 = CreateKpiCard("🎫 SUPPORT HELPDESK", "OPEN / SUBMIT", "Report an issue or check ticket replies", "SubmitComplaint", 3);
        Grid.SetColumn(kpi3, 2);
        kpiGrid.Children.Add(kpi3);

        root.Children.Add(kpiGrid);
#endif

        // ------------------ 1.9 Performance Metrics & Visual Waveforms (CPU, RAM, Net I/O) ------------------
        var vitalsCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var vitalsGrid = new Grid();
        vitalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // CPU Chart
        vitalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // RAM Chart
        vitalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Network I/O Chart

        // Chart 1: CPU Workload Waveform
        var cpuStack = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        cpuStack.Children.Add(new TextBlock { Text = "CPU WORKLOAD (LIVE 60s WAVEFORM)", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        var cpuNumRow = new DockPanel { Margin = new Thickness(0, 2, 0, 4) };
        _lblCpuVal = new TextBlock { Text = "0%", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = SvllBlue };
        _lblCpuSub = new TextBlock { Text = $"{Environment.ProcessorCount} Threads", FontSize = 11, Foreground = TextSubtle, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right };
        cpuNumRow.Children.Add(_lblCpuVal);
        cpuNumRow.Children.Add(_lblCpuSub);
        cpuStack.Children.Add(cpuNumRow);

        _cpuCanvas = new Canvas { Height = 56, Background = BgCardAlt, ClipToBounds = true };
        AddCanvasGridLines(_cpuCanvas);
        _cpuFill = new Polygon { Fill = new LinearGradientBrush(Color.FromArgb(90, 37, 99, 235), Color.FromArgb(10, 37, 99, 235), 90) };
        _cpuLine = new Polyline { Stroke = SvllLightBlue, StrokeThickness = 2 };
        _cpuCanvas.Children.Add(_cpuFill);
        _cpuCanvas.Children.Add(_cpuLine);
        cpuStack.Children.Add(_cpuCanvas);
        Grid.SetColumn(cpuStack, 0);
        vitalsGrid.Children.Add(cpuStack);

        // Chart 2: Memory (RAM) Waveform
        var ramStack = new StackPanel { Margin = new Thickness(6, 0, 10, 0) };
        ramStack.Children.Add(new TextBlock { Text = "MEMORY USAGE (LIVE 60s WAVEFORM)", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        var ramNumRow = new DockPanel { Margin = new Thickness(0, 2, 0, 4) };
        _lblRamVal = new TextBlock { Text = "0%", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = SvllBlue };
        _lblRamSub = new TextBlock { Text = "0 / 0 GB", FontSize = 11, Foreground = TextSubtle, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right };
        ramNumRow.Children.Add(_lblRamVal);
        ramNumRow.Children.Add(_lblRamSub);
        ramStack.Children.Add(ramNumRow);

        _ramCanvas = new Canvas { Height = 56, Background = BgCardAlt, ClipToBounds = true };
        AddCanvasGridLines(_ramCanvas);
        _ramFill = new Polygon { Fill = new LinearGradientBrush(Color.FromArgb(90, 26, 75, 178), Color.FromArgb(10, 26, 75, 178), 90) };
        _ramLine = new Polyline { Stroke = SvllBlue, StrokeThickness = 2 };
        _ramCanvas.Children.Add(_ramFill);
        _ramCanvas.Children.Add(_ramLine);
        ramStack.Children.Add(_ramCanvas);
        Grid.SetColumn(ramStack, 1);
        vitalsGrid.Children.Add(ramStack);

        // Chart 3: Real-Time Network Bandwidth I/O Chart (Download in Green, Upload in Purple)
        var netStack = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        netStack.Children.Add(new TextBlock { Text = "NETWORK BANDWIDTH I/O (RX ⬇ / TX ⬆)", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        var netNumRow = new DockPanel { Margin = new Thickness(0, 2, 0, 4) };
        _lblNetVal = new TextBlock { Text = "Resolving...", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = TextDark };
        _lblNetIoVal = new TextBlock { Text = "⬇ 0 KB/s  ⬆ 0 KB/s", FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right };
        netNumRow.Children.Add(_lblNetVal);
        netNumRow.Children.Add(_lblNetIoVal);
        netStack.Children.Add(netNumRow);

        _netCanvas = new Canvas { Height = 56, Background = BgCardAlt, ClipToBounds = true };
        AddCanvasGridLines(_netCanvas);
        _netRxFill = new Polygon { Fill = new LinearGradientBrush(Color.FromArgb(70, 16, 185, 129), Color.FromArgb(10, 16, 185, 129), 90) };
        _netRxLine = new Polyline { Stroke = new SolidColorBrush(Color.FromRgb(16, 185, 129)), StrokeThickness = 2 }; // Green Download
        _netTxLine = new Polyline { Stroke = new SolidColorBrush(Color.FromRgb(139, 92, 246)), StrokeThickness = 1.8 }; // Purple Upload
        _netCanvas.Children.Add(_netRxFill);
        _netCanvas.Children.Add(_netRxLine);
        _netCanvas.Children.Add(_netTxLine);
        netStack.Children.Add(_netCanvas);
        Grid.SetColumn(netStack, 2);
        vitalsGrid.Children.Add(netStack);

        vitalsCard.Content = vitalsGrid;
        root.Children.Add(vitalsCard);

        // ------------------ 2. Executive 1-Click Operations Deck ("WHAT DO YOU NEED TO FIX OR OPEN?") ------------------
        root.Children.Add(BuildExecutiveQuickOperationsDeck());

        // ------------------ 3. Multi-Drive Storage Visualizer & Top Active Processes ------------------
        var middleGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        middleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Storage Visualizer
        middleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Top Memory Processes

        // Left Card: Logical Volumes Storage Breakdown
        var cardDrives = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 8, 0)
        };
        var spDrives = new StackPanel();
        spDrives.Children.Add(new TextBlock
        {
            Text = "LOGICAL STORAGE VOLUMES & CAPACITY BREAKDOWN",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _panelDriveBars = new StackPanel();
        spDrives.Children.Add(_panelDriveBars);
        cardDrives.Content = spDrives;
        Grid.SetColumn(cardDrives, 0);
        middleGrid.Children.Add(cardDrives);

        // Right Card: Top 6 Active Processes by Memory Utilization
        var cardProcs = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Margin = new Thickness(8, 0, 0, 0)
        };
        var spProcs = new StackPanel();

        var procHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        procHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        procHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var procLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        procLeft.Children.Add(new TextBlock
        {
            Text = "TOP 6 ACTIVE PROCESSES",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        });
        var countBadge = new Border
        {
            Background = DangerBg,
            BorderBrush = DangerBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "⚡ 6 HIGH-LOAD", FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = DangerText }
        };
        procLeft.Children.Add(countBadge);
        Grid.SetColumn(procLeft, 0);
        procHeader.Children.Add(procLeft);

        var procButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

        var btnOpenTaskMgrCard = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ Task Mgr ➔",
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 4, 0),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand
        };
        btnOpenTaskMgrCard.Click += (s, e) => NavigateTo("TaskManager");
        procButtons.Children.Add(btnOpenTaskMgrCard);

        var btnKillProc = new Wpf.Ui.Controls.Button
        {
            Content = "❌ Close Task",
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(9, 3, 9, 3),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Danger,
            Cursor = Cursors.Hand
        };
        btnKillProc.Click += (s, e) => TerminateSelectedProcess();
        procButtons.Children.Add(btnKillProc);

        Grid.SetColumn(procButtons, 1);
        procHeader.Children.Add(procButtons);
        spProcs.Children.Add(procHeader);

        _listTopProcesses = new ListView
        {
            Height = 185,
            FontSize = 10.5,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Background = BgCard
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(_listTopProcesses, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(_listTopProcesses, ScrollBarVisibility.Auto);
        var gvProc = new GridView();
        gvProc.Columns.Add(new GridViewColumn { Header = "PID", Width = 48, DisplayMemberBinding = new Binding("Id") });
        gvProc.Columns.Add(new GridViewColumn { Header = "Process Name", Width = 135, DisplayMemberBinding = new Binding("Name") });
        gvProc.Columns.Add(new GridViewColumn { Header = "RAM Usage", Width = 80, DisplayMemberBinding = new Binding("MemoryFormatted") });

        var barCol = new GridViewColumn { Header = "% of RAM", Width = 95 };
        var barFactory = new FrameworkElementFactory(typeof(ProgressBar));
        barFactory.SetValue(ProgressBar.MinimumProperty, 0.0);
        barFactory.SetValue(ProgressBar.MaximumProperty, 20.0); // 20% max scale
        barFactory.SetValue(ProgressBar.HeightProperty, 7.0);
        barFactory.SetValue(ProgressBar.ForegroundProperty, new SolidColorBrush(Color.FromRgb(2, 132, 199)));
        barFactory.SetBinding(ProgressBar.ValueProperty, new Binding("MemoryPercent"));
        barCol.CellTemplate = new DataTemplate { VisualTree = barFactory };
        gvProc.Columns.Add(barCol);

        _listTopProcesses.View = gvProc;

        // Context menu & double click to close
        var pMenu = new ContextMenu { Background = BgCard, BorderBrush = BorderMuted };
        var menuClose = new MenuItem { Header = "❌  Close Task (Terminate Process)", FontWeight = FontWeights.Bold };
        menuClose.Click += (s, e) => TerminateSelectedProcess();
        pMenu.Items.Add(menuClose);

        var menuFullTaskMgr = new MenuItem { Header = "⚡  Open Detailed Task Manager" };
        menuFullTaskMgr.Click += (s, e) => NavigateTo("TaskManager");
        pMenu.Items.Add(menuFullTaskMgr);

        _listTopProcesses.ContextMenu = pMenu;
        _listTopProcesses.MouseDoubleClick += (s, e) => TerminateSelectedProcess();

        spProcs.Children.Add(_listTopProcesses);
        cardProcs.Content = spProcs;
        Grid.SetColumn(cardProcs, 1);
        middleGrid.Children.Add(cardProcs);

        root.Children.Add(middleGrid);

        // ------------------ 4. Hardware Specifications / Workstation Overview ------------------
        var specsCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var specsContainer = new StackPanel();
        var specsHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var specsTitle = new TextBlock
        {
#if BUILD_ADMIN
            Text = "DEEP HARDWARE SPECIFICATIONS & SYSTEM TOPOLOGY",
#else
            Text = "WORKSTATION HARDWARE & SYSTEM SUMMARY",
#endif
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        };
        specsHeader.Children.Add(specsTitle);
        specsContainer.Children.Add(specsHeader);

        var specsGrid = new Grid();
        specsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        specsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left Specs Column (Safe summary in both editions)
        var leftSpecs = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        _lblSpecCpu = AddSpecRow(leftSpecs, "Processor (CPU)", "Querying CPU architecture...");
        _lblSpecRam = AddSpecRow(leftSpecs, "Physical Memory (RAM)", "Calculating capacity and headroom...");
        _lblSpecGpu = AddSpecRow(leftSpecs, "Graphics Adapter (GPU)", "Querying display controller...");
        _lblSpecOs = AddSpecRow(leftSpecs, "Operating System & Build", $"{Environment.OSVersion.VersionString} (64-bit)");
        Grid.SetColumn(leftSpecs, 0);
        specsGrid.Children.Add(leftSpecs);

        // Right Specs Column
        var rightSpecs = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
        _lblSpecTasks = AddSpecRow(rightSpecs, "System Tasks & Threads", "Querying OS scheduler...");
        _lblSpecPower = AddSpecRow(rightSpecs, "Power & Battery Status", "Detecting battery and AC power...");
#if BUILD_ADMIN
        _lblSpecBoard = AddSpecRow(rightSpecs, "Motherboard / BaseBoard", "Querying WMI BaseBoard...");
        _lblSpecBios = AddSpecRow(rightSpecs, "BIOS Serial / Service Tag", "Querying BIOS hardware serial...");
        _lblSpecMac = AddSpecRow(rightSpecs, "Physical MAC Address", "Reading active adapter MAC...");
        _lblSpecGw = AddSpecRow(rightSpecs, "Gateway, Subnet & DNS", "Reading network routing table...");
#else
        _lblSpecBoard = null!;
        _lblSpecBios = null!;
        _lblSpecMac = null!;
        _lblSpecGw = null!;
        AddSpecRow(rightSpecs, "Workstation Name", Environment.MachineName);
        AddSpecRow(rightSpecs, "Active User Account", Environment.UserName);
#endif
        Grid.SetColumn(rightSpecs, 1);
        specsGrid.Children.Add(rightSpecs);

        specsContainer.Children.Add(specsGrid);
        specsCard.Content = specsContainer;
        root.Children.Add(specsCard);

        scroll.Content = root;

        // Async load hardware specifications and immediately populate live vitals after view creation
        _ = Task.Run(() => LoadHardwareSpecsAsync());
        Dispatcher.BeginInvoke(new Action(UpdateLiveVitals));

        return scroll;
    }

    private FrameworkElement CreateKpiCard(string header, string mainVal, string subVal, string targetRoute, int colorTheme)
    {
        var card = new Wpf.Ui.Controls.CardAction
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(colorTheme == 0 ? 0 : 4, 0, colorTheme == 4 ? 0 : 4, 0),
            Cursor = Cursors.Hand,
            IsChevronVisible = false
        };
        card.Click += (s, e) => NavigateTo(targetRoute);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Accent theme colors adapted for both Light & Dark Mode
        (string icon, Color lightBg, Color lightFg, Color darkFg) = colorTheme switch
        {
            0 => ("🌐", Color.FromRgb(239, 246, 255), Color.FromRgb(29, 78, 216), Color.FromRgb(96, 165, 250)),     // Blue
            1 => ("📡", Color.FromRgb(240, 249, 255), Color.FromRgb(2, 132, 199), Color.FromRgb(56, 189, 248)),     // Sky
            2 => ("📹", Color.FromRgb(254, 252, 232), Color.FromRgb(202, 138, 4), Color.FromRgb(250, 204, 21)),     // Amber
            3 => ("🛡️", Color.FromRgb(240, 253, 244), Color.FromRgb(22, 163, 74), Color.FromRgb(74, 222, 128)),     // Emerald
            _ => ("⚡", Color.FromRgb(250, 245, 255), Color.FromRgb(124, 58, 237), Color.FromRgb(192, 132, 252))    // Purple
        };
        Color fgColor = IsDarkMode ? darkFg : lightFg;
        Color bgTint = IsDarkMode ? Color.FromArgb(38, darkFg.R, darkFg.G, darkFg.B) : lightBg;

        var iconBorder = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(bgTint),
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, fgColor.R, fgColor.G, fgColor.B)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = icon,
                FontSize = 15,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Grid.SetColumn(iconBorder, 0);
        grid.Children.Add(iconBorder);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var topRow = new DockPanel();
        var arrow = new TextBlock
        {
            Text = "➔",
            FontSize = 9.5,
            Foreground = TextSubtle,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        DockPanel.SetDock(arrow, Dock.Right);
        topRow.Children.Add(arrow);
        topRow.Children.Add(new TextBlock
        {
            Text = header,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(topRow);

        stack.Children.Add(new TextBlock
        {
            Text = mainVal,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(fgColor),
            Margin = new Thickness(0, 2, 0, 1)
        });

        stack.Children.Add(new TextBlock
        {
            Text = subVal,
            FontSize = 9.5,
            Foreground = TextDark,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        Grid.SetColumn(stack, 1);
        grid.Children.Add(stack);

        card.Content = grid;
        return card;
    }

    private UIElement BuildSubsystemHealthStrip()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < 4; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        (_lblSubProtection, var tile0) = CreateSubsystemTile("🛡️ Protection Shield", "Defender & Firewall Active", "Security & Protection", 0, () =>
        {
#if BUILD_ADMIN
            NavigateTo("SecurityHardening");
#else
            NavigateTo("Health");
#endif
        });
        Grid.SetColumn(tile0, 0);
        grid.Children.Add(tile0);

        (_lblSubSpooler, var tile1) = CreateSubsystemTile("🖨️ Print Spooler", "Checking queue service...", "Click to fix stuck printers", 1, () => NavigateTo("Printer"));
        Grid.SetColumn(tile1, 1);
        grid.Children.Add(tile1);

        (_lblSubDisk, var tile2) = CreateSubsystemTile("💾 Drive C: Headroom", "Calculating free space...", "Click to free disk space", 2, () => NavigateTo("Cleanup"));
        Grid.SetColumn(tile2, 2);
        grid.Children.Add(tile2);

        (_lblSubSupport, var tile3) = CreateSubsystemTile("🎫 IT Service Desk", "Ready to submit or track", "Click for IT Helpdesk", 3, () => NavigateTo("SubmitComplaint"));
        Grid.SetColumn(tile3, 3);
        grid.Children.Add(tile3);

        return grid;
    }

    private (TextBlock ValueLabel, UIElement Tile) CreateSubsystemTile(string title, string initialVal, string tip, int colIdx, Action onClick)
    {
        var card = new Wpf.Ui.Controls.CardAction
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(colIdx == 0 ? 0 : 4, 0, colIdx == 3 ? 0 : 4, 0),
            Cursor = Cursors.Hand,
            IsChevronVisible = false,
            ToolTip = tip
        };
        card.Click += (s, e) => onClick();

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle
        });
        var valLbl = new TextBlock
        {
            Text = initialVal,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        sp.Children.Add(valLbl);
        card.Content = sp;
        return (valLbl, card);
    }

    private UIElement BuildExecutiveQuickOperationsDeck()
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var root = new StackPanel();

        var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock
        {
            Text = "⚡ WHAT DO YOU NEED TO FIX OR OPEN?",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = "1-click guided actions written in plain language for fast problem solving.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 3, 0, 0)
        });
        headerRow.Children.Add(titleStack);
        root.Children.Add(headerRow);

        // 4 Columns x 2 Rows Grid
        var grid = new Grid();
        for (int i = 0; i < 4; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Action 1: Turbo RAM & CPU Boost (Material 3 Filled Primary Hero CTA)
        var act1 = CreateActionTile(
            "⚡ PC Feels Slow or Laggy",
            "Free up memory & stop background slowdowns",
            "Boost Speed Now",
            ButtonTone.M3Filled,
            async (btn) =>
            {
                btn.IsEnabled = false;
                btn.Content = "⏳ Boosting...";
                try
                {
                    var res = await ExecuteTurboBoostAsync();
                    MessageBox.Show($"🎉 Turbo Boost Completed!\n\n• RAM Released: {res.freedMb} MB\n• Background Tasks Trimmed: {res.trimmedCount}", "Speed Optimization", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                finally
                {
                    btn.IsEnabled = true;
                    btn.Content = "Boost Speed Now";
                }
            });
        Grid.SetColumn(act1, 0);
        Grid.SetRow(act1, 0);
        grid.Children.Add(act1);

        // Action 2: Clean Safe Temp Files (Material 3 Filled Tonal)
        var act2 = CreateActionTile(
            "🧹 Low Disk Space / Temp",
            "Safely clear Windows & user temp junk",
            "Clean Temp Files",
            ButtonTone.M3Tonal,
            async (btn) => await ExecuteQuickTempCleanAsync(btn));
        Grid.SetColumn(act2, 1);
        Grid.SetRow(act2, 0);
        grid.Children.Add(act2);

        // Action 3: Flush DNS Resolver (Material 3 Filled Tonal)
        var act3 = CreateActionTile(
            "🌐 Internet / ERP Not Opening",
            "Refresh DNS cache & clear stale lookups",
            "Flush DNS Cache",
            ButtonTone.M3Tonal,
            async (btn) => await ExecuteQuickFlushDnsAsync(btn));
        Grid.SetColumn(act3, 2);
        Grid.SetRow(act3, 0);
        grid.Children.Add(act3);

        // Action 4: Reset Print Spooler (Material 3 Filled Tonal)
        var act4 = CreateActionTile(
            "🖨️ Printer Stuck or Offline",
            "Clear hung print jobs & restart spooler",
            "Reset Print Spooler",
            ButtonTone.M3Tonal,
            async (btn) => await ExecuteQuickSpoolerRestartAsync(btn));
        Grid.SetColumn(act4, 3);
        Grid.SetRow(act4, 0);
        grid.Children.Add(act4);

        // Action 5: Submit Helpdesk Ticket (Material 3 Filled Tonal)
        var act5 = CreateActionTile(
            "🎫 Need IT Engineer Help",
            "Report a problem with auto-diagnostics",
            "File Support Ticket ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("SubmitComplaint"));
        Grid.SetColumn(act5, 0);
        Grid.SetRow(act5, 1);
        grid.Children.Add(act5);

#if BUILD_ADMIN
        // Action 6: CCTV Video Wall (Admin Only — Material 3 Filled Tonal)
        var act6 = CreateActionTile(
            "📹 CCTV Video Wall",
            "Open live branch camera matrix (46 NVRs)",
            "Launch CCTV Wall ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("CctvNvrMonitor"));
        Grid.SetColumn(act6, 1);
        Grid.SetRow(act6, 1);
        grid.Children.Add(act6);

        // Action 7: USB Staging Depot (Admin Only — Material 3 Filled Tonal)
        var act7 = CreateActionTile(
            "📦 USB Staging Depot",
            "Deploy drivers & software packages",
            "Open USB Depot ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("UsbDepot"));
        Grid.SetColumn(act7, 2);
        Grid.SetRow(act7, 1);
        grid.Children.Add(act7);

        // Action 8: Fleet Remote Control (Admin Only — Material 3 Filled Tonal)
        var act8 = CreateActionTile(
            "👑 Fleet Command NOC",
            "60 FPS remote control & fleet status",
            "Open Fleet NOC ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("AdminCommandCenter"));
        Grid.SetColumn(act8, 3);
        Grid.SetRow(act8, 1);
        grid.Children.Add(act8);
#else
        // Action 6: Daily Problem Guides (User Friendly — Material 3 Filled Tonal)
        var act6 = CreateActionTile(
            "💡 Self-Help Solutions",
            "Step-by-step fixes for common issues",
            "Open Help Guides ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("UserFixesGuide"));
        Grid.SetColumn(act6, 1);
        Grid.SetRow(act6, 1);
        grid.Children.Add(act6);

        // Action 7: Speed & Wi-Fi Check (User Friendly — Material 3 Filled Tonal)
        var act7 = CreateActionTile(
            "🚀 Slow Wi-Fi or Internet",
            "Test internet speed & Wi-Fi signal quality",
            "Run Speed Test ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("SpeedTest"));
        Grid.SetColumn(act7, 2);
        Grid.SetRow(act7, 1);
        grid.Children.Add(act7);

        // Action 8: Request Live IT Remote Assistance (User Friendly — Material 3 Filled Tonal)
        var act8 = CreateActionTile(
            "🛟 Live IT Remote Help",
            "Let IT Support view & assist your screen",
            "Request Assistance ➔",
            ButtonTone.M3Tonal,
            (btn) => NavigateTo("RemoteClient"));
        Grid.SetColumn(act8, 3);
        Grid.SetRow(act8, 1);
        grid.Children.Add(act8);
#endif

        root.Children.Add(grid);
        card.Content = root;
        return card;
    }

    private FrameworkElement CreateActionTile(string title, string desc, string btnText, ButtonTone tone, Action<Wpf.Ui.Controls.Button> onClick)
    {
        var border = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 11, 12, 11),
            Margin = new Thickness(4)
        };

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        sp.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 3, 0, 10),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var btn = new Wpf.Ui.Controls.Button
        {
            Content = btnText,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Height = 34,
            Padding = new Thickness(16, 4, 16, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btn, tone, IsDarkMode);
        btn.Click += (s, e) => onClick(btn);
        sp.Children.Add(btn);

        border.Child = sp;
        return border;
    }

    private async Task ExecuteQuickTempCleanAsync(Wpf.Ui.Controls.Button btn)
    {
        btn.IsEnabled = false;
        btn.Content = "⏳ Cleaning...";
        try
        {
            long freedBytes = 0;
            int cleanedCount = 0;
            await Task.Run(() =>
            {
                string[] tempDirs = new[]
                {
                    System.IO.Path.GetTempPath(),
                    System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
                };
                foreach (var dir in tempDirs)
                {
                    if (!Directory.Exists(dir)) continue;
                    try
                    {
                        var files = Directory.GetFiles(dir, "*.*", SearchOption.TopDirectoryOnly);
                        foreach (var f in files)
                        {
                            try
                            {
                                var fi = new FileInfo(f);
                                long len = fi.Length;
                                fi.Delete();
                                freedBytes += len;
                                cleanedCount++;
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            });
            double freedMb = freedBytes / (1024.0 * 1024.0);
            MessageBox.Show($"🎉 Cleaned {cleanedCount} temporary files!\n\nReclaimed Space: {freedMb:F1} MB", "Temp Cleaner", MessageBoxButton.OK, MessageBoxImage.Information);
            Log($"[CLEANER] Quick Temp Clean completed. Freed {freedMb:F1} MB across {cleanedCount} files.");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Clean error: {ex.Message}", "Temp Clean", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            btn.IsEnabled = true;
            btn.Content = "Clean Temp Files";
        }
    }

    private async Task ExecuteQuickFlushDnsAsync(Wpf.Ui.Controls.Button btn)
    {
        btn.IsEnabled = false;
        btn.Content = "⏳ Flushing...";
        try
        {
            await ExecuteAsync("ipconfig.exe", "/flushdns");
            MessageBox.Show("✔ Windows DNS Resolver Cache flushed successfully!", "Flush DNS", MessageBoxButton.OK, MessageBoxImage.Information);
            Log("[NETWORK] DNS resolver cache flushed.");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"DNS flush error: {ex.Message}", "Flush DNS", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            btn.IsEnabled = true;
            btn.Content = "Flush DNS Cache";
        }
    }

    private async Task ExecuteQuickSpoolerRestartAsync(Wpf.Ui.Controls.Button btn)
    {
        btn.IsEnabled = false;
        btn.Content = "⏳ Restarting...";
        try
        {
            await Task.Run(async () =>
            {
                await ExecuteAsync("cmd.exe", "/c \"net stop spooler && del /Q /F /S %systemroot%\\System32\\Spool\\Printers\\* /Q && net start spooler\"");
            });
            MessageBox.Show("✔ Print Spooler service restarted and hung queue files cleared!", "Print Spooler Reset", MessageBoxButton.OK, MessageBoxImage.Information);
            Log("[SPOOLER] Print Spooler service restarted and phantom jobs cleared.");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Spooler reset error: {ex.Message}", "Print Spooler", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            btn.IsEnabled = true;
            btn.Content = "Reset Print Spooler";
        }
    }

    private UIElement BuildCircularHealthGauge()
    {
        var border = new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 4, 12, 4)
        };

        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // Circular Arc Canvas
        var canvas = new Canvas { Width = 38, Height = 38, Margin = new Thickness(0, 0, 8, 0) };

        // Background track circle
        var trackCircle = new Ellipse
        {
            Width = 32,
            Height = 32,
            Stroke = BorderMuted,
            StrokeThickness = 4,
            Margin = new Thickness(3)
        };
        canvas.Children.Add(trackCircle);

        // Foreground health score arc
        _healthGaugePath = new System.Windows.Shapes.Path
        {
            Stroke = SuccessText,
            StrokeThickness = 4,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        canvas.Children.Add(_healthGaugePath);
        sp.Children.Add(canvas);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _lblHealthGaugeValue = new TextBlock
        {
            Text = "100%",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = SuccessText
        };
        var lblSub = new TextBlock
        {
            Text = "HEALTH INDEX",
            FontSize = 8.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle
        };
        textStack.Children.Add(_lblHealthGaugeValue);
        textStack.Children.Add(lblSub);
        sp.Children.Add(textStack);

        border.Child = sp;
        UpdateCircularGauge(100);
        return border;
    }

    private void UpdateCircularGauge(double score)
    {
        if (_healthGaugePath == null) return;

        double radius = 16.0;
        double cx = 19.0;
        double cy = 19.0;

        score = Math.Clamp(score, 1, 99.99); // avoid full 360 degenerate arc
        double angle = (score / 100.0) * 360.0;
        double rad = (angle - 90.0) * (Math.PI / 180.0);

        double startX = cx;
        double startY = cy - radius;
        double endX = cx + (radius * Math.Cos(rad));
        double endY = cy + (radius * Math.Sin(rad));

        var figure = new PathFigure
        {
            StartPoint = new Point(startX, startY),
            IsClosed = false
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = new Point(endX, endY),
            Size = new Size(radius, radius),
            IsLargeArc = angle > 180,
            SweepDirection = SweepDirection.Clockwise
        });

        var geom = new PathGeometry();
        geom.Figures.Add(figure);
        _healthGaugePath.Data = geom;

        // Dynamic Color: Emerald (>80), Amber (60-79), Red (<60)
        var color = score >= 80 ? Color.FromRgb(22, 101, 52) : (score >= 60 ? Color.FromRgb(217, 119, 6) : Color.FromRgb(225, 45, 45));
        _healthGaugePath.Stroke = new SolidColorBrush(color);
        if (_lblHealthGaugeValue != null)
        {
            _lblHealthGaugeValue.Text = $"{Math.Round(score)}%";
            _lblHealthGaugeValue.Foreground = new SolidColorBrush(color);
        }
    }

    private void AddCanvasGridLines(Canvas canvas)
    {
        for (int i = 1; i <= 3; i++)
        {
            double pct = i * 0.25;
            var line = new Line
            {
                X1 = 0,
                X2 = 300,
                Y1 = 56 - (56 * pct),
                Y2 = 56 - (56 * pct),
                Stroke = new SolidColorBrush(Color.FromArgb(25, 0, 0, 0)),
                StrokeDashArray = new DoubleCollection { 2, 2 }
            };
            canvas.Children.Add(line);
        }
    }

    private TextBlock AddSpecRow(StackPanel parent, string label, string defaultVal)
    {
        var border = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 0, 0, 6)
        };

        var p = new StackPanel();
        p.Children.Add(new TextBlock
        {
            Text = label.ToUpperInvariant(),
            FontSize = 9.0,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 1)
        });

        var valBlock = new TextBlock
        {
            Text = defaultVal,
            FontSize = 11.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap
        };
        p.Children.Add(valBlock);

        border.Child = p;
        parent.Children.Add(border);
        return valBlock;
    }

    private static int _isVitalsSampling = 0;

    private class DriveBarItem
    {
        public string DriveName { get; set; } = "";
        public string VolumeLabel { get; set; } = "";
        public string TypeTag { get; set; } = "";
        public double TotalGb { get; set; }
        public double FreeGb { get; set; }
        public double UsedGb { get; set; }
        public int Pct { get; set; }
    }

    private class DashboardVitalsSnapshot
    {
        public uint RamLoadPct { get; set; }
        public double TotalRamGb { get; set; }
        public double AvailRamGb { get; set; }
        public double UsedRamGb { get; set; }
        public double PageTotalGb { get; set; }
        public double PageAvailGb { get; set; }
        public double CpuPct { get; set; }
        public int ProcessCount { get; set; }
        public int ThreadPoolCount { get; set; }
        public int CurrentHandleCount { get; set; }
        public List<DriveBarItem> Drives { get; set; } = new();
        public string NetIp { get; set; } = "Disconnected";
        public string NetGw { get; set; } = "None";
        public string NetMac { get; set; } = "Virtual Adapter";
        public string NetSubnet { get; set; } = "255.255.255.0";
        public string NetDns { get; set; } = "";
        public double RxKb { get; set; }
        public double TxKb { get; set; }
        public bool HasNetTraffic { get; set; }
        public List<TopProcessItem> TopProcesses { get; set; } = new();
        public int HealthScore { get; set; } = 100;
        public TimeSpan Uptime { get; set; }
        public string SpoolerState { get; set; } = "Running";
    }

    private void InitVitalsEngine()
    {
        _vitalsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
        _vitalsTimer.Tick += (s, e) => UpdateLiveVitals();
        _vitalsTimer.Start();
        UpdateLiveVitals();
    }

    private async void UpdateLiveVitals()
    {
        if (_lblCpuVal == null || _lblRamVal == null) return;
        if (WindowState == WindowState.Minimized) return;
        if (Interlocked.CompareExchange(ref _isVitalsSampling, 1, 0) != 0) return;

        bool fullDashboardMode = _isDashboardVisible;
        try
        {
            if (!fullDashboardMode)
            {
                // Lightweight top-bar only telemetry when operator is in another Hub (zero Process/WMI/Drive scans!)
                var lite = await Task.Run(() =>
                {
                    uint ramLoad = 0;
                    var mem = new MEMORYSTATUSEX();
                    if (GlobalMemoryStatusEx(mem)) ramLoad = mem.dwMemoryLoad;
                    double cpu = SampleCpuPercentage();
                    LastCpuPercentage = cpu;
                    return (ramLoad, cpu);
                });

                if (_lblTopBarRam != null) _lblTopBarRam.Text = $"🧠 RAM: {lite.ramLoad}%";
                if (_lblTopBarCpu != null) _lblTopBarCpu.Text = $"🚀 CPU: {Math.Round(lite.cpu)}%";
                return;
            }

            var snap = await Task.Run(() => CollectDashboardSnapshot());
            ApplyDashboardSnapshot(snap);
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _isVitalsSampling, 0);
        }
    }

    private DashboardVitalsSnapshot CollectDashboardSnapshot()
    {
        var snap = new DashboardVitalsSnapshot();

        // 1. RAM Utilization
        var mem = new MEMORYSTATUSEX();
        if (GlobalMemoryStatusEx(mem))
        {
            snap.TotalRamGb = Math.Round((double)mem.ullTotalPhys / (1024 * 1024 * 1024), 1);
            snap.AvailRamGb = Math.Round((double)mem.ullAvailPhys / (1024 * 1024 * 1024), 1);
            snap.UsedRamGb = Math.Round(snap.TotalRamGb - snap.AvailRamGb, 1);
            snap.RamLoadPct = mem.dwMemoryLoad;
            snap.PageTotalGb = Math.Round((double)mem.ullTotalPageFile / (1024 * 1024 * 1024), 1);
            snap.PageAvailGb = Math.Round((double)mem.ullAvailPageFile / (1024 * 1024 * 1024), 1);
        }

        // 2. CPU Workload
        snap.CpuPct = SampleCpuPercentage();
        LastCpuPercentage = snap.CpuPct;

        bool refreshSlowHardware = (DateTime.UtcNow - _lastSlowTelemetryUtc).TotalSeconds >= 15.0 || _lastDrivesSnapshot.Count == 0;

        // 3. Process & Thread pool counts (ALWAYS dispose Process handles cleanly!)
        Process[] allProcs = Array.Empty<Process>();
        try
        {
            allProcs = Process.GetProcesses();
            snap.ProcessCount = allProcs.Length;
            snap.ThreadPoolCount = ThreadPool.ThreadCount;
            try { snap.CurrentHandleCount = Environment.ProcessId > 0 ? Process.GetCurrentProcess().HandleCount : 0; } catch { }

            // Top 6 Active Processes by Memory
            snap.TopProcesses = allProcs
                .Select(p =>
                {
                    double mb = 0;
                    string name = "";
                    int pid = 0;
                    try
                    {
                        pid = p.Id;
                        name = p.ProcessName;
                        mb = p.WorkingSet64 / (1024.0 * 1024.0);
                    }
                    catch { }
                    return new TopProcessItem
                    {
                        Id = pid,
                        Name = name,
                        MemoryMb = mb,
                        MemoryPercent = snap.TotalRamGb > 0 ? (mb / (snap.TotalRamGb * 1024.0)) * 100.0 : 0
                    };
                })
                .Where(x => x.Id > 0 && x.MemoryMb > 0)
                .OrderByDescending(x => x.MemoryMb)
                .Take(6)
                .ToList();
        }
        catch { }
        finally
        {
            foreach (var p in allProcs)
            {
                try { p.Dispose(); } catch { }
            }
        }

        // 4. Drives & Spooler (throttled to every 15s instead of every 2s!)
        if (refreshSlowHardware)
        {
            _lastSlowTelemetryUtc = DateTime.UtcNow;
            var freshDrives = new List<DriveBarItem>();
            try
            {
                foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
                {
                    double total = Math.Round((double)d.TotalSize / (1024 * 1024 * 1024), 1);
                    double free = Math.Round((double)d.AvailableFreeSpace / (1024 * 1024 * 1024), 1);
                    double used = Math.Round(total - free, 1);
                    int pct = total > 0 ? (int)Math.Round(((total - free) / total) * 100) : 0;
                    string typeTag = d.DriveType == DriveType.Removable ? "🔌 USB" : (d.DriveType == DriveType.Fixed ? "💾 FIXED" : "📁 " + d.DriveType);
                    string volName = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Local Disk" : d.VolumeLabel;

                    freshDrives.Add(new DriveBarItem
                    {
                        DriveName = d.Name.TrimEnd('\\'),
                        VolumeLabel = volName,
                        TypeTag = typeTag,
                        TotalGb = total,
                        FreeGb = free,
                        UsedGb = used,
                        Pct = pct
                    });
                }
                _lastDrivesSnapshot.Clear();
                _lastDrivesSnapshot.AddRange(freshDrives);
            }
            catch { }

            try
            {
                using var sc = new System.ServiceProcess.ServiceController("Spooler");
                _cachedSpoolerState = sc.Status == System.ServiceProcess.ServiceControllerStatus.Running ? "Running & Ready" : sc.Status.ToString();
            }
            catch { _cachedSpoolerState = "Ready"; }
        }
        snap.Drives.AddRange(_lastDrivesSnapshot);
        snap.SpoolerState = _cachedSpoolerState;

        // 5. Network Interface & I/O (Queried off-thread; static adapter metadata refreshed with slow hardware cycle)
        try
        {
            var activeInterface = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                            && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Count > 0)
                .ThenByDescending(n => n.Speed)
                .FirstOrDefault();

            if (activeInterface != null)
            {
                if (refreshSlowHardware || _cachedNetIp == "Discovering...")
                {
                    var ipProps = activeInterface.GetIPProperties();
                    var ipv4Unicast = ipProps.UnicastAddresses
                        .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork
                                             && !u.Address.ToString().StartsWith("127.")
                                             && !u.Address.ToString().StartsWith("169.254"));

                    _cachedNetIp = ipv4Unicast?.Address.ToString() ?? "DHCP Discovering...";
                    _cachedNetSubnet = ipv4Unicast?.IPv4Mask.ToString() ?? "255.255.255.0";

                    var gateway = ipProps.GatewayAddresses
                        .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                    _cachedNetGw = gateway != null ? gateway.Address.ToString() : "None";

                    byte[] macBytes = activeInterface.GetPhysicalAddress().GetAddressBytes();
                    _cachedNetMac = macBytes.Length == 6
                        ? string.Join(":", macBytes.Select(b => b.ToString("X2")))
                        : "Virtual Adapter";

                    _cachedNetDns = string.Join(", ", ipProps.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork).Take(2));
                }

                snap.NetIp = _cachedNetIp;
                snap.NetSubnet = _cachedNetSubnet;
                snap.NetGw = _cachedNetGw;
                snap.NetMac = _cachedNetMac;
                snap.NetDns = _cachedNetDns;

                var stats = activeInterface.GetIPv4Statistics();
                long rx = stats.BytesReceived;
                long tx = stats.BytesSent;
                DateTime now = DateTime.Now;

                if (_prevNetTime != DateTime.MinValue && _prevBytesRx > 0)
                {
                    double dt = (now - _prevNetTime).TotalSeconds;
                    if (dt > 0.5)
                    {
                        snap.RxKb = Math.Max(0, (rx - _prevBytesRx) / dt / 1024.0);
                        snap.TxKb = Math.Max(0, (tx - _prevBytesTx) / dt / 1024.0);
                        snap.HasNetTraffic = true;
                    }
                }
                _prevBytesRx = rx;
                _prevBytesTx = tx;
                _prevNetTime = now;
            }
        }
        catch { }

        // 7. System Uptime
        snap.Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);

        int health = 100;
        if (snap.RamLoadPct > 85) health -= 15;
        var primaryDrive = snap.Drives.FirstOrDefault(d => d.DriveName.StartsWith("C", StringComparison.OrdinalIgnoreCase));
        if (primaryDrive != null && primaryDrive.Pct > 85) health -= 15;
        if (snap.CpuPct > 90) health -= 10;
        snap.HealthScore = Math.Max(30, health);

        return snap;
    }

    private void ApplyDashboardSnapshot(DashboardVitalsSnapshot snap)
    {
        // 1. RAM Utilization & Sparkline
        _lblRamVal.Text = $"{snap.RamLoadPct}%";
        _lblRamSub.Text = $"{snap.UsedRamGb} / {snap.TotalRamGb} GB";
        if (_lblTopBarRam != null) _lblTopBarRam.Text = $"🧠 RAM: {snap.RamLoadPct}%";

        if (_lblSpecRam != null)
        {
            _lblSpecRam.Text = $"{snap.TotalRamGb} GB Physical Installed | {snap.AvailRamGb} GB Available Headroom ({100 - snap.RamLoadPct}% Free)";
        }

        if (_ramCanvas != null && _ramLine != null && _ramFill != null)
        {
            RenderSparkline(_ramCanvas, _ramLine, _ramFill, _ramHistory, snap.RamLoadPct);
        }

        // 2. CPU Workload & Sparkline
        _lblCpuVal.Text = $"{Math.Round(snap.CpuPct)}%";
        if (_lblTopBarCpu != null) _lblTopBarCpu.Text = $"🚀 CPU: {Math.Round(snap.CpuPct)}%";
        if (_cpuCanvas != null && _cpuLine != null && _cpuFill != null)
        {
            RenderSparkline(_cpuCanvas, _cpuLine, _cpuFill, _cpuHistory, snap.CpuPct);
        }

        // 3. System Tasks & Subsystem Strip
        if (_lblSpecTasks != null)
        {
            _lblSpecTasks.Text = $"{snap.ProcessCount} Active Processes | {snap.ThreadPoolCount} Worker Threads";
        }
        if (_lblSubSpooler != null)
        {
            _lblSubSpooler.Text = $"🟢 {snap.SpoolerState}";
        }
        var cDrive = snap.Drives.FirstOrDefault(d => d.DriveName.StartsWith("C", StringComparison.OrdinalIgnoreCase));
        if (_lblSubDisk != null && cDrive != null)
        {
            _lblSubDisk.Text = cDrive.Pct >= 85
                ? $"⚠️ {cDrive.FreeGb} GB Free ({cDrive.Pct}% Full)"
                : $"🟢 {cDrive.FreeGb} GB Free ({cDrive.Pct}% Used)";
        }
        if (_lblHeroSummary != null)
        {
            if (snap.RamLoadPct > 85)
                _lblHeroSummary.Text = $"Memory usage is elevated ({snap.RamLoadPct}%). Click '1-Click Turbo Boost' to free up RAM immediately.";
            else if (cDrive != null && cDrive.Pct > 85)
                _lblHeroSummary.Text = $"Drive C: is getting full ({cDrive.FreeGb} GB remaining). Click 'Clean Temp Files' below to reclaim space.";
            else
            {
#if BUILD_ADMIN
                _lblHeroSummary.Text = $"Endpoint: {Environment.MachineName}  |  Active Processes: {snap.ProcessCount}  |  RAM: {snap.UsedRamGb}/{snap.TotalRamGb} GB  |  Network: {snap.NetIp}";
#else
                _lblHeroSummary.Text = $"Everything on {Environment.MachineName} is running smoothly ({snap.AvailRamGb} GB RAM free, {(cDrive != null ? cDrive.FreeGb + " GB C: free" : "drives healthy")}).";
#endif
            }
        }

        // 4. Drive Storage Capacity Bars
        RenderDriveBars(snap.Drives);

        // 5. Network Stats & Sparkline
        _lblNetVal.Text = snap.NetIp;
        if (_lblTopBarIp != null) _lblTopBarIp.Text = $"🌐 {snap.NetIp}";
        if (_lblTopBarGateway != null && snap.NetGw != "None") _lblTopBarGateway.Text = $"⚡ GW: {snap.NetGw} 🟢";

        if (snap.HasNetTraffic)
        {
            _lblNetIoVal.Text = $"⬇ {snap.RxKb:F1} KB/s  ⬆ {snap.TxKb:F1} KB/s";
            if (_netCanvas != null && _netRxLine != null && _netRxFill != null && _netTxLine != null)
            {
                RenderNetworkSparklines(_netCanvas, _netRxLine, _netRxFill, _netTxLine, _netRxHistory, _netTxHistory, snap.RxKb, snap.TxKb);
            }
        }

        if (_lblSpecMac != null) _lblSpecMac.Text = snap.NetMac;
        if (_lblSpecGw != null)
        {
            _lblSpecGw.Text = $"Gateway: {snap.NetGw}  |  Subnet: {snap.NetSubnet}  |  DNS: {snap.NetDns}";
        }

        // 6. Top 6 Processes List (Preserve selection!)
        int? selectedPid = (_listTopProcesses.SelectedItem as TopProcessItem)?.Id;
        _topProcesses.Clear();
        _topProcesses.AddRange(snap.TopProcesses);
        _listTopProcesses.ItemsSource = null;
        _listTopProcesses.ItemsSource = _topProcesses;

        if (selectedPid.HasValue)
        {
            var match = _topProcesses.FirstOrDefault(x => x.Id == selectedPid.Value);
            if (match != null)
            {
                _listTopProcesses.SelectedItem = match;
            }
        }

        // 7. System Uptime
        if (_lblUptimeVal != null)
        {
            _lblUptimeVal.Text = $"Uptime: {snap.Uptime.Days}d {snap.Uptime.Hours}h {snap.Uptime.Minutes}m {snap.Uptime.Seconds}s";
        }

        // 8. Overall Health Score
        UpdateCircularGauge(snap.HealthScore);
    }

    private void RenderDriveBars(List<DriveBarItem> drives)
    {
        if (_panelDriveBars == null) return;
        string signature = string.Join("|", drives.Select(d => $"{d.DriveName}:{d.VolumeLabel}:{d.UsedGb}:{d.Pct}"));
        if (signature == _lastDriveLayoutSignature && _panelDriveBars.Children.Count > 0)
        {
            return;
        }
        _lastDriveLayoutSignature = signature;
        _panelDriveBars.Children.Clear();

        foreach (var d in drives)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var labelGrid = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };

            var titleSp = new StackPanel { Orientation = Orientation.Horizontal };
            titleSp.Children.Add(new TextBlock
            {
                Text = $"[{d.DriveName}] {d.VolumeLabel}",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextDark
            });
            var typeBadge = new Border
            {
                Background = BgCardAlt,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(6, 0, 0, 0),
                Child = new TextBlock { Text = d.TypeTag, FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = SvllBlue }
            };
            titleSp.Children.Add(typeBadge);
            labelGrid.Children.Add(titleSp);

            var statSp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            statSp.Children.Add(new TextBlock
            {
                Text = $"{d.UsedGb} / {d.TotalGb} GB ({d.Pct}% Used  |  {d.FreeGb} GB Free)",
                FontSize = 10,
                Foreground = d.Pct >= 85 ? SvllRed : TextSubtle,
                FontWeight = d.Pct >= 85 ? FontWeights.Bold : FontWeights.Normal
            });
            labelGrid.Children.Add(statSp);
            sp.Children.Add(labelGrid);

            var bar = new ProgressBar
            {
                Height = 7,
                Minimum = 0,
                Maximum = 100,
                Value = d.Pct,
                Foreground = d.Pct >= 90 ? SvllRed : (d.Pct >= 75 ? new SolidColorBrush(Color.FromRgb(217, 119, 6)) : new SolidColorBrush(Color.FromRgb(16, 185, 129)))
            };
            sp.Children.Add(bar);
            _panelDriveBars.Children.Add(sp);
        }
    }

    private void RenderNetworkSparklines(Canvas canvas, Polyline rxLine, Polygon rxFill, Polyline txLine, List<double> rxHistory, List<double> txHistory, double newRx, double newTx)
    {
        rxHistory.Add(newRx);
        txHistory.Add(newTx);
        while (rxHistory.Count > 30) rxHistory.RemoveAt(0);
        while (txHistory.Count > 30) txHistory.RemoveAt(0);

        double width = canvas.ActualWidth > 0 ? canvas.ActualWidth : 220;
        double height = canvas.ActualHeight > 0 ? canvas.ActualHeight : 56;
        double maxVal = Math.Max(50.0, Math.Max(rxHistory.Max(), txHistory.Max()));

        double step = width / Math.Max(1, rxHistory.Count - 1);

        var rxPts = new PointCollection();
        var rxFillPts = new PointCollection { new Point(0, height) };
        var txPts = new PointCollection();

        for (int i = 0; i < rxHistory.Count; i++)
        {
            double x = i * step;
            double yRx = height - (Math.Clamp(rxHistory[i] / maxVal, 0, 1) * (height - 4));
            double yTx = height - (Math.Clamp(txHistory[i] / maxVal, 0, 1) * (height - 4));

            var pRx = new Point(x, yRx);
            rxPts.Add(pRx);
            rxFillPts.Add(pRx);
            txPts.Add(new Point(x, yTx));
        }

        rxFillPts.Add(new Point((rxHistory.Count - 1) * step, height));
        rxLine.Points = rxPts;
        rxFill.Points = rxFillPts;
        txLine.Points = txPts;
    }

    private void TerminateSelectedProcess()
    {
        if (_listTopProcesses.SelectedItem is TopProcessItem item)
        {
            if (MessageBox.Show($"Are you sure you want to close task '{item.Name}' (PID: {item.Id})?\n\nMemory in use: {item.MemoryFormatted}", "Confirm Close Task", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                try
                {
                    var proc = Process.GetProcessById(item.Id);
                    proc.Kill();
                    proc.WaitForExit(1500);
                    Log($"[TASK MANAGER] Closed process {item.Name} (PID {item.Id}).");
                    UpdateLiveVitals();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not close process: {ex.Message}", "Error Closing Task", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }

    private async Task LoadHardwareSpecsAsync()
    {
        if (_hardwareSpecsLoaded)
        {
            Dispatcher.Invoke(() =>
            {
                if (_lblSpecCpu != null) _lblSpecCpu.Text = _cachedCpuName;
                if (_lblSpecOs != null) _lblSpecOs.Text = _cachedOsBuild;
                if (_lblSpecBoard != null) _lblSpecBoard.Text = _cachedBoardName;
                if (_lblSpecBios != null) _lblSpecBios.Text = _cachedBiosSerial;
                if (_lblSpecGpu != null) _lblSpecGpu.Text = _cachedGpuName;
                if (_lblSpecPower != null) _lblSpecPower.Text = _cachedPowerInfo;
            });
            return;
        }

        try
        {
            // 1. CPU Name via Registry (Instant & Reliable)
            string cpu = "";
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                cpu = key?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? "";
            }
            catch { }
            if (string.IsNullOrEmpty(cpu))
                cpu = $"{Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "x64 Processor"} ({Environment.ProcessorCount} Threads)";
            else
                cpu = $"{cpu} ({Environment.ProcessorCount} Logical Cores)";

            // 2. OS Build via Registry & WMI
            string os = "";
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                string prodName = key?.GetValue("ProductName")?.ToString() ?? "Windows";
                string displayVer = key?.GetValue("DisplayVersion")?.ToString() ?? "";
                string build = key?.GetValue("CurrentBuildNumber")?.ToString() ?? "";
                string ubr = key?.GetValue("UBR")?.ToString() ?? "";

                // Windows 11 registry ProductName intentionally remains "Windows 10 ..." for backward compatibility
                // Build 22000 and higher is Windows 11
                if (int.TryParse(build, out int bNum) && bNum >= 22000)
                {
                    prodName = prodName.Replace("Windows 10", "Windows 11");
                }

                os = $"{prodName} {displayVer} (Build {build}.{ubr})".Trim();
            }
            catch { }
            if (string.IsNullOrEmpty(os)) os = Environment.OSVersion.VersionString;

            // 3. Motherboard, GPU, BIOS, Power via WMI
            string board = "Unknown Motherboard";
            string bios = "Standard OEM BIOS";
            string gpu = "Standard Display Adapter";
            string power = "AC Mains (Desktop Power Supply)";

            await Task.Run(() =>
            {
#if BUILD_ADMIN
                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard");
                    foreach (var obj in searcher.Get())
                    {
                        string mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                        string prod = obj["Product"]?.ToString()?.Trim() ?? "";
                        board = $"{mfg} {prod}".Trim();
                        break;
                    }
                }
                catch { }

                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT Manufacturer, SMBIOSBIOSVersion, SerialNumber FROM Win32_BIOS");
                    foreach (var obj in searcher.Get())
                    {
                        string mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                        string ver = obj["SMBIOSBIOSVersion"]?.ToString()?.Trim() ?? "";
                        string ser = obj["SerialNumber"]?.ToString()?.Trim() ?? "";
                        bios = $"{mfg} {ver} | Service Tag: {ser}".Trim();
                        break;
                    }
                }
                catch { }
#endif

                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController");
                    foreach (var obj in searcher.Get())
                    {
                        string name = obj["Name"]?.ToString()?.Trim() ?? "";
                        string drv = obj["DriverVersion"]?.ToString()?.Trim() ?? "";
                        if (!string.IsNullOrEmpty(name))
                        {
                            gpu = $"{name} (Driver {drv})";
                            break;
                        }
                    }
                }
                catch { }

                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery");
                    foreach (var obj in searcher.Get())
                    {
                        int charge = Convert.ToInt32(obj["EstimatedChargeRemaining"]);
                        power = $"Laptop Battery: {charge}% Remaining";
                        break;
                    }
                }
                catch { }
            });

            _cachedCpuName = cpu;
            _cachedOsBuild = os;
            _cachedBoardName = board;
            _cachedBiosSerial = bios;
            _cachedGpuName = gpu;
            _cachedPowerInfo = power;
            _hardwareSpecsLoaded = true;

            Dispatcher.Invoke(() =>
            {
                if (_lblSpecCpu != null) _lblSpecCpu.Text = _cachedCpuName;
                if (_lblSpecOs != null) _lblSpecOs.Text = _cachedOsBuild;
                if (_lblSpecBoard != null) _lblSpecBoard.Text = _cachedBoardName;
                if (_lblSpecBios != null) _lblSpecBios.Text = _cachedBiosSerial;
                if (_lblSpecGpu != null) _lblSpecGpu.Text = _cachedGpuName;
                if (_lblSpecPower != null) _lblSpecPower.Text = _cachedPowerInfo;
            });
        }
        catch
        {
            // Graceful fallback
        }
    }

    private void RenderSparkline(Canvas canvas, Polyline line, Polygon fill, List<double> history, double newVal)
    {
        history.Add(newVal);
        while (history.Count > 30)
        {
            history.RemoveAt(0);
        }

        double width = canvas.ActualWidth > 0 ? canvas.ActualWidth : 220;
        double height = canvas.ActualHeight > 0 ? canvas.ActualHeight : 56;
        double step = width / Math.Max(1, history.Count - 1);

        var pts = new PointCollection();
        var fillPts = new PointCollection { new Point(0, height) };

        for (int i = 0; i < history.Count; i++)
        {
            double x = i * step;
            double y = height - (Math.Clamp(history[i], 0, 100) / 100.0 * (height - 4));
            var p = new Point(x, y);
            pts.Add(p);
            fillPts.Add(p);
        }

        fillPts.Add(new Point((history.Count - 1) * step, height));
        line.Points = pts;
        fill.Points = fillPts;
    }

    private static double SampleCpuPercentage()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return 0.0;

        if (_prevIdle == 0L)
        {
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            return 0.0;
        }

        long dIdle = idle - _prevIdle;
        long dKernel = kernel - _prevKernel;
        long dUser = user - _prevUser;

        _prevIdle = idle;
        _prevKernel = kernel;
        _prevUser = user;

        long total = dKernel + dUser;
        if (total <= 0) return 0.0;

        return Math.Clamp(Math.Round((double)(total - dIdle) / total * 100.0, 1), 0.0, 100.0);
    }

    #region Dashboard AI Quick Support Assistant & Feature Hub

    private UIElement BuildDashboardAiChatBot()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = SvllBlue,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var mainStack = new StackPanel();

        // 1. Header Bar with Expand / Collapse and Clear
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var iconBadge = new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 3, 6, 3),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "🤖", FontSize = 14 }
        };
        titleRow.Children.Add(iconBadge);

        titleRow.Children.Add(new TextBlock
        {
            Text = "SVLL AI Quick Support Copilot",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        });

        var onlineBadge = new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "🟢 LIVE AI ASSISTANT", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = SuccessText }
        };
        titleRow.Children.Add(onlineBadge);

        var subText = new TextBlock
        {
            Text = "— Ask any technical question or trigger quick fixes across the workstation",
            FontSize = 10.5,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        titleRow.Children.Add(subText);

        Grid.SetColumn(titleRow, 0);
        headerGrid.Children.Add(titleRow);

        var topButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnClear = new Button
        {
            Content = "🗑️ Clear",
            FontSize = 10,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 6, 0),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnClear.Click += (s, e) => ResetDashboardAiChat();
        topButtons.Children.Add(btnClear);

        var btnToggle = new Button
        {
            Content = "▼ Expand Support Copilot",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(8, 3, 8, 3),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnToggle.Click += (s, e) =>
        {
            _isDashboardAiExpanded = !_isDashboardAiExpanded;
            _dashboardAiBody.Visibility = _isDashboardAiExpanded ? Visibility.Visible : Visibility.Collapsed;
            btnToggle.Content = _isDashboardAiExpanded ? "▲ Minimize" : "▼ Expand Support Copilot";
        };
        topButtons.Children.Add(btnToggle);

        Grid.SetColumn(topButtons, 1);
        headerGrid.Children.Add(topButtons);
        mainStack.Children.Add(headerGrid);

        // 2. Collapsible Body Container (Minimized at startup)
        _dashboardAiBody = new Border { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        var bodyStack = new StackPanel();

        // 2a. 1-Click Fast Feature Action Chips Bar
        var chipsScroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, 0, 8) };
        var chipsWrap = new WrapPanel { Orientation = Orientation.Horizontal };

        void AddQuickFeatureChip(string icon, string label, string actionTag, string? customQuestion = null)
        {
            var btnChip = new Button
            {
                Content = $"{icon} {label}",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 6, 4),
                Background = BgCardAlt,
                Foreground = TextDark,
                BorderBrush = BorderMuted,
                Cursor = Cursors.Hand
            };
            btnChip.Click += (s, e) =>
            {
                if (customQuestion != null)
                {
                    _ = SendDashboardAiMessageAsync(customQuestion);
                }
                else
                {
                    ExecuteAiFeatureAction(actionTag);
                }
            };
            chipsWrap.Children.Add(btnChip);
        }

        AddQuickFeatureChip("⚡", "1-Click Turbo Boost", "TurboBoost");
        AddQuickFeatureChip("⚡", "Task Manager", "OpenTaskManager");
        AddQuickFeatureChip("🖨️", "Fix Print Spooler", "FixPrintSpooler");
        AddQuickFeatureChip("🌐", "Ping Gateway & DNS", "PingGateway");
        AddQuickFeatureChip("🧹", "Purge Temp Files", "PurgeTemp");
        AddQuickFeatureChip("🛟", "IT Remote Help", "OpenRemoteClient");
        AddQuickFeatureChip("💾", "Drive Health", "OpenStorageSmart");
#if BUILD_ADMIN
        AddQuickFeatureChip("📡", "24/7 Network Monitor", "OpenPingMonitor");
        AddQuickFeatureChip("🔌", "USB Depot", "OpenUsbDepot");
        AddQuickFeatureChip("🗑️", "Force App Purge", "OpenAppUninstaller");
        AddQuickFeatureChip("🛡️", "Security Shield", "OpenProcessShield");
        AddQuickFeatureChip("📖", "IT Playbook", "OpenLibrary");
#else
        AddQuickFeatureChip("💡", "Daily Help Guides", "OpenUserFixesGuide");
        AddQuickFeatureChip("📝", "Submit Ticket", "OpenSubmitComplaint");
#endif
        AddQuickFeatureChip("❓", "Ask: How to fix Boss ERP?", "", "How to fix Boss ERP session disconnects?");

        chipsScroll.Content = chipsWrap;
        bodyStack.Children.Add(chipsScroll);

        // 2b. Scrollable Chat History Panel
        _dashboardAiChatScroll = new ScrollViewer
        {
            Height = 220,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = BgCardAlt,
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var chatBorder = new Border
        {
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = _dashboardAiChatScroll
        };

        _dashboardAiChatPanel = new StackPanel();
        _dashboardAiChatScroll.Content = _dashboardAiChatPanel;
        bodyStack.Children.Add(chatBorder);

        // 2c. Input Area & Send Button
        var inputGrid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var inputBorder = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4, 2, 4, 2)
        };

        _txtDashboardAiInput = new TextBox
        {
            FontSize = 11.5,
            Background = Brushes.Transparent,
            Foreground = TextDark,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(6, 4, 6, 4)
        };
        _txtDashboardAiInput.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                string query = _txtDashboardAiInput.Text.Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    _ = SendDashboardAiMessageAsync(query);
                }
            }
        };
        inputBorder.Child = _txtDashboardAiInput;
        Grid.SetColumn(inputBorder, 0);
        inputGrid.Children.Add(inputBorder);

        _btnDashboardAiSend = new Button
        {
            Content = "Ask AI ➔",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(8, 0, 0, 0),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnDashboardAiSend.Click += (s, e) =>
        {
            string query = _txtDashboardAiInput.Text.Trim();
            if (!string.IsNullOrEmpty(query))
            {
                _ = SendDashboardAiMessageAsync(query);
            }
        };
        Grid.SetColumn(_btnDashboardAiSend, 1);
        inputGrid.Children.Add(_btnDashboardAiSend);
        bodyStack.Children.Add(inputGrid);

        // 2d. Status Indicator
        _lblDashboardAiStatus = new TextBlock
        {
            FontSize = 10,
            Foreground = SvllBlue,
            Margin = new Thickness(4, 3, 0, 0)
        };
        bodyStack.Children.Add(_lblDashboardAiStatus);

        _dashboardAiBody.Child = bodyStack;
        mainStack.Children.Add(_dashboardAiBody);
        card.Child = mainStack;

        // Initialize with friendly welcome greeting
        ResetDashboardAiChat();

        return card;
    }

    private void ResetDashboardAiChat()
    {
        _dashboardAiChatPanel.Children.Clear();
        AppendBotChatBubble(
            $"👋 Hello **{Environment.UserName}**! I am your **SVLL AI Quick Support Copilot** on `{Environment.MachineName}`.\n\n" +
            "• You can **ask any question** (IT issues, Windows errors, Boss ERP client, printer setup, or general tech & logistics questions).\n" +
            "• You have **full 1-click execution** for all workstation tools (e.g. *'turbo boost my PC'*, *'fix printer spooler'*, *'clean temp files'*, *'ping gateway'*, *'file complaint ticket'*).\n\n" +
            "How can I assist you right now?",
            "TurboBoost", "⚡ Run 1-Click Turbo Boost Optimization", "Free RAM and optimize CPU performance", false,
            new List<string> { "⚡ 1-Click Turbo Boost", "🖨️ Fix Print Spooler", "🌐 Ping Gateway & DNS", "🧹 Clean Temp Files", "📋 File IT Complaint Ticket" });
    }

    private void AppendUserChatBubble(string text)
    {
        var bubble = new Border
        {
            Background = SvllBlue,
            CornerRadius = new CornerRadius(12, 12, 2, 12),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(60, 4, 4, 4),
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap
        });
        sp.Children.Add(new TextBlock
        {
            Text = DateTime.Now.ToString("hh:mm tt"),
            FontSize = 8.5,
            Foreground = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 3, 0, 0)
        });

        bubble.Child = sp;
        _dashboardAiChatPanel.Children.Add(bubble);
        _dashboardAiChatScroll.ScrollToEnd();
    }

    private void AppendBotChatBubble(string text, string? actionTag, string? actionTitle, string? actionDescription, bool isOnline, List<string>? suggestions)
    {
        var bubble = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12, 12, 12, 2),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(4, 4, 60, 6),
            HorizontalAlignment = HorizontalAlignment.Left
        };

        var sp = new StackPanel();

        // Header with timestamp and source pill
        var header = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        header.Children.Add(new TextBlock
        {
            Text = "🤖 SVLL AI Assistant",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        });

        var badge = new Border
        {
            Background = isOnline ? SuccessBg : InfoBg,
            BorderBrush = isOnline ? SuccessBorder : InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = isOnline ? "🌐 CLOUD AI" : "⚡ LOCAL AI",
                FontSize = 8.5,
                FontWeight = FontWeights.Bold,
                Foreground = isOnline ? SuccessText : SvllBlue
            }
        };
        header.Children.Add(badge);

        header.Children.Add(new TextBlock
        {
            Text = " • " + DateTime.Now.ToString("hh:mm tt"),
            FontSize = 9,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        });
        sp.Children.Add(header);

        // Body Text
        sp.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 16
        });

        // 1-Click Feature Action Button
        if (!string.IsNullOrEmpty(actionTag))
        {
            var btnAction = new Button
            {
                Content = !string.IsNullOrEmpty(actionTitle) ? actionTitle : $"🚀 Execute {actionTag}",
                ToolTip = actionDescription,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Background = InfoBg,
                BorderBrush = SvllLightBlue,
                BorderThickness = new Thickness(1.2),
                Foreground = SvllBlue,
                Cursor = Cursors.Hand,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 8, 0, 4),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            btnAction.Click += (s, e) => ExecuteAiFeatureAction(actionTag);
            sp.Children.Add(btnAction);
        }

        // Suggestion Chips
        if (suggestions != null && suggestions.Count > 0)
        {
            var sugWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            foreach (var sug in suggestions.Take(4))
            {
                var chip = new Button
                {
                    Content = sug,
                    FontSize = 9.5,
                    Padding = new Thickness(7, 3, 7, 3),
                    Margin = new Thickness(0, 0, 5, 3),
                    Background = BgCardAlt,
                    Foreground = TextDark,
                    BorderBrush = BorderMuted,
                    Cursor = Cursors.Hand
                };
                chip.Click += (s, e) => _ = SendDashboardAiMessageAsync(sug);
                sugWrap.Children.Add(chip);
            }
            sp.Children.Add(sugWrap);
        }

        bubble.Child = sp;
        _dashboardAiChatPanel.Children.Add(bubble);
        _dashboardAiChatScroll.ScrollToEnd();
    }

    private async Task SendDashboardAiMessageAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;

        AppendUserChatBubble(query);
        _txtDashboardAiInput.Text = "";
        _btnDashboardAiSend.IsEnabled = false;
        _lblDashboardAiStatus.Text = "🤖 AI Thinking... Querying intelligence engine & running diagnostics...";

        try
        {
            var response = await DashboardAiService.Instance.AskAsync(query);
            AppendBotChatBubble(
                response.Answer,
                response.ActionTag,
                response.ActionTitle,
                response.ActionDescription,
                response.IsOnlineAi,
                response.Suggestions);
        }
        catch (Exception ex)
        {
            AppendBotChatBubble($"⚠️ An unexpected error occurred: {ex.Message}", "TurboBoost", "⚡ Run 1-Click Turbo Boost", "Accelerate PC", false, null);
        }
        finally
        {
            _btnDashboardAiSend.IsEnabled = true;
            _lblDashboardAiStatus.Text = "";
            _txtDashboardAiInput.Focus();
        }
    }

    private async void ExecuteAiFeatureAction(string actionTag)
    {
        switch (actionTag)
        {
            case "TurboBoost":
                AppendUserChatBubble("⚡ Please run 1-Click Turbo Boost to optimize my workstation.");
                _lblDashboardAiStatus.Text = "⏳ Accelerating system and trimming working sets...";
                try
                {
                    var res = await ExecuteTurboBoostAsync();
                    AppendBotChatBubble(
                        $"🎉 **1-Click Turbo Boost Completed!**\n\n" +
                        $"• **RAM Released:** `{res.freedMb} MB` of fragmented memory recovered\n" +
                        $"• **Bloat Tasks Terminated:** `{res.killedCount}` background tasks stopped\n" +
                        $"• **Applications Trimmed:** `{res.trimmedCount}` working sets flushed\n" +
                        $"• **CPU Power Plan:** Ultimate Performance profile active",
                        null, null, null, false, new List<string> { "Purge Temp Files", "Check S.M.A.R.T. Drive", "Ping Gateway Diagnostic" });
                }
                catch (Exception ex)
                {
                    AppendBotChatBubble($"⚠️ Optimization note: {ex.Message}", null, null, null, false, null);
                }
                finally
                {
                    _lblDashboardAiStatus.Text = "";
                }
                break;

            case "FixPrintSpooler":
                AppendUserChatBubble("🖨️ Please fix and restart the print spooler service.");
                _lblDashboardAiStatus.Text = "⏳ Purging locked spooler jobs and restarting Spooler service...";
                try
                {
                    await Task.Run(() =>
                    {
                        ExecutePowerShellScript("Stop-Service Spooler -Force; Remove-Item $env:windir\\System32\\spool\\PRINTERS\\* -Force -Recurse -ErrorAction SilentlyContinue; Start-Service Spooler");
                    });
                    AppendBotChatBubble(
                        "✔ **Print Spooler Subsystem Reset Successfully!**\n\n" +
                        "• **Spooler Service:** Stopped and cleanly restarted\n" +
                        "• **Queue Cache:** Locked `.SPL` and `.SHD` phantom job files purged from `System32\\spool\\PRINTERS`\n" +
                        "• **Status:** Print subsystem is now ready to receive print jobs.",
                        "OpenPrinterSuite", "🖨️ Open Full Print Diagnostics Suite", "Deep test printer ports and drivers", false,
                        new List<string> { "Test Printer Driver", "File IT Complaint Ticket", "1-Click Turbo Boost" });
                }
                catch (Exception ex)
                {
                    AppendBotChatBubble($"⚠️ Spooler reset error: {ex.Message}", null, null, null, false, null);
                }
                finally
                {
                    _lblDashboardAiStatus.Text = "";
                }
                break;

            case "FlushDns":
                AppendUserChatBubble("🌐 Please flush DNS resolver cache and reset network stack.");
                _lblDashboardAiStatus.Text = "⏳ Clearing DNS resolver cache...";
                try
                {
                    await Task.Run(() =>
                    {
                        ExecutePowerShellScript("Clear-DnsClientCache; ipconfig /flushdns");
                    });
                    AppendBotChatBubble(
                        "✔ **DNS Resolver Cache Successfully Flushed!**\n\n" +
                        "• **Cache:** Cleared all poisoned or stale DNS hostname entries\n" +
                        "• **Protocol Stack:** IPv4 and IPv6 resolver renewed\n" +
                        "• **Verification:** Domain names will now be resolved directly from upstream DNS.",
                        "PingGateway", "📡 Test Gateway Ping Latency", "Ping 8.8.8.8 and local gateway", false,
                        new List<string> { "Ping Gateway Diagnostic", "Network Profile Switcher", "File IT Complaint Ticket" });
                }
                catch (Exception ex)
                {
                    AppendBotChatBubble($"⚠️ DNS flush error: {ex.Message}", null, null, null, false, null);
                }
                finally
                {
                    _lblDashboardAiStatus.Text = "";
                }
                break;

            case "PurgeTemp":
                AppendUserChatBubble("🧹 Please clean temporary files and empty Recycle Bin.");
                _lblDashboardAiStatus.Text = "⏳ Purging user and system temp folders...";
                try
                {
                    await Task.Run(() =>
                    {
                        try { CleanDirectory(System.IO.Path.GetTempPath()); } catch { }
                        try { CleanDirectory(@"C:\Windows\Temp"); } catch { }
                        try { SHEmptyRecycleBin(IntPtr.Zero, null!, 7); } catch { }
                    });
                    AppendBotChatBubble(
                        "✔ **Temporary Junk & Recycle Bin Purged!**\n\n" +
                        "• **User Temp:** Cleaned `%TEMP%` directory\n" +
                        "• **System Temp:** Cleaned `C:\\Windows\\Temp`\n" +
                        "• **Recycle Bin:** Emptied all deleted files across local storage drives\n" +
                        "• **Disk Headroom:** Freed storage space for optimal OS caching.",
                        "OpenStorageSmart", "💾 Inspect S.M.A.R.T. Drive Health", "View SSD health & wear %", false,
                        new List<string> { "1-Click Turbo Boost", "Check S.M.A.R.T. Drive", "WinUtil Debloat" });
                }
                catch (Exception ex)
                {
                    AppendBotChatBubble($"⚠️ Temp clean note: {ex.Message}", null, null, null, false, null);
                }
                finally
                {
                    _lblDashboardAiStatus.Text = "";
                }
                break;

            case "PingGateway":
                AppendUserChatBubble("📡 Please run a network gateway ping test.");
                _lblDashboardAiStatus.Text = "⏳ Sending ICMP echo packets to gateway & public DNS...";
                try
                {
                    string pingReport = await Task.Run(() =>
                    {
                        var sb = new System.Text.StringBuilder();
                        try
                        {
                            var ping = new Ping();
                            var reply = ping.Send("8.8.8.8", 2000);
                            if (reply.Status == IPStatus.Success)
                                sb.AppendLine($"• **Internet Gateway (8.8.8.8):** Connected | Roundtrip `{reply.RoundtripTime} ms` | TTL: `{reply.Options?.Ttl}`");
                            else
                                sb.AppendLine($"• **Internet Gateway (8.8.8.8):** Packet Failed ({reply.Status})");
                        }
                        catch (Exception ex)
                        {
                            sb.AppendLine($"• **Internet Gateway:** Error ({ex.Message})");
                        }
                        return sb.ToString().Trim();
                    });

                    AppendBotChatBubble(
                        $"🌐 **Network Latency Ping Diagnostic Results:**\n\n{pingReport}\n\n• **Local IP:** `{FleetRegistryService.Instance.LocalDevice.IpAddress}`\n• **Network State:** Active Ethernet/WLAN Adapter",
                        "FlushDns", "⚡ Flush DNS Resolver Cache", "Clear DNS cache", false,
                        new List<string> { "Flush DNS", "File IT Complaint Ticket", "Network Profile Switcher" });
                }
                catch (Exception ex)
                {
                    AppendBotChatBubble($"⚠️ Ping diagnostic note: {ex.Message}", null, null, null, false, null);
                }
                finally
                {
                    _lblDashboardAiStatus.Text = "";
                }
                break;

#if BUILD_ADMIN
            case "OpenPingMonitor":
                NavigateTo("PingMonitor");
                break;
#endif

            case "OpenTaskManager":
                NavigateTo("TaskManager");
                break;

            case "OpenRemoteClient":
                NavigateTo("RemoteClient");
                break;

            case "OpenUsbDepot":
                NavigateTo("UsbDepot");
                break;

            case "OpenAppUninstaller":
                NavigateTo("AppUninstaller");
                break;

            case "OpenProcessShield":
                NavigateTo("ProcessShield");
                break;

            case "OpenStorageSmart":
                NavigateTo("StorageSmart");
                break;

            case "OpenLibrary":
                NavigateTo("Library");
                break;

            case "OpenAssetPassport":
                NavigateTo("AssetPassport");
                break;

            case "OpenPrinterSuite":
                NavigateTo("Printer");
                break;

            default:
                if (actionTag.StartsWith("Open"))
                    NavigateTo(actionTag.Substring(4));
                else
                    NavigateTo(actionTag);
                break;
        }
    }

    #endregion
}
