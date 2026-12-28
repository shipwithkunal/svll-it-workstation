using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // ==========================================
    // OFFLINE USB DEPOT & DRIVER FINDER STATE
    // ==========================================

    // Sub-tab view switching
    private Border _panelUsbDeployer = null!;
    private Border _panelDriverFinder = null!;
    private Border _panelDriverBackup = null!;
    private Button _btnTabUsbDeployer = null!;
    private Button _btnTabDriverFinder = null!;
    private Button _btnTabDriverBackup = null!;

    // 1. USB Deployer Controls
    private ComboBox _cmbUsbDrives = null!;
    private TextBox _txtCustomFolderPath = null!;
    private ListView _listUsbItems = null!;
    private readonly List<UsbDepotItem> _allUsbItems = new List<UsbDepotItem>();
    private TextBox _txtUsbSearch = null!;
    private ProgressBar _progUsbBatch = null!;
    private TextBlock _lblUsbBatchStatus = null!;
    private Button _btnBatchInstall = null!;
    private Button _btnAbortBatch = null!;
    private CheckBox _chkInteractiveMode = null!;
    private CheckBox _chkCreateRestorePoint = null!;
    private CheckBox _chkSaveDeployJson = null!;
    private TextBlock _lblMetricPkgCount = null!;
    private TextBlock _lblMetricTotalSize = null!;
    private TextBlock _lblMetricSelectedCount = null!;
    private TextBlock _lblMetricDriveInfo = null!;
    private bool _isBatchInstalling = false;
    private CancellationTokenSource? _batchCancelCts;
    private string _activeUsbFilter = "ALL";

    // 2. Automated Driver Finder Controls
    private TextBlock _lblOemSystemInfo = null!;
    private TextBlock _lblMissingDevicesHeader = null!;
    private ListView _listMissingDevices = null!;
    private readonly List<MissingHardwareDeviceItem> _missingDevices = new List<MissingHardwareDeviceItem>();
    private ListView _listWhqlDrivers = null!;
    private readonly List<WhqlDriverPackageItem> _whqlDrivers = new List<WhqlDriverPackageItem>();
    private ProgressBar _progDriverScan = null!;
    private TextBlock _lblDriverScanStatus = null!;
    private Button _btnWhqlInstall = null!;
    private string _detectedOemMake = "";
    private string _detectedOemModel = "";
    private string _detectedOemSerial = "";

    // 3. Driver Export / Backup Controls
    private TextBox _txtExportTargetDir = null!;
    private ProgressBar _progDriverExport = null!;
    private TextBlock _lblDriverExportStatus = null!;
    private Button _btnExportDrivers = null!;

    private UIElement BuildUsbDepotView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // ------------------ Top Executive Header Card ------------------
        var headerCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 12)
        };

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var mainTitle = new TextBlock
        {
            Text = "🔌 OFFLINE USB SOFTWARE & DRIVER DEPOT",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        };
        var subTitle = new TextBlock
        {
            Text = "Rapid PC & Laptop Staging: Batch USB Silent Installer, Microsoft WHQL Driver Finder & 1-Click Driver Export",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0)
        };
        titleStack.Children.Add(mainTitle);
        titleStack.Children.Add(subTitle);
        headerGrid.Children.Add(titleStack);

        // Sub-Tab Switcher Pills
        var pillStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        _btnTabUsbDeployer = CreateSubTabPill("🔌 USB Offline Deployer", true);
        _btnTabDriverFinder = CreateSubTabPill("🌐 Auto Driver Finder (WHQL)", false);
        _btnTabDriverBackup = CreateSubTabPill("💾 Driver Backup to USB", false);

        _btnTabUsbDeployer.Click += (s, e) => SwitchDepotTab(0);
        _btnTabDriverFinder.Click += (s, e) => SwitchDepotTab(1);
        _btnTabDriverBackup.Click += (s, e) => SwitchDepotTab(2);

        pillStack.Children.Add(_btnTabUsbDeployer);
        pillStack.Children.Add(_btnTabDriverFinder);
        pillStack.Children.Add(_btnTabDriverBackup);

        Grid.SetColumn(pillStack, 1);
        headerGrid.Children.Add(pillStack);
        headerCard.Child = headerGrid;
        root.Children.Add(headerCard);

        // ------------------ Section 1: Offline USB Deployer Panel ------------------
        _panelUsbDeployer = BuildUsbDeployerSection();
        root.Children.Add(_panelUsbDeployer);

        // ------------------ Section 2: Automated Driver Finder Panel ------------------
        _panelDriverFinder = BuildDriverFinderSection();
        _panelDriverFinder.Visibility = Visibility.Collapsed;
        root.Children.Add(_panelDriverFinder);

        // ------------------ Section 3: Driver Backup Panel ------------------
        _panelDriverBackup = BuildDriverBackupSection();
        _panelDriverBackup.Visibility = Visibility.Collapsed;
        root.Children.Add(_panelDriverBackup);

        scroll.Content = root;

        // Auto initialize drives & query OEM info asynchronously
        Dispatcher.BeginInvoke(new Action(() =>
        {
            RefreshUsbDrivesList();
            _ = Task.Run(DetectOemSystemSpecsAsync);
        }));

        return scroll;
    }

    private Button CreateSubTabPill(string label, bool isActive)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = label,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        UpdatePillVisual(btn, isActive);
        return btn;
    }

    private void UpdatePillVisual(Button btn, bool isActive)
    {
        if (btn is Wpf.Ui.Controls.Button uiBtn)
        {
            uiBtn.Appearance = isActive ? Wpf.Ui.Controls.ControlAppearance.Primary : Wpf.Ui.Controls.ControlAppearance.Secondary;
            uiBtn.FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold;
        }
        else
        {
            if (isActive)
            {
                btn.Background = SvllBlue;
                btn.Foreground = Brushes.White;
                btn.BorderBrush = SvllBlue;
            }
            else
            {
                btn.Background = BgCardAlt;
                btn.Foreground = TextDark;
                btn.BorderBrush = BorderMuted;
            }
        }
    }

    private void SwitchDepotTab(int tabIndex)
    {
        UpdatePillVisual(_btnTabUsbDeployer, tabIndex == 0);
        UpdatePillVisual(_btnTabDriverFinder, tabIndex == 1);
        UpdatePillVisual(_btnTabDriverBackup, tabIndex == 2);

        _panelUsbDeployer.Visibility = tabIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        _panelDriverFinder.Visibility = tabIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        _panelDriverBackup.Visibility = tabIndex == 2 ? Visibility.Visible : Visibility.Collapsed;

        if (tabIndex == 1 && _missingDevices.Count == 0 && _whqlDrivers.Count == 0)
        {
            _ = ScanMissingDevicesAndWhqlDriversAsync(false);
        }
    }

    #region Tab 1: Offline USB Software & Driver Deployer

    private CheckBox _chkIncludeSubfolders = null!;
    private ComboBox _cmbExtFilter = null!;
    private string _activeExtFilter = "ALL EXT";
    private bool _suppressDriveSelectionChanged = false;
    private CancellationTokenSource? _usbScanCts;
    private long _usbScanSeq = 0;

    private sealed class SavedUsbDepotPreset
    {
        public string ProfileName { get; set; } = "Custom SVLL Preset";
        public string SavedAt { get; set; } = "";
        public string RootPath { get; set; } = "";
        public bool IncludeSubfolders { get; set; }
        public List<SavedUsbDepotPresetEntry> Entries { get; set; } = new();
    }

    private sealed class SavedUsbDepotPresetEntry
    {
        public string FullPath { get; set; } = "";
        public bool IsSelected { get; set; }
        public string SilentCommand { get; set; } = "";
        public string CategoryBadge { get; set; } = "";
        public string CategoryColor { get; set; } = "";
    }

    private Border BuildUsbDeployerSection()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var root = new StackPanel();

        // 1. USB Selection & Drive Status Dock
        var driveDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

        var lblDrive = new TextBlock
        {
            Text = "SELECT USB DRIVE OR DEPOT REPOSITORY:",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        driveDock.Children.Add(lblDrive);

        var btnRescanDrives = new Button
        {
            Content = "🔄 Rescan Drives",
            FontSize = 11,
            Padding = new Thickness(10, 4, 10, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnRescanDrives, Dock.Right);
        btnRescanDrives.Click += (s, e) => RefreshUsbDrivesList();
        driveDock.Children.Add(btnRescanDrives);

        var btnOpenExplorer = new Button
        {
            Content = "📂 Open in Explorer",
            ToolTip = "Opens the selected USB depot directory in Windows Explorer",
            FontSize = 11,
            Padding = new Thickness(10, 4, 10, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnOpenExplorer, Dock.Right);
        btnOpenExplorer.Click += (s, e) =>
        {
            string target = _txtCustomFolderPath?.Text?.Trim() ?? "";
            if (!string.IsNullOrEmpty(target) && Directory.Exists(target))
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{target}\"", UseShellExecute = true });
                }
                catch { }
            }
            else
            {
                MessageBox.Show("Please select a valid drive first.", "Explorer", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        };
        driveDock.Children.Add(btnOpenExplorer);

        var btnPickFiles = new Button
        {
            Content = "➕ Add Files...",
            ToolTip = "Pick individual .exe, .msi, .inf, .ps1, .bat, or .reg files manually into your custom deployment queue",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 4, 10, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnPickFiles, Dock.Right);
        btnPickFiles.Click += (s, e) => PickIndividualDepotFiles();
        driveDock.Children.Add(btnPickFiles);

        var btnBrowseFolder = new Button
        {
            Content = "📁 Browse Folder...",
            FontSize = 11,
            Padding = new Thickness(10, 4, 10, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnBrowseFolder, Dock.Right);
        btnBrowseFolder.Click += (s, e) => BrowseDepotFolder();
        driveDock.Children.Add(btnBrowseFolder);

        var btnSetupStructure = new Button
        {
            Content = "📁 Init USB Structure",
            ToolTip = "Creates recommended \\SVLL_Depot\\Software, \\Drivers, and sample deploy.json on the selected drive",
            FontSize = 11,
            Padding = new Thickness(10, 4, 10, 4),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 58, 138)) : new SolidColorBrush(Color.FromRgb(239, 246, 255)),
            Foreground = IsDarkMode ? Brushes.White : SvllBlue,
            BorderBrush = IsDarkMode ? new SolidColorBrush(Color.FromRgb(59, 130, 246)) : new SolidColorBrush(Color.FromRgb(191, 219, 254)),
            Cursor = Cursors.Hand,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnSetupStructure, Dock.Right);
        btnSetupStructure.Click += (s, e) => InitUsbDepotFolderStructure();
        driveDock.Children.Add(btnSetupStructure);

        _cmbUsbDrives = new ComboBox
        {
            FontSize = 12,
            Height = 36,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _cmbUsbDrives.SelectionChanged += (s, e) => OnUsbDriveSelectionChanged();
        driveDock.Children.Add(_cmbUsbDrives);

        root.Children.Add(driveDock);

        // Path indicator + strict Selected Folder Only scope toggle
        var scopeBar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

        _chkIncludeSubfolders = new CheckBox
        {
            Content = "Include Subfolders",
            IsChecked = false,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
            ToolTip = "Unchecked (Default): Displays and queues ONLY files directly inside the selected folder. Check to recurse up to 5 subfolders."
        };
        _chkIncludeSubfolders.Checked += async (s, e) => await ScanUsbDepotDirectoryAsync();
        _chkIncludeSubfolders.Unchecked += async (s, e) => await ScanUsbDepotDirectoryAsync();
        DockPanel.SetDock(_chkIncludeSubfolders, Dock.Right);
        scopeBar.Children.Add(_chkIncludeSubfolders);

        _txtCustomFolderPath = new TextBox
        {
            FontSize = 11,
            Padding = new Thickness(8, 4, 8, 4),
            BorderBrush = BorderMuted,
            Background = BgCardAlt,
            Foreground = TextDark,
            IsReadOnly = true,
            Visibility = Visibility.Collapsed
        };
        scopeBar.Children.Add(_txtCustomFolderPath);
        root.Children.Add(scopeBar);

        // 2. Depot Health & Capacity KPI Cards
        var metricGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 12) };
        metricGrid.Children.Add(CreateDepotMetricCard("PACKAGES FOUND", "📦", out _lblMetricPkgCount));
        metricGrid.Children.Add(CreateDepotMetricCard("DEPOT SIZE", "💾", out _lblMetricTotalSize));
        metricGrid.Children.Add(CreateDepotMetricCard("SELECTED PACKAGES", "☑️", out _lblMetricSelectedCount));
        metricGrid.Children.Add(CreateDepotMetricCard("TARGET STORAGE", "🔌", out _lblMetricDriveInfo));
        root.Children.Add(metricGrid);

        // 3. Filter & Action Strip
        var filterStrip = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

        var btnScanNow = new Button
        {
            Content = "🔍 Scan Selected Folder",
            FontWeight = FontWeights.Bold,
            FontSize = 11,
            Padding = new Thickness(12, 5, 12, 5),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        btnScanNow.Click += async (s, e) => await ScanUsbDepotDirectoryAsync();
        filterStrip.Children.Add(btnScanNow);

        var btnSelectAll = new Button
        {
            Content = "☑️ All",
            FontSize = 10.5,
            Padding = new Thickness(7, 4, 7, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 4, 0)
        };
        btnSelectAll.Click += (s, e) => SetAllUsbItemsSelection(true);
        filterStrip.Children.Add(btnSelectAll);

        var btnSelectSw = new Button
        {
            Content = "📦 Software",
            FontSize = 10.5,
            Padding = new Thickness(7, 4, 7, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 4, 0)
        };
        btnSelectSw.Click += (s, e) => SelectUsbItemsByCategory(UsbItemCategory.Software);
        filterStrip.Children.Add(btnSelectSw);

        var btnSelectDrv = new Button
        {
            Content = "🔧 Drivers",
            FontSize = 10.5,
            Padding = new Thickness(7, 4, 7, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 4, 0)
        };
        btnSelectDrv.Click += (s, e) => SelectUsbItemsByCategory(UsbItemCategory.Driver);
        filterStrip.Children.Add(btnSelectDrv);

        var btnDeselectAll = new Button
        {
            Content = "⬜ None",
            FontSize = 10.5,
            Padding = new Thickness(7, 4, 7, 4),
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 10, 0)
        };
        btnDeselectAll.Click += (s, e) => SetAllUsbItemsSelection(false);
        filterStrip.Children.Add(btnDeselectAll);

        // Search text box
        _txtUsbSearch = new TextBox
        {
            FontSize = 11,
            Height = 26,
            Padding = new Thickness(6, 2, 6, 2),
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _txtUsbSearch.TextChanged += (s, e) => ApplyUsbFilter();
        DockPanel.SetDock(_txtUsbSearch, Dock.Right);
        filterStrip.Children.Add(_txtUsbSearch);

        var lblSearch = new TextBlock
        {
            Text = "Filter:",
            FontSize = 11,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 4, 0)
        };
        DockPanel.SetDock(lblSearch, Dock.Right);
        filterStrip.Children.Add(lblSearch);

        // Category Filter Buttons
        var filterPillStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 0) };
        string[] categories = { "ALL", "SOFTWARE", "DRIVERS", "SCRIPTS" };
        foreach (var cat in categories)
        {
            var pBtn = new Button
            {
                Content = cat,
                FontSize = 10,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(2, 0, 2, 0),
                Background = cat == "ALL" ? SvllBlue : BgCardAlt,
                Foreground = cat == "ALL" ? Brushes.White : TextDark,
                BorderBrush = BorderMuted,
                Cursor = Cursors.Hand
            };
            pBtn.Click += (s, e) =>
            {
                _activeUsbFilter = cat;
                foreach (UIElement child in filterPillStack.Children)
                {
                    if (child is Button b)
                    {
                        bool isSel = (string)b.Content == cat;
                        b.Background = isSel ? SvllBlue : BgCardAlt;
                        b.Foreground = isSel ? Brushes.White : TextDark;
                    }
                }
                ApplyUsbFilter();
            };
            filterPillStack.Children.Add(pBtn);
        }
        filterStrip.Children.Add(filterPillStack);

        root.Children.Add(filterStrip);

        // 3B. Customization Toolbar: Extension Filter, Queue Ordering, Profiles
        var customRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), VerticalAlignment = VerticalAlignment.Center };
        customRow.Children.Add(new TextBlock { Text = "Ext:", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });

        _cmbExtFilter = new ComboBox { Height = 26, Width = 115, FontSize = 10.5, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        foreach (var extOpt in new[] { "ALL EXT", ".exe", ".msi", ".inf", ".ps1", ".bat/.cmd", ".reg" })
            _cmbExtFilter.Items.Add(extOpt);
        _cmbExtFilter.SelectedIndex = 0;
        _cmbExtFilter.SelectionChanged += (s, e) =>
        {
            _activeExtFilter = _cmbExtFilter.SelectedItem?.ToString() ?? "ALL EXT";
            ApplyUsbFilter();
        };
        customRow.Children.Add(_cmbExtFilter);

        var btnMoveUp = new Button { Content = "⬆ Move Up", FontSize = 10.5, Height = 26, Padding = new Thickness(8, 0, 8, 0), Background = BgCardAlt, Foreground = TextDark, BorderBrush = BorderMuted, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 4, 0) };
        btnMoveUp.Click += (s, e) => MoveSelectedUsbItem(-1);
        customRow.Children.Add(btnMoveUp);

        var btnMoveDown = new Button { Content = "⬇ Move Down", FontSize = 10.5, Height = 26, Padding = new Thickness(8, 0, 8, 0), Background = BgCardAlt, Foreground = TextDark, BorderBrush = BorderMuted, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 4, 0) };
        btnMoveDown.Click += (s, e) => MoveSelectedUsbItem(1);
        customRow.Children.Add(btnMoveDown);

        var btnRemoveSel = new Button { Content = "🗑 Remove Item", FontSize = 10.5, Height = 26, Padding = new Thickness(8, 0, 8, 0), Background = BgCardAlt, Foreground = TextDark, BorderBrush = BorderMuted, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 10, 0) };
        btnRemoveSel.Click += (s, e) => RemoveSelectedUsbItem();
        customRow.Children.Add(btnRemoveSel);

        var btnSavePreset = new Button { Content = "💾 Save Queue Preset", FontSize = 10.5, Height = 26, Padding = new Thickness(9, 0, 9, 0), Background = BgCardAlt, Foreground = TextDark, BorderBrush = BorderMuted, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 4, 0) };
        btnSavePreset.Click += (s, e) => SaveCustomDepotPreset();
        customRow.Children.Add(btnSavePreset);

        var btnLoadPreset = new Button { Content = "📂 Load Preset", FontSize = 10.5, Height = 26, Padding = new Thickness(9, 0, 9, 0), Background = BgCardAlt, Foreground = TextDark, BorderBrush = BorderMuted, Cursor = Cursors.Hand };
        btnLoadPreset.Click += (s, e) => LoadCustomDepotPreset();
        customRow.Children.Add(btnLoadPreset);

        root.Children.Add(customRow);

        // 4. Scanned Packages ListView
        _listUsbItems = new ListView
        {
            Height = 290,
            FontSize = 11,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var gv = new GridView();

        // Column 1: Checkbox
        var chkCol = new GridViewColumn { Header = "Install", Width = 55 };
        var chkFactory = new FrameworkElementFactory(typeof(CheckBox));
        chkFactory.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay });
        chkFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        chkCol.CellTemplate = new DataTemplate { VisualTree = chkFactory };
        gv.Columns.Add(chkCol);

        // Column 2: Type / Category Badge
        var badgeCol = new GridViewColumn { Header = "Type", Width = 100 };
        var badgeFactory = new FrameworkElementFactory(typeof(Border));
        badgeFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        badgeFactory.SetValue(Border.PaddingProperty, new Thickness(6, 2, 6, 2));
        badgeFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        
        var badgeText = new FrameworkElementFactory(typeof(TextBlock));
        badgeText.SetBinding(TextBlock.TextProperty, new Binding("CategoryBadge"));
        badgeText.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        badgeText.SetValue(TextBlock.FontSizeProperty, 10.0);
        badgeText.SetValue(TextBlock.ForegroundProperty, Brushes.White);
        badgeFactory.AppendChild(badgeText);

        badgeFactory.SetBinding(Border.BackgroundProperty, new Binding("CategoryColor")
        {
            Converter = new StringToBrushConverter()
        });
        badgeCol.CellTemplate = new DataTemplate { VisualTree = badgeFactory };
        gv.Columns.Add(badgeCol);

        // Column 3: Name & Relative Path
        gv.Columns.Add(new GridViewColumn { Header = "Package / Driver Name", Width = 230, DisplayMemberBinding = new Binding("Name") });
        gv.Columns.Add(new GridViewColumn { Header = "Relative Folder", Width = 150, DisplayMemberBinding = new Binding("RelativePath") });
        gv.Columns.Add(new GridViewColumn { Header = "Size", Width = 75, DisplayMemberBinding = new Binding("FileSizeFormatted") });

        // Column 4: Command / Silent Arguments (Editable)
        var cmdCol = new GridViewColumn { Header = "Execution Command & Switches (Double-click or Right-click to Run)", Width = 310 };
        var cmdFactory = new FrameworkElementFactory(typeof(TextBox));
        cmdFactory.SetBinding(TextBox.TextProperty, new Binding("SilentCommand") { Mode = BindingMode.TwoWay });
        cmdFactory.SetValue(TextBox.FontSizeProperty, 10.5);
        cmdFactory.SetValue(TextBox.PaddingProperty, new Thickness(4, 1, 4, 1));
        cmdFactory.SetValue(TextBox.BorderBrushProperty, BorderMuted);
        cmdFactory.SetValue(TextBox.BackgroundProperty, BgCardAlt);
        cmdFactory.SetValue(TextBox.ForegroundProperty, TextDark);
        cmdCol.CellTemplate = new DataTemplate { VisualTree = cmdFactory };
        gv.Columns.Add(cmdCol);

        // Column 5: Status
        var statusCol = new GridViewColumn { Header = "Status", Width = 120 };
        var statusFactory = new FrameworkElementFactory(typeof(TextBlock));
        statusFactory.SetBinding(TextBlock.TextProperty, new Binding("Status"));
        statusFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        statusFactory.SetBinding(TextBlock.ForegroundProperty, new Binding("StatusColor")
        {
            Converter = new StringToBrushConverter()
        });
        statusCol.CellTemplate = new DataTemplate { VisualTree = statusFactory };
        gv.Columns.Add(statusCol);

        _listUsbItems.View = gv;

        // Context Menu for individual run & preset switching
        var cm = new ContextMenu();
        var miRunSilent = new MenuItem { Header = "⚡ Run Silently Now" };
        miRunSilent.Click += async (s, e) =>
        {
            if (_listUsbItems.SelectedItem is UsbDepotItem item)
                await RunSinglePackageAsync(item, false);
        };
        var miRunGui = new MenuItem { Header = "🖥️ Run Interactive GUI Wizard Now" };
        miRunGui.Click += async (s, e) =>
        {
            if (_listUsbItems.SelectedItem is UsbDepotItem item)
                await RunSinglePackageAsync(item, true);
        };
        var miExplore = new MenuItem { Header = "📂 Open Containing Folder in Explorer" };
        miExplore.Click += (s, e) =>
        {
            if (_listUsbItems.SelectedItem is UsbDepotItem item && File.Exists(item.FullPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"/select,\"{item.FullPath}\"", UseShellExecute = true });
                }
                catch { }
            }
        };

        var miPresets = new MenuItem { Header = "⚙️ Change Silent Switch Preset" };
        var pInno = new MenuItem { Header = "Inno Setup (/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-)" };
        pInno.Click += (s, e) => ChangeItemPreset("INNO");
        var pNsis = new MenuItem { Header = "NSIS Setup (/S)" };
        pNsis.Click += (s, e) => ChangeItemPreset("NSIS");
        var pWix = new MenuItem { Header = "WiX / Burn Bundle (/install /quiet /norestart)" };
        pWix.Click += (s, e) => ChangeItemPreset("WIX");
        var pMsi = new MenuItem { Header = "Windows Installer (/qn /norestart ALLUSERS=1)" };
        pMsi.Click += (s, e) => ChangeItemPreset("MSI");
        var pNone = new MenuItem { Header = "No Flags (Standard GUI Wizard)" };
        pNone.Click += (s, e) => ChangeItemPreset("NONE");

        miPresets.Items.Add(pInno);
        miPresets.Items.Add(pNsis);
        miPresets.Items.Add(pWix);
        miPresets.Items.Add(pMsi);
        miPresets.Items.Add(pNone);

        cm.Items.Add(miRunSilent);
        cm.Items.Add(miRunGui);
        cm.Items.Add(new Separator());
        cm.Items.Add(miExplore);
        cm.Items.Add(miPresets);

        _listUsbItems.ContextMenu = cm;

        // Double-click to prompt run
        _listUsbItems.MouseDoubleClick += async (s, e) =>
        {
            if (_listUsbItems.SelectedItem is UsbDepotItem item)
            {
                await PromptRunSinglePackageAsync(item);
            }
        };

        root.Children.Add(_listUsbItems);

        // 5. Batch Installation Progress & Action Execution Bar
        _progUsbBatch = new ProgressBar
        {
            Height = 7,
            Margin = new Thickness(0, 0, 0, 6),
            Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            Visibility = Visibility.Collapsed
        };
        root.Children.Add(_progUsbBatch);

        _lblUsbBatchStatus = new TextBlock
        {
            Text = "Select packages above and click 'Install Selected from USB' to begin sequential deployment.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 10)
        };
        root.Children.Add(_lblUsbBatchStatus);

        var actionDock = new DockPanel();

        _btnBatchInstall = new Button
        {
            Content = "🚀 1-CLICK INSTALL ALL SELECTED FROM USB",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(18, 9, 18, 9),
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Emerald Green
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnBatchInstall.Click += async (s, e) => await ExecuteBatchUsbInstallAsync();
        actionDock.Children.Add(_btnBatchInstall);

        _btnAbortBatch = new Button
        {
            Content = "⏹️ Abort Queue",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 9, 12, 9),
            Background = new SolidColorBrush(Color.FromRgb(254, 242, 242)),
            Foreground = SvllRed,
            BorderBrush = new SolidColorBrush(Color.FromRgb(254, 202, 202)),
            Margin = new Thickness(8, 0, 0, 0),
            IsEnabled = false
        };
        _btnAbortBatch.Click += (s, e) => CancelBatchInstallation();
        actionDock.Children.Add(_btnAbortBatch);

        var optStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(optStack, Dock.Right);

        _chkInteractiveMode = new CheckBox
        {
            Content = "🖥️ Run Interactive GUI (Show Setup Wizards)",
            ToolTip = "When checked, installs software with visible windows instead of trying background silent mode",
            IsChecked = false,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        optStack.Children.Add(_chkInteractiveMode);

        _chkCreateRestorePoint = new CheckBox
        {
            Content = "Create Restore Point",
            IsChecked = false,
            FontSize = 10.5,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        optStack.Children.Add(_chkCreateRestorePoint);

        _chkSaveDeployJson = new CheckBox
        {
            Content = "Save Manifest",
            IsChecked = true,
            FontSize = 10.5,
            VerticalAlignment = VerticalAlignment.Center
        };
        optStack.Children.Add(_chkSaveDeployJson);

        actionDock.Children.Add(optStack);
        root.Children.Add(actionDock);

        card.Child = root;
        return card;
    }

    private Border CreateDepotMetricCard(string title, string icon, out TextBlock valueLabel)
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 8, 0)
        };

        var sp = new StackPanel();
        var hStack = new StackPanel { Orientation = Orientation.Horizontal };
        hStack.Children.Add(new TextBlock { Text = icon + " ", FontSize = 12 });
        hStack.Children.Add(new TextBlock { Text = title, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        sp.Children.Add(hStack);

        valueLabel = new TextBlock
        {
            Text = "--",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 2, 0, 0)
        };
        sp.Children.Add(valueLabel);

        card.Child = sp;
        return card;
    }

    #endregion

    #region Tab 2: Automated System Driver Finder (WHQL & PnP Yellow Bangs)

    private Border BuildDriverFinderSection()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var root = new StackPanel();

        // 1. OEM System Identification & Direct Assistant Card
        var oemCard = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(240, 249, 255)),
            BorderBrush = IsDarkMode ? BorderMuted : new SolidColorBrush(Color.FromRgb(186, 230, 253)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var oemGrid = new Grid();
        oemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        oemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var oemTextStack = new StackPanel();
        var lblOemTitle = new TextBlock
        {
            Text = "DETECTED SYSTEM HARDWARE & OEM SPECIFICATIONS",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        };
        _lblOemSystemInfo = new TextBlock
        {
            Text = "Identifying Motherboard, Model, and OEM Service Tag...",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            Margin = new Thickness(0, 3, 0, 0)
        };
        oemTextStack.Children.Add(lblOemTitle);
        oemTextStack.Children.Add(_lblOemSystemInfo);
        oemGrid.Children.Add(oemTextStack);

        var oemBtnStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnOpenOemWeb = new Button
        {
            Content = "🌐 Open OEM Driver Portal",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 5, 10, 5),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(4, 0, 0, 0)
        };
        btnOpenOemWeb.Click += (s, e) => OpenOemDriverPortal();
        oemBtnStack.Children.Add(btnOpenOemWeb);

        var btnLaunchOemApp = new Button
        {
            Content = "🚀 Launch OEM Update Tool",
            ToolTip = "Runs Dell Command Update, Lenovo Vantage, HP Support Assistant, or Intel Driver Assistant if installed",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 5, 10, 5),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Margin = new Thickness(6, 0, 0, 0)
        };
        btnLaunchOemApp.Click += (s, e) => LaunchOrDownloadOemDriverTool();
        oemBtnStack.Children.Add(btnLaunchOemApp);

        Grid.SetColumn(oemBtnStack, 1);
        oemGrid.Children.Add(oemBtnStack);
        oemCard.Child = oemGrid;
        root.Children.Add(oemCard);

        // 2. Hardware Diagnostic: Missing & Problem Devices (Yellow Bangs)
        var missingHeaderDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        _lblMissingDevicesHeader = new TextBlock
        {
            Text = "1. MISSING OR UNCONFIGURED HARDWARE DEVICES (YELLOW EXCLAMATION MARKS):",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        missingHeaderDock.Children.Add(_lblMissingDevicesHeader);

        var btnScanMissing = new Button
        {
            Content = "🔄 Rescan Hardware Devices",
            FontSize = 10.5,
            Padding = new Thickness(8, 3, 8, 3),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnScanMissing, Dock.Right);
        btnScanMissing.Click += async (s, e) => await ScanMissingDevicesAndWhqlDriversAsync(false);
        missingHeaderDock.Children.Add(btnScanMissing);

        var btnPnpRebind = new Button
        {
            Content = "⚡ PnP Auto-Bind (pnputil /scan-devices)",
            ToolTip = "Triggers immediate kernel PnP bus re-enumeration to bind newly staged drivers",
            FontSize = 10.5,
            Padding = new Thickness(8, 3, 8, 3),
            Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)),
            Foreground = SvllBlue,
            BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)),
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnPnpRebind, Dock.Right);
        btnPnpRebind.Click += async (s, e) => await TriggerPnpRescanAsync();
        missingHeaderDock.Children.Add(btnPnpRebind);

        root.Children.Add(missingHeaderDock);

        _listMissingDevices = new ListView
        {
            Height = 130,
            FontSize = 11,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var gvMissing = new GridView();
        gvMissing.Columns.Add(new GridViewColumn { Header = "Device Description", Width = 230, DisplayMemberBinding = new Binding("DeviceName") });
        gvMissing.Columns.Add(new GridViewColumn { Header = "Class", Width = 90, DisplayMemberBinding = new Binding("ClassName") });
        gvMissing.Columns.Add(new GridViewColumn { Header = "Manufacturer", Width = 130, DisplayMemberBinding = new Binding("Manufacturer") });
        gvMissing.Columns.Add(new GridViewColumn { Header = "Hardware ID", Width = 280, DisplayMemberBinding = new Binding("HardwareId") });
        gvMissing.Columns.Add(new GridViewColumn { Header = "Problem State", Width = 180, DisplayMemberBinding = new Binding("ProblemDescription") });
        _listMissingDevices.View = gvMissing;
        root.Children.Add(_listMissingDevices);

        // 3. Microsoft WHQL Windows Update Driver Catalog Section
        var whqlHeaderDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        var lblWhqlHeader = new TextBlock
        {
            Text = "2. AUTOMATED BEST DRIVERS FROM MICROSOFT WHQL CATALOG:",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        whqlHeaderDock.Children.Add(lblWhqlHeader);

        var btnSearchWhql = new Button
        {
            Content = "🔍 Search Windows Update WHQL Drivers",
            FontWeight = FontWeights.SemiBold,
            FontSize = 11,
            Padding = new Thickness(12, 4, 12, 4),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnSearchWhql, Dock.Right);
        btnSearchWhql.Click += async (s, e) => await ScanMissingDevicesAndWhqlDriversAsync(true);
        whqlHeaderDock.Children.Add(btnSearchWhql);

        root.Children.Add(whqlHeaderDock);

        _listWhqlDrivers = new ListView
        {
            Height = 170,
            FontSize = 11,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var gvWhql = new GridView();
        var chkWhqlCol = new GridViewColumn { Header = "Install", Width = 55 };
        var chkWhqlFactory = new FrameworkElementFactory(typeof(CheckBox));
        chkWhqlFactory.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay });
        chkWhqlFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        chkWhqlCol.CellTemplate = new DataTemplate { VisualTree = chkWhqlFactory };
        gvWhql.Columns.Add(chkWhqlCol);

        gvWhql.Columns.Add(new GridViewColumn { Header = "Certified Driver Package Title", Width = 340, DisplayMemberBinding = new Binding("Title") });
        gvWhql.Columns.Add(new GridViewColumn { Header = "Hardware Class", Width = 110, DisplayMemberBinding = new Binding("DriverClass") });
        gvWhql.Columns.Add(new GridViewColumn { Header = "Provider", Width = 150, DisplayMemberBinding = new Binding("DriverProvider") });
        gvWhql.Columns.Add(new GridViewColumn { Header = "Version / Date", Width = 130, DisplayMemberBinding = new Binding("DriverDate") });

        var statusWhqlCol = new GridViewColumn { Header = "Status", Width = 160 };
        var statusWhqlFactory = new FrameworkElementFactory(typeof(TextBlock));
        statusWhqlFactory.SetBinding(TextBlock.TextProperty, new Binding("Status"));
        statusWhqlFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        statusWhqlFactory.SetBinding(TextBlock.ForegroundProperty, new Binding("StatusColor")
        {
            Converter = new StringToBrushConverter()
        });
        statusWhqlCol.CellTemplate = new DataTemplate { VisualTree = statusWhqlFactory };
        gvWhql.Columns.Add(statusWhqlCol);

        _listWhqlDrivers.View = gvWhql;
        root.Children.Add(_listWhqlDrivers);

        // 4. Progress and 1-Click Install Button
        _progDriverScan = new ProgressBar
        {
            Height = 6,
            Margin = new Thickness(0, 0, 0, 6),
            Foreground = SvllBlue,
            Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            Visibility = Visibility.Collapsed
        };
        root.Children.Add(_progDriverScan);

        _lblDriverScanStatus = new TextBlock
        {
            Text = "Click 'Search Windows Update WHQL Drivers' to automatically match certified drivers against laptop hardware IDs.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 10)
        };
        root.Children.Add(_lblDriverScanStatus);

        var whqlActionDock = new DockPanel();

        _btnWhqlInstall = new Button
        {
            Content = "⚡ 1-CLICK DOWNLOAD & INSTALL BEST DRIVERS (MICROSOFT WHQL)",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(18, 9, 18, 9),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnWhqlInstall.Click += async (s, e) => await ExecuteWhqlDriverInstallAsync();
        whqlActionDock.Children.Add(_btnWhqlInstall);

        root.Children.Add(whqlActionDock);

        card.Child = root;
        return card;
    }

    #endregion

    #region Tab 3: Driver Backup / Export to USB

    private Border BuildDriverBackupSection()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var root = new StackPanel();

        var descText = new TextBlock
        {
            Text = "EXPORT INSTALLED OEM DRIVERS TO USB REPOSITORY",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 4)
        };
        var subDesc = new TextBlock
        {
            Text = "Backs up all installed third-party drivers (Audio, Wi-Fi, Chipset, GPU, LAN) directly into cleanly structured .INF folders on your USB drive. These can be deployed offline to other PCs in 30 seconds via Tab 1.",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14)
        };
        root.Children.Add(descText);
        root.Children.Add(subDesc);

        // Destination selector
        var destDock = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var lblDest = new TextBlock
        {
            Text = "Target Export Directory:",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        destDock.Children.Add(lblDest);

        var btnBrowseDest = new Button
        {
            Content = "📂 Choose Folder...",
            FontSize = 11,
            Padding = new Thickness(10, 4, 10, 4),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Margin = new Thickness(6, 0, 0, 0)
        };
        DockPanel.SetDock(btnBrowseDest, Dock.Right);
        btnBrowseDest.Click += (s, e) =>
        {
            var dlg = new OpenFolderDialog();
            dlg.Title = "Select Destination Folder for Driver Backup";
            if (dlg.ShowDialog() == true)
            {
                _txtExportTargetDir.Text = dlg.FolderName;
            }
        };
        destDock.Children.Add(btnBrowseDest);

        _txtExportTargetDir = new TextBox
        {
            FontSize = 11,
            Padding = new Thickness(6, 4, 6, 4),
            Text = @"D:\SVLL_Depot\Drivers\Backup",
            BorderBrush = BorderMuted
        };
        destDock.Children.Add(_txtExportTargetDir);
        root.Children.Add(destDock);

        _progDriverExport = new ProgressBar
        {
            Height = 6,
            Margin = new Thickness(0, 0, 0, 6),
            Foreground = SvllBlue,
            Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            Visibility = Visibility.Collapsed
        };
        root.Children.Add(_progDriverExport);

        _lblDriverExportStatus = new TextBlock
        {
            Text = "Ready to export drivers using Windows DISM / PnP driver store engine.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 12)
        };
        root.Children.Add(_lblDriverExportStatus);

        _btnExportDrivers = new Button
        {
            Content = "💾 1-CLICK EXPORT ALL INSTALLED DRIVERS",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(18, 9, 18, 9),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = Cursors.Hand
        };
        _btnExportDrivers.Click += async (s, e) => await ExecuteDriverBackupAsync();
        root.Children.Add(_btnExportDrivers);

        card.Child = root;
        return card;
    }

    #endregion

    #region USB Drive Detection & Scanning Engine

    private void RefreshUsbDrivesList()
    {
        _suppressDriveSelectionChanged = true;
        try
        {
            _cmbUsbDrives.Items.Clear();

            var drives = DriveInfo.GetDrives().Where(d => d.IsReady).ToList();
            int selectedIndex = -1;

            for (int i = 0; i < drives.Count; i++)
            {
                var d = drives[i];
                string driveTypeStr = d.DriveType == DriveType.Removable ? "🔌 USB Removable" : "💾 " + d.DriveType.ToString();
                string label = string.IsNullOrEmpty(d.VolumeLabel) ? "No Label" : d.VolumeLabel;
                double freeGb = Math.Round((double)d.AvailableFreeSpace / (1024 * 1024 * 1024), 1);
                double totalGb = Math.Round((double)d.TotalSize / (1024 * 1024 * 1024), 1);

                string itemText = $"{d.Name} [{label}] ({driveTypeStr}, {freeGb} GB free of {totalGb} GB)";
                _cmbUsbDrives.Items.Add(new ComboBoxItem { Content = itemText, Tag = d.RootDirectory.FullName });

                if (selectedIndex == -1 && d.DriveType == DriveType.Removable)
                {
                    selectedIndex = i;
                }
            }

            if (selectedIndex != -1)
            {
                _cmbUsbDrives.SelectedIndex = selectedIndex;
            }
            else if (_cmbUsbDrives.Items.Count > 0)
            {
                _cmbUsbDrives.SelectedIndex = 0;
            }
            else
            {
                _cmbUsbDrives.Items.Add(new ComboBoxItem { Content = "No ready drives detected. Click Browse Folder...", Tag = "" });
                _cmbUsbDrives.SelectedIndex = 0;
            }
            UpdateDepotMetrics();
        }
        catch (Exception ex)
        {
            Log($"[USB DRIVE DETECT ERROR] {ex.Message}");
        }
        finally
        {
            _suppressDriveSelectionChanged = false;
        }

        OnUsbDriveSelectionChanged();
    }

    private void OnUsbDriveSelectionChanged()
    {
        if (_suppressDriveSelectionChanged) return;
        if (_cmbUsbDrives.SelectedItem is ComboBoxItem item && item.Tag is string rootPath && !string.IsNullOrEmpty(rootPath))
        {
            _txtCustomFolderPath.Text = rootPath;
            _txtCustomFolderPath.Visibility = Visibility.Visible;

            // Default driver export directory to this drive
            string modelFolder = string.IsNullOrEmpty(_detectedOemModel) ? "PC_Drivers" : SanitizeFileName(_detectedOemModel);
            _txtExportTargetDir.Text = Path.Combine(rootPath, "SVLL_Depot", "Drivers", modelFolder);

            UpdateDepotMetrics();

            // Auto scan ONLY the selected path cleanly
            _ = ScanUsbDepotDirectoryAsync();
        }
    }

    private void BrowseDepotFolder()
    {
        var dlg = new OpenFolderDialog();
        dlg.Title = "Select USB Drive or Software/Driver Depot Folder";
        if (dlg.ShowDialog() == true)
        {
            string chosenPath = dlg.FolderName;
            _txtCustomFolderPath.Text = chosenPath;
            _txtCustomFolderPath.Visibility = Visibility.Visible;

            string modelFolder = string.IsNullOrEmpty(_detectedOemModel) ? "PC_Drivers" : SanitizeFileName(_detectedOemModel);
            _txtExportTargetDir.Text = Path.Combine(chosenPath, "SVLL_Depot", "Drivers", modelFolder);

            // Prevent double concurrent ScanUsbDepotDirectoryAsync triggered by SelectedIndex change
            _suppressDriveSelectionChanged = true;
            try
            {
                int existingIdx = -1;
                for (int i = 0; i < _cmbUsbDrives.Items.Count; i++)
                {
                    if (_cmbUsbDrives.Items[i] is ComboBoxItem ci && ci.Tag is string tagPath &&
                        string.Equals(tagPath.TrimEnd('\\'), chosenPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    {
                        existingIdx = i;
                        break;
                    }
                }

                if (existingIdx >= 0)
                {
                    _cmbUsbDrives.SelectedIndex = existingIdx;
                }
                else
                {
                    var cbItem = new ComboBoxItem { Content = $"📂 Custom: {chosenPath}", Tag = chosenPath };
                    _cmbUsbDrives.Items.Insert(0, cbItem);
                    _cmbUsbDrives.SelectedIndex = 0;
                }
            }
            finally
            {
                _suppressDriveSelectionChanged = false;
            }

            _ = ScanUsbDepotDirectoryAsync();
        }
    }

    private void PickIndividualDepotFiles()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select Specific Installers, Drivers, or Scripts",
            Multiselect = true,
            Filter = "Installers, Drivers & Scripts|*.exe;*.msi;*.inf;*.ps1;*.bat;*.cmd;*.reg|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true || dlg.FileNames.Length == 0) return;

        string baseFolder = Path.GetDirectoryName(dlg.FileNames[0]) ?? "";
        if (!string.IsNullOrEmpty(baseFolder))
        {
            _txtCustomFolderPath.Text = baseFolder;
            _txtCustomFolderPath.Visibility = Visibility.Visible;
        }

        int added = 0;
        foreach (string filePath in dlg.FileNames)
        {
            if (_allUsbItems.Any(x => string.Equals(x.FullPath, filePath, StringComparison.OrdinalIgnoreCase)))
                continue;
            try
            {
                var fi = new FileInfo(filePath);
                if (!fi.Exists) continue;
                _allUsbItems.Add(CreateDepotItemFromFile(fi, baseFolder));
                added++;
            }
            catch { }
        }

        ApplyUsbFilter();
        UpdateDepotMetrics();
        _lblUsbBatchStatus.Text = added > 0
            ? $"Added {added} custom file(s) to queue ({_allUsbItems.Count} total)."
            : "Selected files are already in queue.";
    }

    private void MoveSelectedUsbItem(int delta)
    {
        if (_listUsbItems.SelectedItem is not UsbDepotItem item) return;
        int oldIdx = _allUsbItems.IndexOf(item);
        if (oldIdx < 0) return;
        int newIdx = Math.Clamp(oldIdx + delta, 0, _allUsbItems.Count - 1);
        if (newIdx == oldIdx) return;

        _allUsbItems.RemoveAt(oldIdx);
        _allUsbItems.Insert(newIdx, item);
        ApplyUsbFilter();
        _listUsbItems.SelectedItem = item;
    }

    private void RemoveSelectedUsbItem()
    {
        if (_listUsbItems.SelectedItem is not UsbDepotItem item) return;
        _allUsbItems.Remove(item);
        ApplyUsbFilter();
        UpdateDepotMetrics();
    }

    private static string GetUsbPresetsFilePath()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "usb_depot_profiles.json");
    }

    private void SaveCustomDepotPreset()
    {
        if (_allUsbItems.Count == 0)
        {
            MessageBox.Show("Scan a folder or add files before saving a queue preset.", "Preset", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var preset = new SavedUsbDepotPreset
            {
                ProfileName = $"Depot Preset ({DateTime.Now:MMM dd HH:mm})",
                SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                RootPath = _txtCustomFolderPath?.Text?.Trim() ?? "",
                IncludeSubfolders = _chkIncludeSubfolders?.IsChecked == true,
                Entries = _allUsbItems.Select(x => new SavedUsbDepotPresetEntry
                {
                    FullPath = x.FullPath,
                    IsSelected = x.IsSelected,
                    SilentCommand = x.SilentCommand,
                    CategoryBadge = x.CategoryBadge,
                    CategoryColor = x.CategoryColor
                }).ToList()
            };
            File.WriteAllText(GetUsbPresetsFilePath(), JsonSerializer.Serialize(preset, new JsonSerializerOptions { WriteIndented = true }));
            MessageBox.Show($"Saved custom USB Depot queue preset ({preset.Entries.Count} items, order & switches preserved).", "Preset Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed saving preset: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void LoadCustomDepotPreset()
    {
        try
        {
            string pPath = GetUsbPresetsFilePath();
            if (!File.Exists(pPath))
            {
                MessageBox.Show("No saved USB Depot queue preset found yet. Configure a queue and click 'Save Queue Preset'.", "No Preset", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var preset = JsonSerializer.Deserialize<SavedUsbDepotPreset>(File.ReadAllText(pPath));
            if (preset == null || preset.Entries.Count == 0) return;

            _allUsbItems.Clear();
            string baseDir = preset.RootPath ?? "";
            foreach (var e in preset.Entries)
            {
                if (!File.Exists(e.FullPath)) continue;
                var item = CreateDepotItemFromFile(new FileInfo(e.FullPath), string.IsNullOrEmpty(baseDir) ? (Path.GetDirectoryName(e.FullPath) ?? "") : baseDir);
                item.IsSelected = e.IsSelected;
                if (!string.IsNullOrWhiteSpace(e.SilentCommand)) item.SilentCommand = e.SilentCommand;
                if (!string.IsNullOrWhiteSpace(e.CategoryBadge)) item.CategoryBadge = e.CategoryBadge;
                if (!string.IsNullOrWhiteSpace(e.CategoryColor)) item.CategoryColor = e.CategoryColor;
                _allUsbItems.Add(item);
            }

            if (!string.IsNullOrEmpty(baseDir))
            {
                _txtCustomFolderPath.Text = baseDir;
                _txtCustomFolderPath.Visibility = Visibility.Visible;
            }
            ApplyUsbFilter();
            UpdateDepotMetrics();
            _lblUsbBatchStatus.Text = $"Loaded preset '{preset.ProfileName}' with {_allUsbItems.Count} existing item(s).";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed loading preset: {ex.Message}", "Load Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void InitUsbDepotFolderStructure()
    {
        string rootPath = _txtCustomFolderPath.Text.Trim();
        if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath))
        {
            MessageBox.Show("Please select a valid USB drive first.", "Initialize USB Depot", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            string depotRoot = Path.Combine(rootPath, "SVLL_Depot");
            string swDir = Path.Combine(depotRoot, "Software");
            string drvDir = Path.Combine(depotRoot, "Drivers");
            string scrDir = Path.Combine(depotRoot, "Scripts");

            Directory.CreateDirectory(swDir);
            Directory.CreateDirectory(drvDir);
            Directory.CreateDirectory(scrDir);

            // Create readme
            string readmePath = Path.Combine(depotRoot, "README_DEPOT.txt");
            if (!File.Exists(readmePath))
            {
                File.WriteAllText(readmePath,
                    "SVLL IT WORKSTATION - OFFLINE USB DEPOT REPOSITORY\n" +
                    "===================================================\n" +
                    "1. Place software (.msi, .exe) in \\Software\n" +
                    "2. Place extracted hardware drivers (.inf) in \\Drivers\n" +
                    "3. Place automation scripts (.bat, .ps1) in \\Scripts\n" +
                    "When plugged into any new PC, SVLL Workstation will auto-scan and silently install all items.\n");
            }

            // Create sample manifest
            string manifestPath = Path.Combine(depotRoot, "deploy.json");
            if (!File.Exists(manifestPath))
            {
                var sampleManifest = new
                {
                    RepositoryName = "SVLL Corporate Deployment Depot",
                    CreatedBy = "SVLL IT Dept",
                    CreatedDate = DateTime.Now.ToString("yyyy-MM-dd"),
                    AutoInstallOnPlugin = false,
                    CreateRestorePoint = true
                };
                string json = JsonSerializer.Serialize(sampleManifest, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(manifestPath, json);
            }

            MessageBox.Show(
                $"USB Depot Directory Structure initialized successfully!\n\n" +
                $"• {swDir}\n" +
                $"• {drvDir}\n" +
                $"• {scrDir}\n" +
                $"• {manifestPath}\n\n" +
                "You can now copy your setup installers and driver folders into these directories.",
                "USB Depot Initialized", MessageBoxButton.OK, MessageBoxImage.Information);

            Log($"[USB DEPOT] Initialized repository structure at {depotRoot}");
            _ = ScanUsbDepotDirectoryAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to initialize USB depot: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task ScanUsbDepotDirectoryAsync()
    {
        string rootPath = _txtCustomFolderPath?.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath)) return;

        bool includeSubfolders = _chkIncludeSubfolders?.IsChecked == true;
        int maxDepth = includeSubfolders ? 5 : 0;

        _usbScanCts?.Cancel();
        _usbScanCts = new CancellationTokenSource();
        var token = _usbScanCts.Token;
        long scanSeq = Interlocked.Increment(ref _usbScanSeq);

        _progUsbBatch.Visibility = Visibility.Visible;
        _progUsbBatch.IsIndeterminate = true;
        _lblUsbBatchStatus.Text = includeSubfolders
            ? $"Scanning '{rootPath}' (and subfolders) for software, drivers & scripts..."
            : $"Scanning '{rootPath}' (selected folder only)...";

        var scanned = await Task.Run(() =>
        {
            var results = new List<UsbDepotItem>();
            try
            {
                if (token.IsCancellationRequested) return results;

                if (SvllNativeCore.TryScanUsbDepot(rootPath, includeSubfolders, ".msi;.exe;.inf;.ps1;.bat;.cmd;.reg", out var nativeEntries))
                {
                    foreach (var ne in nativeEntries)
                    {
                        if (token.IsCancellationRequested) break;
                        var item = CreateDepotItemFromNativeEntry(ne, rootPath);
                        results.Add(item);
                    }
                    return results;
                }

                var dirInfo = new DirectoryInfo(rootPath);
                var searchExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    ".msi", ".exe", ".inf", ".ps1", ".bat", ".cmd", ".reg"
                };

                var skipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "$RECYCLE.BIN", "System Volume Information", ".git", ".vs", "Windows", "Program Files", "Program Files (x86)"
                };

                ScanDirectoryRecursive(dirInfo, rootPath, searchExtensions, skipDirs, results, 0, maxDepth);
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => Log($"[USB SCAN ERROR] {ex.Message}"));
            }
            return results;
        }, token);

        if (token.IsCancellationRequested || scanSeq != Volatile.Read(ref _usbScanSeq))
        {
            return;
        }

        _allUsbItems.Clear();
        _allUsbItems.AddRange(scanned);

        _progUsbBatch.IsIndeterminate = false;
        _progUsbBatch.Visibility = Visibility.Collapsed;

        ApplyUsbFilter();
        UpdateDepotMetrics();
        string scopeDesc = includeSubfolders ? "including subfolders" : "selected folder only";
        _lblUsbBatchStatus.Text = $"Scan complete ({scopeDesc}). Showing {_allUsbItems.Count} package(s) from selected folder.";
        Log($"[USB DEPOT] Scanned {rootPath} ({scopeDesc}): found {_allUsbItems.Count} deployable packages.");
    }

    private UsbDepotItem CreateDepotItemFromNativeEntry(SvllNativeCore.NativeDepotEntry ne, string rootPath)
    {
        var fi = new FileInfo(ne.FullPath);
        var item = CreateDepotItemFromFile(fi, rootPath);
        if (string.Equals(ne.Extension, ".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ne.InstallerHint))
        {
            switch (ne.InstallerHint)
            {
                case "inno":
                    item.SilentCommand = $"\"{ne.FullPath}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-";
                    item.InstallerType = "Inno Setup";
                    item.CategoryBadge = "[INNO]";
                    item.CategoryColor = "#0284C7";
                    break;
                case "nsis":
                    item.SilentCommand = $"\"{ne.FullPath}\" /S";
                    item.InstallerType = "NSIS Setup";
                    item.CategoryBadge = "[NSIS]";
                    item.CategoryColor = "#06B6D4";
                    break;
                case "installshield":
                    item.SilentCommand = $"\"{ne.FullPath}\" /s /v\"/qn /norestart\"";
                    item.InstallerType = "InstallShield";
                    item.CategoryBadge = "[ISHIELD]";
                    item.CategoryColor = "#8B5CF6";
                    break;
            }
        }
        return item;
    }

    private void ScanDirectoryRecursive(DirectoryInfo dir, string rootPath, HashSet<string> validExts, HashSet<string> skipDirs, List<UsbDepotItem> items, int depth, int maxDepth)
    {
        if (depth > maxDepth) return;

        FileInfo[] files;
        try
        {
            files = dir.GetFiles();
        }
        catch
        {
            return;
        }

        foreach (var f in files)
        {
            string ext = f.Extension.ToLowerInvariant();
            if (validExts.Contains(ext))
            {
                // Skip setup files that are uninstaller helpers
                string fName = f.Name.ToLowerInvariant();
                if (fName.Contains("unins000") || fName.Contains("uninstall")) continue;

                var item = CreateDepotItemFromFile(f, rootPath);
                items.Add(item);
            }
        }

        DirectoryInfo[] subDirs;
        try
        {
            subDirs = dir.GetDirectories();
        }
        catch
        {
            return;
        }

        foreach (var sub in subDirs)
        {
            if (skipDirs.Contains(sub.Name) || sub.Name.StartsWith(".")) continue;
            ScanDirectoryRecursive(sub, rootPath, validExts, skipDirs, items, depth + 1, maxDepth);
        }
    }

    private UsbDepotItem CreateDepotItemFromFile(FileInfo f, string rootPath)
    {
        string ext = f.Extension.ToLowerInvariant();
        string relPath = "";
        try
        {
            relPath = Path.GetRelativePath(rootPath, f.DirectoryName ?? rootPath);
            if (relPath == ".") relPath = "\\ (Root)";
            else relPath = "\\" + relPath;
        }
        catch
        {
            relPath = f.DirectoryName ?? "";
        }

        var item = new UsbDepotItem
        {
            Name = f.Name,
            FullPath = f.FullName,
            RelativePath = relPath,
            Extension = ext,
            FileSizeBytes = f.Length,
            FileSizeFormatted = FormatBytes(f.Length),
            IsSelected = true,
            Status = "Ready",
            StatusColor = "#64748B"
        };

        // Classify Category & Detect Silent/Interactive Install Arguments
        switch (ext)
        {
            case ".msi":
                item.Category = UsbItemCategory.Software;
                item.CategoryBadge = "[MSI]";
                item.CategoryColor = "#2563EB"; // Blue
                item.InstallerType = "Windows Installer (MSI)";
                item.SilentCommand = $"msiexec.exe /i \"{f.FullName}\" /qn /norestart ALLUSERS=1";
                item.InteractiveCommand = $"msiexec.exe /i \"{f.FullName}\"";
                break;

            case ".inf":
                item.Category = UsbItemCategory.Driver;
                item.CategoryBadge = "[DRIVER]";
                item.CategoryColor = "#10B981"; // Emerald
                item.InstallerType = "Hardware Driver (INF)";
                item.SilentCommand = $"pnputil.exe /add-driver \"{f.FullName}\" /install";
                item.InteractiveCommand = $"pnputil.exe /add-driver \"{f.FullName}\" /install";
                break;

            case ".ps1":
                item.Category = UsbItemCategory.Script;
                item.CategoryBadge = "[PS1]";
                item.CategoryColor = "#8B5CF6"; // Purple
                item.InstallerType = "PowerShell Script";
                item.SilentCommand = $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"{f.FullName}\"";
                item.InteractiveCommand = $"powershell.exe -NoProfile -ExecutionPolicy Bypass -NoExit -File \"{f.FullName}\"";
                break;

            case ".bat":
            case ".cmd":
                item.Category = UsbItemCategory.Script;
                item.CategoryBadge = "[BATCH]";
                item.CategoryColor = "#D97706"; // Amber
                item.InstallerType = "Batch Automation Script";
                item.SilentCommand = $"cmd.exe /c call \"{f.FullName}\"";
                item.InteractiveCommand = $"cmd.exe /k call \"{f.FullName}\"";
                break;

            case ".reg":
                item.Category = UsbItemCategory.Script;
                item.CategoryBadge = "[REG]";
                item.CategoryColor = "#0D9488"; // Teal
                item.InstallerType = "Windows Registry Merge";
                item.SilentCommand = $"reg.exe import \"{f.FullName}\"";
                item.InteractiveCommand = $"regedit.exe \"{f.FullName}\"";
                break;

            case ".exe":
            default:
                item.Category = UsbItemCategory.Software;
                var (silentCmd, interactiveCmd, installerType, badge, color) = DetectExeInstallerProfile(f);
                item.SilentCommand = silentCmd;
                item.InteractiveCommand = interactiveCmd;
                item.InstallerType = installerType;
                item.CategoryBadge = badge;
                item.CategoryColor = color;
                break;
        }

        return item;
    }

    private (string silentCmd, string interactiveCmd, string installerType, string badge, string color) DetectExeInstallerProfile(FileInfo f)
    {
        string name = f.Name.ToLowerInvariant();
        string interactive = $"\"{f.FullName}\"";

        // 1. Specific known applications
        if (name.Contains("chrome") || name.Contains("firefox") || name.Contains("edge") || name.Contains("brave"))
        {
            return ($"\"{f.FullName}\" /silent /install", interactive, "Web Browser", "[BROWSER]", "#0284C7");
        }
        if (name.Contains("anydesk"))
        {
            return ($"\"{f.FullName}\" --install \"C:\\Program Files (x86)\\AnyDesk\" --start-with-win --silent", interactive, "AnyDesk Remote", "[ANYDESK]", "#EF4444");
        }
        if (name.Contains("teamviewer"))
        {
            return ($"\"{f.FullName}\" /S", interactive, "TeamViewer", "[TEAMVIEWER]", "#2563EB");
        }
        if (name.Contains("zoom"))
        {
            return ($"\"{f.FullName}\" /silent", interactive, "Zoom Client", "[ZOOM]", "#0284C7");
        }
        if (name.Contains("adobe") || name.Contains("acrobat") || name.Contains("reader"))
        {
            return ($"\"{f.FullName}\" /sAll /rs /msi EULA_ACCEPT=YES", interactive, "Adobe Reader", "[ADOBE]", "#DC2626");
        }
        if (name.Contains("vcredist") || name.Contains("vc_redist"))
        {
            return ($"\"{f.FullName}\" /install /quiet /norestart", interactive, "Visual C++ Runtime", "[VCREDIST]", "#6366F1");
        }
        if (name.Contains("dotnet") || name.Contains("windowsdesktop-runtime") || name.Contains("aspnetcore-runtime"))
        {
            return ($"\"{f.FullName}\" /install /quiet /norestart", interactive, ".NET Runtime", "[DOTNET]", "#8B5CF6");
        }
        if (name.Contains("python-"))
        {
            return ($"\"{f.FullName}\" /quiet InstallAllUsers=1 PrependPath=1", interactive, "Python Runtime", "[PYTHON]", "#3B82F6");
        }
        if (name.Contains("node-v"))
        {
            return ($"\"{f.FullName}\" /quiet /norestart", interactive, "Node.js Runtime", "[NODEJS]", "#10B981");
        }
        if (name.Contains("git-") || name.Contains("git_"))
        {
            return ($"\"{f.FullName}\" /VERYSILENT /NORESTART", interactive, "Git for Windows", "[GIT]", "#F97316");
        }
        if (name.Contains("7z") || name.Contains("7-zip") || name.Contains("vlc") || name.Contains("notepad++") ||
            name.Contains("winrar") || name.Contains("filezilla") || name.Contains("putty") || name.Contains("wireshark") || name.Contains("audacity"))
        {
            return ($"\"{f.FullName}\" /S", interactive, "NSIS Setup", "[NSIS]", "#06B6D4");
        }
        if (name.Contains("vscode") || name.Contains("vscodesetup"))
        {
            return ($"\"{f.FullName}\" /VERYSILENT /NORESTART /MERGETASKS=\"!runcode,desktopicon\"", interactive, "VS Code", "[VSCODE]", "#0284C7");
        }
        if (name.Contains("rustup"))
        {
            return ($"\"{f.FullName}\" -y", interactive, "Rustup", "[RUST]", "#D97706");
        }
        if (name.Contains("powershell-") || name.Contains("pwsh"))
        {
            return ($"\"{f.FullName}\" /quiet /norestart", interactive, "PowerShell", "[PWSH]", "#2563EB");
        }

        // 2. Binary inspection for standard installer signatures
        try
        {
            using var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            // Check first 32 KB
            byte[] headBuffer = new byte[Math.Min(32768, (int)fs.Length)];
            int headRead = fs.Read(headBuffer, 0, headBuffer.Length);
            string headStr = Encoding.ASCII.GetString(headBuffer, 0, headRead);

            if (headStr.Contains("NullsoftInst"))
            {
                return ($"\"{f.FullName}\" /S", interactive, "NSIS Setup", "[NSIS]", "#06B6D4");
            }
            if (headStr.Contains("Inno Setup"))
            {
                return ($"\"{f.FullName}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-", interactive, "Inno Setup", "[INNO]", "#0284C7");
            }
            if (headStr.Contains("Burn") || headStr.Contains("WixBundle"))
            {
                return ($"\"{f.FullName}\" /install /quiet /norestart", interactive, "WiX / Burn", "[WIX/BURN]", "#6366F1");
            }
            if (headStr.Contains("InstallShield"))
            {
                return ($"\"{f.FullName}\" /s /v\"/qn /norestart\"", interactive, "InstallShield", "[ISHIELD]", "#8B5CF6");
            }

            // Check tail (last 64 KB)
            if (fs.Length > 65536)
            {
                fs.Seek(-65536, SeekOrigin.End);
                byte[] tailBuffer = new byte[65536];
                int tailRead = fs.Read(tailBuffer, 0, tailBuffer.Length);
                string tailStr = Encoding.ASCII.GetString(tailBuffer, 0, tailRead);

                if (tailStr.Contains("Inno Setup"))
                {
                    return ($"\"{f.FullName}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-", interactive, "Inno Setup", "[INNO]", "#0284C7");
                }
                if (tailStr.Contains("NullsoftInst"))
                {
                    return ($"\"{f.FullName}\" /S", interactive, "NSIS Setup", "[NSIS]", "#06B6D4");
                }
                if (tailStr.Contains("Burn") || tailStr.Contains("WixBundle"))
                {
                    return ($"\"{f.FullName}\" /install /quiet /norestart", interactive, "WiX / Burn", "[WIX/BURN]", "#6366F1");
                }
            }
        }
        catch
        {
            // Ignore stream read errors and fallback to default
        }

        // Default heuristic: Inno/General silent flags
        return ($"\"{f.FullName}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-", interactive, "Universal EXE", "[EXE SETUP]", "#0284C7");
    }

    private void ApplyUsbFilter()
    {
        string query = _txtUsbSearch?.Text?.Trim().ToLowerInvariant() ?? "";
        string extFilter = _activeExtFilter ?? "ALL EXT";

        var filtered = _allUsbItems.Where(it =>
        {
            // Category filter
            if (_activeUsbFilter == "SOFTWARE" && it.Category != UsbItemCategory.Software) return false;
            if (_activeUsbFilter == "DRIVERS" && it.Category != UsbItemCategory.Driver) return false;
            if (_activeUsbFilter == "SCRIPTS" && it.Category != UsbItemCategory.Script) return false;

            // Extension filter
            if (extFilter != "ALL EXT")
            {
                string ext = (it.Extension ?? "").ToLowerInvariant();
                if (extFilter == ".bat/.cmd")
                {
                    if (ext != ".bat" && ext != ".cmd") return false;
                }
                else if (ext != extFilter)
                {
                    return false;
                }
            }

            // Search query
            if (!string.IsNullOrEmpty(query))
            {
                if (!it.Name.ToLowerInvariant().Contains(query) &&
                    !it.RelativePath.ToLowerInvariant().Contains(query) &&
                    !it.CategoryBadge.ToLowerInvariant().Contains(query))
                {
                    return false;
                }
            }

            return true;
        }).ToList();

        if (_listUsbItems != null)
        {
            _listUsbItems.ItemsSource = filtered;
        }
    }

    private void SetAllUsbItemsSelection(bool select)
    {
        foreach (var it in _allUsbItems)
        {
            it.IsSelected = select;
        }
        _listUsbItems.Items.Refresh();
        UpdateDepotMetrics();
    }

    private void SelectUsbItemsByCategory(UsbItemCategory cat)
    {
        foreach (var it in _allUsbItems)
        {
            it.IsSelected = (it.Category == cat);
        }
        _listUsbItems.Items.Refresh();
        UpdateDepotMetrics();
    }

    private void UpdateDepotMetrics()
    {
        if (_lblMetricPkgCount == null) return;

        int totalCount = _allUsbItems.Count;
        long totalBytes = _allUsbItems.Sum(x => x.FileSizeBytes);
        int selectedCount = _allUsbItems.Count(x => x.IsSelected);

        _lblMetricPkgCount.Text = $"{totalCount} Package{(totalCount == 1 ? "" : "s")}";
        _lblMetricTotalSize.Text = FormatBytes(totalBytes);
        _lblMetricSelectedCount.Text = $"{selectedCount} of {totalCount} Selected";

        if (_cmbUsbDrives?.SelectedItem is ComboBoxItem cb && cb.Content != null)
        {
            string drvText = cb.Content.ToString() ?? "";
            int paren = drvText.IndexOf('(');
            if (paren > 0) drvText = drvText.Substring(0, paren).Trim();
            _lblMetricDriveInfo.Text = drvText;
        }
        else
        {
            _lblMetricDriveInfo.Text = "No Drive Selected";
        }
    }

    private void ChangeItemPreset(string preset)
    {
        if (_listUsbItems.SelectedItem is UsbDepotItem item)
        {
            switch (preset)
            {
                case "INNO":
                    item.SilentCommand = $"\"{item.FullPath}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-";
                    item.CategoryBadge = "[INNO]";
                    item.CategoryColor = "#0284C7";
                    break;
                case "NSIS":
                    item.SilentCommand = $"\"{item.FullPath}\" /S";
                    item.CategoryBadge = "[NSIS]";
                    item.CategoryColor = "#06B6D4";
                    break;
                case "WIX":
                    item.SilentCommand = $"\"{item.FullPath}\" /install /quiet /norestart";
                    item.CategoryBadge = "[WIX/BURN]";
                    item.CategoryColor = "#6366F1";
                    break;
                case "MSI":
                    item.SilentCommand = $"msiexec.exe /i \"{item.FullPath}\" /qn /norestart ALLUSERS=1";
                    item.CategoryBadge = "[MSI]";
                    item.CategoryColor = "#2563EB";
                    break;
                case "NONE":
                    item.SilentCommand = $"\"{item.FullPath}\"";
                    item.CategoryBadge = "[GUI]";
                    item.CategoryColor = "#64748B";
                    break;
            }
            _listUsbItems.Items.Refresh();
        }
    }

    private async Task PromptRunSinglePackageAsync(UsbDepotItem item)
    {
        var res = MessageBox.Show(
            $"Deploy '{item.Name}' now?\n\n" +
            "• Click YES for Interactive GUI Mode (displays installer wizard)\n" +
            "• Click NO for Silent Background Mode\n" +
            "• Click CANCEL to abort",
            "Deploy Package", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            await RunSinglePackageAsync(item, true);
        }
        else if (res == MessageBoxResult.No)
        {
            await RunSinglePackageAsync(item, false);
        }
    }

    private async Task RunSinglePackageAsync(UsbDepotItem item, bool interactive)
    {
        if (_isBatchInstalling)
        {
            MessageBox.Show("A batch deployment is currently active. Please wait or abort the queue first.", "Depot Busy", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        item.Status = "Installing...";
        item.StatusColor = "#2563EB";
        _listUsbItems.Items.Refresh();

        string cmd = interactive ? item.InteractiveCommand : item.SilentCommand;
        if (string.IsNullOrEmpty(cmd)) cmd = item.SilentCommand;

        Log($"\n[MANUAL DEPLOY] Launching {item.Name} (Interactive={interactive})...");
        Log($"    Command: {cmd}");

        try
        {
            using var cts = new CancellationTokenSource();
            int exitCode = await RunDepotProcessAsync(cmd, cts.Token, interactive);
            if (exitCode == 0 || exitCode == 3010)
            {
                item.Status = exitCode == 3010 ? "✅ Done (Reboot Req)" : "✅ Installed";
                item.StatusColor = "#16A34A";
                Log($"    Status: SUCCESS (Exit Code {exitCode})");
            }
            else
            {
                item.Status = $"❌ Error ({exitCode})";
                item.StatusColor = "#DC2626";
                Log($"    Status: FAILED with Exit Code {exitCode}");
                if (!interactive)
                {
                    Log($"    [HINT] Try right-clicking this item and selecting '🖥️ Run Interactive GUI Wizard Now' if silent flags are unsupported.");
                }
            }
        }
        catch (Exception ex)
        {
            item.Status = "❌ Failed";
            item.StatusColor = "#DC2626";
            Log($"    Status: EXCEPTION: {ex.Message}");
        }

        _listUsbItems.Items.Refresh();
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        double d = bytes;
        while (d >= 1024 && i < suffixes.Length - 1)
        {
            d /= 1024;
            i++;
        }
        return $"{d:0.##} {suffixes[i]}";
    }

    #endregion

    #region Tab 1 Execution Engine: Sequential Silent Batch Installer

    private async Task ExecuteBatchUsbInstallAsync()
    {
        var selected = _allUsbItems.Where(it => it.IsSelected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("Please select at least one package or driver to install.", "No Selection", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        bool isInteractive = _chkInteractiveMode?.IsChecked == true;
        string modeNotice = isInteractive ? "Running in INTERACTIVE GUI Mode (installer wizards will display)." : "Running in SILENT AUTOMATED Mode.";

        var confirm = MessageBox.Show(
            $"Are you ready to deploy {selected.Count} package(s) from USB?\n\n" +
            $"{modeNotice}\n\nProceed with installation queue?",
            "Confirm USB Deployment", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        _isBatchInstalling = true;
        _batchCancelCts = new CancellationTokenSource();
        _btnBatchInstall.IsEnabled = false;
        _btnAbortBatch.IsEnabled = true;
        _progUsbBatch.Visibility = Visibility.Visible;
        _progUsbBatch.Minimum = 0;
        _progUsbBatch.Maximum = selected.Count;
        _progUsbBatch.Value = 0;

        Log($"\n=======================================================");
        Log($"[USB BATCH DEPLOYMENT STARTED] Installing {selected.Count} packages (Interactive={isInteractive})...");
        Log($"=======================================================");

        // 1. Optional System Restore Point
        if (_chkCreateRestorePoint.IsChecked == true)
        {
            _lblUsbBatchStatus.Text = "Creating System Restore Point before installation...";
            Log("[RESTORE POINT] Initiating system checkpoint...");
            await ExecuteAsync("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"Checkpoint-Computer -Description 'SVLL USB Depot Batch Deployment' -RestorePointType 'APPLICATION_INSTALL' -ErrorAction SilentlyContinue\"");
        }

        int successCount = 0;
        int failCount = 0;

        for (int i = 0; i < selected.Count; i++)
        {
            if (_batchCancelCts.IsCancellationRequested)
            {
                Log("[USB BATCH DEPLOYMENT] Queue aborted by operator.");
                break;
            }

            var item = selected[i];
            item.Status = "Installing...";
            item.StatusColor = "#2563EB"; // Blue
            _listUsbItems.Items.Refresh();

            _lblUsbBatchStatus.Text = $"[{i + 1}/{selected.Count}] Installing {item.Name}...";
            _progUsbBatch.Value = i;

            string cmdToRun = isInteractive ? item.InteractiveCommand : item.SilentCommand;
            if (string.IsNullOrEmpty(cmdToRun)) cmdToRun = item.SilentCommand;

            Log($"\n--> [{i + 1}/{selected.Count}] DEPLOYING: {item.Name} ({item.CategoryBadge})");
            Log($"    Command: {cmdToRun}");

            int exitCode = -1;
            try
            {
                exitCode = await RunDepotProcessAsync(cmdToRun, _batchCancelCts.Token, isInteractive);
                if (exitCode == 0 || exitCode == 3010) // 3010 = reboot required (success)
                {
                    item.Status = exitCode == 3010 ? "✅ Done (Reboot Req)" : "✅ Installed";
                    item.StatusColor = "#16A34A"; // Green
                    successCount++;
                    Log($"    Status: COMPLETED (Exit Code: {exitCode})");
                }
                else
                {
                    item.Status = $"❌ Error ({exitCode})";
                    item.StatusColor = "#DC2626"; // Red
                    failCount++;
                    Log($"    Status: FAILED with Exit Code: {exitCode}");
                    if (!isInteractive)
                    {
                        Log($"    [HINT] If silent mode failed, right-click '{item.Name}' and choose '🖥️ Run Interactive GUI Wizard Now' or check 'Run Interactive GUI'.");
                    }
                }
            }
            catch (Exception ex)
            {
                item.Status = "❌ Failed";
                item.StatusColor = "#DC2626";
                failCount++;
                Log($"    Status: EXCEPTION: {ex.Message}");
            }

            _listUsbItems.Items.Refresh();
        }

        _progUsbBatch.Value = selected.Count;

        // Save deployment profile to USB if requested
        if (_chkSaveDeployJson.IsChecked == true)
        {
            SaveDepotManifestProfile(selected);
        }

        _isBatchInstalling = false;
        _btnBatchInstall.IsEnabled = true;
        _btnAbortBatch.IsEnabled = false;

        string summary = $"Batch Deployment Completed.\n\nSucceeded: {successCount}\nFailed: {failCount}\nTotal Processed: {selected.Count}";
        _lblUsbBatchStatus.Text = summary.Replace("\n\n", " | ").Replace("\n", " ");
        Log($"\n=======================================================");
        Log($"[USB BATCH DEPLOYMENT FINISHED] {summary}");
        Log($"=======================================================\n");

        MessageBox.Show(summary, "Batch Deployment Summary", MessageBoxButton.OK,
            failCount == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void CancelBatchInstallation()
    {
        if (_isBatchInstalling && _batchCancelCts != null)
        {
            _batchCancelCts.Cancel();
            _lblUsbBatchStatus.Text = "Cancelling installation queue...";
        }
    }

    private async Task<int> RunDepotProcessAsync(string commandLine, CancellationToken ct, bool forceInteractive = false)
    {
        return await Task.Run(() =>
        {
            // Parse executable and arguments
            string exe = "";
            string args = "";

            commandLine = commandLine.Trim();
            if (commandLine.StartsWith("\""))
            {
                int nextQuote = commandLine.IndexOf('"', 1);
                if (nextQuote != -1)
                {
                    exe = commandLine.Substring(1, nextQuote - 1);
                    args = commandLine.Substring(nextQuote + 1).Trim();
                }
                else
                {
                    exe = commandLine;
                }
            }
            else
            {
                int firstSpace = commandLine.IndexOf(' ');
                if (firstSpace != -1)
                {
                    exe = commandLine.Substring(0, firstSpace);
                    args = commandLine.Substring(firstSpace + 1).Trim();
                }
                else
                {
                    exe = commandLine;
                }
            }

            // CRITICAL FIX: Determine correct WorkingDirectory so companion files (.cab, archives, scripts) resolve properly
            string workDir = "";
            try
            {
                if (File.Exists(exe))
                {
                    workDir = Path.GetDirectoryName(exe) ?? "";
                }
                else if (!string.IsNullOrEmpty(_txtCustomFolderPath?.Text) && Directory.Exists(_txtCustomFolderPath.Text))
                {
                    workDir = _txtCustomFolderPath.Text;
                }
            }
            catch { }

            bool isInteractive = forceInteractive || (_chkInteractiveMode != null && _chkInteractiveMode.IsChecked == true);

            if (isInteractive)
            {
                Dispatcher.Invoke(() => Log($"    [MODE] Launching in elevated GUI mode (WorkDir: '{workDir}')..."));
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    WorkingDirectory = workDir,
                    UseShellExecute = true,
                    Verb = "runas"
                };

                using var p = Process.Start(psi);
                if (p == null) return -1;

                while (!p.WaitForExit(500))
                {
                    if (ct.IsCancellationRequested)
                    {
                        try { p.Kill(); } catch { }
                        return -999;
                    }
                }

                return p.ExitCode;
            }
            else
            {
                using var p = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = exe,
                        Arguments = args,
                        WorkingDirectory = workDir,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                p.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        Dispatcher.Invoke(() => Log($"    [OUT] {e.Data}"));
                    }
                };
                p.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        Dispatcher.Invoke(() => Log($"    [ERR] {e.Data}"));
                    }
                };

                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                // 15-minute timeout protection so stalled silent installers don't hang indefinitely
                var startTime = DateTime.Now;
                var maxDuration = TimeSpan.FromMinutes(15);

                while (!p.WaitForExit(500))
                {
                    if (ct.IsCancellationRequested)
                    {
                        try { p.Kill(); } catch { }
                        return -999;
                    }

                    if (DateTime.Now - startTime > maxDuration)
                    {
                        Dispatcher.Invoke(() => Log($"    [TIMEOUT] Process '{exe}' exceeded 15 minute limit without finishing. Terminating..."));
                        try { p.Kill(); } catch { }
                        return -1001;
                    }
                }

                return p.ExitCode;
            }
        });
    }

    private void SaveDepotManifestProfile(List<UsbDepotItem> items)
    {
        string rootPath = _txtCustomFolderPath.Text.Trim();
        if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath)) return;

        try
        {
            string profilePath = Path.Combine(rootPath, "SVLL_Depot", "deploy_installed_profile.json");
            var profileData = new
            {
                HostName = Environment.MachineName,
                InstalledDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Items = items.Select(it => new
                {
                    it.Name,
                    it.CategoryBadge,
                    it.RelativePath,
                    it.SilentCommand,
                    it.Status
                })
            };

            string json = JsonSerializer.Serialize(profileData, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(profilePath, json);
            Log($"[USB PROFILE] Saved deployment record to {profilePath}");
        }
        catch (Exception ex)
        {
            Log($"[USB PROFILE ERROR] {ex.Message}");
        }
    }

    #endregion

    #region Tab 2: Automated Driver Finder Implementation (WMI + WHQL + OEM)

    private async Task DetectOemSystemSpecsAsync()
    {
        string make = "Unknown";
        string model = "Unknown";
        string serial = "Unknown";

        await Task.Run(() =>
        {
            try
            {
                using var csSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem");
                foreach (var obj in csSearcher.Get())
                {
                    make = obj["Manufacturer"]?.ToString()?.Trim() ?? "Unknown";
                    model = obj["Model"]?.ToString()?.Trim() ?? "Unknown";
                    break;
                }

                using var biosSearcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS");
                foreach (var obj in biosSearcher.Get())
                {
                    serial = obj["SerialNumber"]?.ToString()?.Trim() ?? "Unknown";
                    break;
                }
            }
            catch (Exception ex)
            {
                Log($"[OEM DETECT ERROR] {ex.Message}");
            }
        });

        _detectedOemMake = make;
        _detectedOemModel = model;
        _detectedOemSerial = serial;

        Dispatcher.Invoke(() =>
        {
            _lblOemSystemInfo.Text = $"Manufacturer: {make}  |  Model: {model}  |  Serial / Service Tag: {serial}";
        });
    }

    private void OpenOemDriverPortal()
    {
        string make = _detectedOemMake.ToLowerInvariant();
        string url = "https://www.google.com/search?q=" + Uri.EscapeDataString($"{_detectedOemMake} {_detectedOemModel} drivers support");

        if (make.Contains("dell"))
        {
            url = string.IsNullOrEmpty(_detectedOemSerial) || _detectedOemSerial == "Unknown"
                ? "https://www.dell.com/support/home/en-us?app=drivers"
                : $"https://www.dell.com/support/home/en-us/product-support/servicetag/{_detectedOemSerial}/drivers";
        }
        else if (make.Contains("lenovo"))
        {
            url = string.IsNullOrEmpty(_detectedOemSerial) || _detectedOemSerial == "Unknown"
                ? "https://pcsupport.lenovo.com/us/en/"
                : $"https://pcsupport.lenovo.com/us/en/products/search?query={_detectedOemSerial}";
        }
        else if (make.Contains("hp") || make.Contains("hewlett"))
        {
            url = "https://support.hp.com/us-en/drivers/laptops";
        }
        else if (make.Contains("asus"))
        {
            url = "https://www.asus.com/support/Download-Center/";
        }
        else if (make.Contains("acer"))
        {
            url = "https://www.acer.com/us-en/support/drivers-and-manuals";
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            Log($"[OEM PORTAL] Opened browser to: {url}");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open browser: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LaunchOrDownloadOemDriverTool()
    {
        string make = _detectedOemMake.ToLowerInvariant();

        // 1. Dell Command Update
        if (make.Contains("dell"))
        {
            string[] dellPaths =
            {
                @"C:\Program Files\Dell\CommandUpdate\dcu-cli.exe",
                @"C:\Program Files (x86)\Dell\CommandUpdate\dcu-cli.exe",
                @"C:\Program Files\Dell\CommandUpdate\DellCommandUpdate.exe"
            };
            string? found = dellPaths.FirstOrDefault(File.Exists);
            if (found != null)
            {
                Process.Start(new ProcessStartInfo { FileName = found, UseShellExecute = true });
                Log($"[OEM TOOL] Launched Dell Command | Update: {found}");
                return;
            }

            var res = MessageBox.Show(
                "Dell Command | Update is not installed on this system.\n\nWould you like to open the official Dell download page?",
                "Dell Command | Update", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo { FileName = "https://www.dell.com/support/kbdoc/en-us/000177325/dell-command-update", UseShellExecute = true });
            }
            return;
        }

        // 2. Lenovo System Update / Commercial Vantage
        if (make.Contains("lenovo"))
        {
            string lenovoPath = @"C:\Program Files (x86)\Lenovo\System Update\tvsu.exe";
            if (File.Exists(lenovoPath))
            {
                Process.Start(new ProcessStartInfo { FileName = lenovoPath, UseShellExecute = true });
                Log($"[OEM TOOL] Launched Lenovo System Update: {lenovoPath}");
                return;
            }

            var res = MessageBox.Show(
                "Lenovo System Update is not installed on this system.\n\nWould you like to open the official Lenovo download page?",
                "Lenovo System Update", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo { FileName = "https://support.lenovo.com/us/en/downloads/ds012808", UseShellExecute = true });
            }
            return;
        }

        // 3. HP Support Assistant
        if (make.Contains("hp") || make.Contains("hewlett"))
        {
            string hpPath = @"C:\Program Files (x86)\Hewlett-Packard\HP Support Framework\HPSA\HPSF.exe";
            if (File.Exists(hpPath))
            {
                Process.Start(new ProcessStartInfo { FileName = hpPath, UseShellExecute = true });
                Log($"[OEM TOOL] Launched HP Support Assistant: {hpPath}");
                return;
            }

            var res = MessageBox.Show(
                "HP Support Assistant is not installed on this system.\n\nWould you like to open the official HP download page?",
                "HP Support Assistant", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo { FileName = "https://www.hp.com/go/hpsupportassistant", UseShellExecute = true });
            }
            return;
        }

        // Generic / Intel Driver Assistant
        var intelPrompt = MessageBox.Show(
            "Would you like to open the Intel Driver & Support Assistant (DSA) which automatically detects and updates Intel Wi-Fi, Bluetooth, GPU, and Chipset drivers?",
            "Intel Driver & Support Assistant", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (intelPrompt == MessageBoxResult.Yes)
        {
            Process.Start(new ProcessStartInfo { FileName = "https://www.intel.com/content/www/us/en/support/detect.html", UseShellExecute = true });
        }
    }

    private async Task TriggerPnpRescanAsync()
    {
        Log("[PNP RESCAN] Triggering device bus re-enumeration (pnputil /scan-devices)...");
        await ExecuteAsync("pnputil.exe", "/scan-devices");
        Log("[PNP RESCAN] Kernel re-enumeration complete.");
        await ScanMissingDevicesAndWhqlDriversAsync(false);
    }

    private async Task ScanMissingDevicesAndWhqlDriversAsync(bool searchWhql)
    {
        _progDriverScan.Visibility = Visibility.Visible;
        _progDriverScan.IsIndeterminate = true;
        _lblDriverScanStatus.Text = "Scanning system hardware for missing drivers (Yellow Bangs)...";

        _missingDevices.Clear();

        // 1. Scan Missing & Problem Devices (WMI Win32_PnPEntity)
        await Task.Run(() =>
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT Name, DeviceID, ClassGuid, Manufacturer, ConfigManagerErrorCode, Status FROM Win32_PnPEntity WHERE ConfigManagerErrorCode > 0");

                foreach (var obj in searcher.Get())
                {
                    int errCode = 0;
                    if (obj["ConfigManagerErrorCode"] != null)
                        int.TryParse(obj["ConfigManagerErrorCode"].ToString(), out errCode);

                    string name = obj["Name"]?.ToString() ?? "Unknown Device";
                    string devId = obj["DeviceID"]?.ToString() ?? "";
                    string mfg = obj["Manufacturer"]?.ToString() ?? "Unknown";

                    string desc = GetPnpErrorDescription(errCode);

                    _missingDevices.Add(new MissingHardwareDeviceItem
                    {
                        DeviceName = name,
                        DeviceId = devId,
                        HardwareId = devId,
                        ClassName = GetClassFromGuid(obj["ClassGuid"]?.ToString() ?? ""),
                        Manufacturer = mfg,
                        StatusCode = errCode,
                        ProblemDescription = $"Code {errCode}: {desc}",
                        Status = "Problem Device"
                    });
                }
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => Log($"[HARDWARE SCAN ERROR] {ex.Message}"));
            }
        });

        _listMissingDevices.ItemsSource = null;
        _listMissingDevices.ItemsSource = _missingDevices;

        if (_missingDevices.Count > 0)
        {
            _lblMissingDevicesHeader.Text = $"1. MISSING OR UNCONFIGURED HARDWARE DEVICES ({_missingDevices.Count} YELLOW EXCLAMATION MARKS DETECTED):";
            _lblMissingDevicesHeader.Foreground = SvllRed;
            Log($"[HARDWARE SCAN] Found {_missingDevices.Count} problem/missing device(s).");
        }
        else
        {
            _lblMissingDevicesHeader.Text = "1. MISSING OR UNCONFIGURED HARDWARE DEVICES (✅ 0 PROBLEM DEVICES DETECTED - ALL HARDWARE DRIVERS OK):";
            _lblMissingDevicesHeader.Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129));
            Log("[HARDWARE SCAN] All system hardware devices are operating normally.");
        }

        // 2. Query Windows Update WHQL Driver Catalog if requested
        if (searchWhql)
        {
            _lblDriverScanStatus.Text = "Querying Microsoft Windows Update WHQL Driver Catalog for matching drivers...";
            _whqlDrivers.Clear();

            await Task.Run(() =>
            {
                try
                {
                    // PowerShell worker script for COM API search
                    string psCmd =
                        "$ErrorActionPreference = 'SilentlyContinue'; " +
                        "$Session = New-Object -ComObject Microsoft.Update.Session; " +
                        "$Searcher = $Session.CreateUpdateSearcher(); " +
                        "$Searcher.ServerSelection = 2; " +
                        "$Result = $Searcher.Search(\"IsInstalled=0 and Type='Driver'\"); " +
                        "if ($Result.Updates.Count -gt 0) { " +
                        "  foreach ($u in $Result.Updates) { " +
                        "    Write-Host \"[WHQL_DRIVER]|$($u.Title)|$($u.DriverClass)|$($u.DriverModel)|$($u.DriverProvider)|$($u.LastDeploymentChangeTime)\"; " +
                        "  } " +
                        "} else { " +
                        "  Write-Host '[WHQL_NONE]'; " +
                        "}";

                    using var p = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "powershell.exe",
                            Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{psCmd}\"",
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            CreateNoWindow = true
                        }
                    };

                    p.Start();
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();

                    using var reader = new StringReader(output);
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.StartsWith("[WHQL_DRIVER]|"))
                        {
                            string[] parts = line.Split('|');
                            if (parts.Length >= 6)
                            {
                                _whqlDrivers.Add(new WhqlDriverPackageItem
                                {
                                    IsSelected = true,
                                    Title = parts[1],
                                    DriverClass = parts[2],
                                    DriverModel = parts[3],
                                    DriverProvider = parts[4],
                                    DriverDate = parts[5],
                                    Status = "Available from Microsoft WHQL",
                                    StatusColor = "#16A34A"
                                });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => Log($"[WHQL DRIVER SEARCH ERROR] {ex.Message}"));
                }
            });

            _listWhqlDrivers.ItemsSource = null;
            _listWhqlDrivers.ItemsSource = _whqlDrivers;

            _lblDriverScanStatus.Text = _whqlDrivers.Count > 0
                ? $"Found {_whqlDrivers.Count} certified WHQL driver package(s) ready for download."
                : "No pending uninstalled drivers found on Microsoft WHQL Catalog (System is up to date).";

            Log($"[WHQL DRIVER SEARCH] Search completed. Found {_whqlDrivers.Count} matching driver package(s).");
        }
        else
        {
            _lblDriverScanStatus.Text = "Hardware device scan complete. Click 'Search Windows Update WHQL Drivers' to check cloud catalog.";
        }

        _progDriverScan.IsIndeterminate = false;
        _progDriverScan.Visibility = Visibility.Collapsed;
    }

    private static string GetPnpErrorDescription(int code)
    {
        return code switch
        {
            1 => "Device is not configured correctly",
            10 => "Device cannot start (Hardware or driver issue)",
            14 => "Device requires computer reboot",
            18 => "Reinstall drivers for this device",
            28 => "Drivers for this device are NOT INSTALLED (Yellow Bang)",
            31 => "Windows cannot load driver (Driver missing/corrupt)",
            39 => "Driver corrupted or missing from system store",
            43 => "Windows has stopped this device (Reported problem)",
            _ => "Hardware driver configuration error"
        };
    }

    private static string GetClassFromGuid(string guid)
    {
        guid = guid.Trim('{', '}').ToLowerInvariant();
        return guid switch
        {
            "4d36e972-e325-11ce-bfc1-08002be10318" => "Network Adapter",
            "4d36e968-e325-11ce-bfc1-08002be10318" => "Display / GPU",
            "4d36e96c-e325-11ce-bfc1-08002be10318" => "Audio / Sound",
            "4d36e97d-e325-11ce-bfc1-08002be10318" => "System / Chipset",
            "36fc9e60-c465-11cf-8056-444553540000" => "USB Controller",
            "e0cbf06c-cdb3-4647-bb8a-263b43f0f974" => "Bluetooth",
            "4d36e967-e325-11ce-bfc1-08002be10318" => "Storage / Disk",
            _ => "System Device"
        };
    }

    private async Task ExecuteWhqlDriverInstallAsync()
    {
        var selected = _whqlDrivers.Where(d => d.IsSelected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("Please search for WHQL drivers and select at least one driver package to install.", "No Drivers Selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Download and install {selected.Count} WHQL-certified driver package(s) via Microsoft Windows Update Agent?",
            "Confirm Driver Installation", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        _btnWhqlInstall.IsEnabled = false;
        _progDriverScan.Visibility = Visibility.Visible;
        _progDriverScan.IsIndeterminate = true;
        _lblDriverScanStatus.Text = "Downloading and installing certified drivers from Microsoft WHQL Catalog...";

        Log($"\n[WHQL DRIVER DEPLOYMENT] Initiating download & installation for {selected.Count} driver packages...");

        await Task.Run(async () =>
        {
            string psScript =
                "$ErrorActionPreference = 'SilentlyContinue'; " +
                "$Session = New-Object -ComObject Microsoft.Update.Session; " +
                "$Searcher = $Session.CreateUpdateSearcher(); " +
                "$Searcher.ServerSelection = 2; " +
                "$Result = $Searcher.Search(\"IsInstalled=0 and Type='Driver'\"); " +
                "if ($Result.Updates.Count -gt 0) { " +
                "  $UpdatesToDownload = New-Object -ComObject Microsoft.Update.UpdateColl; " +
                "  foreach ($u in $Result.Updates) { $UpdatesToDownload.Add($u) | Out-Null }; " +
                "  $Downloader = $Session.CreateUpdateDownloader(); " +
                "  $Downloader.Updates = $UpdatesToDownload; " +
                "  Write-Host 'Downloading WHQL driver payload...'; " +
                "  $DownResult = $Downloader.Download(); " +
                "  $UpdatesToInstall = New-Object -ComObject Microsoft.Update.UpdateColl; " +
                "  foreach ($u in $Result.Updates) { if ($u.IsDownloaded) { $UpdatesToInstall.Add($u) | Out-Null } }; " +
                "  $Installer = $Session.CreateUpdateInstaller(); " +
                "  $Installer.Updates = $UpdatesToInstall; " +
                "  Write-Host 'Installing drivers into Windows Driver Store...'; " +
                "  $InstResult = $Installer.Install(); " +
                "  Write-Host \"Installation Result Code: $($InstResult.ResultCode)\"; " +
                "} else { " +
                "  Write-Host 'No pending WHQL drivers to install.'; " +
                "}";

            await ExecuteAsync("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -Command \"{psScript}\"");
        });

        // Trigger PnP bus rescan to bind installed drivers
        await ExecuteAsync("pnputil.exe", "/scan-devices");

        _progDriverScan.IsIndeterminate = false;
        _progDriverScan.Visibility = Visibility.Collapsed;
        _btnWhqlInstall.IsEnabled = true;

        MessageBox.Show("WHQL Driver installation completed. Re-checking hardware devices...", "Driver Installation Finished", MessageBoxButton.OK, MessageBoxImage.Information);
        await ScanMissingDevicesAndWhqlDriversAsync(true);
    }

    #endregion

    #region Tab 3: Driver Backup / Export Implementation

    private async Task ExecuteDriverBackupAsync()
    {
        string targetDir = _txtExportTargetDir.Text.Trim();
        if (string.IsNullOrEmpty(targetDir))
        {
            MessageBox.Show("Please choose a valid destination folder for driver backup.", "Export Drivers", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Export all installed third-party drivers into:\n{targetDir}?\n\n" +
            "This will create organized .INF packages that can be used on other machines.",
            "Confirm Driver Export", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to create destination folder: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _btnExportDrivers.IsEnabled = false;
        _progDriverExport.Visibility = Visibility.Visible;
        _progDriverExport.IsIndeterminate = true;
        _lblDriverExportStatus.Text = $"Exporting drivers to '{targetDir}' using pnputil /export-driver...";

        Log($"\n[DRIVER BACKUP] Exporting third-party drivers to: {targetDir}");

        await Task.Run(async () =>
        {
            await ExecuteAsync("pnputil.exe", $"/export-driver * \"{targetDir}\"");
        });

        _progDriverExport.IsIndeterminate = false;
        _progDriverExport.Visibility = Visibility.Collapsed;
        _btnExportDrivers.IsEnabled = true;

        int exportedInfCount = 0;
        try
        {
            exportedInfCount = Directory.GetFiles(targetDir, "*.inf", SearchOption.AllDirectories).Length;
        }
        catch { }

        string doneMsg = $"Driver export completed successfully!\n\nExported {exportedInfCount} .INF driver package(s) into:\n{targetDir}";
        _lblDriverExportStatus.Text = $"Export complete: {exportedInfCount} driver package(s) saved.";
        Log($"[DRIVER BACKUP] Finished. {exportedInfCount} driver packages exported to {targetDir}");

        MessageBox.Show(doneMsg, "Driver Backup Completed", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    #endregion

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name.Replace(' ', '_');
    }
}

public class StringToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrEmpty(hex))
        {
            try
            {
                return (SolidColorBrush)new BrushConverter().ConvertFrom(hex)!;
            }
            catch
            {
                return Brushes.SlateGray;
            }
        }
        return Brushes.SlateGray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
