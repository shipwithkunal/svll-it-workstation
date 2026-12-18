using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.Windows.Shapes.Path;

namespace SVLL_IT_Workstation;

/// <summary>
/// Faithful .NET 9 + WPF LibreSpeed interface (matching librespeed/speedtest modern UI & stability.html):
/// Animated radial Download & Upload arc gauges, Ping & Jitter cards, server latency selector,
/// live throughput waveform, shareable PNG result card, 100-run history, and Stability Monitor.
/// </summary>
public sealed class LibreSpeedControl : UserControl
{
    private static readonly Color ColorDownload = Color.FromRgb(59, 130, 246);   // LibreSpeed Blue
    private static readonly Color ColorUpload = Color.FromRgb(139, 92, 246);     // LibreSpeed Violet
    private static readonly Color ColorPing = Color.FromRgb(6, 182, 212);        // Cyan
    private static readonly Color ColorStability = Color.FromRgb(16, 185, 129);  // Emerald

    private readonly LibreSpeedEngine _engine = LibreSpeedEngine.Instance;
    private readonly Action<string>? _logger;
    private readonly string _relayBaseUrl;

    // Mutable theme brushes
    private readonly SolidColorBrush _bgApp = new();
    private readonly SolidColorBrush _bgCard = new();
    private readonly SolidColorBrush _bgElevated = new();
    private readonly SolidColorBrush _border = new();
    private readonly SolidColorBrush _textPrimary = new();
    private readonly SolidColorBrush _textMuted = new();
    private readonly SolidColorBrush _trackBrush = new();
    private readonly SolidColorBrush _okFg = new();
    private readonly SolidColorBrush _warnFg = new();
    private readonly SolidColorBrush _dangerFg = new();

    private bool _isDark;
    private int _activeSubTab; // 0 = Speedtest, 1 = Stability, 2 = History
    private List<LibreSpeedServer> _servers = [];
    private CancellationTokenSource? _testCts;
    private CancellationTokenSource? _stabilityCts;
    private LibreSpeedHistoryRecord? _lastRecord;

    private readonly List<double> _waveDl = [];
    private readonly List<double> _waveUl = [];
    private readonly List<LibreSpeedStabilitySample> _stabilitySamples = [];
    private readonly ObservableCollection<LibreSpeedHistoryRecord> _historyRows = [];

    // Header & tabs
    private readonly Dictionary<int, Wpf.Ui.Controls.Button> _tabBtns = [];
    private readonly ContentControl _bodyHost = new();
    private UIElement? _speedtestTab;
    private UIElement? _stabilityTab;
    private UIElement? _historyTab;

    // Speedtest tab controls
    private ComboBox? _cmbServer;
    private ComboBox? _cmbDuration;
    private Wpf.Ui.Controls.Button? _btnStartAbort;
    private Wpf.Ui.Controls.Button? _btnNearestServer;
    private Wpf.Ui.Controls.Button? _btnSharePng;
    private Wpf.Ui.Controls.Button? _btnCopyCard;
    private TextBlock? _lblIpIsp;
    private TextBlock? _lblStatusMsg;
    private TextBlock? _lblQualityBadge;
    private ProgressBar? _phaseProgress;

    // Radial arc gauges
    private Path? _dlArcPath;
    private TextBlock? _lblDlMbps;
    private TextBlock? _lblDlPeak;
    private Path? _ulArcPath;
    private TextBlock? _lblUlMbps;
    private TextBlock? _lblUlPeak;
    private TextBlock? _lblPingVal;
    private TextBlock? _lblMinPingVal;
    private TextBlock? _lblJitterVal;
    private Canvas? _waveCanvas;

    // Stability tab controls
    private TextBox? _txtStabHost;
    private ComboBox? _cmbStabDuration;
    private TextBox? _txtStabThreshold;
    private Wpf.Ui.Controls.Button? _btnStabToggle;
    private TextBlock? _lblStabCur;
    private TextBlock? _lblStabAvg;
    private TextBlock? _lblStabMin;
    private TextBlock? _lblStabMax;
    private TextBlock? _lblStabJitter;
    private TextBlock? _lblStabLoss;
    private Canvas? _stabCanvas;

    public LibreSpeedControl(bool isDark, string? relayBaseUrl = null, Action<string>? logger = null)
    {
        _isDark = isDark;
        _relayBaseUrl = string.IsNullOrWhiteSpace(relayBaseUrl) ? "http://192.168.10.222:5000" : relayBaseUrl;
        _logger = logger;

        ApplyThemeBrushes(isDark);
        _servers = LibreSpeedEngine.BuildServerList(_relayBaseUrl);
        foreach (var h in _engine.GetHistory()) _historyRows.Add(h);

        var root = new Grid { Background = _bgApp, Margin = new Thickness(0, 0, 8, 0) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        root.Children.Add(BuildHeader());
        Grid.SetRow(_bodyHost, 1);
        root.Children.Add(_bodyHost);
        Content = root;

        SwitchTab(0);
        Unloaded += (_, _) => AbortAll();
    }

    public void ApplyTheme(bool isDark)
    {
        _isDark = isDark;
        ApplyThemeBrushes(isDark);
        RefreshTabButtons();
        if (_btnStartAbort != null)
        {
            bool running = _testCts != null && !_testCts.IsCancellationRequested;
            SvllThemeEngine.ApplySemanticButtonTint(_btnStartAbort, running ? ButtonTone.M3DangerFilled : ButtonTone.M3Filled, _isDark);
        }
    }

    private void ApplyThemeBrushes(bool isDark)
    {
        var t = SvllThemeEngine.GetTokens(isDark);
        SetBrush(_bgApp, t.BgCanvas);
        SetBrush(_bgCard, t.BgSurface);
        SetBrush(_bgElevated, t.BgElevated);
        SetBrush(_border, t.BorderSubtle);
        SetBrush(_textPrimary, t.TextPrimary);
        SetBrush(_textMuted, t.TextMuted);
        SetBrush(_trackBrush, isDark ? Color.FromRgb(51, 65, 85) : Color.FromRgb(226, 232, 240));
        SetBrush(_okFg, t.SuccessFg);
        SetBrush(_warnFg, t.WarningFg);
        SetBrush(_dangerFg, t.DangerFg);
    }

    private static void SetBrush(SolidColorBrush brush, Color c)
    {
        if (!brush.IsFrozen) brush.Color = c;
    }

    public void AbortAll()
    {
        try { _testCts?.Cancel(); } catch { }
        try { _stabilityCts?.Cancel(); } catch { }
    }

    // -------------------------------------------------------------------------
    // HEADER & TAB NAVIGATION
    // -------------------------------------------------------------------------

    private UIElement BuildHeader()
    {
        var card = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var st = new StackPanel();
        var topDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        _lblIpIsp = new TextBlock
        {
            Text = "🌐 Ready — Multi-Stream WAN & SVLL Intranet Speedtest",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textMuted,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(_lblIpIsp, Dock.Right);
        topDock.Children.Add(_lblIpIsp);

        var titleRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var pill = new Border
        {
            Background = _bgElevated,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 10, 0),
            Child = new TextBlock { Text = "⚡ LIBRESPEED", FontSize = 11, FontWeight = FontWeights.ExtraBold, Foreground = new SolidColorBrush(ColorDownload) }
        };
        titleRow.Children.Add(pill);
        titleRow.Children.Add(new TextBlock
        {
            Text = "Free & Open Source Speedtest",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });
        topDock.Children.Add(titleRow);
        st.Children.Add(topDock);

        var tabRow = new WrapPanel { Orientation = Orientation.Horizontal };
        AddTabButton(tabRow, 0, "🚀 Speedtest (Modern Gauges)");
        AddTabButton(tabRow, 1, "📈 Stability Test (Ping Monitor)");
        AddTabButton(tabRow, 2, "📋 Test History");
        st.Children.Add(tabRow);

        card.Child = st;
        return card;
    }

    private void AddTabButton(Panel parent, int idx, string title)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = title,
            Height = 32,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => SwitchTab(idx);
        _tabBtns[idx] = btn;
        parent.Children.Add(btn);
    }

    private void SwitchTab(int idx)
    {
        _activeSubTab = idx;
        RefreshTabButtons();
        _bodyHost.Content = idx switch
        {
            0 => _speedtestTab ??= BuildSpeedtestTab(),
            1 => _stabilityTab ??= BuildStabilityTab(),
            2 => _historyTab ??= BuildHistoryTab(),
            _ => _speedtestTab ??= BuildSpeedtestTab()
        };
    }

    private void RefreshTabButtons()
    {
        foreach (var kvp in _tabBtns)
        {
            SvllThemeEngine.ApplySemanticButtonTint(
                kvp.Value,
                kvp.Key == _activeSubTab ? ButtonTone.M3Filled : ButtonTone.M3Outlined,
                _isDark);
        }
    }

    // -------------------------------------------------------------------------
    // TAB 0: LIBRESPEED MODERN RADIAL GAUGES & STREAM WAVEFORM
    // -------------------------------------------------------------------------

    private UIElement BuildSpeedtestTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var stack = new StackPanel();

        // Server Selector + Start CTA Card
        var ctrlCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var ctrlGrid = new Grid();
        ctrlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ctrlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftSel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        leftSel.Children.Add(new TextBlock { Text = "Current Server:", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _textMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });

        _cmbServer = new ComboBox
        {
            Width = 315,
            Height = 36,
            FontSize = 12,
            ItemsSource = _servers,
            DisplayMemberPath = nameof(LibreSpeedServer.DisplayLabel),
            SelectedIndex = 0,
            Margin = new Thickness(0, 0, 8, 0)
        };
        leftSel.Children.Add(_cmbServer);

        _btnNearestServer = MakeBtn("🎯 Auto Nearest", ButtonTone.M3Tonal, async () => await ProbeNearestServerAsync());
        leftSel.Children.Add(_btnNearestServer);

        _cmbDuration = new ComboBox
        {
            Width = 138,
            Height = 36,
            FontSize = 12,
            Margin = new Thickness(8, 0, 8, 0),
            ItemsSource = new[] { "Express (8s)", "Standard (12s)", "Deep (16s)" },
            SelectedIndex = 1
        };
        leftSel.Children.Add(_cmbDuration);
        Grid.SetColumn(leftSel, 0);
        ctrlGrid.Children.Add(leftSel);

        var rightCta = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _btnStartAbort = new Wpf.Ui.Controls.Button
        {
            Content = "▶ Start LibreSpeed",
            Height = 38,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(20, 0, 20, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(_btnStartAbort, ButtonTone.M3Filled, _isDark);
        _btnStartAbort.Click += async (_, _) => await ToggleStartOrAbortAsync();
        rightCta.Children.Add(_btnStartAbort);
        Grid.SetColumn(rightCta, 1);
        ctrlGrid.Children.Add(rightCta);

        ctrlCard.Child = ctrlGrid;
        stack.Children.Add(ctrlCard);

        // Gauges Stage Card (Download Gauge | Ping + Jitter Center | Upload Gauge)
        var gaugeCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var gaugeOuter = new StackPanel();

        var gaugeGrid = new Grid { Margin = new Thickness(0, 4, 0, 14) };
        gaugeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        gaugeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        gaugeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });

        // Left Radial Gauge: Download
        var dlBox = BuildRadialGaugeCard("DOWNLOAD", ColorDownload, out _dlArcPath, out _lblDlMbps, out _lblDlPeak);
        Grid.SetColumn(dlBox, 0);
        gaugeGrid.Children.Add(dlBox);

        // Center Ping / Jitter / Status Column
        var centerStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };

        _lblQualityBadge = new TextBlock
        {
            Text = "READY",
            FontSize = 12,
            FontWeight = FontWeights.ExtraBold,
            Foreground = _textPrimary,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };
        centerStack.Children.Add(_lblQualityBadge);

        var pingCard = BuildSmallStatTile("PING", ColorPing, out _lblPingVal, "0.0 ms", out _lblMinPingVal, "Min: -- ms");
        centerStack.Children.Add(pingCard);

        var jitterCard = BuildSmallStatTile("JITTER", ColorDownload, out _lblJitterVal, "0.0 ms", out _, "Latency Variation");
        jitterCard.Margin = new Thickness(0, 8, 0, 10);
        centerStack.Children.Add(jitterCard);

        _phaseProgress = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, Value = 0, Margin = new Thickness(0, 0, 0, 6) };
        centerStack.Children.Add(_phaseProgress);

        _lblStatusMsg = new TextBlock
        {
            Text = "Select server or click Start LibreSpeed",
            FontSize = 11,
            Foreground = _textMuted,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        centerStack.Children.Add(_lblStatusMsg);

        Grid.SetColumn(centerStack, 1);
        gaugeGrid.Children.Add(centerStack);

        // Right Radial Gauge: Upload
        var ulBox = BuildRadialGaugeCard("UPLOAD", ColorUpload, out _ulArcPath, out _lblUlMbps, out _lblUlPeak);
        Grid.SetColumn(ulBox, 2);
        gaugeGrid.Children.Add(ulBox);

        gaugeOuter.Children.Add(gaugeGrid);

        // Dual Stream Waveform Chart
        var waveCard = new Border
        {
            Background = _bgElevated,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var waveDock = new DockPanel();
        var waveLbl = new TextBlock
        {
            Text = "LIVE MULTI-STREAM THROUGHPUT (Blue: Download • Violet: Upload)",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textMuted,
            Margin = new Thickness(0, 0, 0, 6)
        };
        DockPanel.SetDock(waveLbl, Dock.Top);
        waveDock.Children.Add(waveLbl);
        _waveCanvas = new Canvas { Height = 92, ClipToBounds = true };
        waveDock.Children.Add(_waveCanvas);
        waveCard.Child = waveDock;
        gaugeOuter.Children.Add(waveCard);

        // Share & Result Actions Footer
        var shareRow = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        _btnCopyCard = MakeBtn("📋 Copy Result Summary", ButtonTone.M3Outlined, () =>
        {
            if (_lastRecord == null) return;
            Clipboard.SetText(LibreSpeedEngine.BuildShareSummaryText(_lastRecord));
            MessageBox.Show("Copied LibreSpeed report to clipboard.", "LibreSpeed", MessageBoxButton.OK, MessageBoxImage.Information);
        });
        _btnSharePng = MakeBtn("🖼️ Share PNG Result Card", ButtonTone.M3Tonal, () => ExportShareCardPng());
        var btnReset = MakeBtn("🔄 Reset Gauges", ButtonTone.M3Outlined, () => ResetGauges());
        _btnCopyCard.IsEnabled = false;
        _btnSharePng.IsEnabled = false;

        shareRow.Children.Add(_btnCopyCard);
        shareRow.Children.Add(_btnSharePng);
        shareRow.Children.Add(btnReset);
        gaugeOuter.Children.Add(shareRow);

        gaugeCard.Child = gaugeOuter;
        stack.Children.Add(gaugeCard);

        scroll.Content = stack;
        return scroll;
    }

    private Border BuildRadialGaugeCard(string title, Color accent, out Path activeArc, out TextBlock bigText, out TextBlock peakText)
    {
        var card = new Border
        {
            Background = _bgElevated,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12)
        };

        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        st.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(accent),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6)
        });

        var gaugeCanvas = new Grid { Width = 200, Height = 165, HorizontalAlignment = HorizontalAlignment.Center };

        // Background track arc (-130 deg to +130 deg)
        var trackPath = new Path
        {
            Stroke = _trackBrush,
            StrokeThickness = 14,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = BuildArcGeometry(100, 95, 76, -130, 130)
        };
        gaugeCanvas.Children.Add(trackPath);

        activeArc = new Path
        {
            Stroke = new SolidColorBrush(accent),
            StrokeThickness = 14,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = BuildArcGeometry(100, 95, 76, -130, -130)
        };
        gaugeCanvas.Children.Add(activeArc);

        var centerVals = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
        bigText = new TextBlock
        {
            Text = "0.00",
            FontSize = 28,
            FontWeight = FontWeights.ExtraBold,
            Foreground = _textPrimary,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        centerVals.Children.Add(bigText);
        centerVals.Children.Add(new TextBlock
        {
            Text = "Mbps",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textMuted,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        gaugeCanvas.Children.Add(centerVals);
        st.Children.Add(gaugeCanvas);

        peakText = new TextBlock
        {
            Text = "Peak: -- Mbps",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = _textMuted,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };
        st.Children.Add(peakText);

        card.Child = st;
        return card;
    }

    private Border BuildSmallStatTile(string label, Color accent, out TextBlock valueBlock, string defVal, out TextBlock subBlock, string defSub)
    {
        var border = new Border
        {
            Background = _bgElevated,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 8)
        };
        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        st.Children.Add(new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = _textMuted, HorizontalAlignment = HorizontalAlignment.Center });
        valueBlock = new TextBlock { Text = defVal, FontSize = 18, FontWeight = FontWeights.ExtraBold, Foreground = new SolidColorBrush(accent), HorizontalAlignment = HorizontalAlignment.Center };
        st.Children.Add(valueBlock);
        subBlock = new TextBlock { Text = defSub, FontSize = 10, Foreground = _textMuted, HorizontalAlignment = HorizontalAlignment.Center };
        st.Children.Add(subBlock);
        border.Child = st;
        return border;
    }

    // -------------------------------------------------------------------------
    // TAB 1: STABILITY TEST (STABILITY.HTML CONTINUOUS PING PROBE)
    // -------------------------------------------------------------------------

    private UIElement BuildStabilityTab()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        wrap.Children.Add(new TextBlock { Text = "Target Host / IP:", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _textMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });

        _txtStabHost = new TextBox { Text = "1.1.1.1", Width = 180, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
        wrap.Children.Add(_txtStabHost);

        wrap.Children.Add(MakeBtn("1.1.1.1", ButtonTone.M3Outlined, () => { if (_txtStabHost != null) _txtStabHost.Text = "1.1.1.1"; }));
        wrap.Children.Add(MakeBtn("8.8.8.8", ButtonTone.M3Outlined, () => { if (_txtStabHost != null) _txtStabHost.Text = "8.8.8.8"; }));

        _cmbStabDuration = new ComboBox { Width = 135, Height = 36, SelectedIndex = 1, Margin = new Thickness(8, 0, 8, 0), ItemsSource = new[] { "30 Seconds", "60 Seconds", "5 Minutes", "Continuous" } };
        wrap.Children.Add(_cmbStabDuration);

        wrap.Children.Add(new TextBlock { Text = "Alert > ms:", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _textMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        _txtStabThreshold = new TextBox { Text = "100", Width = 66, Height = 36, FontSize = 12, Margin = new Thickness(0, 0, 10, 0) };
        wrap.Children.Add(_txtStabThreshold);

        _btnStabToggle = MakeBtn("▶ Start Stability Test", ButtonTone.M3Filled, () => ToggleStabilityTest());
        wrap.Children.Add(_btnStabToggle);
        wrap.Children.Add(MakeBtn("💾 Export CSV", ButtonTone.M3Tonal, () => ExportStabilityCsv()));

        bar.Child = wrap;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        // 6 KPI Cards
        var kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        for (int i = 0; i < 6; i++) kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        AddStabKpi(kpiGrid, 0, "CURRENT", out _lblStabCur, ColorStability);
        AddStabKpi(kpiGrid, 1, "AVERAGE", out _lblStabAvg, ColorDownload);
        AddStabKpi(kpiGrid, 2, "MIN RTT", out _lblStabMin, ColorPing);
        AddStabKpi(kpiGrid, 3, "MAX RTT", out _lblStabMax, ColorUpload);
        AddStabKpi(kpiGrid, 4, "JITTER", out _lblStabJitter, ColorDownload);
        AddStabKpi(kpiGrid, 5, "LOSS %", out _lblStabLoss, Color.FromRgb(239, 68, 68));
        Grid.SetRow(kpiGrid, 1);
        grid.Children.Add(kpiGrid);

        // Stability Waveform Card
        var chartCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14)
        };
        var chartDock = new DockPanel();
        var hdr = new TextBlock { Text = "REAL-TIME STABILITY LATENCY TIMELINE (ms) — Dashed line indicates Alert Threshold", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = _textMuted, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(hdr, Dock.Top);
        chartDock.Children.Add(hdr);
        _stabCanvas = new Canvas { ClipToBounds = true, Background = _bgElevated };
        chartDock.Children.Add(_stabCanvas);
        chartCard.Child = chartDock;
        Grid.SetRow(chartCard, 2);
        grid.Children.Add(chartCard);

        return grid;
    }

    private void AddStabKpi(Grid g, int col, string label, out TextBlock valBlock, Color c)
    {
        var border = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = col < 5 ? new Thickness(0, 0, 8, 0) : new Thickness(0)
        };
        var st = new StackPanel();
        st.Children.Add(new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = _textMuted });
        valBlock = new TextBlock { Text = "--", FontSize = 18, FontWeight = FontWeights.ExtraBold, Foreground = new SolidColorBrush(c) };
        st.Children.Add(valBlock);
        border.Child = st;
        Grid.SetColumn(border, col);
        g.Children.Add(border);
    }

    // -------------------------------------------------------------------------
    // TAB 2: BENCHMARK HISTORY
    // -------------------------------------------------------------------------

    private UIElement BuildHistoryTab()
    {
        var card = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8)
        };
        var dg = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            Background = Brushes.Transparent,
            Foreground = _textPrimary,
            RowBackground = _bgCard,
            AlternatingRowBackground = _bgElevated,
            BorderThickness = new Thickness(0),
            RowHeight = 30,
            FontSize = 12,
            ItemsSource = _historyRows
        };
        dg.Columns.Add(new DataGridTextColumn { Header = "Time", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.TimestampFormatted)), Width = 155 });
        dg.Columns.Add(new DataGridTextColumn { Header = "Server", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.ServerName)), Width = 210 });
        dg.Columns.Add(new DataGridTextColumn { Header = "Download (Mbps)", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.DownloadMbps)) { StringFormat = "0.00" }, Width = 125 });
        dg.Columns.Add(new DataGridTextColumn { Header = "Upload (Mbps)", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.UploadMbps)) { StringFormat = "0.00" }, Width = 115 });
        dg.Columns.Add(new DataGridTextColumn { Header = "Ping (ms)", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.PingMs)) { StringFormat = "0.0" }, Width = 95 });
        dg.Columns.Add(new DataGridTextColumn { Header = "Jitter (ms)", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.JitterMs)) { StringFormat = "0.0" }, Width = 95 });
        dg.Columns.Add(new DataGridTextColumn { Header = "Client IP", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.ClientIp)), Width = 135 });
        dg.Columns.Add(new DataGridTextColumn { Header = "ISP / Network", Binding = new System.Windows.Data.Binding(nameof(LibreSpeedHistoryRecord.IspInfo)), Width = 210 });
        card.Child = dg;
        return card;
    }

    // -------------------------------------------------------------------------
    // EXECUTION & LIVE VISUAL UPDATES
    // -------------------------------------------------------------------------

    private async Task ProbeNearestServerAsync()
    {
        if (_btnNearestServer == null) return;
        _btnNearestServer.IsEnabled = false;
        _btnNearestServer.Content = "⏳ Probing...";
        try
        {
            var best = await _engine.SelectNearestInternetServerAsync(_servers, CancellationToken.None);
            if (_cmbServer != null)
            {
                _cmbServer.ItemsSource = null;
                _cmbServer.ItemsSource = _servers;
                _cmbServer.SelectedItem = best;
            }
            if (_lblStatusMsg != null)
                _lblStatusMsg.Text = $"Selected nearest internet node: {best.Name} ({best.PingLatencyMs:0} ms)";
        }
        finally
        {
            _btnNearestServer.Content = "🎯 Auto Nearest";
            _btnNearestServer.IsEnabled = true;
        }
    }

    private async Task ToggleStartOrAbortAsync()
    {
        if (_testCts != null && !_testCts.IsCancellationRequested)
        {
            _testCts.Cancel();
            return;
        }

        var server = _cmbServer?.SelectedItem as LibreSpeedServer ?? _servers[0];
        int durSec = (_cmbDuration?.SelectedIndex ?? 1) switch
        {
            0 => 8,
            2 => 16,
            _ => 12
        };

        _testCts = new CancellationTokenSource();
        var ct = _testCts.Token;

        _waveDl.Clear();
        _waveUl.Clear();
        if (_btnStartAbort != null)
        {
            _btnStartAbort.Content = "⏹ Abort Test";
            SvllThemeEngine.ApplySemanticButtonTint(_btnStartAbort, ButtonTone.M3DangerFilled, _isDark);
        }
        if (_btnCopyCard != null) _btnCopyCard.IsEnabled = false;
        if (_btnSharePng != null) _btnSharePng.IsEnabled = false;

        _logger?.Invoke($"[LIBRESPEED] Starting multi-stream benchmark against {server.Name}...");

        var rec = await _engine.RunFullBenchmarkAsync(server, durSec, update =>
        {
            Dispatcher.BeginInvoke(() => ApplySpeedtestUpdate(update));
        }, ct);

        _testCts.Dispose();
        _testCts = null;

        if (_btnStartAbort != null)
        {
            _btnStartAbort.Content = "▶ Start LibreSpeed";
            SvllThemeEngine.ApplySemanticButtonTint(_btnStartAbort, ButtonTone.M3Filled, _isDark);
        }

        if (rec != null)
        {
            _lastRecord = rec;
            _historyRows.Insert(0, rec);
            if (_btnCopyCard != null) _btnCopyCard.IsEnabled = true;
            if (_btnSharePng != null) _btnSharePng.IsEnabled = true;
            _logger?.Invoke($"[LIBRESPEED] Done: DL {rec.DownloadMbps:0.00} Mbps | UL {rec.UploadMbps:0.00} Mbps | Ping {rec.PingMs:0.0} ms | Jitter {rec.JitterMs:0.0} ms");
        }
    }

    private void ApplySpeedtestUpdate(LibreSpeedUpdate u)
    {
        if (_lblIpIsp != null) _lblIpIsp.Text = $"🌐 {u.ClientIp}  •  {u.IspInfo}";
        if (_lblStatusMsg != null) _lblStatusMsg.Text = u.StatusMessage;
        if (_phaseProgress != null) _phaseProgress.Value = u.ProgressPercent;

        if (_lblDlMbps != null) _lblDlMbps.Text = $"{u.DownloadMbps:0.00}";
        if (_lblDlPeak != null) _lblDlPeak.Text = $"Peak: {u.PeakDownloadMbps:0.00} Mbps";
        if (_dlArcPath != null) _dlArcPath.Data = BuildArcGeometry(100, 95, 76, -130, SpeedToSweepAngle(u.DownloadMbps));

        if (_lblUlMbps != null) _lblUlMbps.Text = $"{u.UploadMbps:0.00}";
        if (_lblUlPeak != null) _lblUlPeak.Text = $"Peak: {u.PeakUploadMbps:0.00} Mbps";
        if (_ulArcPath != null) _ulArcPath.Data = BuildArcGeometry(100, 95, 76, -130, SpeedToSweepAngle(u.UploadMbps));

        if (_lblPingVal != null) _lblPingVal.Text = $"{u.PingMs:0.0} ms";
        if (_lblMinPingVal != null) _lblMinPingVal.Text = u.MinPingMs > 0 ? $"Min: {u.MinPingMs:0.0} ms" : "Min: -- ms";
        if (_lblJitterVal != null) _lblJitterVal.Text = $"{u.JitterMs:0.0} ms";

        if (u.WaveDownloadSample.HasValue)
        {
            _waveDl.Add(u.WaveDownloadSample.Value);
            if (_waveDl.Count > 100) _waveDl.RemoveAt(0);
        }
        if (u.WaveUploadSample.HasValue)
        {
            _waveUl.Add(u.WaveUploadSample.Value);
            if (_waveUl.Count > 100) _waveUl.RemoveAt(0);
        }
        DrawDualWaveform();

        if (_lblQualityBadge != null)
        {
            switch (u.Phase)
            {
                case LibreSpeedPhase.Completed:
                    bool good = u.DownloadMbps >= 50 && u.PingMs < 40;
                    _lblQualityBadge.Text = good ? "EXCELLENT LINE" : (u.DownloadMbps >= 15 ? "OPERATIONAL" : "CONGESTED");
                    _lblQualityBadge.Foreground = good ? _okFg : (u.DownloadMbps >= 15 ? _textPrimary : _dangerFg);
                    break;
                case LibreSpeedPhase.Failed:
                    _lblQualityBadge.Text = "FAILED";
                    _lblQualityBadge.Foreground = _dangerFg;
                    break;
                case LibreSpeedPhase.Aborted:
                    _lblQualityBadge.Text = "ABORTED";
                    _lblQualityBadge.Foreground = _warnFg;
                    break;
                default:
                    _lblQualityBadge.Text = u.Phase.ToString().ToUpperInvariant();
                    _lblQualityBadge.Foreground = _textPrimary;
                    break;
            }
        }
    }

    private void ResetGauges()
    {
        if (_dlArcPath != null) _dlArcPath.Data = BuildArcGeometry(100, 95, 76, -130, -130);
        if (_ulArcPath != null) _ulArcPath.Data = BuildArcGeometry(100, 95, 76, -130, -130);
        if (_lblDlMbps != null) _lblDlMbps.Text = "0.00";
        if (_lblUlMbps != null) _lblUlMbps.Text = "0.00";
        if (_lblDlPeak != null) _lblDlPeak.Text = "Peak: -- Mbps";
        if (_lblUlPeak != null) _lblUlPeak.Text = "Peak: -- Mbps";
        if (_lblPingVal != null) _lblPingVal.Text = "0.0 ms";
        if (_lblMinPingVal != null) _lblMinPingVal.Text = "Min: -- ms";
        if (_lblJitterVal != null) _lblJitterVal.Text = "0.0 ms";
        if (_phaseProgress != null) _phaseProgress.Value = 0;
        if (_lblQualityBadge != null) { _lblQualityBadge.Text = "READY"; _lblQualityBadge.Foreground = _textPrimary; }
        _waveDl.Clear();
        _waveUl.Clear();
        _waveCanvas?.Children.Clear();
    }

    private void DrawDualWaveform()
    {
        if (_waveCanvas == null) return;
        _waveCanvas.Children.Clear();
        double w = _waveCanvas.ActualWidth > 20 ? _waveCanvas.ActualWidth : 680;
        double h = 88;
        double maxY = Math.Max(25, Math.Max(_waveDl.DefaultIfEmpty(0).Max(), _waveUl.DefaultIfEmpty(0).Max()) * 1.2);

        DrawSeriesOnCanvas(_waveCanvas, _waveDl, w, h, maxY, ColorDownload);
        DrawSeriesOnCanvas(_waveCanvas, _waveUl, w, h, maxY, ColorUpload);
    }

    private static void DrawSeriesOnCanvas(Canvas canvas, IReadOnlyList<double> values, double w, double h, double maxY, Color c)
    {
        if (values.Count < 2) return;
        double stepX = w / Math.Max(1, values.Count - 1);
        var pts = new PointCollection(values.Count);
        var fill = new PointCollection(values.Count + 2) { new Point(0, h) };
        for (int i = 0; i < values.Count; i++)
        {
            double x = i * stepX;
            double y = h - Math.Clamp(values[i] / maxY, 0, 1) * (h - 6) - 3;
            var pt = new Point(x, y);
            pts.Add(pt);
            fill.Add(pt);
        }
        fill.Add(new Point((values.Count - 1) * stepX, h));

        canvas.Children.Add(new Polygon { Points = fill, Fill = new SolidColorBrush(Color.FromArgb(40, c.R, c.G, c.B)) });
        canvas.Children.Add(new Polyline { Points = pts, Stroke = new SolidColorBrush(c), StrokeThickness = 2 });
    }

    // -------------------------------------------------------------------------
    // STABILITY PROBE LOOP
    // -------------------------------------------------------------------------

    private void ToggleStabilityTest()
    {
        if (_stabilityCts != null && !_stabilityCts.IsCancellationRequested)
        {
            _stabilityCts.Cancel();
            return;
        }

        string host = string.IsNullOrWhiteSpace(_txtStabHost?.Text) ? "1.1.1.1" : _txtStabHost.Text.Trim();
        int maxSec = (_cmbStabDuration?.SelectedIndex ?? 1) switch
        {
            0 => 30,
            1 => 60,
            2 => 300,
            _ => int.MaxValue
        };
        double threshold = double.TryParse(_txtStabThreshold?.Text.Trim(), out double thr) ? thr : 100.0;

        _stabilitySamples.Clear();
        _stabilityCts = new CancellationTokenSource();
        var ct = _stabilityCts.Token;

        if (_btnStabToggle != null)
        {
            _btnStabToggle.Content = "⏹ Stop Monitor";
            SvllThemeEngine.ApplySemanticButtonTint(_btnStabToggle, ButtonTone.M3DangerFilled, _isDark);
        }

        _ = Task.Run(async () =>
        {
            var swTotal = Stopwatch.StartNew();
            using var pinger = new Ping();
            while (!ct.IsCancellationRequested && swTotal.Elapsed.TotalSeconds < maxSec)
            {
                try
                {
                    var reply = await pinger.SendPingAsync(host, 1500).ConfigureAwait(false);
                    _stabilitySamples.Add(new LibreSpeedStabilitySample
                    {
                        Timestamp = DateTime.Now,
                        Success = reply.Status == IPStatus.Success,
                        RttMs = reply.Status == IPStatus.Success ? reply.RoundtripTime : 0,
                        Note = reply.Status.ToString()
                    });
                }
                catch (Exception ex)
                {
                    _stabilitySamples.Add(new LibreSpeedStabilitySample
                    {
                        Timestamp = DateTime.Now,
                        Success = false,
                        RttMs = 0,
                        Note = ex.Message
                    });
                }

                var stats = LibreSpeedEngine.ComputeStabilityStats(_stabilitySamples, threshold);
                await Dispatcher.InvokeAsync(() => RenderStabilityStats(stats, threshold));

                try { await Task.Delay(500, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }

            await Dispatcher.InvokeAsync(() =>
            {
                if (_btnStabToggle != null)
                {
                    _btnStabToggle.Content = "▶ Start Stability Test";
                    SvllThemeEngine.ApplySemanticButtonTint(_btnStabToggle, ButtonTone.M3Filled, _isDark);
                }
            });
        }, ct);
    }

    private void RenderStabilityStats(LibreSpeedStabilityStats s, double threshold)
    {
        if (_lblStabCur != null) _lblStabCur.Text = $"{s.CurrentMs:0.0} ms";
        if (_lblStabAvg != null) _lblStabAvg.Text = $"{s.AverageMs:0.0} ms";
        if (_lblStabMin != null) _lblStabMin.Text = $"{s.MinMs:0.0} ms";
        if (_lblStabMax != null) _lblStabMax.Text = $"{s.MaxMs:0.0} ms";
        if (_lblStabJitter != null) _lblStabJitter.Text = $"{s.JitterMs:0.0} ms";
        if (_lblStabLoss != null) _lblStabLoss.Text = $"{s.LossPercent:0.0}%";

        if (_stabCanvas == null) return;
        _stabCanvas.Children.Clear();
        double w = _stabCanvas.ActualWidth > 40 ? _stabCanvas.ActualWidth : 740;
        double h = _stabCanvas.ActualHeight > 40 ? _stabCanvas.ActualHeight : 210;

        var recent = _stabilitySamples.TakeLast(120).ToList();
        double maxRtt = Math.Max(threshold * 1.25, recent.Where(x => x.Success).Select(x => x.RttMs).DefaultIfEmpty(20).Max() * 1.2);

        // Threshold dashed line
        double thrY = h - Math.Clamp(threshold / maxRtt, 0, 1) * (h - 14) - 7;
        _stabCanvas.Children.Add(new Line
        {
            X1 = 0,
            X2 = w,
            Y1 = thrY,
            Y2 = thrY,
            Stroke = new SolidColorBrush(Color.FromRgb(239, 68, 68)),
            StrokeThickness = 1.2,
            StrokeDashArray = [4, 3]
        });

        var rtts = recent.Select(x => x.Success ? x.RttMs : maxRtt).ToList();
        DrawSeriesOnCanvas(_stabCanvas, rtts, w, h, maxRtt, ColorStability);
    }

    private void ExportStabilityCsv()
    {
        if (_stabilitySamples.Count == 0)
        {
            MessageBox.Show("No stability samples collected yet.", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var sfd = new SaveFileDialog
        {
            FileName = $"librespeed_stability_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            Filter = "CSV File|*.csv"
        };
        if (sfd.ShowDialog() == true)
        {
            File.WriteAllText(sfd.FileName, LibreSpeedEngine.BuildStabilityCsv(_stabilitySamples));
        }
    }

    private void ExportShareCardPng()
    {
        if (_lastRecord == null) return;
        var sfd = new SaveFileDialog
        {
            FileName = $"librespeed_result_{DateTime.Now:yyyyMMdd_HHmmss}.png",
            Filter = "PNG Image|*.png"
        };
        if (sfd.ShowDialog() != true) return;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(15, 23, 42)), null, new Rect(0, 0, 620, 260), 14, 14);
            var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            dc.DrawText(new FormattedText("LIBRESPEED BENCHMARK REPORT", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 18, new SolidColorBrush(Color.FromRgb(96, 165, 250)), dpi), new Point(28, 22));
            dc.DrawText(new FormattedText($"Server: {_lastRecord.ServerName}   |   {_lastRecord.Timestamp:yyyy-MM-dd HH:mm}", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 12, new SolidColorBrush(Color.FromRgb(148, 163, 184)), dpi), new Point(28, 50));

            dc.DrawText(new FormattedText($"DOWNLOAD\n{_lastRecord.DownloadMbps:0.00} Mbps", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 24, Brushes.White, dpi), new Point(28, 92));
            dc.DrawText(new FormattedText($"UPLOAD\n{_lastRecord.UploadMbps:0.00} Mbps", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 24, Brushes.White, dpi), new Point(260, 92));
            dc.DrawText(new FormattedText($"PING / JITTER\n{_lastRecord.PingMs:0.0} / {_lastRecord.JitterMs:0.0} ms", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 18, new SolidColorBrush(Color.FromRgb(56, 189, 248)), dpi), new Point(460, 96));

            dc.DrawText(new FormattedText($"Client IP: {_lastRecord.ClientIp}  •  {_lastRecord.IspInfo}", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 11.5, new SolidColorBrush(Color.FromRgb(148, 163, 184)), dpi), new Point(28, 214));
        }

        var rtb = new RenderTargetBitmap(620, 260, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = new FileStream(sfd.FileName, FileMode.Create);
        enc.Save(fs);
        Process.Start(new ProcessStartInfo { FileName = sfd.FileName, UseShellExecute = true });
    }

    // -------------------------------------------------------------------------
    // RADIAL ARC MATH & HELPERS
    // -------------------------------------------------------------------------

    /// <summary>
    /// Maps 0..1000 Mbps smoothly onto -130..+130 degree LibreSpeed gauge sweep
    /// using logarithmic perception curve (faster visual needle response on typical lines).
    /// </summary>
    internal static double SpeedToSweepAngle(double mbps)
    {
        if (mbps <= 0) return -130.0;
        double norm = Math.Clamp(Math.Log10(1.0 + mbps) / Math.Log10(1001.0), 0.0, 1.0);
        return -130.0 + norm * 260.0;
    }

    private static Geometry BuildArcGeometry(double cx, double cy, double r, double startDeg, double endDeg)
    {
        double clampedEnd = Math.Clamp(endDeg, startDeg + 0.5, startDeg + 260.0);
        if (endDeg <= startDeg) return Geometry.Empty;

        Point startPt = PolarToCartesian(cx, cy, r, startDeg);
        Point endPt = PolarToCartesian(cx, cy, r, clampedEnd);
        bool isLargeArc = (clampedEnd - startDeg) > 180.0;

        var fig = new PathFigure { StartPoint = startPt, IsClosed = false };
        fig.Segments.Add(new ArcSegment
        {
            Point = endPt,
            Size = new Size(r, r),
            IsLargeArc = isLargeArc,
            SweepDirection = SweepDirection.Clockwise
        });
        return new PathGeometry([fig]);
    }

    private static Point PolarToCartesian(double cx, double cy, double r, double angleDegFromTop)
    {
        double rad = (angleDegFromTop - 90.0) * Math.PI / 180.0;
        return new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
    }

    private Wpf.Ui.Controls.Button MakeBtn(string text, ButtonTone tone, Action onClick)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = text,
            Height = 34,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btn, tone, _isDark);
        btn.Click += (_, _) => onClick();
        return btn;
    }
}
