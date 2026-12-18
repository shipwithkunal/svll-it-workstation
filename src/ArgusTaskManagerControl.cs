using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

/// <summary>
/// Faithful .NET 9 + WPF implementation of the Argus Windows Task Manager UI
/// (Processes Apps/Tree/List, Performance & Logical Core grids, Connections & Ports,
/// Services, Startup Apps, 30-Day History Inspector, and Restart Manager File Locks).
/// </summary>
public sealed class ArgusTaskManagerControl : UserControl
{
    // Argus official semantic telemetry palette
    private static readonly Color ColorCpu = Color.FromRgb(6, 182, 212);       // Cyan
    private static readonly Color ColorCpuDark = Color.FromRgb(34, 211, 238);  // Bright Cyan
    private static readonly Color ColorECore = Color.FromRgb(99, 102, 241);    // Periwinkle
    private static readonly Color ColorMem = Color.FromRgb(139, 92, 246);      // Purple
    private static readonly Color ColorDisk = Color.FromRgb(245, 158, 11);     // Amber
    private static readonly Color ColorNet = Color.FromRgb(16, 185, 129);      // Emerald
    private static readonly Color ColorGpu = Color.FromRgb(244, 63, 94);       // Rose

    private readonly ArgusEngine _engine = ArgusEngine.Instance;
    private readonly Func<Task>? _turboBoostCallback;

    // Mutable theme brushes (never frozen in templates)
    private readonly SolidColorBrush _bgApp = new();
    private readonly SolidColorBrush _bgCard = new();
    private readonly SolidColorBrush _bgElevated = new();
    private readonly SolidColorBrush _border = new();
    private readonly SolidColorBrush _textPrimary = new();
    private readonly SolidColorBrush _textMuted = new();
    private readonly SolidColorBrush _accentBlue = new();
    private readonly SolidColorBrush _dangerBg = new();
    private readonly SolidColorBrush _dangerFg = new();
    private readonly SolidColorBrush _warnBg = new();
    private readonly SolidColorBrush _warnFg = new();
    private readonly SolidColorBrush _okBg = new();
    private readonly SolidColorBrush _okFg = new();

    private bool _isDark;
    private ArgusPage _currentPage = ArgusPage.Processes;
    private ArgusProcessViewMode _processViewMode = ArgusProcessViewMode.Apps;
    private string _processCategoryFilter = "All"; // All | Apps | Background | Windows | Leaks
    private bool _isPaused;
    private bool _isHoveringProcessGrid;
    private bool _showOverviewBand = true;
    private bool _showCpuLogicalCores;
    private string _selectedPerfDevice = "CPU";
    private int _selectedPid = -1;
    private string _processSearchQuery = "";

    // Top bar & overview band controls
    private readonly Dictionary<ArgusPage, Wpf.Ui.Controls.Button> _navButtons = [];
    private Wpf.Ui.Controls.Button? _btnPause;
    private Wpf.Ui.Controls.Button? _btnOverviewToggle;
    private Border? _leakAlertBanner;
    private TextBlock? _lblLeakBannerText;
    private Grid? _overviewBand;
    private readonly Dictionary<string, (TextBlock val, TextBlock sub, Canvas chart)> _overviewCards = [];

    // Page hosts
    private readonly ContentControl _pageHost = new();
    private UIElement? _processesPage;
    private UIElement? _performancePage;
    private UIElement? _connectionsPage;
    private UIElement? _servicesPage;
    private UIElement? _startupPage;
    private UIElement? _historyPage;
    private UIElement? _fileLocksPage;

    // Processes Page controls
    private Wpf.Ui.Controls.TextBox? _txtProcSearch;
    private readonly Dictionary<ArgusProcessViewMode, Wpf.Ui.Controls.Button> _viewModeBtns = [];
    private readonly Dictionary<string, Wpf.Ui.Controls.Button> _catFilterBtns = [];
    private DataGrid? _gridProcesses;
    private readonly ObservableCollection<ArgusProcessInfo> _visibleProcesses = [];
    private TextBlock? _lblSortPausedPill;
    private TextBlock? _lblProcStatusBar;
    private Border? _detailsDrawer;
    private TextBlock? _lblDetailTitle;
    private TextBlock? _lblDetailMeta;
    private TextBlock? _lblDetailPath;
    private Canvas? _canvasDetailCpu;
    private Canvas? _canvasDetailMem;

    // Performance Page controls
    private StackPanel? _perfDeviceRail;
    private TextBlock? _lblPerfTitle;
    private TextBlock? _lblPerfSub;
    private StackPanel? _perfViewToggleRow;
    private Canvas? _canvasPerfMain;
    private Grid? _perfStatsGrid;
    private WrapPanel? _perfCoresWrap;
    private Border? _memCompBarContainer;
    private StackPanel? _memCompLegend;
    private Border? _perfMainChartCard;
    private Border? _perfCoresCard;

    // Connections Page controls
    private Wpf.Ui.Controls.TextBox? _txtConnSearch;
    private ComboBox? _cmbConnProto;
    private ComboBox? _cmbConnState;
    private DataGrid? _gridConnections;
    private readonly ObservableCollection<ArgusConnectionInfo> _visibleConnections = [];
    private TextBlock? _lblConnStats;

    // Services Page controls
    private Wpf.Ui.Controls.TextBox? _txtSvcSearch;
    private ComboBox? _cmbSvcStatus;
    private DataGrid? _gridServices;
    private readonly ObservableCollection<ArgusServiceInfo> _visibleServices = [];

    // Startup Page controls
    private Wpf.Ui.Controls.TextBox? _txtStartupSearch;
    private DataGrid? _gridStartup;
    private readonly ObservableCollection<ArgusStartupItem> _visibleStartup = [];

    // History Page controls
    private ComboBox? _cmbHistoryRange;
    private Canvas? _canvasHistory;
    private DataGrid? _gridHistoryTop;
    private readonly ObservableCollection<ArgusHistoryTopProcess> _historyTopProcs = [];
    private TextBlock? _lblHistoryBucketTitle;
    private List<ArgusHistoryBucket> _renderedBuckets = [];

    // File Locks Page controls
    private Wpf.Ui.Controls.TextBox? _txtLockPath;
    private DataGrid? _gridFileLocks;
    private readonly ObservableCollection<ArgusFileLockInfo> _visibleLocks = [];
    private TextBlock? _lblLockStatus;

    private ArgusSnapshot _lastSnap = new();
    private List<ArgusConnectionInfo> _allConnections = [];
    private List<ArgusServiceInfo> _allServices = [];
    private List<ArgusStartupItem> _allStartup = [];
    private bool _serialRevealed;

    public ArgusTaskManagerControl(bool isDark, Func<Task>? turboBoostCallback = null)
    {
        _turboBoostCallback = turboBoostCallback;
        _isDark = isDark;
        ApplyThemeBrushes(isDark);

        var root = new Grid { Background = _bgApp, Margin = new Thickness(0, 0, 6, 0) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top Header & Page Switcher
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Overview Sparkline Strip
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Page Body

        root.Children.Add(BuildHeaderBar());

        _overviewBand = BuildOverviewStrip();
        Grid.SetRow(_overviewBand, 1);
        root.Children.Add(_overviewBand);

        Grid.SetRow(_pageHost, 2);
        root.Children.Add(_pageHost);

        Content = root;

        SwitchPage(ArgusPage.Processes);

        Loaded += OnControlLoaded;
        Unloaded += OnControlUnloaded;
        PreviewKeyDown += OnControlKeyDown;
    }

    public void ApplyTheme(bool isDark)
    {
        _isDark = isDark;
        ApplyThemeBrushes(isDark);
        RefreshAllButtonTones();
        if (_lastSnap.Processes.Count > 0)
        {
            RenderSnapshot(_lastSnap);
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
        SetBrush(_accentBlue, isDark ? Color.FromRgb(96, 165, 250) : Color.FromRgb(29, 78, 216));
        SetBrush(_dangerBg, t.DangerBg);
        SetBrush(_dangerFg, t.DangerFg);
        SetBrush(_warnBg, t.WarningBg);
        SetBrush(_warnFg, t.WarningFg);
        SetBrush(_okBg, t.SuccessBg);
        SetBrush(_okFg, t.SuccessFg);
    }

    private static void SetBrush(SolidColorBrush brush, Color color)
    {
        if (!brush.IsFrozen) brush.Color = color;
    }

    private void OnControlLoaded(object sender, RoutedEventArgs e)
    {
        _engine.SnapshotUpdated -= OnEngineSnapshotUpdated;
        _engine.SnapshotUpdated += OnEngineSnapshotUpdated;
        _engine.StartSampling();

        if (_engine.LatestSnapshot.Processes.Count > 0)
        {
            RenderSnapshot(_engine.LatestSnapshot);
        }
    }

    private void OnControlUnloaded(object sender, RoutedEventArgs e)
    {
        _engine.SnapshotUpdated -= OnEngineSnapshotUpdated;
    }

    private void OnEngineSnapshotUpdated(ArgusSnapshot snapshot)
    {
        if (_isPaused) return;
        Dispatcher.BeginInvoke(() => RenderSnapshot(snapshot));
    }

    private void OnControlKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.D1: SwitchPage(ArgusPage.Processes); e.Handled = true; break;
                case Key.D2: SwitchPage(ArgusPage.Performance); e.Handled = true; break;
                case Key.D3: SwitchPage(ArgusPage.Connections); e.Handled = true; break;
                case Key.D4: SwitchPage(ArgusPage.Services); e.Handled = true; break;
                case Key.D5: SwitchPage(ArgusPage.Startup); e.Handled = true; break;
                case Key.D6: SwitchPage(ArgusPage.History); e.Handled = true; break;
                case Key.D7: SwitchPage(ArgusPage.FileLocks); e.Handled = true; break;
                case Key.F:
                    if (_currentPage == ArgusPage.Processes) _txtProcSearch?.Focus();
                    else if (_currentPage == ArgusPage.Connections) _txtConnSearch?.Focus();
                    else if (_currentPage == ArgusPage.Services) _txtSvcSearch?.Focus();
                    else if (_currentPage == ArgusPage.Startup) _txtStartupSearch?.Focus();
                    e.Handled = true;
                    break;
            }
        }
    }

    // -------------------------------------------------------------------------
    // HEADER & 5-CARD SPARKLINE OVERVIEW BAND
    // -------------------------------------------------------------------------

    private UIElement BuildHeaderBar()
    {
        var card = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var outer = new StackPanel();

        // Row 0: Brand + Leak pill + Global Action Buttons
        var topDock = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        topDock.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topDock.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftTitle = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var badge = new Border
        {
            Background = _okBg,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 10, 0),
            Child = new TextBlock
            {
                Text = "👁️ ARGUS ENGINE",
                FontSize = 11,
                FontWeight = FontWeights.ExtraBold,
                Foreground = _okFg
            }
        };
        leftTitle.Children.Add(badge);

        leftTitle.Children.Add(new TextBlock
        {
            Text = "Argus Task Manager & Native Hardware Telemetry",
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        _leakAlertBanner = new Border
        {
            Background = _warnBg,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 3, 10, 3),
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            ToolTip = "Click to filter processes showing potential handle or child leaks"
        };
        _lblLeakBannerText = new TextBlock
        {
            Text = "⚠ 0 Resource Leaks",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = _warnFg
        };
        _leakAlertBanner.Child = _lblLeakBannerText;
        _leakAlertBanner.MouseLeftButtonUp += (_, _) =>
        {
            SwitchPage(ArgusPage.Processes);
            SetCategoryFilter("Leaks");
        };
        leftTitle.Children.Add(_leakAlertBanner);

        Grid.SetColumn(leftTitle, 0);
        topDock.Children.Add(leftTitle);

        var rightActions = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };

        var btnNewTask = MakeActionBtn("+ Run Task", ButtonTone.M3Tonal, () => ShowRunNewTaskDialog());
        var btnExplorer = MakeActionBtn("↻ Restart Explorer", ButtonTone.M3Outlined, () => RestartWindowsExplorer());
        var btnTurbo = MakeActionBtn("⚡ Boost", ButtonTone.M3Filled, async () =>
        {
            if (_turboBoostCallback != null) await _turboBoostCallback();
        });
        _btnOverviewToggle = MakeActionBtn("📉 Charts", ButtonTone.M3Outlined, () =>
        {
            _showOverviewBand = !_showOverviewBand;
            if (_overviewBand != null)
                _overviewBand.Visibility = _showOverviewBand ? Visibility.Visible : Visibility.Collapsed;
        });
        _btnPause = MakeActionBtn("⏸ Pause", ButtonTone.M3Outlined, () =>
        {
            _isPaused = !_isPaused;
            if (_btnPause != null)
            {
                _btnPause.Content = _isPaused ? "▶ Resume" : "⏸ Pause";
                SvllThemeEngine.ApplySemanticButtonTint(_btnPause, _isPaused ? ButtonTone.M3SuccessTonal : ButtonTone.M3Outlined, _isDark);
            }
        });

        rightActions.Children.Add(btnNewTask);
        rightActions.Children.Add(btnExplorer);
        rightActions.Children.Add(btnTurbo);
        rightActions.Children.Add(_btnOverviewToggle);
        rightActions.Children.Add(_btnPause);

        Grid.SetColumn(rightActions, 1);
        topDock.Children.Add(rightActions);
        outer.Children.Add(topDock);

        // Row 1: Argus Page Navigation Tabs
        var navRow = new WrapPanel { Orientation = Orientation.Horizontal };
        AddNavTab(navRow, ArgusPage.Processes, "⚡ Processes");
        AddNavTab(navRow, ArgusPage.Performance, "📊 Performance");
        AddNavTab(navRow, ArgusPage.Connections, "🔌 Connections");
        AddNavTab(navRow, ArgusPage.Services, "⚙️ Services");
        AddNavTab(navRow, ArgusPage.Startup, "🚀 Startup");
        AddNavTab(navRow, ArgusPage.History, "🕒 History (30d)");
        AddNavTab(navRow, ArgusPage.FileLocks, "🔒 File Locks");
        outer.Children.Add(navRow);

        card.Child = outer;
        return card;
    }

    private void AddNavTab(Panel parent, ArgusPage page, string label)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = label,
            Height = 32,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 6, 2),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => SwitchPage(page);
        _navButtons[page] = btn;
        parent.Children.Add(btn);
    }

    private Grid BuildOverviewStrip()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        for (int i = 0; i < 5; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        AddOverviewMiniCard(grid, 0, "CPU", "CPU", ColorCpu);
        AddOverviewMiniCard(grid, 1, "Memory", "MEMORY", ColorMem);
        AddOverviewMiniCard(grid, 2, "Disk", "DISK I/O", ColorDisk);
        AddOverviewMiniCard(grid, 3, "Network", "NETWORK", ColorNet);
        AddOverviewMiniCard(grid, 4, "GPU", "GPU / HANDLES", ColorGpu);
        return grid;
    }

    private void AddOverviewMiniCard(Grid grid, int col, string key, string title, Color accent)
    {
        var card = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = col < 4 ? new Thickness(0, 0, 8, 0) : new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = $"Open Performance → {title}"
        };

        var stack = new StackPanel();
        var top = new DockPanel();
        top.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(accent)
        });
        var val = new TextBlock
        {
            Text = "0%",
            FontSize = 15,
            FontWeight = FontWeights.ExtraBold,
            Foreground = _textPrimary,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        DockPanel.SetDock(val, Dock.Right);
        top.Children.Add(val);
        stack.Children.Add(top);

        var sub = new TextBlock
        {
            Text = "Sampling...",
            FontSize = 10.5,
            Foreground = _textMuted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 4)
        };
        stack.Children.Add(sub);

        var chart = new Canvas
        {
            Height = 30,
            ClipToBounds = true
        };
        stack.Children.Add(chart);

        card.Child = stack;
        card.MouseLeftButtonUp += (_, _) =>
        {
            _selectedPerfDevice = key switch
            {
                "CPU" => "CPU",
                "Memory" => "Memory",
                "Disk" => _engine.Disks.FirstOrDefault()?.Label ?? "CPU",
                "Network" => _engine.Adapters.FirstOrDefault()?.Id ?? "CPU",
                "GPU" => "GPU",
                _ => "CPU"
            };
            SwitchPage(ArgusPage.Performance);
        };

        _overviewCards[key] = (val, sub, chart);
        Grid.SetColumn(card, col);
        grid.Children.Add(card);
    }

    private void SwitchPage(ArgusPage page)
    {
        _currentPage = page;
        RefreshAllButtonTones();

        _pageHost.Content = page switch
        {
            ArgusPage.Processes => _processesPage ??= BuildProcessesPage(),
            ArgusPage.Performance => _performancePage ??= BuildPerformancePage(),
            ArgusPage.Connections => _connectionsPage ??= BuildConnectionsPage(),
            ArgusPage.Services => _servicesPage ??= BuildServicesPage(),
            ArgusPage.Startup => _startupPage ??= BuildStartupPage(),
            ArgusPage.History => _historyPage ??= BuildHistoryPage(),
            ArgusPage.FileLocks => _fileLocksPage ??= BuildFileLocksPage(),
            _ => _processesPage ??= BuildProcessesPage()
        };

        switch (page)
        {
            case ArgusPage.Connections: _ = RefreshConnectionsAsync(); break;
            case ArgusPage.Services: _ = RefreshServicesAsync(); break;
            case ArgusPage.Startup: _ = RefreshStartupAsync(); break;
            case ArgusPage.History: RenderHistoryView(); break;
            case ArgusPage.Performance:
                if (_lastSnap.Processes.Count > 0) RenderPerformancePage(_lastSnap);
                break;
        }
    }

    private void RefreshAllButtonTones()
    {
        foreach (var kvp in _navButtons)
        {
            SvllThemeEngine.ApplySemanticButtonTint(
                kvp.Value,
                kvp.Key == _currentPage ? ButtonTone.M3Filled : ButtonTone.M3Outlined,
                _isDark);
        }

        foreach (var kvp in _viewModeBtns)
        {
            SvllThemeEngine.ApplySemanticButtonTint(
                kvp.Value,
                kvp.Key == _processViewMode ? ButtonTone.M3Filled : ButtonTone.M3Outlined,
                _isDark);
        }

        foreach (var kvp in _catFilterBtns)
        {
            SvllThemeEngine.ApplySemanticButtonTint(
                kvp.Value,
                kvp.Key == _processCategoryFilter ? ButtonTone.M3Tonal : ButtonTone.M3Outlined,
                _isDark);
        }
    }

    // -------------------------------------------------------------------------
    // PAGE 1: PROCESSES (APPS / TREE / LIST + DETAILS DRAWER + CONTEXT MENU)
    // -------------------------------------------------------------------------

    private UIElement BuildProcessesPage()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Filter Bar
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Table + Drawer
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Action Strip

        // Filter & Mode Bar
        var bar = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var barDock = new DockPanel();
        var rightFilters = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

        // View mode: Apps | Tree | List
        AddViewModeButton(rightFilters, ArgusProcessViewMode.Apps, "Apps");
        AddViewModeButton(rightFilters, ArgusProcessViewMode.Tree, "Tree");
        AddViewModeButton(rightFilters, ArgusProcessViewMode.List, "List");

        rightFilters.Children.Add(new Border { Width = 1, Height = 20, Background = _border, Margin = new Thickness(6, 0, 10, 0) });

        // Category pills
        AddCategoryFilterButton(rightFilters, "All", "All");
        AddCategoryFilterButton(rightFilters, "Apps", "Apps");
        AddCategoryFilterButton(rightFilters, "Background", "Background");
        AddCategoryFilterButton(rightFilters, "Windows", "Windows");
        AddCategoryFilterButton(rightFilters, "Leaks", "⚠ Leaks");

        DockPanel.SetDock(rightFilters, Dock.Right);
        barDock.Children.Add(rightFilters);

        var leftSearch = new StackPanel { Orientation = Orientation.Horizontal };
        _txtProcSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Filter process name, PID, or path (Ctrl+F)...",
            Width = 280,
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 10, 0)
        };
        _txtProcSearch.TextChanged += (_, _) =>
        {
            _processSearchQuery = _txtProcSearch.Text.Trim();
            ApplyProcessFilterAndSort();
        };
        leftSearch.Children.Add(_txtProcSearch);

        _lblSortPausedPill = new TextBlock
        {
            Text = "⏸ Sorting paused on hover",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = _warnFg,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        leftSearch.Children.Add(_lblSortPausedPill);
        barDock.Children.Add(leftSearch);

        bar.Child = barDock;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        // Main Split: Process DataGrid (Left) + Slide-in Details Drawer (Right)
        var bodyGrid = new Grid();
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tableBorder = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4)
        };

        _gridProcesses = CreateStyledGrid();
        _gridProcesses.ItemsSource = _visibleProcesses;
        _gridProcesses.SelectionMode = DataGridSelectionMode.Extended;
        _gridProcesses.Columns.Add(BuildTextColumn("Process / App Name", nameof(ArgusProcessInfo.DisplayNameFormatted), 240));
        _gridProcesses.Columns.Add(BuildTextColumn("Image", nameof(ArgusProcessInfo.ImageName), 145));
        _gridProcesses.Columns.Add(BuildTextColumn("PID", nameof(ArgusProcessInfo.Pid), 68));
        _gridProcesses.Columns.Add(BuildTextColumn("Category", nameof(ArgusProcessInfo.CategoryLabel), 90));
        _gridProcesses.Columns.Add(BuildTextColumn("Status / Leaks", nameof(ArgusProcessInfo.StatusBadge), 128));
        _gridProcesses.Columns.Add(BuildTextColumn("CPU %", nameof(ArgusProcessInfo.CpuFormatted), 72));
        _gridProcesses.Columns.Add(BuildTextColumn("Memory", nameof(ArgusProcessInfo.MemoryFormatted), 95));
        _gridProcesses.Columns.Add(BuildTextColumn("Handles", nameof(ArgusProcessInfo.HandleCount), 78));
        _gridProcesses.Columns.Add(BuildTextColumn("Threads", nameof(ArgusProcessInfo.ThreadCount), 72));
        _gridProcesses.Columns.Add(BuildTextColumn("Priority", nameof(ArgusProcessInfo.PriorityLabel), 96));

        _gridProcesses.MouseEnter += (_, _) =>
        {
            _isHoveringProcessGrid = true;
            if (_lblSortPausedPill != null) _lblSortPausedPill.Visibility = Visibility.Visible;
        };
        _gridProcesses.MouseLeave += (_, _) =>
        {
            _isHoveringProcessGrid = false;
            if (_lblSortPausedPill != null) _lblSortPausedPill.Visibility = Visibility.Collapsed;
        };
        _gridProcesses.SelectionChanged += (_, _) => UpdateProcessDetailsDrawer();
        _gridProcesses.ContextMenu = BuildProcessContextMenu();

        tableBorder.Child = _gridProcesses;
        Grid.SetColumn(tableBorder, 0);
        bodyGrid.Children.Add(tableBorder);

        // Right Process Details Drawer
        _detailsDrawer = BuildProcessDetailsDrawer();
        Grid.SetColumn(_detailsDrawer, 1);
        bodyGrid.Children.Add(_detailsDrawer);

        Grid.SetRow(bodyGrid, 1);
        grid.Children.Add(bodyGrid);

        // Bottom Bar
        var footer = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 8, 0, 0)
        };
        var footDock = new DockPanel();
        var footBtns = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        footBtns.Children.Add(MakeActionBtn("⛔ End Process", ButtonTone.M3DangerFilled, () => ExecuteProcessAction(endTree: false)));
        footBtns.Children.Add(MakeActionBtn("🌳 End Tree", ButtonTone.M3DangerTonal, () => ExecuteProcessAction(endTree: true)));
        footBtns.Children.Add(MakeActionBtn("🌿 Efficiency Mode", ButtonTone.M3Tonal, () => ToggleSelectedEfficiencyMode(true)));
        footBtns.Children.Add(MakeActionBtn("📂 Open Location", ButtonTone.M3Outlined, () => OpenSelectedProcessLocation()));
        DockPanel.SetDock(footBtns, Dock.Right);
        footDock.Children.Add(footBtns);

        _lblProcStatusBar = new TextBlock
        {
            Text = "Sampling live Win32 processes...",
            FontSize = 11.5,
            Foreground = _textMuted,
            VerticalAlignment = VerticalAlignment.Center
        };
        footDock.Children.Add(_lblProcStatusBar);
        footer.Child = footDock;
        Grid.SetRow(footer, 2);
        grid.Children.Add(footer);

        RefreshAllButtonTones();
        return grid;
    }

    private Border BuildProcessDetailsDrawer()
    {
        var drawer = new Border
        {
            Width = 300,
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(8, 0, 0, 0),
            Visibility = Visibility.Collapsed
        };

        var st = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var btnClose = new Wpf.Ui.Controls.Button
        {
            Content = "✕",
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnClose.Click += (_, _) =>
        {
            _selectedPid = -1;
            drawer.Visibility = Visibility.Collapsed;
        };
        DockPanel.SetDock(btnClose, Dock.Right);
        top.Children.Add(btnClose);

        _lblDetailTitle = new TextBlock
        {
            Text = "Process Details",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        top.Children.Add(_lblDetailTitle);
        st.Children.Add(top);

        _lblDetailMeta = new TextBlock
        {
            FontSize = 11.5,
            Foreground = _textMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        st.Children.Add(_lblDetailMeta);

        st.Children.Add(new TextBlock { Text = "CPU Usage History (Last 40 samples)", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(ColorCpu), Margin = new Thickness(0, 4, 0, 2) });
        _canvasDetailCpu = new Canvas { Height = 46, Margin = new Thickness(0, 0, 0, 8), ClipToBounds = true };
        st.Children.Add(new Border { Background = _bgElevated, CornerRadius = new CornerRadius(6), Padding = new Thickness(4), Child = _canvasDetailCpu, Margin = new Thickness(0, 0, 0, 8) });

        st.Children.Add(new TextBlock { Text = "Memory Usage History (MB)", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(ColorMem), Margin = new Thickness(0, 2, 0, 2) });
        _canvasDetailMem = new Canvas { Height = 46, Margin = new Thickness(0, 0, 0, 8), ClipToBounds = true };
        st.Children.Add(new Border { Background = _bgElevated, CornerRadius = new CornerRadius(6), Padding = new Thickness(4), Child = _canvasDetailMem, Margin = new Thickness(0, 0, 0, 8) });

        _lblDetailPath = new TextBlock
        {
            FontSize = 10.5,
            Foreground = _textMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        };
        st.Children.Add(_lblDetailPath);

        var quickWrap = new WrapPanel();
        quickWrap.Children.Add(MakeActionBtn("⏸ Suspend", ButtonTone.M3Outlined, () => ToggleSelectedSuspend(true)));
        quickWrap.Children.Add(MakeActionBtn("▶ Resume", ButtonTone.M3Outlined, () => ToggleSelectedSuspend(false)));
        quickWrap.Children.Add(MakeActionBtn("💾 Dump", ButtonTone.M3Tonal, () => CreateSelectedDump()));
        st.Children.Add(quickWrap);

        drawer.Child = st;
        return drawer;
    }

    private ContextMenu BuildProcessContextMenu()
    {
        var cm = new ContextMenu();

        cm.Items.Add(MakeMenu("⛔ End Selected Process(es)", () => ExecuteProcessAction(endTree: false)));
        cm.Items.Add(MakeMenu("🌳 End Process Tree", () => ExecuteProcessAction(endTree: true)));
        cm.Items.Add(new Separator());
        cm.Items.Add(MakeMenu("🌿 Enable Efficiency Mode (EcoQoS)", () => ToggleSelectedEfficiencyMode(true)));
        cm.Items.Add(MakeMenu("⚡ Disable Efficiency Mode", () => ToggleSelectedEfficiencyMode(false)));
        cm.Items.Add(MakeMenu("⏸ Suspend Process", () => ToggleSelectedSuspend(true)));
        cm.Items.Add(MakeMenu("▶ Resume Process", () => ToggleSelectedSuspend(false)));
        cm.Items.Add(new Separator());

        var prioMenu = new MenuItem { Header = "🎚️ Set Priority" };
        prioMenu.Items.Add(MakeMenu("High", () => SetSelectedPriority(ProcessPriorityClass.High)));
        prioMenu.Items.Add(MakeMenu("Above Normal", () => SetSelectedPriority(ProcessPriorityClass.AboveNormal)));
        prioMenu.Items.Add(MakeMenu("Normal", () => SetSelectedPriority(ProcessPriorityClass.Normal)));
        prioMenu.Items.Add(MakeMenu("Below Normal", () => SetSelectedPriority(ProcessPriorityClass.BelowNormal)));
        prioMenu.Items.Add(MakeMenu("Idle (Low)", () => SetSelectedPriority(ProcessPriorityClass.Idle)));
        cm.Items.Add(prioMenu);

        cm.Items.Add(MakeMenu("💾 Create Crash Dump (.dmp)", () => CreateSelectedDump()));
        cm.Items.Add(MakeMenu("📂 Open File Location", () => OpenSelectedProcessLocation()));
        cm.Items.Add(MakeMenu("📋 Copy PID & Path", () =>
        {
            var sel = GetSelectedProcesses().FirstOrDefault();
            if (sel != null)
                Clipboard.SetText($"{sel.Name} | PID={sel.Pid} | {sel.ExecutablePath ?? sel.ImageName}");
        }));

        return cm;
    }

    // -------------------------------------------------------------------------
    // PAGE 2: PERFORMANCE (DEVICE RAIL + LOGICAL CORES + MEMORY COMPOSITION + DISKS)
    // -------------------------------------------------------------------------

    private UIElement BuildPerformancePage()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left Device Rail
        var railBorder = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 8, 0)
        };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _perfDeviceRail = new StackPanel();
        scroll.Content = _perfDeviceRail;
        railBorder.Child = scroll;
        Grid.SetColumn(railBorder, 0);
        grid.Children.Add(railBorder);

        // Right Detail Area
        var rightScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var rightStack = new StackPanel();

        // Device Title + Mode Switcher
        var hdrCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var hdrDock = new DockPanel();
        _perfViewToggleRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(_perfViewToggleRow, Dock.Right);
        hdrDock.Children.Add(_perfViewToggleRow);

        var titleCol = new StackPanel();
        _lblPerfTitle = new TextBlock { Text = "CPU", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = _textPrimary };
        _lblPerfSub = new TextBlock { Text = "Loading processor telemetry...", FontSize = 12, Foreground = _textMuted, Margin = new Thickness(0, 2, 0, 0) };
        titleCol.Children.Add(_lblPerfTitle);
        titleCol.Children.Add(_lblPerfSub);
        hdrDock.Children.Add(titleCol);
        hdrCard.Child = hdrDock;
        rightStack.Children.Add(hdrCard);

        // Overall 60s Chart Card
        _perfMainChartCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 8)
        };
        _canvasPerfMain = new Canvas { Height = 190, ClipToBounds = true };
        _perfMainChartCard.Child = _canvasPerfMain;
        rightStack.Children.Add(_perfMainChartCard);

        // Logical Processors Grid Card (CPU Logical mode)
        _perfCoresCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed
        };
        _perfCoresWrap = new WrapPanel { Orientation = Orientation.Horizontal };
        _perfCoresCard.Child = _perfCoresWrap;
        rightStack.Children.Add(_perfCoresCard);

        // Memory Composition Stacked Bar Card
        _memCompBarContainer = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed
        };
        _memCompLegend = new StackPanel();
        _memCompBarContainer.Child = _memCompLegend;
        rightStack.Children.Add(_memCompBarContainer);

        // Live Stats & Hardware Specs Grid
        var statsCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14)
        };
        _perfStatsGrid = new Grid();
        _perfStatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _perfStatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _perfStatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statsCard.Child = _perfStatsGrid;
        rightStack.Children.Add(statsCard);

        rightScroll.Content = rightStack;
        Grid.SetColumn(rightScroll, 1);
        grid.Children.Add(rightScroll);

        return grid;
    }

    // -------------------------------------------------------------------------
    // PAGE 3: CONNECTIONS & PORTS
    // -------------------------------------------------------------------------

    private UIElement BuildConnectionsPage()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var bar = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };

        _txtConnSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Search port (e.g. 8086, 443), IP, or process...",
            Width = 280,
            Height = 36,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _txtConnSearch.TextChanged += (_, _) => FilterConnections();
        wrap.Children.Add(_txtConnSearch);

        _cmbConnProto = new ComboBox { Width = 115, Height = 36, SelectedIndex = 0, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "All Proto", "TCP", "UDP" } };
        _cmbConnProto.SelectionChanged += (_, _) => FilterConnections();
        wrap.Children.Add(_cmbConnProto);

        _cmbConnState = new ComboBox { Width = 135, Height = 36, SelectedIndex = 0, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "All States", "Listening", "Connected" } };
        _cmbConnState.SelectionChanged += (_, _) => FilterConnections();
        wrap.Children.Add(_cmbConnState);

        wrap.Children.Add(MakeActionBtn("🔄 Refresh", ButtonTone.M3Tonal, () => _ = RefreshConnectionsAsync()));
        wrap.Children.Add(MakeActionBtn("⛔ Close TCP Socket", ButtonTone.M3DangerTonal, () => CloseSelectedConnection()));
        wrap.Children.Add(MakeActionBtn("🔍 Go to Process", ButtonTone.M3Outlined, () => JumpToSelectedConnectionProcess()));

        bar.Child = wrap;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        var tblCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4)
        };
        _gridConnections = CreateStyledGrid();
        _gridConnections.ItemsSource = _visibleConnections;
        _gridConnections.Columns.Add(BuildTextColumn("Process", nameof(ArgusConnectionInfo.ProcessName), 180));
        _gridConnections.Columns.Add(BuildTextColumn("PID", nameof(ArgusConnectionInfo.Pid), 70));
        _gridConnections.Columns.Add(BuildTextColumn("Proto", nameof(ArgusConnectionInfo.Protocol), 70));
        _gridConnections.Columns.Add(BuildTextColumn("Local Endpoint", nameof(ArgusConnectionInfo.LocalEndpoint), 190));
        _gridConnections.Columns.Add(BuildTextColumn("Remote Endpoint", nameof(ArgusConnectionInfo.RemoteEndpoint), 190));
        _gridConnections.Columns.Add(BuildTextColumn("State", nameof(ArgusConnectionInfo.State), 130));
        _gridConnections.MouseDoubleClick += (_, _) => JumpToSelectedConnectionProcess();
        tblCard.Child = _gridConnections;
        Grid.SetRow(tblCard, 1);
        grid.Children.Add(tblCard);

        var foot = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 8, 0, 0)
        };
        _lblConnStats = new TextBlock { Text = "Active TCP/UDP sockets...", FontSize = 11.5, Foreground = _textMuted };
        foot.Child = _lblConnStats;
        Grid.SetRow(foot, 2);
        grid.Children.Add(foot);

        return grid;
    }

    // -------------------------------------------------------------------------
    // PAGE 4: SERVICES
    // -------------------------------------------------------------------------

    private UIElement BuildServicesPage()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };

        _txtSvcSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Search Windows service name or description...",
            Width = 280,
            Height = 36,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _txtSvcSearch.TextChanged += (_, _) => FilterServices();
        wrap.Children.Add(_txtSvcSearch);

        _cmbSvcStatus = new ComboBox { Width = 140, Height = 36, SelectedIndex = 0, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "All Services", "Running", "Stopped" } };
        _cmbSvcStatus.SelectionChanged += (_, _) => FilterServices();
        wrap.Children.Add(_cmbSvcStatus);

        wrap.Children.Add(MakeActionBtn("🔄 Refresh", ButtonTone.M3Tonal, () => _ = RefreshServicesAsync()));
        wrap.Children.Add(MakeActionBtn("▶ Start", ButtonTone.M3SuccessTonal, () => ExecuteServiceAction("Start")));
        wrap.Children.Add(MakeActionBtn("⏹ Stop", ButtonTone.M3DangerTonal, () => ExecuteServiceAction("Stop")));
        wrap.Children.Add(MakeActionBtn("↻ Restart", ButtonTone.M3Outlined, () => ExecuteServiceAction("Restart")));

        bar.Child = wrap;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        var card = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4)
        };
        _gridServices = CreateStyledGrid();
        _gridServices.ItemsSource = _visibleServices;
        _gridServices.Columns.Add(BuildTextColumn("Display Name", nameof(ArgusServiceInfo.DisplayName), 280));
        _gridServices.Columns.Add(BuildTextColumn("Service Name", nameof(ArgusServiceInfo.ServiceName), 200));
        _gridServices.Columns.Add(BuildTextColumn("Status", nameof(ArgusServiceInfo.Status), 110));
        _gridServices.Columns.Add(BuildTextColumn("Startup Type", nameof(ArgusServiceInfo.StartType), 120));
        card.Child = _gridServices;
        Grid.SetRow(card, 1);
        grid.Children.Add(card);

        return grid;
    }

    // -------------------------------------------------------------------------
    // PAGE 5: STARTUP APPS
    // -------------------------------------------------------------------------

    private UIElement BuildStartupPage()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };

        _txtStartupSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Search startup item, command, or location...",
            Width = 280,
            Height = 36,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _txtStartupSearch.TextChanged += (_, _) => FilterStartup();
        wrap.Children.Add(_txtStartupSearch);

        wrap.Children.Add(MakeActionBtn("🔄 Refresh", ButtonTone.M3Tonal, () => _ = RefreshStartupAsync()));
        wrap.Children.Add(MakeActionBtn("✅ Enable", ButtonTone.M3SuccessTonal, () => ToggleSelectedStartup(true)));
        wrap.Children.Add(MakeActionBtn("⛔ Disable", ButtonTone.M3DangerTonal, () => ToggleSelectedStartup(false)));

        bar.Child = wrap;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        var card = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4)
        };
        _gridStartup = CreateStyledGrid();
        _gridStartup.ItemsSource = _visibleStartup;
        _gridStartup.Columns.Add(BuildTextColumn("Startup Name", nameof(ArgusStartupItem.Name), 200));
        _gridStartup.Columns.Add(BuildTextColumn("Status", nameof(ArgusStartupItem.StatusText), 115));
        _gridStartup.Columns.Add(BuildTextColumn("Location", nameof(ArgusStartupItem.Location), 165));
        _gridStartup.Columns.Add(BuildTextColumn("Command / Path", nameof(ArgusStartupItem.Command), 420));
        card.Child = _gridStartup;
        Grid.SetRow(card, 1);
        grid.Children.Add(card);

        return grid;
    }

    // -------------------------------------------------------------------------
    // PAGE 6: 30-DAY HISTORY INSPECTOR
    // -------------------------------------------------------------------------

    private UIElement BuildHistoryPage()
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
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        wrap.Children.Add(new TextBlock { Text = "Time Horizon:", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _textPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });

        _cmbHistoryRange = new ComboBox { Width = 140, Height = 36, SelectedIndex = 1, Margin = new Thickness(0, 0, 10, 0), ItemsSource = new[] { "Last 1 Hour", "Last 24 Hours", "Last 7 Days", "Last 30 Days" } };
        _cmbHistoryRange.SelectionChanged += (_, _) => RenderHistoryView();
        wrap.Children.Add(_cmbHistoryRange);
        wrap.Children.Add(MakeActionBtn("🔄 Refresh Timeline", ButtonTone.M3Tonal, () => RenderHistoryView()));
        wrap.Children.Add(new TextBlock { Text = "Click any bar on the timeline below to inspect the busiest processes at that moment.", FontSize = 11.5, Foreground = _textMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
        bar.Child = wrap;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        var chartCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 8)
        };
        _canvasHistory = new Canvas { Height = 160, ClipToBounds = true, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        _canvasHistory.MouseLeftButtonUp += OnHistoryChartClicked;
        chartCard.Child = _canvasHistory;
        Grid.SetRow(chartCard, 1);
        grid.Children.Add(chartCard);

        var tableCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10)
        };
        var tblStack = new DockPanel();
        _lblHistoryBucketTitle = new TextBlock { Text = "Busiest Processes Snapshot", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = _textPrimary, Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(_lblHistoryBucketTitle, Dock.Top);
        tblStack.Children.Add(_lblHistoryBucketTitle);

        _gridHistoryTop = CreateStyledGrid();
        _gridHistoryTop.ItemsSource = _historyTopProcs;
        _gridHistoryTop.Columns.Add(BuildTextColumn("Process", nameof(ArgusHistoryTopProcess.Name), 260));
        _gridHistoryTop.Columns.Add(BuildTextColumn("PID", nameof(ArgusHistoryTopProcess.Pid), 85));
        _gridHistoryTop.Columns.Add(BuildTextColumn("CPU %", nameof(ArgusHistoryTopProcess.CpuPercent), 95));
        _gridHistoryTop.Columns.Add(BuildTextColumn("Memory (MB)", nameof(ArgusHistoryTopProcess.MemoryMb), 115));
        tblStack.Children.Add(_gridHistoryTop);
        tableCard.Child = tblStack;
        Grid.SetRow(tableCard, 2);
        grid.Children.Add(tableCard);

        return grid;
    }

    // -------------------------------------------------------------------------
    // PAGE 7: FILE LOCKS (RESTART MANAGER API + DRAG AND DROP)
    // -------------------------------------------------------------------------

    private UIElement BuildFileLocksPage()
    {
        var grid = new Grid { AllowDrop = true };
        grid.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        grid.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                if (_txtLockPath != null) _txtLockPath.Text = files[0];
                _ = ScanFileLocksAsync(files[0]);
            }
        };

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var topCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = "🔒 Who Is Locking This File? (Windows Restart Manager Probe)",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = _textPrimary,
            Margin = new Thickness(0, 0, 0, 4)
        });
        stack.Children.Add(new TextBlock
        {
            Text = "Drag & drop any locked file/folder onto this panel or pick a path below to reveal the processes holding open file handles.",
            FontSize = 11.5,
            Foreground = _textMuted,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _txtLockPath = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = @"Paste or drop file/folder path (e.g. C:\Users\Public\report.xlsx)...",
            Height = 36,
            FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(_txtLockPath, 0);
        row.Children.Add(_txtLockPath);

        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(MakeActionBtn("📁 Browse...", ButtonTone.M3Outlined, () =>
        {
            var dlg = new OpenFileDialog { Title = "Select locked file to inspect" };
            if (dlg.ShowDialog() == true && _txtLockPath != null)
            {
                _txtLockPath.Text = dlg.FileName;
                _ = ScanFileLocksAsync(dlg.FileName);
            }
        }));
        btns.Children.Add(MakeActionBtn("🔍 Check Locks", ButtonTone.M3Filled, () =>
        {
            if (_txtLockPath != null) _ = ScanFileLocksAsync(_txtLockPath.Text.Trim());
        }));
        btns.Children.Add(MakeActionBtn("⛔ Unlock (End Selected)", ButtonTone.M3DangerTonal, () => EndSelectedLockingProcess()));
        Grid.SetColumn(btns, 1);
        row.Children.Add(btns);
        stack.Children.Add(row);

        _lblLockStatus = new TextBlock { Text = "Ready — waiting for file or folder path.", FontSize = 11.5, Foreground = _textMuted, Margin = new Thickness(0, 8, 0, 0) };
        stack.Children.Add(_lblLockStatus);

        topCard.Child = stack;
        Grid.SetRow(topCard, 0);
        grid.Children.Add(topCard);

        var tableCard = new Border
        {
            Background = _bgCard,
            BorderBrush = _border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4)
        };
        _gridFileLocks = CreateStyledGrid();
        _gridFileLocks.ItemsSource = _visibleLocks;
        _gridFileLocks.Columns.Add(BuildTextColumn("Locking Application", nameof(ArgusFileLockInfo.AppName), 220));
        _gridFileLocks.Columns.Add(BuildTextColumn("PID", nameof(ArgusFileLockInfo.Pid), 75));
        _gridFileLocks.Columns.Add(BuildTextColumn("Type", nameof(ArgusFileLockInfo.ApplicationType), 120));
        _gridFileLocks.Columns.Add(BuildTextColumn("Service Short Name", nameof(ArgusFileLockInfo.ServiceName), 150));
        _gridFileLocks.Columns.Add(BuildTextColumn("Executable Path", nameof(ArgusFileLockInfo.ExecutablePath), 350));
        tableCard.Child = _gridFileLocks;
        Grid.SetRow(tableCard, 1);
        grid.Children.Add(tableCard);

        return grid;
    }

    // -------------------------------------------------------------------------
    // LIVE RENDERING (OVERVIEW BAND, PROCESSES, PERFORMANCE)
    // -------------------------------------------------------------------------

    private void RenderSnapshot(ArgusSnapshot snap)
    {
        _lastSnap = snap;
        var perf = snap.Performance;

        // Overview 5-card telemetry strip
        if (_overviewCards.TryGetValue("CPU", out var cCpu))
        {
            cCpu.val.Text = $"{perf.CpuPercent:0.0}%";
            cCpu.sub.Text = $"Kernel {perf.KernelPercent:0.0}% • {perf.LogicalCores} threads";
            DrawSparkline(cCpu.chart, _engine.CpuSeries, 100.0, ColorCpu, _engine.KernelSeries);
        }
        if (_overviewCards.TryGetValue("Memory", out var cMem))
        {
            cMem.val.Text = $"{perf.MemoryPercent:0.0}%";
            cMem.sub.Text = $"{perf.UsedMemoryGb:0.0} / {perf.TotalMemoryGb:0.0} GB";
            DrawSparkline(cMem.chart, _engine.MemorySeries, 100.0, ColorMem);
        }
        if (_overviewCards.TryGetValue("Disk", out var cDisk))
        {
            cDisk.val.Text = $"{perf.TotalDiskActivePercent:0.0}%";
            cDisk.sub.Text = $"{perf.TotalDiskMbPerSec:0.0} MB/s R/W";
            DrawSparkline(cDisk.chart, _engine.DiskSeries, 100.0, ColorDisk);
        }
        if (_overviewCards.TryGetValue("Network", out var cNet))
        {
            cNet.val.Text = $"{perf.TotalNetMbps:0.0} Mbps";
            double netMax = Math.Max(10, _engine.NetworkSeries.DefaultIfEmpty(0).Max() * 1.25);
            cNet.sub.Text = $"{_engine.Adapters.Count(a => a.IsUp)} active adapter(s)";
            DrawSparkline(cNet.chart, _engine.NetworkSeries, netMax, ColorNet);
        }
        if (_overviewCards.TryGetValue("GPU", out var cGpu))
        {
            cGpu.val.Text = perf.HandleCount.ToString("N0");
            cGpu.sub.Text = $"{perf.GpuName} • {perf.ProcessCount} procs";
            DrawSparkline(cGpu.chart, _engine.CpuSeries, 100.0, ColorGpu);
        }

        // Leak alert badge
        if (_leakAlertBanner != null && _lblLeakBannerText != null)
        {
            if (snap.Leaks.Count > 0)
            {
                _leakAlertBanner.Visibility = Visibility.Visible;
                _lblLeakBannerText.Text = $"⚠ {snap.Leaks.Count} Resource Leak Alert(s)";
            }
            else
            {
                _leakAlertBanner.Visibility = Visibility.Collapsed;
            }
        }

        if (_currentPage == ArgusPage.Processes)
        {
            ApplyProcessFilterAndSort();
            UpdateProcessDetailsDrawer();
            if (_lblProcStatusBar != null)
            {
                TimeSpan up = TimeSpan.FromSeconds(perf.UptimeSeconds);
                _lblProcStatusBar.Text =
                    $"Processes: {perf.ProcessCount}  |  Threads: {perf.ThreadCount:N0}  |  Handles: {perf.HandleCount:N0}  |  Commit: {perf.CommittedGb:0.0}/{perf.CommitLimitGb:0.0} GB  |  Uptime: {(int)up.TotalDays}d {up.Hours:D2}:{up.Minutes:D2}:{up.Seconds:D2}";
            }
        }
        else if (_currentPage == ArgusPage.Performance)
        {
            RenderPerformancePage(snap);
        }
    }

    private void ApplyProcessFilterAndSort()
    {
        if (_gridProcesses == null || _isHoveringProcessGrid) return;

        IEnumerable<ArgusProcessInfo> source = _lastSnap.Processes;
        if (_processViewMode == ArgusProcessViewMode.Apps)
        {
            source = ArgusEngine.GroupProcessesByApplication(_lastSnap.Processes);
        }
        else if (_processViewMode == ArgusProcessViewMode.Tree)
        {
            source = ArgusEngine.BuildProcessTreeOrder(_lastSnap.Processes);
        }

        source = _processCategoryFilter switch
        {
            "Apps" => source.Where(p => p.Category == ArgusProcessCategory.Apps),
            "Background" => source.Where(p => p.Category == ArgusProcessCategory.Background),
            "Windows" => source.Where(p => p.Category == ArgusProcessCategory.Windows),
            "Leaks" => source.Where(p => p.LeakKind != ArgusLeakKind.None),
            _ => source
        };

        if (!string.IsNullOrEmpty(_processSearchQuery))
        {
            string q = _processSearchQuery;
            source = source.Where(p =>
                p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.ImageName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Pid.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.ExecutablePath?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (_processViewMode != ArgusProcessViewMode.Tree)
        {
            source = source
                .OrderByDescending(p => p.CpuPercent)
                .ThenByDescending(p => p.MemoryMb)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase);
        }

        var selectedPids = _gridProcesses.SelectedItems.OfType<ArgusProcessInfo>().Select(x => x.Pid).ToHashSet();
        var nextRows = source.ToList();

        _visibleProcesses.Clear();
        foreach (var item in nextRows)
        {
            _visibleProcesses.Add(item);
        }

        if (selectedPids.Count > 0)
        {
            foreach (var row in nextRows.Where(r => selectedPids.Contains(r.Pid)))
            {
                _gridProcesses.SelectedItems.Add(row);
            }
        }
    }

    private void UpdateProcessDetailsDrawer()
    {
        if (_detailsDrawer == null || _gridProcesses == null) return;
        var sel = _gridProcesses.SelectedItems.OfType<ArgusProcessInfo>().FirstOrDefault();
        if (sel == null)
        {
            if (_selectedPid < 0) _detailsDrawer.Visibility = Visibility.Collapsed;
            return;
        }

        _selectedPid = sel.Pid;
        _detailsDrawer.Visibility = Visibility.Visible;

        if (_lblDetailTitle != null) _lblDetailTitle.Text = sel.Name;
        if (_lblDetailMeta != null)
        {
            _lblDetailMeta.Text =
                $"PID: {sel.Pid}  •  Parent PID: {sel.ParentPid}\n" +
                $"CPU: {sel.CpuPercent:0.0}%  •  RAM: {sel.MemoryMb:N1} MB (Private {sel.PrivateMb:N1} MB)\n" +
                $"Threads: {sel.ThreadCount}  •  Handles: {sel.HandleCount:N0}  •  Priority: {sel.PriorityLabel}";
        }
        if (_lblDetailPath != null)
        {
            _lblDetailPath.Text = $"Image: {sel.ExecutablePath ?? sel.ImageName}";
        }

        var (cpuHist, memHist) = _engine.GetProcessTrends(sel.Pid);
        if (_canvasDetailCpu != null) DrawSparkline(_canvasDetailCpu, cpuHist, 100.0, ColorCpu);
        if (_canvasDetailMem != null)
        {
            double maxM = Math.Max(16, memHist.DefaultIfEmpty(16).Max() * 1.25);
            DrawSparkline(_canvasDetailMem, memHist, maxM, ColorMem);
        }
    }

    private void RenderPerformancePage(ArgusSnapshot snap)
    {
        if (_perfDeviceRail == null || _perfStatsGrid == null || _canvasPerfMain == null || _lblPerfTitle == null || _lblPerfSub == null)
            return;

        var perf = snap.Performance;

        // Build left device rail items dynamically
        _perfDeviceRail.Children.Clear();
        AddPerfRailItem("CPU", "CPU", $"{perf.CpuPercent:0.0}%", perf.CpuName, ColorCpu);
        AddPerfRailItem("Memory", "Memory", $"{perf.MemoryPercent:0.0}%", $"{perf.UsedMemoryGb:0.0} / {perf.TotalMemoryGb:0.0} GB", ColorMem);

        foreach (var disk in _engine.Disks)
            AddPerfRailItem(disk.Label, disk.Label, $"{disk.ActivePercent:0.0}%", disk.Model, ColorDisk);

        foreach (var nic in _engine.Adapters.Take(6))
            AddPerfRailItem(nic.Id, nic.Name, $"{(nic.RxKbps + nic.TxKbps) / 1000.0:0.1} Mbps", nic.IpAddress, ColorNet);

        AddPerfRailItem("GPU", "GPU", $"{perf.GpuName}", $"{perf.GpuVramTotalMb:0} MB VRAM", ColorGpu);

        // Configure toggle buttons on right header
        _perfViewToggleRow!.Children.Clear();
        _perfCoresCard!.Visibility = Visibility.Collapsed;
        _memCompBarContainer!.Visibility = Visibility.Collapsed;
        _perfMainChartCard!.Visibility = Visibility.Visible;
        _perfStatsGrid.Children.Clear();

        if (_selectedPerfDevice == "CPU")
        {
            _lblPerfTitle.Text = $"CPU  —  {perf.CpuPercent:0.0}%";
            _lblPerfSub.Text = perf.CpuName;

            var btnOverall = MakeActionBtn("Overall Graph", _showCpuLogicalCores ? ButtonTone.M3Outlined : ButtonTone.M3Filled, () =>
            {
                _showCpuLogicalCores = false;
                RenderPerformancePage(_lastSnap);
            });
            var btnLogical = MakeActionBtn($"Logical Cores ({perf.LogicalCores})", _showCpuLogicalCores ? ButtonTone.M3Filled : ButtonTone.M3Outlined, () =>
            {
                _showCpuLogicalCores = true;
                RenderPerformancePage(_lastSnap);
            });
            _perfViewToggleRow.Children.Add(btnOverall);
            _perfViewToggleRow.Children.Add(btnLogical);

            if (_showCpuLogicalCores)
            {
                _perfMainChartCard.Visibility = Visibility.Collapsed;
                _perfCoresCard.Visibility = Visibility.Visible;
                RenderLogicalCoresGrid(perf);
            }
            else
            {
                DrawSparkline(_canvasPerfMain, _engine.CpuSeries, 100.0, ColorCpu, _engine.KernelSeries);
            }

            AddPerfStatTile(0, 0, "Utilization", $"{perf.CpuPercent:0.0}%");
            AddPerfStatTile(0, 1, "Kernel Times", $"{perf.KernelPercent:0.0}%");
            AddPerfStatTile(0, 2, "Base Speed", perf.CpuBaseMhz > 0 ? $"{perf.CpuBaseMhz / 1000.0:0.2} GHz" : "Auto");
            AddPerfStatTile(1, 0, "Physical Cores / Threads", $"{perf.PhysicalCores} Cores / {perf.LogicalCores} Logical");
            AddPerfStatTile(1, 1, "Processes / Threads", $"{perf.ProcessCount} / {perf.ThreadCount:N0}");
            AddPerfStatTile(1, 2, "Total Handles", perf.HandleCount.ToString("N0"));
        }
        else if (_selectedPerfDevice == "Memory")
        {
            _lblPerfTitle.Text = $"Memory  —  {perf.UsedMemoryGb:0.1} / {perf.TotalMemoryGb:0.1} GB ({perf.MemoryPercent:0.0}%)";
            _lblPerfSub.Text = "Physical Memory Composition (In Use • Modified • Standby • Free)";
            DrawSparkline(_canvasPerfMain, _engine.MemorySeries, 100.0, ColorMem);

            _memCompBarContainer.Visibility = Visibility.Visible;
            RenderMemoryCompositionBar(perf);

            AddPerfStatTile(0, 0, "In Use", $"{perf.UsedMemoryGb:0.2} GB");
            AddPerfStatTile(0, 1, "Available", $"{perf.AvailableMemoryGb:0.2} GB");
            AddPerfStatTile(0, 2, "Committed", $"{perf.CommittedGb:0.1} / {perf.CommitLimitGb:0.1} GB");
            AddPerfStatTile(1, 0, "Standby / Cached", $"{perf.StandbyGb:0.2} GB");
            AddPerfStatTile(1, 1, "Paged Pool", $"{perf.PagedPoolMb:N0} MB");
            AddPerfStatTile(1, 2, "Non-Paged Pool", $"{perf.NonPagedPoolMb:N0} MB");
        }
        else if (_engine.Disks.Any(d => d.Label == _selectedPerfDevice))
        {
            var disk = _engine.Disks.First(d => d.Label == _selectedPerfDevice);
            _lblPerfTitle.Text = $"{disk.Label}  —  {disk.ActivePercent:0.0}% Active";
            _lblPerfSub.Text = $"{disk.Model} ({disk.InterfaceType})";
            DrawSparkline(_canvasPerfMain, disk.ActiveHistory, 100.0, ColorDisk);

            var btnSerial = MakeActionBtn(_serialRevealed ? "Hide Serial" : "Show Serial", ButtonTone.M3Outlined, () =>
            {
                _serialRevealed = !_serialRevealed;
                RenderPerformancePage(_lastSnap);
            });
            _perfViewToggleRow.Children.Add(btnSerial);

            AddPerfStatTile(0, 0, "Read Speed", $"{disk.ReadKbPerSec / 1024.0:0.2} MB/s");
            AddPerfStatTile(0, 1, "Write Speed", $"{disk.WriteKbPerSec / 1024.0:0.2} MB/s");
            AddPerfStatTile(0, 2, "Health Status (SMART)", disk.HealthStatus);
            AddPerfStatTile(1, 0, "Capacity / Volumes", $"{disk.CapacityGb:0.1} GB ({disk.Volumes})");
            AddPerfStatTile(1, 1, "Interface", disk.InterfaceType);
            AddPerfStatTile(1, 2, "Serial Number", _serialRevealed ? (string.IsNullOrEmpty(disk.SerialNumber) ? "N/A" : disk.SerialNumber) : "Hidden (click Show)");
        }
        else if (_engine.Adapters.Any(a => a.Id == _selectedPerfDevice))
        {
            var nic = _engine.Adapters.First(a => a.Id == _selectedPerfDevice);
            _lblPerfTitle.Text = $"{nic.Name}  —  RX {nic.RxKbps:0.0} kbps  |  TX {nic.TxKbps:0.0} kbps";
            _lblPerfSub.Text = nic.Description;
            double maxVal = Math.Max(1.0, Math.Max(nic.RxHistory.DefaultIfEmpty(0).Max(), nic.TxHistory.DefaultIfEmpty(0).Max()) * 1.25);
            DrawSparkline(_canvasPerfMain, nic.RxHistory, maxVal, ColorNet, nic.TxHistory);

            AddPerfStatTile(0, 0, "Receive (RX)", $"{nic.RxKbps / 1000.0:0.2} Mbps ({nic.RxKbps:0} kbps)");
            AddPerfStatTile(0, 1, "Send (TX)", $"{nic.TxKbps / 1000.0:0.2} Mbps ({nic.TxKbps:0} kbps)");
            AddPerfStatTile(0, 2, "Link Speed", nic.LinkSpeedMbps > 0 ? $"{nic.LinkSpeedMbps} Mbps" : "Disconnected");
            AddPerfStatTile(1, 0, "IPv4 Address", nic.IpAddress);
            AddPerfStatTile(1, 1, "MAC Address", nic.MacAddress);
            AddPerfStatTile(1, 2, "Adapter Status", nic.IsUp ? "Connected" : "Media Disconnected");
        }
        else
        {
            _lblPerfTitle.Text = $"GPU  —  {perf.GpuName}";
            _lblPerfSub.Text = $"Adapter Dedicated RAM: {perf.GpuVramTotalMb:0} MB";
            DrawSparkline(_canvasPerfMain, _engine.GpuSeries, 100.0, ColorGpu);

            AddPerfStatTile(0, 0, "Display Adapter", perf.GpuName);
            AddPerfStatTile(0, 1, "Dedicated Video Memory", $"{perf.GpuVramTotalMb:N0} MB");
            AddPerfStatTile(0, 2, "Active Processes", perf.ProcessCount.ToString("N0"));
        }
    }

    private void AddPerfRailItem(string key, string title, string metric, string sub, Color accent)
    {
        bool selected = _selectedPerfDevice == key;
        var card = new Border
        {
            Background = selected ? _bgElevated : _bgCard,
            BorderBrush = selected ? new SolidColorBrush(accent) : _border,
            BorderThickness = new Thickness(selected ? 1.5 : 1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand
        };
        var st = new StackPanel();
        var top = new DockPanel();
        var val = new TextBlock { Text = metric, FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(accent) };
        DockPanel.SetDock(val, Dock.Right);
        top.Children.Add(val);
        top.Children.Add(new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = _textPrimary, TextTrimming = TextTrimming.CharacterEllipsis });
        st.Children.Add(top);
        st.Children.Add(new TextBlock { Text = sub, FontSize = 10, Foreground = _textMuted, TextTrimming = TextTrimming.CharacterEllipsis });
        card.Child = st;
        card.MouseLeftButtonUp += (_, _) =>
        {
            _selectedPerfDevice = key;
            RenderPerformancePage(_lastSnap);
        };
        _perfDeviceRail!.Children.Add(card);
    }

    private void RenderLogicalCoresGrid(ArgusSystemPerformance perf)
    {
        _perfCoresWrap!.Children.Clear();
        int count = perf.PerCoreCpuPercent.Length;
        for (int i = 0; i < count; i++)
        {
            double val = perf.PerCoreCpuPercent[i];
            Color coreColor = i < perf.PhysicalCores ? ColorCpu : ColorECore;
            var box = new Border
            {
                Width = 118,
                Height = 68,
                Background = _bgElevated,
                BorderBrush = _border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 6, 6)
            };
            var st = new StackPanel();
            var hdr = new DockPanel();
            hdr.Children.Add(new TextBlock { Text = $"CPU {i}", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = _textMuted });
            var pct = new TextBlock { Text = $"{val:0.0}%", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = _textPrimary, HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(pct, Dock.Right);
            hdr.Children.Add(pct);
            st.Children.Add(hdr);

            var c = new Canvas { Height = 38, ClipToBounds = true, Margin = new Thickness(0, 2, 0, 0) };
            double[] series = i < _engine.CoreSeriesHistory.Count ? _engine.CoreSeriesHistory[i] : [];
            DrawSparkline(c, series, 100.0, coreColor);
            st.Children.Add(c);
            box.Child = st;
            _perfCoresWrap.Children.Add(box);
        }
    }

    private void RenderMemoryCompositionBar(ArgusSystemPerformance perf)
    {
        _memCompLegend!.Children.Clear();
        _memCompLegend.Children.Add(new TextBlock { Text = "Physical Memory Composition Bar", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = _textPrimary, Margin = new Thickness(0, 0, 0, 6) });

        double total = Math.Max(0.1, perf.TotalMemoryGb);
        var barGrid = new Grid { Height = 20, Margin = new Thickness(0, 0, 0, 8) };
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, perf.UsedMemoryGb / total), GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, perf.ModifiedGb / total), GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, perf.StandbyGb / total), GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, perf.FreeGb / total), GridUnitType.Star) });

        AddMemSeg(barGrid, 0, ColorMem, $"In Use: {perf.UsedMemoryGb:0.1} GB");
        AddMemSeg(barGrid, 1, ColorDisk, $"Modified: {perf.ModifiedGb:0.2} GB");
        AddMemSeg(barGrid, 2, ColorCpu, $"Standby: {perf.StandbyGb:0.1} GB");
        AddMemSeg(barGrid, 3, Color.FromRgb(148, 163, 184), $"Free: {perf.FreeGb:0.1} GB");
        _memCompLegend.Children.Add(barGrid);

        var leg = new WrapPanel();
        AddMemSwatch(leg, ColorMem, $"In Use ({perf.UsedMemoryGb:0.1} GB)");
        AddMemSwatch(leg, ColorDisk, $"Modified ({perf.ModifiedGb:0.2} GB)");
        AddMemSwatch(leg, ColorCpu, $"Standby ({perf.StandbyGb:0.1} GB)");
        AddMemSwatch(leg, Color.FromRgb(148, 163, 184), $"Free ({perf.FreeGb:0.1} GB)");
        _memCompLegend.Children.Add(leg);
    }

    private static void AddMemSeg(Grid g, int col, Color c, string tip)
    {
        var b = new Border { Background = new SolidColorBrush(c), ToolTip = tip, Margin = new Thickness(0, 0, 1, 0) };
        Grid.SetColumn(b, col);
        g.Children.Add(b);
    }

    private void AddMemSwatch(WrapPanel panel, Color c, string text)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0) };
        sp.Children.Add(new Border { Width = 10, Height = 10, Background = new SolidColorBrush(c), CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = text, FontSize = 11, Foreground = _textMuted, VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(sp);
    }

    private void AddPerfStatTile(int row, int col, string label, string value)
    {
        while (_perfStatsGrid!.RowDefinitions.Count <= row)
            _perfStatsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 10) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 10.5, Foreground = _textMuted });
        sp.Children.Add(new TextBlock { Text = value, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = _textPrimary, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetRow(sp, row);
        Grid.SetColumn(sp, col);
        _perfStatsGrid.Children.Add(sp);
    }

    // -------------------------------------------------------------------------
    // ASYNC DATA REFRESHERS (CONNECTIONS, SERVICES, STARTUP, HISTORY, LOCKS)
    // -------------------------------------------------------------------------

    private async Task RefreshConnectionsAsync()
    {
        _allConnections = await Task.Run(ArgusEngine.QueryActiveConnections);
        FilterConnections();
    }

    private void FilterConnections()
    {
        string q = _txtConnSearch?.Text.Trim() ?? "";
        string proto = _cmbConnProto?.SelectedItem as string ?? "All Proto";
        string state = _cmbConnState?.SelectedItem as string ?? "All States";

        IEnumerable<ArgusConnectionInfo> rows = _allConnections;
        if (proto != "All Proto") rows = rows.Where(r => r.Protocol.Equals(proto, StringComparison.OrdinalIgnoreCase));
        if (state == "Listening") rows = rows.Where(r => r.State.Contains("LISTEN", StringComparison.OrdinalIgnoreCase) || r.Protocol == "UDP");
        else if (state == "Connected") rows = rows.Where(r => r.State.Equals("ESTABLISHED", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrEmpty(q))
        {
            rows = rows.Where(r =>
                r.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.LocalEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.RemoteEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Pid.ToString() == q);
        }

        _visibleConnections.Clear();
        foreach (var r in rows.Take(1200)) _visibleConnections.Add(r);

        if (_lblConnStats != null)
            _lblConnStats.Text = $"Showing {_visibleConnections.Count} of {_allConnections.Count} active TCP/UDP endpoints (Double-click row to inspect owning process).";
    }

    private async Task RefreshServicesAsync()
    {
        _allServices = await Task.Run(ArgusEngine.QueryServices);
        FilterServices();
    }

    private void FilterServices()
    {
        string q = _txtSvcSearch?.Text.Trim() ?? "";
        string st = _cmbSvcStatus?.SelectedItem as string ?? "All Services";
        IEnumerable<ArgusServiceInfo> rows = _allServices;
        if (st != "All Services") rows = rows.Where(s => s.Status.Equals(st, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(q))
        {
            rows = rows.Where(s =>
                s.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.ServiceName.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        _visibleServices.Clear();
        foreach (var s in rows) _visibleServices.Add(s);
    }

    private async Task RefreshStartupAsync()
    {
        _allStartup = await Task.Run(ArgusEngine.QueryStartupItems);
        FilterStartup();
    }

    private void FilterStartup()
    {
        string q = _txtStartupSearch?.Text.Trim() ?? "";
        IEnumerable<ArgusStartupItem> rows = _allStartup;
        if (!string.IsNullOrEmpty(q))
        {
            rows = rows.Where(s =>
                s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Command.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Location.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        _visibleStartup.Clear();
        foreach (var s in rows) _visibleStartup.Add(s);
    }

    private void RenderHistoryView()
    {
        if (_canvasHistory == null || _cmbHistoryRange == null) return;
        TimeSpan span = _cmbHistoryRange.SelectedIndex switch
        {
            0 => TimeSpan.FromHours(1),
            2 => TimeSpan.FromDays(7),
            3 => TimeSpan.FromDays(30),
            _ => TimeSpan.FromHours(24)
        };

        _renderedBuckets = _engine.GetHistoryBuckets(span);
        _canvasHistory.Children.Clear();

        double w = _canvasHistory.ActualWidth > 40 ? _canvasHistory.ActualWidth : 780;
        double h = 148;
        if (_renderedBuckets.Count == 0)
        {
            var txt = new TextBlock { Text = "History collector running — minute-level telemetry buckets appear within 60 seconds and persist for 30 days.", FontSize = 12, Foreground = _textMuted };
            Canvas.SetLeft(txt, 16);
            Canvas.SetTop(txt, 58);
            _canvasHistory.Children.Add(txt);
            return;
        }

        int n = Math.Min(_renderedBuckets.Count, 120);
        var slice = _renderedBuckets.Skip(_renderedBuckets.Count - n).ToList();
        _renderedBuckets = slice;
        double barW = Math.Max(4, w / Math.Max(1, n));

        for (int i = 0; i < slice.Count; i++)
        {
            double pct = Math.Clamp(slice[i].CpuPercent, 4, 100);
            double bh = (pct / 100.0) * (h - 14);
            var rect = new Rectangle
            {
                Width = Math.Max(2, barW - 2),
                Height = bh,
                Fill = new SolidColorBrush(ColorCpu),
                RadiusX = 2,
                RadiusY = 2,
                ToolTip = $"{slice[i].TimestampUtc.ToLocalTime():g}\nCPU: {slice[i].CpuPercent:0.0}% • RAM: {slice[i].MemoryPercent:0.0}%"
            };
            Canvas.SetLeft(rect, i * barW);
            Canvas.SetTop(rect, h - bh);
            _canvasHistory.Children.Add(rect);
        }

        SelectHistoryBucket(slice[^1]);
    }

    private void OnHistoryChartClicked(object sender, MouseButtonEventArgs e)
    {
        if (_canvasHistory == null || _renderedBuckets.Count == 0) return;
        double w = _canvasHistory.ActualWidth > 40 ? _canvasHistory.ActualWidth : 780;
        double x = e.GetPosition(_canvasHistory).X;
        int idx = Math.Clamp((int)(x / (w / _renderedBuckets.Count)), 0, _renderedBuckets.Count - 1);
        SelectHistoryBucket(_renderedBuckets[idx]);
    }

    private void SelectHistoryBucket(ArgusHistoryBucket bucket)
    {
        if (_lblHistoryBucketTitle != null)
            _lblHistoryBucketTitle.Text = $"Busiest Processes at {bucket.TimestampUtc.ToLocalTime():yyyy-MM-dd HH:mm}  (System CPU {bucket.CpuPercent:0.0}% • RAM {bucket.MemoryPercent:0.0}%)";

        _historyTopProcs.Clear();
        foreach (var p in bucket.TopProcesses)
            _historyTopProcs.Add(p);
    }

    private async Task ScanFileLocksAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (_lblLockStatus != null) _lblLockStatus.Text = $"Scanning handles for: {path}...";
        var locks = await Task.Run(() => ArgusEngine.FindLockingProcesses(path));
        _visibleLocks.Clear();
        foreach (var l in locks) _visibleLocks.Add(l);
        if (_lblLockStatus != null)
        {
            _lblLockStatus.Text = locks.Count == 0
                ? "No active process file locks reported by Windows Restart Manager."
                : $"Found {locks.Count} process(es) currently locking this file/directory.";
        }
    }

    // -------------------------------------------------------------------------
    // INTERACTIVE ACTIONS
    // -------------------------------------------------------------------------

    private List<ArgusProcessInfo> GetSelectedProcesses() =>
        _gridProcesses?.SelectedItems.OfType<ArgusProcessInfo>().ToList() ?? [];

    private IEnumerable<int> ExpandSelectedPids() =>
        GetSelectedProcesses().SelectMany(p => p.MemberPids.Count > 0 ? p.MemberPids : [p.Pid]).Distinct();

    private void ExecuteProcessAction(bool endTree)
    {
        var pids = ExpandSelectedPids().ToList();
        if (pids.Count == 0) return;
        if (MessageBox.Show($"End {pids.Count} selected process(es){(endTree ? " and child trees" : "")}?",
                "Confirm End Task", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var res = ArgusEngine.EndProcesses(pids, endTree);
        MessageBox.Show(res.message, "Argus Process Controller", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ToggleSelectedEfficiencyMode(bool enable)
    {
        var pids = ExpandSelectedPids().ToList();
        if (pids.Count == 0) return;
        var res = _engine.SetEfficiencyMode(pids, enable);
        MessageBox.Show(res.message, "Efficiency Mode (EcoQoS)", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ToggleSelectedSuspend(bool suspend)
    {
        var sel = GetSelectedProcesses().FirstOrDefault();
        if (sel == null) return;
        var res = _engine.SetProcessSuspended(sel.Pid, suspend);
        MessageBox.Show(res.message, "Process Execution State", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void SetSelectedPriority(ProcessPriorityClass prio)
    {
        var pids = ExpandSelectedPids().ToList();
        if (pids.Count == 0) return;
        var res = ArgusEngine.SetProcessPriority(pids, prio);
        MessageBox.Show(res.message, "Process Priority", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void CreateSelectedDump()
    {
        var sel = GetSelectedProcesses().FirstOrDefault();
        if (sel == null) return;
        var (ok, pathOrErr) = ArgusEngine.CreateMiniDump(sel.Pid, sel.Name);
        MessageBox.Show(ok ? $"Memory dump saved:\n{pathOrErr}" : pathOrErr, "Create Memory Dump", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void OpenSelectedProcessLocation()
    {
        var sel = GetSelectedProcesses().FirstOrDefault();
        if (sel == null || string.IsNullOrEmpty(sel.ExecutablePath) || !File.Exists(sel.ExecutablePath))
        {
            MessageBox.Show("Executable path unavailable for selected system process.", "File Location", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Process.Start("explorer.exe", $"/select,\"{sel.ExecutablePath}\"");
    }

    private void JumpToSelectedConnectionProcess()
    {
        if (_gridConnections?.SelectedItem is not ArgusConnectionInfo conn || conn.Pid <= 0) return;
        _selectedPid = conn.Pid;
        _processSearchQuery = conn.Pid.ToString();
        SwitchPage(ArgusPage.Processes);
        if (_txtProcSearch != null) _txtProcSearch.Text = conn.Pid.ToString();
    }

    private void CloseSelectedConnection()
    {
        if (_gridConnections?.SelectedItem is not ArgusConnectionInfo conn) return;
        var res = ArgusEngine.CloseTcpConnection(conn);
        MessageBox.Show(res.message, "Close Socket", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        _ = RefreshConnectionsAsync();
    }

    private void ExecuteServiceAction(string action)
    {
        if (_gridServices?.SelectedItem is not ArgusServiceInfo svc) return;
        var res = ArgusEngine.ControlService(svc.ServiceName, action);
        MessageBox.Show(res.message, "Windows Services", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        _ = RefreshServicesAsync();
    }

    private void ToggleSelectedStartup(bool enable)
    {
        if (_gridStartup?.SelectedItem is not ArgusStartupItem item) return;
        var res = ArgusEngine.ToggleStartupItem(item, enable);
        MessageBox.Show(res.message, "Startup Apps", MessageBoxButton.OK, res.ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        _ = RefreshStartupAsync();
    }

    private void EndSelectedLockingProcess()
    {
        if (_gridFileLocks?.SelectedItem is not ArgusFileLockInfo info) return;
        if (MessageBox.Show($"End locking process {info.AppName} (PID {info.Pid})?", "Release File Lock", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        ArgusEngine.EndProcesses([info.Pid], entireTree: false);
        if (_txtLockPath != null) _ = ScanFileLocksAsync(_txtLockPath.Text.Trim());
    }

    private void ShowRunNewTaskDialog()
    {
        var dlg = new Window
        {
            Title = "Argus — Run New Task",
            Width = 440,
            Height = 210,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            ResizeMode = ResizeMode.NoResize,
            Background = _bgCard
        };
        var st = new StackPanel { Margin = new Thickness(16) };
        st.Children.Add(new TextBlock { Text = "Open program, folder, or command (e.g. cmd, powershell, wt):", FontSize = 12, Foreground = _textPrimary, Margin = new Thickness(0, 0, 0, 8) });
        var txt = new Wpf.Ui.Controls.TextBox { Text = "wt", Height = 36, FontSize = 12.5, Margin = new Thickness(0, 0, 0, 10) };
        st.Children.Add(txt);
        var chkAdmin = new CheckBox { Content = "Create this task with administrative privileges", Foreground = _textPrimary, Margin = new Thickness(0, 0, 0, 12) };
        st.Children.Add(chkAdmin);
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btnRow.Children.Add(MakeActionBtn("Run Task", ButtonTone.M3Filled, () =>
        {
            try
            {
                var psi = new ProcessStartInfo { FileName = txt.Text.Trim(), UseShellExecute = true };
                if (chkAdmin.IsChecked == true) psi.Verb = "runas";
                Process.Start(psi);
                dlg.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Run Task", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }));
        btnRow.Children.Add(MakeActionBtn("Cancel", ButtonTone.M3Outlined, () => dlg.Close()));
        st.Children.Add(btnRow);
        dlg.Content = st;
        dlg.ShowDialog();
    }

    private static void RestartWindowsExplorer()
    {
        if (MessageBox.Show("Restart Windows Explorer shell now?", "Restart Explorer", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            try { p.Kill(); } catch { }
            finally { p.Dispose(); }
        }
        Process.Start(new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = true });
    }

    // -------------------------------------------------------------------------
    // CANVAS & UI BUILDER HELPERS
    // -------------------------------------------------------------------------

    private void DrawSparkline(Canvas canvas, IReadOnlyList<double> values, double maxY, Color primaryColor, IReadOnlyList<double>? secondary = null)
    {
        canvas.Children.Clear();
        double w = canvas.ActualWidth > 20 ? canvas.ActualWidth : (double.IsNaN(canvas.Width) ? 220 : canvas.Width);
        double h = canvas.ActualHeight > 10 ? canvas.ActualHeight : (double.IsNaN(canvas.Height) ? 40 : canvas.Height);
        if (values.Count < 2 || w <= 0 || h <= 0) return;

        double safeMax = Math.Max(0.1, maxY);
        int count = values.Count;
        double stepX = w / Math.Max(1, count - 1);

        var linePts = new PointCollection(count);
        var fillPts = new PointCollection(count + 2) { new Point(0, h) };

        for (int i = 0; i < count; i++)
        {
            double x = i * stepX;
            double y = h - Math.Clamp(values[i] / safeMax, 0, 1) * (h - 4) - 2;
            var pt = new Point(x, y);
            linePts.Add(pt);
            fillPts.Add(pt);
        }
        fillPts.Add(new Point((count - 1) * stepX, h));

        var fillColor = Color.FromArgb(42, primaryColor.R, primaryColor.G, primaryColor.B);
        canvas.Children.Add(new Polygon { Points = fillPts, Fill = new SolidColorBrush(fillColor) });
        canvas.Children.Add(new Polyline { Points = linePts, Stroke = new SolidColorBrush(primaryColor), StrokeThickness = 1.8 });

        if (secondary != null && secondary.Count >= 2)
        {
            int sCount = secondary.Count;
            double sStep = w / Math.Max(1, sCount - 1);
            var secPts = new PointCollection(sCount);
            for (int i = 0; i < sCount; i++)
            {
                double x = i * sStep;
                double y = h - Math.Clamp(secondary[i] / safeMax, 0, 1) * (h - 4) - 2;
                secPts.Add(new Point(x, y));
            }
            var secColor = Color.FromArgb(190, primaryColor.R, (byte)(primaryColor.G * 0.65), (byte)(primaryColor.B * 0.65));
            canvas.Children.Add(new Polyline { Points = secPts, Stroke = new SolidColorBrush(secColor), StrokeThickness = 1.2, StrokeDashArray = [3, 2] });
        }
    }

    private void AddViewModeButton(Panel parent, ArgusProcessViewMode mode, string label)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = label,
            Height = 30,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) =>
        {
            _processViewMode = mode;
            RefreshAllButtonTones();
            ApplyProcessFilterAndSort();
        };
        _viewModeBtns[mode] = btn;
        parent.Children.Add(btn);
    }

    private void AddCategoryFilterButton(Panel parent, string key, string label)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = label,
            Height = 30,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => SetCategoryFilter(key);
        _catFilterBtns[key] = btn;
        parent.Children.Add(btn);
    }

    private void SetCategoryFilter(string key)
    {
        _processCategoryFilter = key;
        RefreshAllButtonTones();
        ApplyProcessFilterAndSort();
    }

    private Wpf.Ui.Controls.Button MakeActionBtn(string text, ButtonTone tone, Action onClick)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = text,
            Height = 32,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btn, tone, _isDark);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static MenuItem MakeMenu(string text, Action onClick)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => onClick();
        return item;
    }

    private DataGrid CreateStyledGrid()
    {
        return new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            Background = Brushes.Transparent,
            Foreground = _textPrimary,
            RowBackground = _bgCard,
            AlternatingRowBackground = _bgElevated,
            BorderThickness = new Thickness(0),
            RowHeight = 30,
            FontSize = 12,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            EnableRowVirtualization = true
        };
    }

    private static DataGridTextColumn BuildTextColumn(string header, string bindingPath, double width) =>
        new()
        {
            Header = header,
            Binding = new Binding(bindingPath),
            Width = width
        };
}
