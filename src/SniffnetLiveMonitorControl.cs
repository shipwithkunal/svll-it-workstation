#if BUILD_ADMIN
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

/// <summary>
/// Sniffnet-inspired live packet monitor, application socket inspector,
/// 3-ISP failover monitor, and custom machine downtime tracker UI.
/// Hosts cleanly inside Hub 11 OR inside its own standalone SniffnetLiveMonitorWindow.
/// </summary>
public sealed class SniffnetLiveMonitorControl : UserControl
{
    private readonly SniffnetMonitorEngine _engine = SniffnetMonitorEngine.Instance;
    private readonly bool _isStandaloneWindow;
    private readonly DispatcherTimer _uiTimer;
    private bool _isDarkTheme;
    private int _activeTabIndex;

    // Theme brushes (Sniffnet Deep Night / Crisp Light)
    private SolidColorBrush _bgCanvas = null!;
    private SolidColorBrush _bgCard = null!;
    private SolidColorBrush _bgElevated = null!;
    private SolidColorBrush _borderMuted = null!;
    private SolidColorBrush _textPrimary = null!;
    private SolidColorBrush _textSubtle = null!;
    private SolidColorBrush _accentBlue = null!;
    private SolidColorBrush _accentCyan = null!;
    private SolidColorBrush _accentCoral = null!;
    private SolidColorBrush _successBg = null!;
    private SolidColorBrush _successFg = null!;
    private SolidColorBrush _warningBg = null!;
    private SolidColorBrush _warningFg = null!;
    private SolidColorBrush _dangerBg = null!;
    private SolidColorBrush _dangerFg = null!;

    // Header & Toolbar controls
    private ComboBox _cmbAdapters = null!;
    private Wpf.Ui.Controls.Button _btnStartStopCapture = null!;
    private TextBlock _lblCaptureMode = null!;
    private TextBlock _lblHeaderSummary = null!;
    private readonly List<Wpf.Ui.Controls.Button> _tabButtons = new();
    private readonly List<UIElement> _tabPanels = new();

    // Overview Tab controls
    private WrapPanel _panelOverviewIspStrip = null!;
    private TextBlock _lblRxRate = null!;
    private TextBlock _lblTxRate = null!;
    private TextBlock _lblPpsRate = null!;
    private TextBlock _lblSessionTotals = null!;
    private Canvas _canvasTraffic = null!;
    private StackPanel _panelServices = null!;
    private DataGrid _gridRemoteHosts = null!;
    private readonly ObservableCollection<SniffnetRemoteHostStat> _remoteHostsObs = new();

    // 3-ISP & Custom Machines Tab controls
    private Grid _ispCardsGrid = null!;
    private readonly TextBox[] _txtIspNames = new TextBox[3];
    private readonly TextBox[] _txtIspHosts = new TextBox[3];
    private readonly TextBox[] _txtIspPorts = new TextBox[3];
    private readonly TextBox[] _txtIspBindIps = new TextBox[3];
    private readonly TextBlock[] _lblIspStatusBadges = new TextBlock[3];
    private readonly TextBlock[] _lblIspMetrics = new TextBlock[3];
    private readonly TextBlock[] _lblIspDownInfo = new TextBlock[3];
    private readonly Canvas[] _canvasIspCharts = new Canvas[3];
    private readonly Border[] _ispCardBorders = new Border[3];

    private Wpf.Ui.Controls.Button _btnProberToggle = null!;
    private TextBlock _lblIspBanner = null!;
    private DataGrid _gridTargets = null!;
    private DataGrid _gridDownEvents = null!;
    private readonly ObservableCollection<SniffnetWatchTarget> _allWatchTargetsObs = new();
    private readonly ObservableCollection<SniffnetDownEvent> _downEventsObs = new();

    // Inspect Tab controls
    private TextBox _txtInspectSearch = null!;
    private ComboBox _cmbInspectProto = null!;
    private ComboBox _cmbInspectDir = null!;
    private CheckBox _chkInspectFlagged = null!;
    private DataGrid _gridFlows = null!;
    private DataGrid _gridPackets = null!;
    private readonly ObservableCollection<SniffnetSocketFlowItem> _flowsObs = new();
    private readonly ObservableCollection<SniffnetCapturedPacket> _packetsObs = new();

    // Notifications Tab controls
    private DataGrid _gridAlerts = null!;
    private readonly ObservableCollection<SniffnetAlertEntry> _alertsObs = new();

    public Action? OnOpenStandaloneRequested { get; set; }
    private readonly Func<UIElement>? _selectivePingViewFactory;
    private ContentControl? _selectivePingHost;

    public SniffnetLiveMonitorControl(
        bool isStandaloneWindow = false,
        bool? darkOverride = null,
        Func<UIElement>? selectivePingViewFactory = null,
        int initialTab = 0)
    {
        _isStandaloneWindow = isStandaloneWindow;
        _isDarkTheme = darkOverride ?? MainWindow.IsDarkMode;
        _selectivePingViewFactory = selectivePingViewFactory;
        _activeTabIndex = initialTab;
        RefreshPalette();
        BuildLayout();

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _uiTimer.Tick += (_, _) => RefreshUiFromSnapshot();

        Loaded += (_, _) =>
        {
            PopulateAdapters();
            LoadIspFieldsFromEngine();
            _engine.StartTargetProber();
            if (_isStandaloneWindow && !_engine.GetSnapshot().IsCapturing)
            {
                _engine.StartCapture();
            }
            RefreshUiFromSnapshot();
            _uiTimer.Start();
        };

        Unloaded += (_, _) =>
        {
            _uiTimer.Stop();
        };
    }

    public void SetTheme(bool isDark)
    {
        _isDarkTheme = isDark;
        RefreshPalette();
        BuildLayout();
        PopulateAdapters();
        LoadIspFieldsFromEngine();
        SwitchTab(_activeTabIndex);
        RefreshUiFromSnapshot();
    }

    private void RefreshPalette()
    {
        if (_isDarkTheme)
        {
            // Sniffnet Deep Slate aesthetic
            _bgCanvas = new SolidColorBrush(Color.FromRgb(14, 18, 28));
            _bgCard = new SolidColorBrush(Color.FromRgb(23, 29, 43));
            _bgElevated = new SolidColorBrush(Color.FromRgb(31, 39, 57));
            _borderMuted = new SolidColorBrush(Color.FromRgb(51, 65, 85));
            _textPrimary = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            _textSubtle = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            _accentBlue = new SolidColorBrush(Color.FromRgb(96, 165, 250));
            _accentCyan = new SolidColorBrush(Color.FromRgb(56, 189, 248));
            _accentCoral = new SolidColorBrush(Color.FromRgb(251, 146, 60));
            _successBg = new SolidColorBrush(Color.FromRgb(20, 83, 45));
            _successFg = new SolidColorBrush(Color.FromRgb(134, 239, 172));
            _warningBg = new SolidColorBrush(Color.FromRgb(120, 53, 15));
            _warningFg = new SolidColorBrush(Color.FromRgb(253, 230, 138));
            _dangerBg = new SolidColorBrush(Color.FromRgb(127, 29, 29));
            _dangerFg = new SolidColorBrush(Color.FromRgb(252, 165, 165));
        }
        else
        {
            var t = SvllThemeEngine.GetTokens(false);
            _bgCanvas = new SolidColorBrush(t.BgCanvas);
            _bgCard = new SolidColorBrush(t.BgSurface);
            _bgElevated = new SolidColorBrush(t.BgElevated);
            _borderMuted = new SolidColorBrush(t.BorderSubtle);
            _textPrimary = new SolidColorBrush(t.TextPrimary);
            _textSubtle = new SolidColorBrush(t.TextMuted);
            _accentBlue = new SolidColorBrush(t.AccentPrimary);
            _accentCyan = new SolidColorBrush(Color.FromRgb(2, 132, 199));
            _accentCoral = new SolidColorBrush(Color.FromRgb(234, 88, 12));
            _successBg = new SolidColorBrush(t.SuccessBg);
            _successFg = new SolidColorBrush(t.SuccessFg);
            _warningBg = new SolidColorBrush(t.WarningBg);
            _warningFg = new SolidColorBrush(t.WarningFg);
            _dangerBg = new SolidColorBrush(t.DangerBg);
            _dangerFg = new SolidColorBrush(t.DangerFg);
        }
        Background = _bgCanvas;
    }

    private void BuildLayout()
    {
        _tabButtons.Clear();
        _tabPanels.Clear();

        var rootGrid = new Grid { Background = _bgCanvas };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header + capture controls
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 5-Tab Sniffnet Bar
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

        // ---------------- 1. HEADER & ADAPTER CAPTURE BAR ----------------
        var headerCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var headerStack = new StackPanel();

        var topDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var titleBlock = new StackPanel();
        var badgeRow = new StackPanel { Orientation = Orientation.Horizontal };
        badgeRow.Children.Add(new Border
        {
            Background = _bgElevated,
            BorderBrush = _accentCyan,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 10, 0),
            Child = new TextBlock
            {
                Text = "HUB 1 • SNIFFNET & 24/7 SELECTIVE PING",
                FontSize = 10.5,
                FontWeight = FontWeights.ExtraBold,
                Foreground = _accentCyan
            }
        });
        badgeRow.Children.Add(new TextBlock
        {
            Text = "Sniffnet Live Traffic, Packet Sniffer & 3-ISP Outage Monitor",
            FontSize = 16.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleBlock.Children.Add(badgeRow);

        _lblHeaderSummary = new TextBlock
        {
            Text = "Real-time adapter packet sniffer, app socket map, 3-ISP failover monitor & 24/7 selective ping.",
            FontSize = 12,
            Foreground = _textSubtle,
            Margin = new Thickness(0, 3, 0, 0)
        };
        titleBlock.Children.Add(_lblHeaderSummary);
        DockPanel.SetDock(titleBlock, Dock.Left);
        topDock.Children.Add(titleBlock);

        var rightHeader = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        if (!_isStandaloneWindow)
        {
            var btnPopout = new Wpf.Ui.Controls.Button
            {
                Content = "🪟 Open Standalone Sniffnet GUI",
                Height = 34,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Launch Sniffnet & 3-ISP Monitor in its own independent desktop window"
            };
            SvllThemeEngine.ApplySemanticButtonTint(btnPopout, ButtonTone.M3Tonal, _isDarkTheme);
            btnPopout.Click += (_, _) => OnOpenStandaloneRequested?.Invoke();
            rightHeader.Children.Add(btnPopout);
        }

        var btnWindowTheme = new Wpf.Ui.Controls.Button
        {
            Content = _isDarkTheme ? "☀️ Light UI" : "🌙 Sniffnet Dark",
            Height = 34,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnWindowTheme, ButtonTone.M3Outlined, _isDarkTheme);
        btnWindowTheme.Click += (_, _) => SetTheme(!_isDarkTheme);
        rightHeader.Children.Add(btnWindowTheme);

        topDock.Children.Add(rightHeader);
        headerStack.Children.Add(topDock);

        // Capture Toolbar Row
        var captureWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        captureWrap.Children.Add(new TextBlock
        {
            Text = "Adapter:",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 4)
        });
        _cmbAdapters = new ComboBox
        {
            Width = 340,
            Height = 34,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 28, 4),
            Margin = new Thickness(0, 0, 8, 4)
        };
        _cmbAdapters.SelectionChanged += (_, _) =>
        {
            if (_cmbAdapters.SelectedItem is SniffnetAdapterInfo info)
            {
                _engine.SelectAdapter(info.Id);
                RefreshUiFromSnapshot();
            }
        };
        captureWrap.Children.Add(_cmbAdapters);

        _btnStartStopCapture = new Wpf.Ui.Controls.Button
        {
            Content = "▶ Start Capture",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 4),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(_btnStartStopCapture, ButtonTone.M3Filled, _isDarkTheme);
        _btnStartStopCapture.Click += (_, _) =>
        {
            if (_engine.GetSnapshot().IsCapturing)
                _engine.StopCapture();
            else
                _engine.StartCapture((_cmbAdapters.SelectedItem as SniffnetAdapterInfo)?.Id);
            RefreshUiFromSnapshot();
        };
        captureWrap.Children.Add(_btnStartStopCapture);

        var btnReset = new Wpf.Ui.Controls.Button
        {
            Content = "↺ Reset Counters",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 4),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnReset, ButtonTone.M3Outlined, _isDarkTheme);
        btnReset.Click += (_, _) =>
        {
            _engine.ResetCaptureSession();
            RefreshUiFromSnapshot();
        };
        captureWrap.Children.Add(btnReset);

        var btnPcap = new Wpf.Ui.Controls.Button
        {
            Content = "💾 Export .PCAP",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 4),
            Cursor = Cursors.Hand,
            ToolTip = "Save captured packets in Wireshark / Sniffnet compatible .pcap binary format"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnPcap, ButtonTone.M3Tonal, _isDarkTheme);
        btnPcap.Click += (_, _) => ExportPcap();
        captureWrap.Children.Add(btnPcap);

        var modePill = new Border
        {
            Background = _bgElevated,
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(2, 0, 0, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblCaptureMode = new TextBlock
        {
            Text = "Ready (Click Start Capture)",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textPrimary
        };
        modePill.Child = _lblCaptureMode;
        captureWrap.Children.Add(modePill);

        headerStack.Children.Add(captureWrap);
        headerCard.Child = headerStack;
        Grid.SetRow(headerCard, 0);
        rootGrid.Children.Add(headerCard);

        // ---------------- 2. SNIFFNET 6-TAB BAR (INCLUDES 24/7 SELECTIVE PING) ----------------
        var tabBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        string[] tabTitles =
        [
            "📊 Overview (Live Traffic)",
            "🌐 3-ISP & Custom Machines",
            "📡 24/7 Selective Ping",
            "🔍 Inspect (Flows & Packets)",
            "🔔 Notifications & Watchlist",
            "⚙️ Settings & Export"
        ];
        for (int i = 0; i < tabTitles.Length; i++)
        {
            int idx = i;
            var tBtn = new Wpf.Ui.Controls.Button
            {
                Content = tabTitles[i],
                Height = 34,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 4),
                Cursor = Cursors.Hand
            };
            tBtn.Click += (_, _) => SwitchTab(idx);
            _tabButtons.Add(tBtn);
            tabBar.Children.Add(tBtn);
        }
        Grid.SetRow(tabBar, 1);
        rootGrid.Children.Add(tabBar);

        // ---------------- 3. TAB CONTENT HOST ----------------
        var bodyHost = new Grid();
        _tabPanels.Add(BuildOverviewTab());
        _tabPanels.Add(BuildMultiIspAndMachinesTab());
        _selectivePingHost = new ContentControl();
        _tabPanels.Add(_selectivePingHost);
        _tabPanels.Add(BuildInspectTab());
        _tabPanels.Add(BuildNotificationsTab());
        _tabPanels.Add(BuildSettingsExportTab());

        foreach (var panel in _tabPanels)
        {
            bodyHost.Children.Add(panel);
        }

        Grid.SetRow(bodyHost, 2);
        rootGrid.Children.Add(bodyHost);

        SwitchTab(_activeTabIndex);
        Content = rootGrid;
    }

    public void SelectTab(int index) => SwitchTab(index);

    private void SwitchTab(int index)
    {
        _activeTabIndex = Math.Clamp(index, 0, _tabPanels.Count - 1);
        if (_activeTabIndex == 2 && _selectivePingHost != null && _selectivePingHost.Content == null)
        {
            _selectivePingHost.Content = _selectivePingViewFactory?.Invoke()
                ?? new TextBlock
                {
                    Text = "24/7 Selective Ping view is available inside Admin Edition.",
                    FontSize = 13,
                    Foreground = _textSubtle,
                    Margin = new Thickness(12)
                };
        }
        for (int i = 0; i < _tabPanels.Count; i++)
        {
            _tabPanels[i].Visibility = i == _activeTabIndex ? Visibility.Visible : Visibility.Collapsed;
        }
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            SvllThemeEngine.ApplySemanticButtonTint(
                _tabButtons[i],
                i == _activeTabIndex ? ButtonTone.M3Filled : ButtonTone.M3Outlined,
                _isDarkTheme);
        }
    }

    private Border CreateCard(Thickness? padding = null, Thickness? margin = null)
    {
        return new Border
        {
            Background = _bgCard,
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = padding ?? new Thickness(14),
            Margin = margin ?? new Thickness(0, 0, 0, 12)
        };
    }

    private UIElement BuildOverviewTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 6, 12) };

        // 3-ISP Quick Summary Strip
        var ispBarCard = CreateCard(new Thickness(12), new Thickness(0, 0, 0, 10));
        var ispBarDock = new DockPanel();
        var btnGoIsp = new Wpf.Ui.Controls.Button
        {
            Content = "Configure 3 ISPs & Custom Machines ➔",
            Height = 30,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnGoIsp, ButtonTone.M3Tonal, _isDarkTheme);
        btnGoIsp.Click += (_, _) => SwitchTab(1);
        DockPanel.SetDock(btnGoIsp, Dock.Right);
        ispBarDock.Children.Add(btnGoIsp);

        var ispStripLeft = new StackPanel();
        ispStripLeft.Children.Add(new TextBlock
        {
            Text = "🌐 LIVE 3-ISP INTERNET STATUS",
            FontSize = 10.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = _accentCyan,
            Margin = new Thickness(0, 0, 0, 6)
        });
        _panelOverviewIspStrip = new WrapPanel();
        ispStripLeft.Children.Add(_panelOverviewIspStrip);
        ispBarDock.Children.Add(ispStripLeft);
        ispBarCard.Child = ispBarDock;
        root.Children.Add(ispBarCard);

        // 4 Live Sniffnet KPI Cards
        var kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < 4; i++)
            kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        kpiGrid.Children.Add(BuildKpiTile("⬇ INCOMING TRAFFIC (RX)", "0 bps", _accentCyan, out _lblRxRate, 0));
        kpiGrid.Children.Add(BuildKpiTile("⬆ OUTGOING TRAFFIC (TX)", "0 bps", _accentCoral, out _lblTxRate, 1));
        kpiGrid.Children.Add(BuildKpiTile("⚡ PACKET RATE", "0 pkt/s", _accentBlue, out _lblPpsRate, 2));
        kpiGrid.Children.Add(BuildKpiTile("📦 SESSION CAPTURED", "0 B (0 pkts)", _textPrimary, out _lblSessionTotals, 3));
        root.Children.Add(kpiGrid);

        // Live Dual-Series Traffic Graph
        var chartCard = CreateCard(new Thickness(16), new Thickness(0, 0, 0, 12));
        var chartStack = new StackPanel();
        var chartHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        chartHdr.Children.Add(new TextBlock
        {
            Text = "📈 Live Traffic Rate Waveform (Incoming vs Outgoing — Last 60s)",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary
        });
        chartHdr.Children.Add(new TextBlock
        {
            Text = "Cyan = Incoming (⬇)   |   Orange = Outgoing (⬆)",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textSubtle,
            HorizontalAlignment = HorizontalAlignment.Right
        });
        chartStack.Children.Add(chartHdr);

        _canvasTraffic = new Canvas
        {
            Height = 160,
            Background = _bgElevated,
            ClipToBounds = true
        };
        _canvasTraffic.SizeChanged += (_, _) => DrawTrafficChart(_engine.GetSnapshot());
        chartStack.Children.Add(new Border
        {
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Child = _canvasTraffic
        });
        chartCard.Child = chartStack;
        root.Children.Add(chartCard);

        // Split Row: Left = Top Services & Protocols | Right = Top Remote Hosts
        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });

        var svcCard = CreateCard(new Thickness(14), new Thickness(0));
        var svcStack = new StackPanel();
        svcStack.Children.Add(new TextBlock
        {
            Text = "🧩 Protocols & Services Breakdown",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 10)
        });
        _panelServices = new StackPanel();
        svcStack.Children.Add(_panelServices);
        svcCard.Child = svcStack;
        Grid.SetColumn(svcCard, 0);
        split.Children.Add(svcCard);

        var hostsCard = CreateCard(new Thickness(14), new Thickness(0));
        var hostsStack = new StackPanel();
        var hostHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        hostHdr.Children.Add(new TextBlock
        {
            Text = "🌍 Active Remote Hosts & Traffic Volume",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary
        });
        var btnFav = new Wpf.Ui.Controls.Button
        {
            Content = "⭐ Toggle Favorite",
            Height = 28,
            FontSize = 11,
            Padding = new Thickness(10, 0, 10, 0),
            Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnFav, ButtonTone.M3Outlined, _isDarkTheme);
        btnFav.Click += (_, _) =>
        {
            if (_gridRemoteHosts.SelectedItem is SniffnetRemoteHostStat h)
            {
                _engine.ToggleFavoriteHost(h.RemoteIp);
                RefreshUiFromSnapshot();
            }
        };
        hostHdr.Children.Add(btnFav);
        hostsStack.Children.Add(hostHdr);

        _gridRemoteHosts = BuildStyledDataGrid(240, _remoteHostsObs);
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "Remote IP", Binding = new Binding("RemoteIp"), Width = 128 });
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "Scope", Binding = new Binding("ScopeTag"), Width = 92 });
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "Service", Binding = new Binding("TopService"), Width = 100 });
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "App", Binding = new Binding("TopProcess"), Width = 100 });
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "In / Out", Binding = new Binding("InOutDisplay"), Width = 155 });
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "Packets", Binding = new Binding("Packets"), Width = 72 });
        _gridRemoteHosts.Columns.Add(new DataGridTextColumn { Header = "Last Seen", Binding = new Binding("LastSeenDisplay"), Width = 84 });
        hostsStack.Children.Add(_gridRemoteHosts);
        hostsCard.Child = hostsStack;
        Grid.SetColumn(hostsCard, 2);
        split.Children.Add(hostsCard);

        root.Children.Add(split);
        scroll.Content = root;
        return scroll;
    }

    private UIElement BuildMultiIspAndMachinesTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 6, 12) };

        // Overall 3-ISP Status Banner
        var bannerCard = CreateCard(new Thickness(14), new Thickness(0, 0, 0, 12));
        var bannerDock = new DockPanel();
        var leftStack = new StackPanel();
        leftStack.Children.Add(new TextBlock
        {
            Text = "📡 3-ISP Internet Health & Multi-WAN Down Tracker",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary
        });
        _lblIspBanner = new TextBlock
        {
            Text = "Tracking ISP 1, ISP 2, ISP 3 + custom office machines simultaneously.",
            FontSize = 12,
            Foreground = _textSubtle,
            Margin = new Thickness(0, 3, 0, 0)
        };
        leftStack.Children.Add(_lblIspBanner);
        DockPanel.SetDock(leftStack, Dock.Left);
        bannerDock.Children.Add(leftStack);

        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        _btnProberToggle = new Wpf.Ui.Controls.Button
        {
            Content = "● Live ISP Monitor Active",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(_btnProberToggle, ButtonTone.M3SuccessTonal, _isDarkTheme);
        _btnProberToggle.Click += (_, _) =>
        {
            if (_engine.IsProbingTargets) _engine.StopTargetProber();
            else _engine.StartTargetProber();
            RefreshUiFromSnapshot();
        };
        rightBtns.Children.Add(_btnProberToggle);

        var btnExportIsp = new Wpf.Ui.Controls.Button
        {
            Content = "📊 Export ISP & Down Report",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnExportIsp, ButtonTone.M3Tonal, _isDarkTheme);
        btnExportIsp.Click += (_, _) => ExportIspReport();
        rightBtns.Children.Add(btnExportIsp);

        bannerDock.Children.Add(rightBtns);
        bannerCard.Child = bannerDock;
        root.Children.Add(bannerCard);

        // 3 ISP Cards Grid
        _ispCardsGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < 3; i++)
        {
            if (i > 0) _ispCardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            _ispCardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int slot = i + 1;
            int col = i * 2;
            var card = BuildIspSlotCard(i, slot);
            _ispCardBorders[i] = card;
            Grid.SetColumn(card, col);
            _ispCardsGrid.Children.Add(card);
        }
        root.Children.Add(_ispCardsGrid);

        // Add Custom Machine Bar
        var addCard = CreateCard(new Thickness(14), new Thickness(0, 0, 0, 12));
        var addStack = new StackPanel();
        addStack.Children.Add(new TextBlock
        {
            Text = "➕ Add Custom Machine / Router / Server to Track Network Downs",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 8)
        });

        var addGrid = new Grid();
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var txtMName = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Machine Name (e.g. Branch Router)", Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
        var txtMHost = new Wpf.Ui.Controls.TextBox { PlaceholderText = "IP / Host (e.g. 192.168.10.222)", Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
        var txtMPort = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Port (0=Ping)", Text = "0", Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0), ToolTip = "0 = ICMP Ping; >0 = TCP port check (e.g. 443, 8086, 3389)" };
        var cmbMType = new ComboBox { Height = 36, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(10, 4, 24, 4), Margin = new Thickness(0, 0, 8, 0), SelectedIndex = 0 };
        foreach (var c in new[] { "Server / ERP", "Gateway / Router", "NVR / CCTV", "Switch / AP", "Workstation / PC", "ISP WAN", "Custom Machine" })
            cmbMType.Items.Add(c);

        var btnAddMachine = new Wpf.Ui.Controls.Button
        {
            Content = "+ Add Machine",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnAddMachine, ButtonTone.M3Filled, _isDarkTheme);
        btnAddMachine.Click += (_, _) =>
        {
            string host = txtMHost.Text.Trim();
            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show("Please enter an IP address or hostname.", "Missing Host", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            int port = int.TryParse(txtMPort.Text.Trim(), out int p) ? Math.Clamp(p, 0, 65535) : 0;
            _engine.AddCustomMachine(txtMName.Text.Trim(), host, port, cmbMType.SelectedItem?.ToString() ?? "Custom Machine");
            txtMName.Text = "";
            txtMHost.Text = "";
            txtMPort.Text = "0";
            RefreshUiFromSnapshot();
        };

        var btnDelMachine = new Wpf.Ui.Controls.Button
        {
            Content = "🗑 Remove Selected",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnDelMachine, ButtonTone.M3DangerTonal, _isDarkTheme);
        btnDelMachine.Click += (_, _) =>
        {
            if (_gridTargets.SelectedItem is SniffnetWatchTarget t)
            {
                if (t.IsIspSlot)
                {
                    MessageBox.Show("ISP 1–3 slots are permanent; edit their IP/Name directly in the cards above.", "ISP Slot", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                _engine.RemoveCustomMachine(t.Id);
                RefreshUiFromSnapshot();
            }
        };

        Grid.SetColumn(txtMName, 0);
        Grid.SetColumn(txtMHost, 1);
        Grid.SetColumn(txtMPort, 2);
        Grid.SetColumn(cmbMType, 3);
        Grid.SetColumn(btnAddMachine, 4);
        Grid.SetColumn(btnDelMachine, 5);
        addGrid.Children.Add(txtMName);
        addGrid.Children.Add(txtMHost);
        addGrid.Children.Add(txtMPort);
        addGrid.Children.Add(cmbMType);
        addGrid.Children.Add(btnAddMachine);
        addGrid.Children.Add(btnDelMachine);
        addStack.Children.Add(addGrid);
        addCard.Child = addStack;
        root.Children.Add(addCard);

        // Live ISPs + Custom Machines DataGrid
        var targetsCard = CreateCard(new Thickness(14), new Thickness(0, 0, 0, 12));
        var targetsStack = new StackPanel();
        targetsStack.Children.Add(new TextBlock
        {
            Text = "📋 All 3 ISPs & Custom Machines (Live Status, Offline Timestamps & Downtime)",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _gridTargets = BuildStyledDataGrid(210, _allWatchTargetsObs);
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Group / Type", Binding = new Binding("Category"), Width = 115 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Machine / ISP Name", Binding = new Binding("Name"), Width = 195 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Target Host", Binding = new Binding("Host"), Width = 130 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Mode", Binding = new Binding("ModeDisplay"), Width = 88 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Current State", Binding = new Binding("StatusBadge"), Width = 135 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Went Down At", Binding = new Binding("WhenDownDisplay"), Width = 160 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Time Down", Binding = new Binding("DowntimeDisplay"), Width = 165 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Outages", Binding = new Binding("OutageCount"), Width = 68 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Uptime %", Binding = new Binding("UptimeSlaDisplay"), Width = 80 });
        _gridTargets.Columns.Add(new DataGridTextColumn { Header = "Latency & Loss", Binding = new Binding("LatencySummary"), Width = 190 });
        targetsStack.Children.Add(_gridTargets);
        targetsCard.Child = targetsStack;
        root.Children.Add(targetsCard);

        // Network Downs & Recovery Event Log
        var downCard = CreateCard(new Thickness(14), new Thickness(0));
        var downStack = new StackPanel();
        var downHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        downHdr.Children.Add(new TextBlock
        {
            Text = "🚨 ISP & Machine Down Event Timeline",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _dangerFg
        });
        var btnClearEv = new Wpf.Ui.Controls.Button
        {
            Content = "Clear History",
            Height = 28,
            FontSize = 11,
            Padding = new Thickness(10, 0, 10, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnClearEv, ButtonTone.M3Outlined, _isDarkTheme);
        btnClearEv.Click += (_, _) =>
        {
            _engine.ClearDownEvents();
            RefreshUiFromSnapshot();
        };
        downHdr.Children.Add(btnClearEv);
        downStack.Children.Add(downHdr);

        _gridDownEvents = BuildStyledDataGrid(175, _downEventsObs);
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Went Down At", Binding = new Binding("Timestamp"), Width = 140 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Back Online At", Binding = new Binding("BackOnlineAt"), Width = 140 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Duration", Binding = new Binding("DurationDisplay"), Width = 88 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "ISP / Machine", Binding = new Binding("TargetName"), Width = 185 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Host", Binding = new Binding("Host"), Width = 125 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Group", Binding = new Binding("Category"), Width = 92 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Status", Binding = new Binding("StatusDisplay"), Width = 112 });
        _gridDownEvents.Columns.Add(new DataGridTextColumn { Header = "Cause", Binding = new Binding("Reason"), Width = 160 });
        downStack.Children.Add(_gridDownEvents);
        downCard.Child = downStack;
        root.Children.Add(downCard);

        scroll.Content = root;
        return scroll;
    }

    private Border BuildIspSlotCard(int index, int slotNumber)
    {
        var card = CreateCard(new Thickness(14), new Thickness(0));
        var st = new StackPanel();

        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        hdr.Children.Add(new TextBlock
        {
            Text = $"ISP {slotNumber}",
            FontSize = 13.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = _accentCyan
        });
        var badge = new TextBlock
        {
            Text = "⚪ STANDBY",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _lblIspStatusBadges[index] = badge;
        hdr.Children.Add(badge);
        st.Children.Add(hdr);

        var metrics = new TextBlock
        {
            Text = "Latency: -- | Uptime: -- | Loss: --",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 3),
            TextWrapping = TextWrapping.Wrap
        };
        _lblIspMetrics[index] = metrics;
        st.Children.Add(metrics);

        var downInfo = new TextBlock
        {
            Text = "Last Down: Never | Downtime: 00s",
            FontSize = 11,
            Foreground = _textSubtle,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };
        _lblIspDownInfo[index] = downInfo;
        st.Children.Add(downInfo);

        var chart = new Canvas { Height = 52, Background = _bgElevated, ClipToBounds = true };
        _canvasIspCharts[index] = chart;
        st.Children.Add(new Border
        {
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(0, 0, 0, 8),
            ClipToBounds = true,
            Child = chart
        });

        // Editable ISP fields
        _txtIspNames[index] = new Wpf.Ui.Controls.TextBox { PlaceholderText = $"ISP {slotNumber} Name", Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 0, 4) };
        st.Children.Add(_txtIspNames[index]);

        var hostRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        hostRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        hostRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
        hostRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _txtIspHosts[index] = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Probe IP / Host", Height = 36, FontSize = 12, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 4, 0) };
        _txtIspPorts[index] = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Port", Text = "0", Height = 36, FontSize = 12, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 4, 0), ToolTip = "0 = ICMP Ping; or TCP port e.g. 443" };
        _txtIspBindIps[index] = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Bind NIC IP (opt)", Height = 36, FontSize = 12, Padding = new Thickness(8, 4, 8, 4), ToolTip = "Optional local NIC IP to bind TCP probes" };

        Grid.SetColumn(_txtIspHosts[index], 0);
        Grid.SetColumn(_txtIspPorts[index], 1);
        Grid.SetColumn(_txtIspBindIps[index], 2);
        hostRow.Children.Add(_txtIspHosts[index]);
        hostRow.Children.Add(_txtIspPorts[index]);
        hostRow.Children.Add(_txtIspBindIps[index]);
        st.Children.Add(hostRow);

        var btnSaveIsp = new Wpf.Ui.Controls.Button
        {
            Content = $"Save ISP {slotNumber}",
            Height = 30,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnSaveIsp, ButtonTone.M3Tonal, _isDarkTheme);
        int capturedIdx = index;
        int capturedSlot = slotNumber;
        btnSaveIsp.Click += (_, _) =>
        {
            string host = _txtIspHosts[capturedIdx].Text.Trim();
            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show($"Please enter a target IP or hostname for ISP {capturedSlot}.", "Invalid ISP Target", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            int port = int.TryParse(_txtIspPorts[capturedIdx].Text.Trim(), out int p) ? Math.Clamp(p, 0, 65535) : 0;
            _engine.UpdateIspSlot(capturedSlot, _txtIspNames[capturedIdx].Text.Trim(), host, port, _txtIspBindIps[capturedIdx].Text.Trim(), enabled: true);
            RefreshUiFromSnapshot();
        };
        st.Children.Add(btnSaveIsp);

        card.Child = st;
        return card;
    }

    private UIElement BuildInspectTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 6, 12) };

        var filterCard = CreateCard(new Thickness(12), new Thickness(0, 0, 0, 12));
        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };

        _txtInspectSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Filter IP, port, service, or app process...",
            Width = 260,
            Height = 34,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 4)
        };
        _txtInspectSearch.TextChanged += (_, _) => ApplyInspectFilters(_engine.GetSnapshot());
        wrap.Children.Add(_txtInspectSearch);

        _cmbInspectProto = new ComboBox { Height = 34, Width = 125, FontSize = 12, Margin = new Thickness(0, 0, 8, 4), SelectedIndex = 0 };
        foreach (var p in new[] { "All Protocols", "TCP", "UDP", "ICMP", "HTTPS", "DNS", "SMB", "RDP" })
            _cmbInspectProto.Items.Add(p);
        _cmbInspectProto.SelectionChanged += (_, _) => ApplyInspectFilters(_engine.GetSnapshot());
        wrap.Children.Add(_cmbInspectProto);

        _cmbInspectDir = new ComboBox { Height = 34, Width = 115, FontSize = 12, Margin = new Thickness(0, 0, 8, 4), SelectedIndex = 0 };
        foreach (var d in new[] { "All Dir", "IN", "OUT" })
            _cmbInspectDir.Items.Add(d);
        _cmbInspectDir.SelectionChanged += (_, _) => ApplyInspectFilters(_engine.GetSnapshot());
        wrap.Children.Add(_cmbInspectDir);

        _chkInspectFlagged = new CheckBox
        {
            Content = "Watchlist Flagged Only",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textPrimary,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 10, 4)
        };
        _chkInspectFlagged.Checked += (_, _) => ApplyInspectFilters(_engine.GetSnapshot());
        _chkInspectFlagged.Unchecked += (_, _) => ApplyInspectFilters(_engine.GetSnapshot());
        wrap.Children.Add(_chkInspectFlagged);

        filterCard.Child = wrap;
        root.Children.Add(filterCard);

        // App-mapped TCP flows
        var flowsCard = CreateCard(new Thickness(14), new Thickness(0, 0, 0, 12));
        var flowsStack = new StackPanel();
        flowsStack.Children.Add(new TextBlock
        {
            Text = "💻 Active Application Connections (Process & Port Mapping)",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _gridFlows = BuildStyledDataGrid(210, _flowsObs);
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "Application (PID)", Binding = new Binding("ProcessDisplay"), Width = 175 });
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "Protocol", Binding = new Binding("Protocol"), Width = 72 });
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "State", Binding = new Binding("State"), Width = 110 });
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "Service", Binding = new Binding("Service"), Width = 120 });
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "Local Endpoint", Binding = new Binding("LocalEndpoint"), Width = 165 });
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "Remote Endpoint", Binding = new Binding("RemoteEndpoint"), Width = 175 });
        _gridFlows.Columns.Add(new DataGridTextColumn { Header = "Flagged", Binding = new Binding("IsSuspect"), Width = 72 });
        flowsStack.Children.Add(_gridFlows);
        flowsCard.Child = flowsStack;
        root.Children.Add(flowsCard);

        // Live Packets Table
        var pktCard = CreateCard(new Thickness(14), new Thickness(0));
        var pktStack = new StackPanel();
        pktStack.Children.Add(new TextBlock
        {
            Text = "📡 Live Captured Packets Feed (Newest First)",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _gridPackets = BuildStyledDataGrid(230, _packetsObs);
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "#", Binding = new Binding("Sequence"), Width = 68 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Time", Binding = new Binding("TimeDisplay"), Width = 100 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Dir", Binding = new Binding("Direction"), Width = 54 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Proto", Binding = new Binding("Protocol"), Width = 68 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Service", Binding = new Binding("Service"), Width = 115 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Source", Binding = new Binding("SourceEndpoint"), Width = 170 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Destination", Binding = new Binding("DestinationEndpoint"), Width = 170 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "Bytes", Binding = new Binding("LengthBytes"), Width = 72 });
        _gridPackets.Columns.Add(new DataGridTextColumn { Header = "App", Binding = new Binding("ProcessName"), Width = 115 });
        pktStack.Children.Add(_gridPackets);
        pktCard.Child = pktStack;
        root.Children.Add(pktCard);

        scroll.Content = root;
        return scroll;
    }

    private UIElement BuildNotificationsTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 6, 12) };

        var cfgCard = CreateCard(new Thickness(14), new Thickness(0, 0, 0, 12));
        var st = new StackPanel();
        st.Children.Add(new TextBlock
        {
            Text = "🔔 Sniffnet Alert Rules & Custom IP Watchlist",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var row = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = "High Traffic Alert (Mbps):", FontSize = 12, Foreground = _textPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 6) });
        var txtBwLimit = new Wpf.Ui.Controls.TextBox { Text = _engine.HighBandwidthAlertMbps.ToString("0.#"), Width = 78, Height = 34, Margin = new Thickness(0, 0, 14, 6) };
        row.Children.Add(txtBwLimit);

        row.Children.Add(new TextBlock { Text = "Watchlist / Suspicious IPs (comma-separated):", FontSize = 12, Foreground = _textPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 6) });
        var txtWatch = new Wpf.Ui.Controls.TextBox { Text = string.Join(", ", _engine.GetWatchlistIps()), Width = 280, Height = 34, PlaceholderText = "e.g. 45.33.32.156, 10.99.99.5", Margin = new Thickness(0, 0, 12, 6) };
        row.Children.Add(txtWatch);

        var chkSound = new CheckBox { Content = "Acoustic Down Alert Beep", IsChecked = _engine.SoundAlertsEnabled, FontSize = 12, Foreground = _textPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 6) };
        row.Children.Add(chkSound);

        var btnSave = new Wpf.Ui.Controls.Button { Content = "Save Rules", Height = 34, FontSize = 12, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 8, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnSave, ButtonTone.M3Filled, _isDarkTheme);
        btnSave.Click += (_, _) =>
        {
            if (double.TryParse(txtBwLimit.Text.Trim(), out double mbps))
                _engine.HighBandwidthAlertMbps = Math.Max(0, mbps);
            _engine.SoundAlertsEnabled = chkSound.IsChecked == true;
            _engine.SetWatchlistIps(txtWatch.Text.Split(',', StringSplitOptions.RemoveEmptyEntries));
            MessageBox.Show("Sniffnet alert thresholds & IP watchlist saved.", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            RefreshUiFromSnapshot();
        };
        row.Children.Add(btnSave);

        var btnClearAlerts = new Wpf.Ui.Controls.Button { Content = "Clear Feed", Height = 34, FontSize = 12, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnClearAlerts, ButtonTone.M3Outlined, _isDarkTheme);
        btnClearAlerts.Click += (_, _) => { _engine.ClearAlerts(); RefreshUiFromSnapshot(); };
        row.Children.Add(btnClearAlerts);

        st.Children.Add(row);
        cfgCard.Child = st;
        root.Children.Add(cfgCard);

        var alertsCard = CreateCard(new Thickness(14), new Thickness(0));
        var alertsStack = new StackPanel();
        alertsStack.Children.Add(new TextBlock
        {
            Text = "📜 Live Alerts & Notification History",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _gridAlerts = BuildStyledDataGrid(340, _alertsObs);
        _gridAlerts.Columns.Add(new DataGridTextColumn { Header = "Time", Binding = new Binding("Timestamp"), Width = 148 });
        _gridAlerts.Columns.Add(new DataGridTextColumn { Header = "Severity", Binding = new Binding("Severity"), Width = 92 });
        _gridAlerts.Columns.Add(new DataGridTextColumn { Header = "Event Title", Binding = new Binding("Title"), Width = 280 });
        _gridAlerts.Columns.Add(new DataGridTextColumn { Header = "Details", Binding = new Binding("Detail"), Width = 420 });
        alertsStack.Children.Add(_gridAlerts);
        alertsCard.Child = alertsStack;
        root.Children.Add(alertsCard);

        scroll.Content = root;
        return scroll;
    }

    private UIElement BuildSettingsExportTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 6, 12) };

        var card = CreateCard(new Thickness(16), new Thickness(0, 0, 0, 12));
        var st = new StackPanel();
        st.Children.Add(new TextBlock
        {
            Text = "⚙️ Capture Engine, Probe Timing & Reports Export",
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var timingRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        timingRow.Children.Add(new TextBlock { Text = "3-ISP & Custom Machine Probe Interval (sec):", FontSize = 12, Foreground = _textPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) });
        var cmbInt = new ComboBox { Height = 34, Width = 84, Margin = new Thickness(0, 0, 14, 6) };
        int[] secs = [1, 2, 3, 5, 10];
        foreach (int s in secs) cmbInt.Items.Add($"{s}s");
        cmbInt.SelectedIndex = Math.Max(0, Array.IndexOf(secs, _engine.ProbeIntervalSeconds));
        cmbInt.SelectionChanged += (_, _) =>
        {
            if (cmbInt.SelectedIndex >= 0)
                _engine.ProbeIntervalSeconds = secs[cmbInt.SelectedIndex];
        };
        timingRow.Children.Add(cmbInt);

        timingRow.Children.Add(new TextBlock { Text = "Probe Timeout (ms):", FontSize = 12, Foreground = _textPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) });
        var txtTimeout = new Wpf.Ui.Controls.TextBox { Text = _engine.ProbeTimeoutMs.ToString(), Width = 82, Height = 34, Margin = new Thickness(0, 0, 8, 6) };
        timingRow.Children.Add(txtTimeout);
        var btnApplyT = new Wpf.Ui.Controls.Button { Content = "Apply Timeout", Height = 34, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnApplyT, ButtonTone.M3Tonal, _isDarkTheme);
        btnApplyT.Click += (_, _) =>
        {
            if (int.TryParse(txtTimeout.Text.Trim(), out int ms))
                _engine.ProbeTimeoutMs = Math.Clamp(ms, 300, 5000);
        };
        timingRow.Children.Add(btnApplyT);
        st.Children.Add(timingRow);

        var expRow = new WrapPanel();
        var btnPcap = new Wpf.Ui.Controls.Button { Content = "💾 Save Capture as .PCAP", Height = 36, FontSize = 12, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 8, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnPcap, ButtonTone.M3Filled, _isDarkTheme);
        btnPcap.Click += (_, _) => ExportPcap();
        expRow.Children.Add(btnPcap);

        var btnPktCsv = new Wpf.Ui.Controls.Button { Content = "📄 Export Packets CSV", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 8, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnPktCsv, ButtonTone.M3Tonal, _isDarkTheme);
        btnPktCsv.Click += (_, _) => ExportPacketsCsv();
        expRow.Children.Add(btnPktCsv);

        var btnIspCsv = new Wpf.Ui.Controls.Button { Content = "📡 Export 3-ISP & Down Log CSV", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 8, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnIspCsv, ButtonTone.M3Tonal, _isDarkTheme);
        btnIspCsv.Click += (_, _) => ExportIspReport();
        expRow.Children.Add(btnIspCsv);

        st.Children.Add(expRow);
        card.Child = st;
        root.Children.Add(card);

        scroll.Content = root;
        return scroll;
    }

    private Border BuildKpiTile(string title, string initialVal, Brush valBrush, out TextBlock valueLabel, int colIdx)
    {
        var border = new Border
        {
            Background = _bgCard,
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(colIdx == 0 ? 0 : 4, 0, colIdx == 3 ? 0 : 4, 0)
        };
        var st = new StackPanel();
        st.Children.Add(new TextBlock { Text = title, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = _textSubtle });
        valueLabel = new TextBlock { Text = initialVal, FontSize = 19, FontWeight = FontWeights.ExtraBold, Foreground = valBrush, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        st.Children.Add(valueLabel);
        border.Child = st;
        Grid.SetColumn(border, colIdx);
        return border;
    }

    private DataGrid BuildStyledDataGrid(double height, object itemsSource)
    {
        var dg = new DataGrid
        {
            ItemsSource = itemsSource as System.Collections.IEnumerable,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            SelectionMode = DataGridSelectionMode.Single,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            EnableRowVirtualization = true,
            EnableColumnVirtualization = true,
            Height = height,
            FontSize = 12,
            RowHeight = 32,
            Background = _bgCard,
            Foreground = _textPrimary,
            BorderBrush = _borderMuted,
            BorderThickness = new Thickness(1)
        };
        VirtualizingPanel.SetIsVirtualizing(dg, true);
        VirtualizingPanel.SetVirtualizationMode(dg, VirtualizationMode.Recycling);
        return dg;
    }

    private void PopulateAdapters()
    {
        if (_cmbAdapters == null) return;
        var adapters = _engine.GetAvailableAdapters();
        _cmbAdapters.ItemsSource = adapters;
        _cmbAdapters.DisplayMemberPath = "DisplayLabel";
        if (adapters.Count > 0 && _cmbAdapters.SelectedIndex < 0)
        {
            _cmbAdapters.SelectedIndex = 0;
        }
    }

    private void LoadIspFieldsFromEngine()
    {
        var snap = _engine.GetSnapshot();
        for (int i = 0; i < 3 && i < snap.IspTargets.Count; i++)
        {
            var isp = snap.IspTargets[i];
            if (_txtIspNames[i] != null) _txtIspNames[i].Text = isp.Name;
            if (_txtIspHosts[i] != null) _txtIspHosts[i].Text = isp.Host;
            if (_txtIspPorts[i] != null) _txtIspPorts[i].Text = isp.TcpPort.ToString();
            if (_txtIspBindIps[i] != null) _txtIspBindIps[i].Text = isp.SourceAdapterIp;
        }
    }

    private void RefreshUiFromSnapshot()
    {
        var snap = _engine.GetSnapshot();

        if (_btnStartStopCapture != null)
        {
            _btnStartStopCapture.Content = snap.IsCapturing ? "⏸ Pause Capture" : "▶ Start Capture";
            SvllThemeEngine.ApplySemanticButtonTint(_btnStartStopCapture, snap.IsCapturing ? ButtonTone.M3DangerFilled : ButtonTone.M3Filled, _isDarkTheme);
        }
        if (_lblCaptureMode != null)
            _lblCaptureMode.Text = snap.CaptureModeLabel;

        // Overview tab KPIs + Charts
        if (_lblRxRate != null) _lblRxRate.Text = SniffnetMonitorEngine.FormatBitsPerSec(snap.CurrentRxBitsPerSec);
        if (_lblTxRate != null) _lblTxRate.Text = SniffnetMonitorEngine.FormatBitsPerSec(snap.CurrentTxBitsPerSec);
        if (_lblPpsRate != null) _lblPpsRate.Text = $"{snap.CurrentPacketsPerSec:N0} pkt/s";
        if (_lblSessionTotals != null) _lblSessionTotals.Text = $"{SniffnetMonitorEngine.FormatBytes(snap.TotalCapturedBytes)} ({snap.TotalCapturedPackets:N0} pkts)";

        RefreshOverviewIspStrip(snap);
        if (_activeTabIndex == 0)
        {
            DrawTrafficChart(snap);
            RenderServicesBreakdown(snap);
            SyncCollection(_remoteHostsObs, snap.RemoteHosts);
        }
        else if (_activeTabIndex == 1)
        {
            RefreshIspCards(snap);
            var combined = snap.IspTargets.Concat(snap.CustomMachines).ToList();
            SyncCollectionPreserveSelection(_gridTargets, _allWatchTargetsObs, combined);
            SyncCollection(_downEventsObs, snap.DownEvents);
        }
        else if (_activeTabIndex == 3)
        {
            ApplyInspectFilters(snap);
        }
        else if (_activeTabIndex == 4)
        {
            SyncCollection(_alertsObs, snap.Alerts);
        }
    }

    private void RefreshOverviewIspStrip(SniffnetSnapshot snap)
    {
        if (_panelOverviewIspStrip == null) return;
        _panelOverviewIspStrip.Children.Clear();
        foreach (var isp in snap.IspTargets)
        {
            bool isDown = isp.Status == "DOWN";
            bool isWarn = isp.Status == "SLOW" || isp.Status == "LOSS";
            var pill = new Border
            {
                Background = isDown ? _dangerBg : (isWarn ? _warningBg : _bgElevated),
                BorderBrush = isDown ? _dangerFg : (isWarn ? _warningFg : _borderMuted),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(0, 0, 8, 2),
                Cursor = Cursors.Hand
            };
            pill.MouseLeftButtonUp += (_, _) => SwitchTab(1);
            pill.Child = new TextBlock
            {
                Text = $"ISP {isp.IspSlotNumber} ({isp.Host}): {isp.StatusBadge} • Down {isp.DowntimeDisplay}",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = isDown ? _dangerFg : (isWarn ? _warningFg : _textPrimary)
            };
            _panelOverviewIspStrip.Children.Add(pill);
        }
    }

    private void RefreshIspCards(SniffnetSnapshot snap)
    {
        int onlineIsps = snap.IspTargets.Count(i => i.ConsecutiveDrops == 0 && i.TotalSent > 0);
        int downIsps = snap.IspTargets.Count(i => i.ConsecutiveDrops >= 2);
        int downCustom = snap.CustomMachines.Count(m => m.ConsecutiveDrops >= 2);
        if (_lblIspBanner != null)
        {
            _lblIspBanner.Text = downIsps > 0 || downCustom > 0
                ? $"🔴 ALERT: {downIsps} ISP(s) down & {downCustom} custom machine(s) down right now!"
                : $"🟢 {onlineIsps}/{snap.IspTargets.Count} ISPs Online  •  {snap.CustomMachines.Count} Custom Machines Monitored";
            _lblIspBanner.Foreground = (downIsps > 0 || downCustom > 0) ? _dangerFg : _successFg;
        }
        if (_btnProberToggle != null)
        {
            _btnProberToggle.Content = _engine.IsProbingTargets ? "● Live ISP Monitor Active" : "▶ Resume ISP Monitor";
            SvllThemeEngine.ApplySemanticButtonTint(_btnProberToggle, _engine.IsProbingTargets ? ButtonTone.M3SuccessTonal : ButtonTone.M3Filled, _isDarkTheme);
        }

        for (int i = 0; i < 3 && i < snap.IspTargets.Count; i++)
        {
            var isp = snap.IspTargets[i];
            bool isDown = isp.Status == "DOWN";
            bool isWarn = isp.Status == "SLOW" || isp.Status == "LOSS";
            if (_ispCardBorders[i] != null)
                _ispCardBorders[i].BorderBrush = isDown ? _dangerFg : (isWarn ? _warningFg : _borderMuted);

            if (_lblIspStatusBadges[i] != null)
            {
                _lblIspStatusBadges[i].Text = isp.StatusBadge;
                _lblIspStatusBadges[i].Foreground = isDown ? _dangerFg : (isWarn ? _warningFg : _successFg);
            }
            if (_lblIspMetrics[i] != null)
                _lblIspMetrics[i].Text = $"SLA: {isp.UptimeSlaDisplay}  •  {isp.LatencySummary}";
            if (_lblIspDownInfo[i] != null)
                _lblIspDownInfo[i].Text = $"Went Down: {isp.WhenDownDisplay}  |  Time Down: {isp.DowntimeDisplay} ({isp.OutageCount}x)";

            DrawIspMiniChart(_canvasIspCharts[i], isp);
        }
    }

    private void DrawIspMiniChart(Canvas? canvas, SniffnetWatchTarget isp)
    {
        if (canvas == null) return;
        canvas.Children.Clear();
        if (isp.LatencyHistory.Count == 0) return;

        double w = canvas.ActualWidth > 40 ? canvas.ActualWidth : 280;
        double h = canvas.Height > 20 ? canvas.Height : 52;
        long maxMs = Math.Max(40, isp.LatencyHistory.Where(v => v >= 0).DefaultIfEmpty(40).Max());
        double slotW = Math.Max(4, w / 45.0);

        for (int i = 0; i < isp.LatencyHistory.Count; i++)
        {
            long val = isp.LatencyHistory[i];
            bool drop = val < 0;
            bool slow = val > isp.HighLatencyMs;
            double barH = drop ? h - 6 : Math.Max(5, ((double)val / maxMs) * (h - 10));
            Color col = drop ? Color.FromRgb(239, 68, 68) : (slow ? Color.FromRgb(245, 158, 11) : Color.FromRgb(34, 197, 94));
            string ts = i < isp.SampleTimestamps.Count ? isp.SampleTimestamps[i].ToString("HH:mm:ss") : "";
            var rect = new Rectangle
            {
                Width = Math.Max(3, slotW - 2),
                Height = barH,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = new SolidColorBrush(col),
                ToolTip = drop ? $"{ts} — ISP DOWN / TIMEOUT" : $"{ts} — {val} ms"
            };
            Canvas.SetLeft(rect, i * slotW + 2);
            Canvas.SetTop(rect, h - barH - 2);
            canvas.Children.Add(rect);
        }
    }

    private void DrawTrafficChart(SniffnetSnapshot snap)
    {
        if (_canvasTraffic == null) return;
        _canvasTraffic.Children.Clear();

        double w = _canvasTraffic.ActualWidth > 60 ? _canvasTraffic.ActualWidth : 680;
        double h = _canvasTraffic.Height > 40 ? _canvasTraffic.Height : 160;
        var pts = snap.TrafficHistory;
        if (pts.Count < 2)
        {
            var hint = new TextBlock
            {
                Text = snap.IsCapturing ? "Collecting 1-second traffic waveform samples..." : "Click '▶ Start Capture' to stream live Incoming/Outgoing throughput chart.",
                FontSize = 12,
                Foreground = _textSubtle
            };
            Canvas.SetLeft(hint, 14);
            Canvas.SetTop(hint, h / 2 - 10);
            _canvasTraffic.Children.Add(hint);
            return;
        }

        double maxBps = Math.Max(10_000, pts.Max(p => Math.Max(p.RxBitsPerSec, p.TxBitsPerSec)));
        for (int g = 1; g <= 3; g++)
        {
            double gy = (h / 4.0) * g;
            _canvasTraffic.Children.Add(new Line
            {
                X1 = 0,
                X2 = w,
                Y1 = gy,
                Y2 = gy,
                Stroke = _borderMuted,
                StrokeThickness = 1,
                Opacity = 0.45
            });
        }

        var peakLbl = new TextBlock { Text = $"Peak: {SniffnetMonitorEngine.FormatBitsPerSec(maxBps)}", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = _textSubtle };
        Canvas.SetLeft(peakLbl, 8);
        Canvas.SetTop(peakLbl, 4);
        _canvasTraffic.Children.Add(peakLbl);

        var rxLine = new Polyline { Stroke = _accentCyan, StrokeThickness = 2.2 };
        var txLine = new Polyline { Stroke = _accentCoral, StrokeThickness = 2.0 };
        var rxFill = new Polygon { Fill = new LinearGradientBrush(Color.FromArgb(80, 56, 189, 248), Color.FromArgb(8, 56, 189, 248), 90) };

        double padBottom = 8;
        double usableH = h - 22;
        double stepX = w / Math.Max(1, pts.Count - 1);

        rxFill.Points.Add(new Point(0, h - padBottom));
        for (int i = 0; i < pts.Count; i++)
        {
            double x = i * stepX;
            double rxY = h - padBottom - (pts[i].RxBitsPerSec / maxBps) * usableH;
            double txY = h - padBottom - (pts[i].TxBitsPerSec / maxBps) * usableH;
            rxLine.Points.Add(new Point(x, rxY));
            txLine.Points.Add(new Point(x, txY));
            rxFill.Points.Add(new Point(x, rxY));
        }
        rxFill.Points.Add(new Point((pts.Count - 1) * stepX, h - padBottom));

        _canvasTraffic.Children.Add(rxFill);
        _canvasTraffic.Children.Add(rxLine);
        _canvasTraffic.Children.Add(txLine);
    }

    private void RenderServicesBreakdown(SniffnetSnapshot snap)
    {
        if (_panelServices == null) return;
        _panelServices.Children.Clear();
        if (snap.ServiceBreakdown.Count == 0)
        {
            _panelServices.Children.Add(new TextBlock
            {
                Text = "Start capture to see HTTP/HTTPS/DNS/SMB/RDP service breakdown.",
                FontSize = 11.5,
                Foreground = _textSubtle
            });
            return;
        }

        Color[] palette =
        [
            Color.FromRgb(56, 189, 248),
            Color.FromRgb(251, 146, 60),
            Color.FromRgb(34, 197, 94),
            Color.FromRgb(168, 85, 247),
            Color.FromRgb(245, 158, 11),
            Color.FromRgb(59, 130, 246)
        ];

        int idx = 0;
        foreach (var svc in snap.ServiceBreakdown)
        {
            var color = palette[idx % palette.Length];
            idx++;
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var top = new DockPanel();
            top.Children.Add(new TextBlock { Text = $"{svc.Service} ({svc.Protocol})", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = _textPrimary });
            top.Children.Add(new TextBlock { Text = $"{svc.BytesDisplay} • {svc.SharePercent:0.#}% ({svc.Packets:N0})", FontSize = 11, Foreground = _textSubtle, HorizontalAlignment = HorizontalAlignment.Right });
            row.Children.Add(top);

            var track = new Grid { Height = 7, Margin = new Thickness(0, 3, 0, 0) };
            track.Children.Add(new Border { Background = _bgElevated, CornerRadius = new CornerRadius(3.5) });
            var fillGrid = new Grid();
            double ratio = Math.Clamp(svc.SharePercent / 100.0, 0.03, 1.0);
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1.0 - ratio), GridUnitType.Star) });
            var bar = new Border { Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(3.5) };
            Grid.SetColumn(bar, 0);
            fillGrid.Children.Add(bar);
            track.Children.Add(fillGrid);
            row.Children.Add(track);
            _panelServices.Children.Add(row);
        }
    }

    private void ApplyInspectFilters(SniffnetSnapshot snap)
    {
        if (_txtInspectSearch == null) return;
        string q = _txtInspectSearch.Text.Trim();
        string proto = _cmbInspectProto?.SelectedItem?.ToString() ?? "All Protocols";
        string dir = _cmbInspectDir?.SelectedItem?.ToString() ?? "All Dir";
        bool flaggedOnly = _chkInspectFlagged?.IsChecked == true;

        var filteredFlows = snap.ActiveSocketFlows.Where(f =>
        {
            if (flaggedOnly && !f.IsSuspect) return false;
            if (proto != "All Protocols" &&
                !f.Protocol.Contains(proto, StringComparison.OrdinalIgnoreCase) &&
                !f.Service.Contains(proto, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrEmpty(q) &&
                !f.ProcessDisplay.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !f.LocalEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !f.RemoteEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !f.Service.Contains(q, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }).ToList();
        SyncCollection(_flowsObs, filteredFlows);

        var filteredPkts = snap.RecentPackets.Where(p =>
        {
            if (flaggedOnly && !p.IsFlagged) return false;
            if (dir != "All Dir" && !string.Equals(p.Direction, dir, StringComparison.OrdinalIgnoreCase))
                return false;
            if (proto != "All Protocols" &&
                !p.Protocol.Contains(proto, StringComparison.OrdinalIgnoreCase) &&
                !p.Service.Contains(proto, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrEmpty(q) &&
                !p.SourceEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !p.DestinationEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !p.Service.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !p.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }).ToList();
        SyncCollection(_packetsObs, filteredPkts);
    }

    private void ExportPcap()
    {
        byte[] bytes = _engine.BuildPcapFileBytes();
        if (bytes.Length <= 24)
        {
            MessageBox.Show("No raw IP frames captured yet. Start live capture first to record packets for PCAP export.", "Empty Capture", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var sfd = new SaveFileDialog { Filter = "PCAP Capture (*.pcap)|*.pcap", FileName = $"SVLL_Sniffnet_{DateTime.Now:yyyyMMdd_HHmmss}.pcap" };
        if (sfd.ShowDialog() == true)
        {
            File.WriteAllBytes(sfd.FileName, bytes);
            MessageBox.Show($"Saved standard PCAP file to:\n{sfd.FileName}", "PCAP Exported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ExportPacketsCsv()
    {
        var sfd = new SaveFileDialog { Filter = "CSV File (*.csv)|*.csv", FileName = $"SVLL_Sniffnet_Packets_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (sfd.ShowDialog() == true)
        {
            File.WriteAllText(sfd.FileName, _engine.BuildPacketsCsvReport());
            MessageBox.Show($"Saved packets CSV to:\n{sfd.FileName}", "CSV Exported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ExportIspReport()
    {
        var sfd = new SaveFileDialog { Filter = "CSV Report (*.csv)|*.csv", FileName = $"SVLL_3ISP_Machines_Report_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (sfd.ShowDialog() == true)
        {
            File.WriteAllText(sfd.FileName, _engine.BuildIspAndMachinesCsvReport());
            MessageBox.Show($"Saved 3-ISP & Custom Machine report to:\n{sfd.FileName}", "Report Exported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private static void SyncCollection<T>(ObservableCollection<T> dest, IReadOnlyList<T> src)
    {
        dest.Clear();
        foreach (var item in src) dest.Add(item);
    }

    private static void SyncCollectionPreserveSelection(DataGrid? grid, ObservableCollection<SniffnetWatchTarget> dest, IReadOnlyList<SniffnetWatchTarget> src)
    {
        string? selectedId = (grid?.SelectedItem as SniffnetWatchTarget)?.Id;
        dest.Clear();
        SniffnetWatchTarget? match = null;
        foreach (var item in src)
        {
            dest.Add(item);
            if (selectedId != null && item.Id == selectedId) match = item;
        }
        if (grid != null && match != null)
        {
            grid.SelectedItem = match;
        }
    }
}
#endif
