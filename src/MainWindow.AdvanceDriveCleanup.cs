#if BUILD_ADMIN
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // =========================================================================
    // HUB 9 (ADMIN ONLY): ADVANCED STORAGE & DRIVE CLEANUP STUDIO
    // Accurately scans, categorizes, displays data locations, and selectively purges
    // Windows caches, update payloads, user junk, and large unneeded files.
    // =========================================================================

    public class StorageCategoryItem
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Icon { get; set; } = "📁";
        public string Description { get; set; } = "";
        public List<string> TargetPaths { get; set; } = new();
        public bool IsChecked { get; set; } = true;
        public long TotalBytes { get; set; } = 0;
        public int FileCount { get; set; } = 0;
        public string RiskLevel { get; set; } = "SAFE"; // SAFE, RECOMMENDED, REVIEW
        public string FormattedSize => FormatStorageBytes(TotalBytes);
        public string FormattedCount => $"{FileCount:N0} files";
    }

    public class LargeStorageFileItem
    {
        public string FilePath { get; set; } = "";
        public string FileName { get; set; } = "";
        public long FileSizeBytes { get; set; } = 0;
        public DateTime LastModified { get; set; }
        public string Extension { get; set; } = "";
        public bool IsSelected { get; set; } = false;
        public string FormattedSize => FormatStorageBytes(FileSizeBytes);
    }

    // UI Elements for Advance Drive Cleanup
    private ComboBox _cmbCleanupDrive = null!;
    private ProgressBar _pbCleanupDriveUsage = null!;
    private TextBlock _lblCleanupDriveTitle = null!;
    private TextBlock _lblCleanupDriveSpace = null!;
    private TextBlock _lblCleanupSelectedSummary = null!;
    private Button _btnRunCleanupScan = null!;
    private Button _btnExecuteCleanup = null!;
    private ProgressBar _pbCleanupActionProgress = null!;
    private TextBlock _lblCleanupActionStatus = null!;
    private StackPanel _stackCleanupCategories = null!;
    private ListView _listLargeFiles = null!;
    private TextBox _txtCleanupLog = null!;

    private readonly List<StorageCategoryItem> _cleanupCategories = new();
    private readonly ObservableCollection<LargeStorageFileItem> _largeFilesFound = new();
    private bool _isCleanupScanning = false;
    private bool _isCleanupExecuting = false;

    public UIElement BuildAdvanceDriveCleanupView()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 10, 0)
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };

        // Pre-initialize state labels to guarantee 100% null safety across all callbacks
        _lblCleanupDriveTitle = new TextBlock
        {
            Text = "Drive C: [System]",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        };

        _lblCleanupDriveSpace = new TextBlock
        {
            Text = "Free: calculating...  •  Total: calculating...",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle
        };

        _pbCleanupDriveUsage = new ProgressBar
        {
            Height = 12,
            Value = 0,
            Maximum = 100,
            Foreground = SvllBlue,
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderThickness = new Thickness(0)
        };

        _lblCleanupSelectedSummary = new TextBlock
        {
            Text = "Selected for Cleanup: 0 B  •  0 items selected",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Margin = new Thickness(0, 0, 0, 4)
        };

        _lblCleanupActionStatus = new TextBlock
        {
            Text = "Ready to scan or execute selective drive cleanup.",
            FontSize = 11,
            Foreground = TextSubtle
        };

        _pbCleanupActionProgress = new ProgressBar
        {
            Height = 6,
            Value = 0,
            Maximum = 100,
            Foreground = SvllBlue,
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 8, 0, 0),
            Visibility = Visibility.Collapsed
        };

        _btnExecuteCleanup = new Button
        {
            Content = "🧹 Clean Selected Items Now",
            Height = 36,
            Padding = new Thickness(18, 0, 18, 0),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };

        _txtCleanupLog = new TextBox
        {
            Height = 120,
            Background = Brushes.Transparent,
            Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(203, 213, 225)) : new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            BorderThickness = new Thickness(0),
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 10.5,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Text = $"[{DateTime.Now:HH:mm:ss}] Advance Drive Cleanup initialized. Select a drive and click 'Deep Scan Drive' to begin.\n"
        };

        // 1. Top Executive Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var badgeStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };

        var badgeHub = new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 8, 0)
        };
        badgeHub.Child = new TextBlock { Text = "HUB 9 • ADMIN CENTER", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = InfoText };
        badgeStack.Children.Add(badgeHub);

        var badgeSecure = new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2)
        };
        badgeSecure.Child = new TextBlock { Text = "ENTERPRISE DRIVE CLEANER", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = SuccessText };
        badgeStack.Children.Add(badgeSecure);
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "ADVANCED STORAGE ANALYSIS & SELECTIVE DRIVE CLEANUP",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 4)
        });

        titleStack.Children.Add(new TextBlock
        {
            Text = "Accurately scans system storage, update caches, bloated user temp, browser data, and oversized files. Review byte-level breakdown and selectively purge safe items without impacting running applications.",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        bannerGrid.Children.Add(titleStack);

        // Drive picker & Action controls
        var rightControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        rightControls.Children.Add(new TextBlock
        {
            Text = "Select Drive:",
            FontWeight = FontWeights.SemiBold,
            FontSize = 11.5,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });

        _cmbCleanupDrive = new ComboBox
        {
            Width = 140,
            Height = 32,
            FontSize = 11,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        PopulateCleanupDrives();
        _cmbCleanupDrive.SelectionChanged += (s, e) => RefreshDriveCapacityMeter();
        rightControls.Children.Add(_cmbCleanupDrive);

        _btnRunCleanupScan = new Button
        {
            Content = "🔍 Deep Scan Drive",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _btnRunCleanupScan.Click += async (s, e) => await StartDeepCleanupScanAsync();
        rightControls.Children.Add(_btnRunCleanupScan);

        var btnQuickClean = new Button
        {
            Content = "⚡ 1-Click Quick Clean",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 4, 0)
        };
        btnQuickClean.Click += async (s, e) => await ExecuteQuickJunkCleanAsync();
        rightControls.Children.Add(btnQuickClean);

        bannerGrid.Children.Add(rightControls);
        Grid.SetColumn(rightControls, 1);

        topBanner.Child = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Drive Capacity Meter Card
        var driveMeterCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var meterGrid = new Grid();
        meterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        meterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var meterHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        meterHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        meterHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        meterHeader.Children.Add(_lblCleanupDriveTitle);
        meterHeader.Children.Add(_lblCleanupDriveSpace);
        Grid.SetColumn(_lblCleanupDriveSpace, 1);
        meterGrid.Children.Add(meterHeader);

        Grid.SetRow(_pbCleanupDriveUsage, 1);
        meterGrid.Children.Add(_pbCleanupDriveUsage);

        driveMeterCard.Child = meterGrid;
        root.Children.Add(driveMeterCard);

        // 3. Main Content Split: Categories & Selection (Left) and Large File Hunter (Right)
        var splitGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) }); // Categories
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); // Spacer
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // Large Files

        // Left Panel: System & Application Categories Card
        var leftCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16)
        };

        var leftStack = new StackPanel();

        var catHeaderGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        catHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        catHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        catHeaderGrid.Children.Add(new TextBlock
        {
            Text = "STORAGE CATEGORIES & CACHE BREAKDOWN",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        });

        var selectToggles = new StackPanel { Orientation = Orientation.Horizontal };
        var btnSelectAll = new Button
        {
            Content = "Select All Safe",
            Height = 24,
            Padding = new Thickness(8, 0, 8, 0),
            FontSize = 10,
            Margin = new Thickness(0, 0, 6, 0),
            Background = Brushes.Transparent,
            Foreground = SvllBlue,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnSelectAll.Click += (s, e) => ToggleAllCategories(true);
        selectToggles.Children.Add(btnSelectAll);

        var btnDeselectAll = new Button
        {
            Content = "Deselect All",
            Height = 24,
            Padding = new Thickness(8, 0, 8, 0),
            FontSize = 10,
            Background = Brushes.Transparent,
            Foreground = TextSubtle,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnDeselectAll.Click += (s, e) => ToggleAllCategories(false);
        selectToggles.Children.Add(btnDeselectAll);

        catHeaderGrid.Children.Add(selectToggles);
        Grid.SetColumn(selectToggles, 1);
        leftStack.Children.Add(catHeaderGrid);

        _stackCleanupCategories = new StackPanel();
        InitializeStorageCategories();
        RenderStorageCategoriesUI();
        leftStack.Children.Add(_stackCleanupCategories);

        leftCard.Child = leftStack;
        Grid.SetColumn(leftCard, 0);
        splitGrid.Children.Add(leftCard);

        // Right Panel: Large File Hunter Card
        var rightCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16)
        };

        var rightStack = new StackPanel();
        var rightHeaderGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        rightHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rightHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        rightHeaderGrid.Children.Add(new TextBlock
        {
            Text = "LARGE FILES SCANNER (> 100 MB)",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            VerticalAlignment = VerticalAlignment.Center
        });

        var btnDeleteSelectedLarge = new Button
        {
            Content = "🗑️ Delete Selected Large",
            Height = 24,
            Padding = new Thickness(8, 0, 8, 0),
            FontSize = 10,
            Background = new SolidColorBrush(Color.FromRgb(185, 28, 28)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnDeleteSelectedLarge.Click += async (s, e) => await DeleteSelectedLargeFilesAsync();
        rightHeaderGrid.Children.Add(btnDeleteSelectedLarge);
        Grid.SetColumn(btnDeleteSelectedLarge, 1);
        rightStack.Children.Add(rightHeaderGrid);

        rightStack.Children.Add(new TextBlock
        {
            Text = "Identifies massive installer files, forgotten ISOs, VM disks, and video archives on the selected drive.",
            FontSize = 10.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap
        });

        _listLargeFiles = new ListView
        {
            Height = 360,
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : Brushes.White,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            ItemsSource = _largeFilesFound
        };

        var gv = new GridView();
        var colCheck = new GridViewColumn { Header = "Del", Width = 36 };
        var cellTemplate = new DataTemplate();
        var cbFactory = new FrameworkElementFactory(typeof(CheckBox));
        cbFactory.SetBinding(CheckBox.IsCheckedProperty, new System.Windows.Data.Binding("IsSelected"));
        cbFactory.SetValue(CheckBox.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cellTemplate.VisualTree = cbFactory;
        colCheck.CellTemplate = cellTemplate;
        gv.Columns.Add(colCheck);

        gv.Columns.Add(new GridViewColumn { Header = "File Name", Width = 150, DisplayMemberBinding = new System.Windows.Data.Binding("FileName") });
        gv.Columns.Add(new GridViewColumn { Header = "Size", Width = 75, DisplayMemberBinding = new System.Windows.Data.Binding("FormattedSize") });
        gv.Columns.Add(new GridViewColumn { Header = "Extension", Width = 65, DisplayMemberBinding = new System.Windows.Data.Binding("Extension") });
        gv.Columns.Add(new GridViewColumn { Header = "Path", Width = 180, DisplayMemberBinding = new System.Windows.Data.Binding("FilePath") });
        _listLargeFiles.View = gv;

        rightStack.Children.Add(_listLargeFiles);
        rightCard.Child = rightStack;
        Grid.SetColumn(rightCard, 2);
        splitGrid.Children.Add(rightCard);

        root.Children.Add(splitGrid);

        // 4. Action Execution Bar Card
        var actionCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var actionGrid = new Grid();
        actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var actionLeft = new StackPanel();
        actionLeft.Children.Add(_lblCleanupSelectedSummary);
        UpdateSelectedSummary();

        actionLeft.Children.Add(_lblCleanupActionStatus);
        actionLeft.Children.Add(_pbCleanupActionProgress);
        actionGrid.Children.Add(actionLeft);

        var actionButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _btnExecuteCleanup.Click += async (s, e) => await ExecuteSelectedCleanupAsync();
        actionButtons.Children.Add(_btnExecuteCleanup);

        actionGrid.Children.Add(actionButtons);
        Grid.SetColumn(actionButtons, 1);

        actionCard.Child = actionGrid;
        root.Children.Add(actionCard);

        // 5. Cleanup Real-Time Log
        var logCard = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14)
        };

        var logStack = new StackPanel();
        logStack.Children.Add(new TextBlock
        {
            Text = "REAL-TIME STORAGE AUDIT & DELETION LOG",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 6)
        });

        logStack.Children.Add(_txtCleanupLog);
        logCard.Child = logStack;
        root.Children.Add(logCard);

        scroll.Content = root;
        RefreshDriveCapacityMeter();

        return scroll;
    }

    private void PopulateCleanupDrives()
    {
        _cmbCleanupDrive.Items.Clear();
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.IsReady && (drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable))
            {
                string label = string.IsNullOrEmpty(drive.VolumeLabel) ? "Drive" : drive.VolumeLabel;
                _cmbCleanupDrive.Items.Add($"{drive.Name.TrimEnd('\\')} [{label}]");
            }
        }
        if (_cmbCleanupDrive.Items.Count > 0)
        {
            _cmbCleanupDrive.SelectedIndex = 0;
        }
    }

    private string GetSelectedDriveRoot()
    {
        string sel = _cmbCleanupDrive.SelectedItem?.ToString() ?? "C:";
        string driveLetter = sel.Split(' ')[0];
        if (!driveLetter.EndsWith("\\")) driveLetter += "\\";
        return driveLetter;
    }

    private void RefreshDriveCapacityMeter()
    {
        if (_lblCleanupDriveTitle == null || _lblCleanupDriveSpace == null || _pbCleanupDriveUsage == null || _cmbCleanupDrive == null) return;
        try
        {
            string root = GetSelectedDriveRoot();
            var d = new DriveInfo(root);
            if (d.IsReady)
            {
                long total = d.TotalSize;
                long free = d.TotalFreeSpace;
                long used = total - free;
                double pctUsed = (double)used / total * 100.0;

                _lblCleanupDriveTitle.Text = $"Drive {d.Name} [{(string.IsNullOrEmpty(d.VolumeLabel) ? d.DriveType.ToString() : d.VolumeLabel)} - {d.DriveFormat}]";
                _lblCleanupDriveSpace.Text = $"Free: {FormatStorageBytes(free)}  •  Used: {FormatStorageBytes(used)}  •  Total: {FormatStorageBytes(total)} ({pctUsed:0.0}%)";
                _pbCleanupDriveUsage.Value = pctUsed;

                if (pctUsed > 88)
                {
                    _pbCleanupDriveUsage.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // Red
                }
                else if (pctUsed > 75)
                {
                    _pbCleanupDriveUsage.Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // Amber
                }
                else
                {
                    _pbCleanupDriveUsage.Foreground = new SolidColorBrush(Color.FromRgb(14, 165, 233)); // Sky Blue
                }
            }
        }
        catch { }
    }

    private void InitializeStorageCategories()
    {
        _cleanupCategories.Clear();

        string sysRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "wu_download",
            Title = "Windows Update Download Cache",
            Icon = "🔄",
            Description = "Downloaded installation packages and payload files from previous Windows updates.",
            TargetPaths = new() { Path.Combine(sysRoot, "SoftwareDistribution", "Download") },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "sys_temp",
            Title = "System Temporary Directory",
            Icon = "⚙️",
            Description = "OS-level temporary files and staging buffers created by system services and installers.",
            TargetPaths = new() { Path.Combine(sysRoot, "Temp") },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "user_temp",
            Title = "User Profile Temp Files",
            Icon = "🧹",
            Description = "Current user %TEMP% cache, temporary extractor archives, and residual application cache.",
            TargetPaths = new() { Path.GetTempPath(), Path.Combine(localApp, "Temp") },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "browser_cache",
            Title = "Web Browsers Cache (Chrome, Edge)",
            Icon = "🌐",
            Description = "Cached static images, scripts, and media from Google Chrome and Microsoft Edge browsers.",
            TargetPaths = new()
            {
                Path.Combine(localApp, "Google", "Chrome", "User Data", "Default", "Cache"),
                Path.Combine(localApp, "Google", "Chrome", "User Data", "Default", "Code Cache"),
                Path.Combine(localApp, "Microsoft", "Edge", "User Data", "Default", "Cache"),
                Path.Combine(localApp, "Microsoft", "Edge", "User Data", "Default", "Code Cache")
            },
            RiskLevel = "RECOMMENDED",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "cbs_logs",
            Title = "Component Store & Setup Logs",
            Icon = "📋",
            Description = "Historical CBS.log, DISM.log, and Panther setup logs generated during update installations.",
            TargetPaths = new()
            {
                Path.Combine(sysRoot, "Logs", "CBS"),
                Path.Combine(sysRoot, "Logs", "DISM"),
                Path.Combine(sysRoot, "Panther")
            },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "crash_dumps",
            Title = "Application Crash Dumps & WER",
            Icon = "⚠️",
            Description = "Post-crash user dump files (.dmp) and Windows Error Reporting diagnostic archives.",
            TargetPaths = new()
            {
                Path.Combine(localApp, "CrashDumps"),
                Path.Combine(progData, "Microsoft", "Windows", "WER", "ReportArchive"),
                Path.Combine(progData, "Microsoft", "Windows", "WER", "ReportQueue"),
                Path.Combine(sysRoot, "Minidump")
            },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "prefetch",
            Title = "Windows Prefetch Cache",
            Icon = "⚡",
            Description = "Execution trace prefetch files. Purging clears out traces of removed or old software.",
            TargetPaths = new() { Path.Combine(sysRoot, "Prefetch") },
            RiskLevel = "RECOMMENDED",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "delivery_opt",
            Title = "Delivery Optimization Cache",
            Icon = "📦",
            Description = "Windows Delivery Optimization cached peer-to-peer distribution packages.",
            TargetPaths = new()
            {
                Path.Combine(sysRoot, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache")
            },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "thumbnails",
            Title = "Explorer Thumbnail Cache",
            Icon = "🖼️",
            Description = "Windows Explorer thumbcache database files (rebuilds automatically upon folder browsing).",
            TargetPaths = new() { Path.Combine(localApp, "Microsoft", "Windows", "Explorer") },
            RiskLevel = "RECOMMENDED",
            IsChecked = false
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "recycle_bin",
            Title = "Recycle Bin Trash",
            Icon = "🗑️",
            Description = "Deleted user files held in the Windows Recycle Bin on all mounted local volumes.",
            TargetPaths = new(), // Handled specifically via Win32 SHEmptyRecycleBin
            RiskLevel = "SAFE",
            IsChecked = true
        });
    }

    private void RenderStorageCategoriesUI()
    {
        _stackCleanupCategories.Children.Clear();

        foreach (var cat in _cleanupCategories)
        {
            var card = new Border
            {
                Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(24, 34, 60)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Checkbox
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Info
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Size & Badge

            var chk = new CheckBox
            {
                IsChecked = cat.IsChecked,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            chk.Checked += (s, e) => { cat.IsChecked = true; UpdateSelectedSummary(); };
            chk.Unchecked += (s, e) => { cat.IsChecked = false; UpdateSelectedSummary(); };
            grid.Children.Add(chk);

            var infoStack = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock { Text = $"{cat.Icon}  ", FontSize = 12 });
            titleRow.Children.Add(new TextBlock { Text = cat.Title, FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = TextDark });
            infoStack.Children.Add(titleRow);

            infoStack.Children.Add(new TextBlock
            {
                Text = cat.Description,
                FontSize = 10,
                Foreground = TextSubtle,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            grid.Children.Add(infoStack);
            Grid.SetColumn(infoStack, 1);

            var sizeStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var lblSize = new TextBlock
            {
                Text = cat.FormattedSize,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = (cat.TotalBytes > 100 * 1024 * 1024) 
                    ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(251, 191, 36)) : new SolidColorBrush(Color.FromRgb(217, 119, 6))) 
                    : (cat.TotalBytes > 0 ? SvllBlue : TextSubtle),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            sizeStack.Children.Add(lblSize);

            var badgeBorder = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            if (cat.RiskLevel == "SAFE")
            {
                badgeBorder.Background = SuccessBg;
                badgeBorder.BorderBrush = SuccessBorder;
                badgeBorder.BorderThickness = new Thickness(1);
                badgeBorder.Child = new TextBlock { Text = "SAFE TO PURGE", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = SuccessText };
            }
            else
            {
                badgeBorder.Background = WarningBg;
                badgeBorder.BorderBrush = WarningBorder;
                badgeBorder.BorderThickness = new Thickness(1);
                badgeBorder.Child = new TextBlock { Text = "RECOMMENDED", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = WarningText };
            }
            sizeStack.Children.Add(badgeBorder);

            grid.Children.Add(sizeStack);
            Grid.SetColumn(sizeStack, 2);

            card.Child = grid;
            _stackCleanupCategories.Children.Add(card);
        }

        UpdateSelectedSummary();
    }

    private async Task ExecuteQuickJunkCleanAsync()
    {
        if (_isCleanupExecuting || _isCleanupScanning) return;

        // Auto-select all SAFE categories (Temp, Logs, Recycle Bin, Thumbnail Cache)
        foreach (var c in _cleanupCategories)
        {
            c.IsChecked = (c.RiskLevel == "SAFE");
        }
        RenderStorageCategoriesUI();
        UpdateSelectedSummary();

        await ExecuteSelectedCleanupAsync();
    }

    private void ToggleAllCategories(bool check)
    {
        foreach (var c in _cleanupCategories) c.IsChecked = check;
        RenderStorageCategoriesUI();
    }

    private void UpdateSelectedSummary()
    {
        if (_lblCleanupSelectedSummary == null) return;
        if (_cleanupCategories == null) return;
        long selBytes = _cleanupCategories.Where(c => c != null && c.IsChecked).Sum(c => c.TotalBytes);
        int selCount = _cleanupCategories.Where(c => c != null && c.IsChecked).Sum(c => c.FileCount);
        int catCount = _cleanupCategories.Count(c => c != null && c.IsChecked);

        _lblCleanupSelectedSummary.Text = $"Selected for Cleanup: {FormatStorageBytes(selBytes)}  •  {selCount:N0} files in {catCount} categories";
        if (_btnExecuteCleanup != null)
        {
            _btnExecuteCleanup.IsEnabled = catCount > 0 && !_isCleanupExecuting;
        }
    }

    private async Task StartDeepCleanupScanAsync()
    {
        if (_isCleanupScanning || _isCleanupExecuting) return;
        _isCleanupScanning = true;

        _btnRunCleanupScan.IsEnabled = false;
        _btnExecuteCleanup.IsEnabled = false;
        _pbCleanupActionProgress.Visibility = Visibility.Visible;
        _pbCleanupActionProgress.IsIndeterminate = true;
        _lblCleanupActionStatus.Text = "Deep scanning selected storage directories and indexing files...";

        _largeFilesFound.Clear();
        AppendCleanupLog($"\n[{DateTime.Now:HH:mm:ss}] Starting Deep Storage Scan on {GetSelectedDriveRoot()}...");

        await Task.Run(() =>
        {
            // 1. Scan storage categories
            foreach (var cat in _cleanupCategories)
            {
                long totalBytes = 0;
                int count = 0;

                if (cat.Id == "recycle_bin")
                {
                    // Query recycle bin size on drive
                    try
                    {
                        string drive = GetSelectedDriveRoot();
                        string rbPath = Path.Combine(drive, "$Recycle.Bin");
                        if (Directory.Exists(rbPath))
                        {
                            var di = new DirectoryInfo(rbPath);
                            foreach (var fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                            {
                                try { totalBytes += fi.Length; count++; } catch { }
                            }
                        }
                    }
                    catch { }
                }
                else
                {
                    foreach (var path in cat.TargetPaths)
                    {
                        if (Directory.Exists(path))
                        {
                            try
                            {
                                var di = new DirectoryInfo(path);
                                foreach (var fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                                {
                                    try
                                    {
                                        totalBytes += fi.Length;
                                        count++;
                                    }
                                    catch { }
                                }
                            }
                            catch { }
                        }
                    }
                }

                cat.TotalBytes = totalBytes;
                cat.FileCount = count;
            }

            // 2. Scan for Large Files (> 100 MB)
            try
            {
                string scanRoot = GetSelectedDriveRoot();
                var targets = new List<string>();

                string userDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (Directory.Exists(userDir)) targets.Add(userDir);

                string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

                var diRoot = new DirectoryInfo(scanRoot);
                foreach (var sub in diRoot.EnumerateDirectories())
                {
                    // Skip inaccessible or virtual directories
                    if (sub.Attributes.HasFlag(FileAttributes.ReparsePoint) || sub.Name.StartsWith("$")) continue;
                    targets.Add(sub.FullName);
                }

                var found = new List<LargeStorageFileItem>();
                long threshold = 100L * 1024L * 1024L; // 100 MB

                foreach (var dir in targets.Take(8))
                {
                    try
                    {
                        var di = new DirectoryInfo(dir);
                        foreach (var fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                if (fi.Length >= threshold)
                                {
                                    found.Add(new LargeStorageFileItem
                                    {
                                        FilePath = fi.FullName,
                                        FileName = fi.Name,
                                        FileSizeBytes = fi.Length,
                                        LastModified = fi.LastWriteTime,
                                        Extension = fi.Extension.ToUpperInvariant()
                                    });
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }

                var topLarge = found.OrderByDescending(f => f.FileSizeBytes).Take(60).ToList();
                Dispatcher.Invoke(() =>
                {
                    foreach (var item in topLarge) _largeFilesFound.Add(item);
                });
            }
            catch { }
        });

        _isCleanupScanning = false;
        _btnRunCleanupScan.IsEnabled = true;
        _btnExecuteCleanup.IsEnabled = true;
        _pbCleanupActionProgress.Visibility = Visibility.Collapsed;
        _pbCleanupActionProgress.IsIndeterminate = false;

        RenderStorageCategoriesUI();
        RefreshDriveCapacityMeter();

        long totalScannedJunk = _cleanupCategories.Sum(c => c.TotalBytes);
        _lblCleanupActionStatus.Text = $"Scan complete! Identified {FormatStorageBytes(totalScannedJunk)} of purgeable caches and {_largeFilesFound.Count} large files.";
        AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Deep Scan Completed. Found {FormatStorageBytes(totalScannedJunk)} of potential space recovery across {_cleanupCategories.Count} categories.");
    }

    private async Task ExecuteSelectedCleanupAsync()
    {
        if (_isCleanupExecuting || _isCleanupScanning) return;

        var selectedCats = _cleanupCategories.Where(c => c.IsChecked && c.TotalBytes > 0).ToList();
        long totalPurgeBytes = selectedCats.Sum(c => c.TotalBytes);

        if (selectedCats.Count == 0 && totalPurgeBytes == 0)
        {
            MessageBox.Show("No categories with purgeable data were selected. Please run a Deep Scan or check categories to clean.",
                "Storage Cleanup", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(
            $"Are you sure you want to clean the selected {selectedCats.Count} categories?\n\n" +
            $"• Space to be Reclaimed: {FormatStorageBytes(totalPurgeBytes)}\n" +
            $"• Target Drive: {GetSelectedDriveRoot()}\n\n" +
            "Files locked by active processes will be safely preserved without interrupting workflows.",
            "Confirm Selective Cleanup",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes) return;

        _isCleanupExecuting = true;
        _btnRunCleanupScan.IsEnabled = false;
        _btnExecuteCleanup.IsEnabled = false;
        _pbCleanupActionProgress.Visibility = Visibility.Visible;
        _pbCleanupActionProgress.IsIndeterminate = false;
        _pbCleanupActionProgress.Value = 0;
        _lblCleanupActionStatus.Text = "Executing safe file purge across selected categories...";

        AppendCleanupLog($"\n[{DateTime.Now:HH:mm:ss}] >>> Commencing Selective Storage Purge...");

        long reclaimedBytes = 0;
        int deletedFiles = 0;

        await Task.Run(() =>
        {
            int step = 0;
            int totalSteps = selectedCats.Count;

            foreach (var cat in selectedCats)
            {
                Dispatcher.Invoke(() =>
                {
                    _lblCleanupActionStatus.Text = $"Purging {cat.Title}...";
                    _pbCleanupActionProgress.Value = (double)step / Math.Max(1, totalSteps) * 100.0;
                });

                if (cat.Id == "recycle_bin")
                {
                    try
                    {
                        SHEmptyRecycleBin(IntPtr.Zero, null!, 7); // SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND
                        reclaimedBytes += cat.TotalBytes;
                        deletedFiles += cat.FileCount;
                        cat.TotalBytes = 0;
                        cat.FileCount = 0;
                    }
                    catch { }
                }
                else
                {
                    foreach (var path in cat.TargetPaths)
                    {
                        if (Directory.Exists(path))
                        {
                            try
                            {
                                var di = new DirectoryInfo(path);
                                foreach (var fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                                {
                                    try
                                    {
                                        long len = fi.Length;
                                        fi.Delete();
                                        reclaimedBytes += len;
                                        deletedFiles++;
                                    }
                                    catch
                                    {
                                        // File in use by OS or active app - safely skip
                                    }
                                }

                                foreach (var subDir in di.EnumerateDirectories())
                                {
                                    try { subDir.Delete(true); } catch { }
                                }
                            }
                            catch { }
                        }
                    }
                    cat.TotalBytes = 0;
                    cat.FileCount = 0;
                }
                step++;
            }
        });

        _isCleanupExecuting = false;
        _btnRunCleanupScan.IsEnabled = true;
        _btnExecuteCleanup.IsEnabled = true;
        _pbCleanupActionProgress.Visibility = Visibility.Collapsed;
        _pbCleanupActionProgress.Value = 100;

        RenderStorageCategoriesUI();
        RefreshDriveCapacityMeter();

        string summaryMsg = $"Successfully reclaimed {FormatStorageBytes(reclaimedBytes)} ({deletedFiles:N0} files purged)!";
        _lblCleanupActionStatus.Text = summaryMsg;
        AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] [COMPLETED] {summaryMsg}");

        MessageBox.Show(
            $"Selective Drive Cleanup Completed Successfully!\n\n" +
            $"• Space Reclaimed: {FormatStorageBytes(reclaimedBytes)}\n" +
            $"• Files Purged: {deletedFiles:N0}\n" +
            $"• Target Volume: {GetSelectedDriveRoot()}\n\n" +
            "Storage indicators have been updated.",
            "Cleanup Complete",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async Task DeleteSelectedLargeFilesAsync()
    {
        var toDelete = _largeFilesFound.Where(f => f.IsSelected).ToList();
        if (toDelete.Count == 0)
        {
            MessageBox.Show("Please check the 'Del' box next to the large files you wish to delete.", "Large Files", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        long totalSize = toDelete.Sum(f => f.FileSizeBytes);
        var res = MessageBox.Show(
            $"Permanently delete {toDelete.Count} selected large files ({FormatStorageBytes(totalSize)})?\n\n" +
            string.Join("\n", toDelete.Take(5).Select(f => $"• {f.FileName} ({f.FormattedSize})")) +
            (toDelete.Count > 5 ? $"\n...and {toDelete.Count - 5} more files." : ""),
            "Confirm Large File Deletion",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (res != MessageBoxResult.Yes) return;

        long deletedBytes = 0;
        await Task.Run(() =>
        {
            foreach (var item in toDelete)
            {
                try
                {
                    if (File.Exists(item.FilePath))
                    {
                        File.Delete(item.FilePath);
                        deletedBytes += item.FileSizeBytes;
                        Dispatcher.Invoke(() => _largeFilesFound.Remove(item));
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => AppendCleanupLog($"Could not delete {item.FileName}: {ex.Message}"));
                }
            }
        });

        RefreshDriveCapacityMeter();
        AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Purged {FormatStorageBytes(deletedBytes)} of large files.");
        MessageBox.Show($"Purged {FormatStorageBytes(deletedBytes)} of selected large files.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void AppendCleanupLog(string line)
    {
        if (_txtCleanupLog == null) return;
        _txtCleanupLog.AppendText(line + "\n");
        _txtCleanupLog.ScrollToEnd();
    }

    private static string FormatStorageBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{(bytes / 1024.0):0.0} KB";
        if (bytes < 1024L * 1024L * 1024L) return $"{(bytes / (1024.0 * 1024.0)):0.0} MB";
        return $"{(bytes / (1024.0 * 1024.0 * 1024.0)):0.00} GB";
    }
}
#endif
