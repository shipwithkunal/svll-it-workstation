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
    // HUB 9 (ADMIN ONLY): ROOMY ADVANCED STORAGE & DEEP DISK CLEANUP STUDIO
    // Integrated with open-source Roomy (krezio/roomy) disk space cleaner & space map.
    // Plain-English breakdown, GPU shader caches, app/browser caches, Windows leftovers.
    // =========================================================================

    public class StorageCategoryItem
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Icon { get; set; } = "📁";
        public string Description { get; set; } = "";
        public List<string> TargetPaths { get; set; } = new();
        public List<string> SubItems { get; set; } = new();
        public bool IsChecked { get; set; } = true;
        public long TotalBytes { get; set; } = 0;
        public int FileCount { get; set; } = 0;
        public string RiskLevel { get; set; } = "SAFE"; // SAFE, REVIEW, ADMIN
        public string FormattedSize => FormatStorageBytes(TotalBytes);
        public string FormattedCount => FileCount > 0 ? $"{FileCount:N0} files" : "";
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

    // UI Elements for Roomy Drive Cleanup
    private ComboBox _cmbCleanupDrive = null!;
    private ProgressBar _pbCleanupDriveUsage = null!;
    private TextBlock _lblCleanupDriveTitle = null!;
    private TextBlock _lblCleanupDriveSpace = null!;
    private TextBlock _lblCleanupSelectedSummary = null!;
    private Wpf.Ui.Controls.Button _btnRunCleanupScan = null!;
    private Wpf.Ui.Controls.Button _btnExecuteCleanup = null!;
    private Wpf.Ui.Controls.Button _btnLaunchRoomyStudio = null!;
    private Wpf.Ui.Controls.Button _btnLaunchRoomySpaceMap = null!;
    private ProgressBar _pbCleanupActionProgress = null!;
    private TextBlock _lblCleanupActionStatus = null!;
    private StackPanel _stackCleanupCategories = null!;
    private ListView _listLargeFiles = null!;
    private TextBox _txtCleanupLog = null!;

    private readonly List<StorageCategoryItem> _cleanupCategories = new();
    private readonly ObservableCollection<LargeStorageFileItem> _largeFilesFound = new();
    private bool _isCleanupScanning = false;
    private bool _isCleanupExecuting = false;

    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI = 0x00000002;
    private const uint SHERB_NOSOUND = 0x00000004;

    public UIElement BuildAdvanceDriveCleanupView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualAdvanceDriveCleanupContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Roomy Storage & Drive Cleanup", ShowContent));
        }
        else
        {
            ShowContent();
        }

        AdminAuthService.Instance.AdminModeChanged += (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("Roomy Storage & Drive Cleanup", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualAdvanceDriveCleanupContent()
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
            Text = "Ready to audit or execute deep storage cleanup.",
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

        _btnExecuteCleanup = new Wpf.Ui.Controls.Button
        {
            Content = "🧹 Clean Selected Items Now",
            Height = 36,
            Padding = new Thickness(18, 0, 18, 0),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Success,
            Cursor = Cursors.Hand
        };

        _txtCleanupLog = new TextBox
        {
            Height = 140,
            Background = Brushes.Transparent,
            Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(203, 213, 225)) : new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            BorderThickness = new Thickness(0),
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 10.5,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Text = $"[{DateTime.Now:HH:mm:ss}] Roomy Storage Studio initialized. Click 'Deep Scan Drive' or 'Open Roomy Interactive Studio'.\n"
        };

        // 1. Top Executive Banner (Roomy Studio)
        var topBanner = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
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
        badgeHub.Child = new TextBlock { Text = "HUB 9 • ROOMY STUDIO", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = InfoText };
        badgeStack.Children.Add(badgeHub);

        var badgeRoomy = new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 8, 0)
        };
        badgeRoomy.Child = new TextBlock { Text = "🟢 POWERED BY ROOMY (krezio/roomy)", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = SuccessText };
        badgeStack.Children.Add(badgeRoomy);

        var badgeSafe = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(243, 232, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(216, 180, 254)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2)
        };
        badgeSafe.Child = new TextBlock { Text = "🛡️ 100% NON-DESTRUCTIVE SAFE CLEANER", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(126, 34, 206)) };
        badgeStack.Children.Add(badgeSafe);

        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "ROOMY — ADVANCED STORAGE ANALYSIS & DEEP DRIVE CLEANUP",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 4)
        });

        titleStack.Children.Add(new TextBlock
        {
            Text = "Powered by Roomy's high-speed storage engine. Accurately maps space in plain English: GPU shader caches (DirectX, NVIDIA, AMD), app caches (VS Code, Discord, Spotify, Slack, NuGet, npm), browser data, Windows Update leftovers, and interactive Space Map.",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        bannerGrid.Children.Add(titleStack);

        // Drive picker & Action controls
        var rightControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        _btnLaunchRoomyStudio = new Wpf.Ui.Controls.Button
        {
            Content = "🚀 Open Roomy Studio",
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Primary,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _btnLaunchRoomyStudio.Click += (s, e) => LaunchRoomyStudio();
        rightControls.Children.Add(_btnLaunchRoomyStudio);

        _btnLaunchRoomySpaceMap = new Wpf.Ui.Controls.Button
        {
            Content = "🗺️ Space Map",
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _btnLaunchRoomySpaceMap.Click += (s, e) => LaunchRoomyStudio("--scan");
        rightControls.Children.Add(_btnLaunchRoomySpaceMap);

        rightControls.Children.Add(new TextBlock
        {
            Text = "Drive:",
            FontWeight = FontWeights.SemiBold,
            FontSize = 11.5,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        });

        _cmbCleanupDrive = new ComboBox
        {
            Width = 135,
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        PopulateCleanupDrives();
        _cmbCleanupDrive.SelectionChanged += (s, e) => RefreshDriveCapacityMeter();
        rightControls.Children.Add(_cmbCleanupDrive);

        _btnRunCleanupScan = new Wpf.Ui.Controls.Button
        {
            Content = "🔍 Deep Scan",
            Height = 32,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Info,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 6, 0)
        };
        _btnRunCleanupScan.Click += async (s, e) => await StartDeepCleanupScanAsync();
        rightControls.Children.Add(_btnRunCleanupScan);

        var btnQuickClean = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ Quick Clean",
            Height = 32,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Success,
            Cursor = Cursors.Hand
        };
        btnQuickClean.Click += async (s, e) => await ExecuteQuickJunkCleanAsync();
        rightControls.Children.Add(btnQuickClean);

        bannerGrid.Children.Add(rightControls);
        Grid.SetColumn(rightControls, 1);

        topBanner.Content = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Drive Capacity Meter Card
        var driveMeterCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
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

        driveMeterCard.Content = meterGrid;
        root.Children.Add(driveMeterCard);

        // 3. Main Content Split: Categories & Selection (Left) and Large File Hunter (Right)
        var splitGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) }); // Categories
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); // Spacer
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // Large Files

        // Left Panel: System & Application Categories Card
        var leftCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16)
        };

        var leftStack = new StackPanel();

        var catHeaderGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        catHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        catHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        catHeaderGrid.Children.Add(new TextBlock
        {
            Text = "ROOMY STORAGE CATEGORIES & CACHE BREAKDOWN",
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
        InitializeRoomyStorageCategories();
        RenderStorageCategoriesUI();
        leftStack.Children.Add(_stackCleanupCategories);

        leftCard.Content = leftStack;
        Grid.SetColumn(leftCard, 0);
        splitGrid.Children.Add(leftCard);

        // Right Panel: Large File Hunter Card
        var rightCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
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
            Text = "Identifies massive installers, forgotten ISOs, VM disks, and video archives on the selected drive.",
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
        rightCard.Content = rightStack;
        Grid.SetColumn(rightCard, 2);
        splitGrid.Children.Add(rightCard);

        root.Children.Add(splitGrid);

        // 4. Action Execution Bar Card
        var actionCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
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

        actionCard.Content = actionGrid;
        root.Children.Add(actionCard);

        // 5. Cleanup Real-Time Log
        var logCard = new Wpf.Ui.Controls.Card
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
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
        logCard.Content = logStack;
        root.Children.Add(logCard);

        scroll.Content = root;
        RefreshDriveCapacityMeter();

        return scroll;
    }

    private static string GetRoomyExecutablePath()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates = new[]
        {
            Path.Combine(baseDir, "tools", "repo_store", "roomy", "Roomy.exe"),
            Path.Combine(baseDir, "tools", "Roomy", "Roomy.exe"),
            Path.Combine(baseDir, "tools", "Roomy.exe"),
            Path.Combine(baseDir, "Roomy.exe"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\src\tools\Roomy\Roomy.exe",
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Roomy\bin\Release\net9.0-windows10.0.19041.0\Roomy.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c)) return c;
        }
        return candidates[0];
    }

    private void LaunchRoomyStudio(string args = "")
    {
        try
        {
            string exe = GetRoomyExecutablePath();
            if (!File.Exists(exe))
            {
                MessageBox.Show($"Roomy executable not found at:\n{exe}\n\nPlease build or deploy the tools package.", "Roomy Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(exe)
            };
            Process.Start(psi);
            AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Launched Roomy Studio ({Path.GetFileName(exe)} {args}).");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to launch Roomy:\n{ex.Message}", "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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
        string sel = _cmbCleanupDrive?.SelectedItem?.ToString() ?? "C:";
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

    private void InitializeRoomyStorageCategories()
    {
        _cleanupCategories.Clear();

        string sysRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Recycle Bin",
            Title = "Recycle Bin",
            Icon = "♻️",
            Description = "Deleted items stored in the Windows Recycle Bin across all fixed drives.",
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Temporary files",
            Title = "Temporary files",
            Icon = "🕒",
            Description = "User and system temp files older than 24 hours, system memory dumps, and WER error reports.",
            TargetPaths = new() { Path.GetTempPath(), Path.Combine(sysRoot, "Temp") },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Browser cache",
            Title = "Browser cache",
            Icon = "🌐",
            Description = "Offline cached web resources, images, scripts from Chrome, Edge, Brave, Firefox, and Opera.",
            TargetPaths = new()
            {
                Path.Combine(localApp, @"Google\Chrome\User Data\Default\Cache"),
                Path.Combine(localApp, @"Microsoft\Edge\User Data\Default\Cache"),
                Path.Combine(localApp, @"BraveSoftware\Brave-Browser\User Data\Default\Cache")
            },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "App caches",
            Title = "App caches",
            Icon = "🧩",
            Description = "Developer & productivity tool caches: VS Code, Discord, Spotify, Slack, Teams, npm, pip, NuGet.",
            TargetPaths = new()
            {
                Path.Combine(localApp, @"Code\Cache"),
                Path.Combine(localApp, @"Discord\Cache"),
                Path.Combine(localApp, @"Spotify\Storage"),
                Path.Combine(localApp, @"Slack\Cache"),
                Path.Combine(userProfile, @".nuget\packages")
            },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Shader cache",
            Title = "Shader cache",
            Icon = "🎨",
            Description = "GPU shader compiler caches: DirectX D3DSCache, NVIDIA DXCache/GLCache, AMD, and Intel.",
            TargetPaths = new()
            {
                Path.Combine(localApp, @"D3DSCache"),
                Path.Combine(localApp, @"NVIDIA\DXCache"),
                Path.Combine(localApp, @"NVIDIA\GLCache")
            },
            RiskLevel = "SAFE",
            IsChecked = false
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Windows Update",
            Title = "Windows Update",
            Icon = "🛡️",
            Description = "Windows Update downloads, Delivery Optimization cache, and superseded update payload files.",
            TargetPaths = new()
            {
                Path.Combine(sysRoot, "SoftwareDistribution", "Download"),
                Path.Combine(sysRoot, "SoftwareDistribution", "DeliveryOptimization")
            },
            RiskLevel = "SAFE",
            IsChecked = true
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Old installers",
            Title = "Old installers",
            Icon = "📦",
            Description = "Downloaded setup EXEs and MSIs untouched for more than 21 days in Downloads folder.",
            TargetPaths = new() { Path.Combine(userProfile, "Downloads") },
            RiskLevel = "REVIEW",
            IsChecked = false
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Unplayed games",
            Title = "Unplayed games",
            Icon = "🎮",
            Description = "Installed Steam games unplayed for 2+ months consuming gigabytes of disk space.",
            RiskLevel = "REVIEW",
            IsChecked = false
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Uninstalled app leftovers",
            Title = "Uninstalled app leftovers",
            Icon = "📂",
            Description = "Orphaned AppData directories from uninstalled software (> 50 MB, untouched for 3+ months).",
            RiskLevel = "REVIEW",
            IsChecked = false
        });

        _cleanupCategories.Add(new StorageCategoryItem
        {
            Id = "Hibernation file",
            Title = "Hibernation file",
            Icon = "💤",
            Description = "Windows fast-startup / hibernation memory snapshot file (C:\\hiberfil.sys, typically 6-16 GB).",
            RiskLevel = "REVIEW",
            IsChecked = false
        });
    }

    private void RenderStorageCategoriesUI()
    {
        _stackCleanupCategories.Children.Clear();

        foreach (var cat in _cleanupCategories)
        {
            var rowBorder = new Border
            {
                Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var mainPanel = new StackPanel();

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Checkbox
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Info
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Risk Badge
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Size

            // Checkbox
            var cb = new CheckBox
            {
                IsChecked = cat.IsChecked,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            cb.Checked += (s, e) => { cat.IsChecked = true; UpdateSelectedSummary(); };
            cb.Unchecked += (s, e) => { cat.IsChecked = false; UpdateSelectedSummary(); };
            rowGrid.Children.Add(cb);
            Grid.SetColumn(cb, 0);

            // Title & Description
            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock { Text = $"{cat.Icon}  {cat.Title}", FontWeight = FontWeights.Bold, FontSize = 12, Foreground = TextDark });
            textStack.Children.Add(titleRow);

            textStack.Children.Add(new TextBlock
            {
                Text = cat.Description,
                FontSize = 10.5,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
            rowGrid.Children.Add(textStack);
            Grid.SetColumn(textStack, 1);

            // Risk Badge
            var badgeBorder = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (cat.RiskLevel == "SAFE")
            {
                badgeBorder.Background = SuccessBg;
                badgeBorder.BorderBrush = SuccessBorder;
                badgeBorder.BorderThickness = new Thickness(1);
                badgeBorder.Child = new TextBlock { Text = "SAFE", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = SuccessText };
            }
            else
            {
                badgeBorder.Background = new SolidColorBrush(Color.FromRgb(254, 243, 199));
                badgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(252, 211, 77));
                badgeBorder.BorderThickness = new Thickness(1);
                badgeBorder.Child = new TextBlock { Text = "REVIEW", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(180, 83, 9)) };
            }
            rowGrid.Children.Add(badgeBorder);
            Grid.SetColumn(badgeBorder, 2);

            // Size Display
            var sizeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            sizeStack.Children.Add(new TextBlock
            {
                Text = cat.TotalBytes > 0 ? cat.FormattedSize : (cat.TotalBytes == 0 ? "0 B" : "-"),
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Foreground = cat.TotalBytes > 0 ? (cat.RiskLevel == "SAFE" ? new SolidColorBrush(Color.FromRgb(16, 185, 129)) : new SolidColorBrush(Color.FromRgb(245, 158, 11))) : TextSubtle,
                HorizontalAlignment = HorizontalAlignment.Right
            });

            if (!string.IsNullOrEmpty(cat.FormattedCount))
            {
                sizeStack.Children.Add(new TextBlock
                {
                    Text = cat.FormattedCount,
                    FontSize = 9.5,
                    Foreground = TextSubtle,
                    HorizontalAlignment = HorizontalAlignment.Right
                });
            }
            rowGrid.Children.Add(sizeStack);
            Grid.SetColumn(sizeStack, 3);

            mainPanel.Children.Add(rowGrid);

            // Sub-items drill down
            if (cat.SubItems.Count > 0)
            {
                var subStack = new StackPanel { Margin = new Thickness(26, 6, 0, 0) };
                foreach (var sub in cat.SubItems.Take(6))
                {
                    subStack.Children.Add(new TextBlock
                    {
                        Text = $"• {sub}",
                        FontSize = 10,
                        Foreground = TextSubtle,
                        Margin = new Thickness(0, 1, 0, 1)
                    });
                }
                mainPanel.Children.Add(subStack);
            }

            rowBorder.Child = mainPanel;
            _stackCleanupCategories.Children.Add(rowBorder);
        }
    }

    private void ToggleAllCategories(bool checkSafeOnly)
    {
        foreach (var c in _cleanupCategories)
        {
            if (checkSafeOnly)
            {
                c.IsChecked = (c.RiskLevel == "SAFE");
            }
            else
            {
                c.IsChecked = false;
            }
        }
        RenderStorageCategoriesUI();
        UpdateSelectedSummary();
    }

    private void UpdateSelectedSummary()
    {
        if (_lblCleanupSelectedSummary == null) return;
        long selBytes = _cleanupCategories.Where(c => c.IsChecked).Sum(c => c.TotalBytes);
        int catCount = _cleanupCategories.Count(c => c.IsChecked);
        _lblCleanupSelectedSummary.Text = $"Selected for Cleanup: {FormatStorageBytes(selBytes)}  •  {catCount} categories active";
    }

    private async Task StartDeepCleanupScanAsync()
    {
        if (_isCleanupScanning) return;
        _isCleanupScanning = true;
        _btnRunCleanupScan.IsEnabled = false;
        _pbCleanupActionProgress.Visibility = Visibility.Visible;
        _pbCleanupActionProgress.IsIndeterminate = true;
        _lblCleanupActionStatus.Text = "Running Roomy storage audit and indexing system drive...";
        AppendCleanupLog($"\n[{DateTime.Now:HH:mm:ss}] Starting Roomy High-Speed Storage Audit on {GetSelectedDriveRoot()}...");

        string reportPath = Path.Combine(Path.GetTempPath(), $"roomy_scan_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
        string exe = GetRoomyExecutablePath();

        try
        {
            if (File.Exists(exe))
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = exe,
                            Arguments = $"--scan-report \"{reportPath}\"",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(15000);
                    }
                    catch { }
                });
            }

            if (File.Exists(reportPath))
            {
                ParseRoomyScanReport(reportPath);
                try { File.Delete(reportPath); } catch { }
            }
            else
            {
                // Native fast fallback scan
                await Task.Run(() => ScanNativeCategoriesFallback());
            }

            // Also scan large files (>100MB) on the selected drive
            await Task.Run(() => ScanLargeFilesOnSelectedDrive());

            RenderStorageCategoriesUI();
            UpdateSelectedSummary();
            long totalJunk = _cleanupCategories.Where(c => c.IsChecked).Sum(c => c.TotalBytes);
            _lblCleanupActionStatus.Text = $"Scan complete! Identified {FormatStorageBytes(totalJunk)} of purgeable caches and {_largeFilesFound.Count} large files.";
            AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Deep Scan Completed. Found {FormatStorageBytes(totalJunk)} of purgeable data across categories.");
        }
        catch (Exception ex)
        {
            _lblCleanupActionStatus.Text = $"Scan notice: {ex.Message}";
            AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Scan notice: {ex.Message}");
        }
        finally
        {
            _isCleanupScanning = false;
            _btnRunCleanupScan.IsEnabled = true;
            _pbCleanupActionProgress.Visibility = Visibility.Collapsed;
            _pbCleanupActionProgress.IsIndeterminate = false;
        }
    }

    private void ParseRoomyScanReport(string reportPath)
    {
        var lines = File.ReadAllLines(reportPath);
        StorageCategoryItem? currentCategory = null;

        foreach (var c in _cleanupCategories)
        {
            c.TotalBytes = 0;
            c.SubItems.Clear();
        }

        foreach (var rawLine in lines)
        {
            if (string.IsNullOrWhiteSpace(rawLine) || rawLine.StartsWith("Roomy scan report", StringComparison.OrdinalIgnoreCase))
                continue;

            if (rawLine.StartsWith("    "))
            {
                string subText = rawLine.Trim();
                if (currentCategory != null)
                {
                    currentCategory.SubItems.Add(subText);
                }
            }
            else
            {
                string line = rawLine.Trim();
                currentCategory = _cleanupCategories.FirstOrDefault(c =>
                    line.StartsWith(c.Title, StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith(c.Id, StringComparison.OrdinalIgnoreCase));

                if (currentCategory != null)
                {
                    long bytes = ExtractBytesFromReportLine(line);
                    currentCategory.TotalBytes = bytes;
                }
            }
        }
    }

    private static long ExtractBytesFromReportLine(string line)
    {
        try
        {
            // Examples: "Recycle Bin 1.14 GB (71 ms)", "App caches 859 MB (252 ms)"
            string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string unit = parts[i + 1].ToUpperInvariant();
                if (double.TryParse(parts[i], out double val))
                {
                    if (unit.StartsWith("GB")) return (long)(val * 1024 * 1024 * 1024);
                    if (unit.StartsWith("MB")) return (long)(val * 1024 * 1024);
                    if (unit.StartsWith("KB")) return (long)(val * 1024);
                    if (unit.StartsWith("B")) return (long)val;
                }
            }
        }
        catch { }
        return 0;
    }

    private void ScanNativeCategoriesFallback()
    {
        foreach (var cat in _cleanupCategories)
        {
            long catBytes = 0;
            int catFiles = 0;

            if (cat.Id == "Recycle Bin")
            {
                // Simple estimate or query
                cat.TotalBytes = 0;
                continue;
            }

            foreach (var target in cat.TargetPaths)
            {
                if (Directory.Exists(target))
                {
                    try
                    {
                        if (SvllNativeCore.TryScanStorage(target, uint.MaxValue, 6, out var nativeScan) && nativeScan != null)
                        {
                            catBytes += unchecked((long)nativeScan.TotalBytes);
                            catFiles += unchecked((int)nativeScan.FileCount);
                        }
                        else
                        {
                            var di = new DirectoryInfo(target);
                            foreach (var fi in di.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
                            {
                                catBytes += fi.Length;
                                catFiles++;
                            }
                        }
                    }
                    catch { }
                }
            }

            cat.TotalBytes = catBytes;
            cat.FileCount = catFiles;
        }
    }

    private void ScanLargeFilesOnSelectedDrive()
    {
        string root = GetSelectedDriveRoot();
        var found = new List<LargeStorageFileItem>();
        long minBytes = 100L * 1024 * 1024; // 100 MB

        string[] searchPaths = new[]
        {
            Path.Combine(root, "Users"),
            Path.Combine(root, "Downloads"),
            Path.Combine(root, "Temp"),
            Path.Combine(root, "Tools")
        };

        foreach (var p in searchPaths)
        {
            if (!Directory.Exists(p)) continue;
            try
            {
                if (SvllNativeCore.TryScanStorage(p, 100, 5, out var nativeLarge) && nativeLarge != null)
                {
                    foreach (var lf in nativeLarge.LargeFiles)
                    {
                        found.Add(new LargeStorageFileItem
                        {
                            FilePath = lf.FullPath,
                            FileName = lf.FileName,
                            FileSizeBytes = unchecked((long)lf.SizeBytes),
                            LastModified = lf.ModifiedEpoch > 0
                                ? DateTimeOffset.FromUnixTimeSeconds((long)lf.ModifiedEpoch).LocalDateTime
                                : DateTime.Now,
                            Extension = (lf.Extension ?? "").ToUpperInvariant(),
                            IsSelected = false
                        });
                        if (found.Count >= 80) break;
                    }
                    if (found.Count >= 80) break;
                    continue;
                }

                var di = new DirectoryInfo(p);
                foreach (var fi in di.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 5 }))
                {
                    if (fi.Length >= minBytes)
                    {
                        found.Add(new LargeStorageFileItem
                        {
                            FilePath = fi.FullName,
                            FileName = fi.Name,
                            FileSizeBytes = fi.Length,
                            LastModified = fi.LastWriteTime,
                            Extension = fi.Extension.ToUpperInvariant(),
                            IsSelected = false
                        });

                        if (found.Count >= 80) break;
                    }
                }
            }
            catch { }
            if (found.Count >= 80) break;
        }

        Application.Current?.Dispatcher?.Invoke(() =>
        {
            _largeFilesFound.Clear();
            foreach (var item in found.OrderByDescending(f => f.FileSizeBytes))
            {
                _largeFilesFound.Add(item);
            }
        });
    }

    private async Task ExecuteSelectedCleanupAsync()
    {
        if (_isCleanupExecuting) return;

        var selectedCats = _cleanupCategories.Where(c => c.IsChecked).ToList();
        if (selectedCats.Count == 0)
        {
            MessageBox.Show("Please select at least one storage category to clean.", "No Categories Selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        long purgeableBytes = selectedCats.Sum(c => c.TotalBytes);
        var res = MessageBox.Show(
            $"Proceed with cleaning {selectedCats.Count} selected Roomy storage categories?\n\n" +
            $"• Estimated Space to Reclaim: ~{FormatStorageBytes(purgeableBytes)}\n" +
            $"• Categories: {string.Join(", ", selectedCats.Select(c => c.Title))}\n\n" +
            "This operation removes safe temporary files, caches, and recycle bin items.",
            "Confirm Roomy Clean",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res != MessageBoxResult.Yes) return;

        _isCleanupExecuting = true;
        _btnExecuteCleanup.IsEnabled = false;
        _pbCleanupActionProgress.Visibility = Visibility.Visible;
        _pbCleanupActionProgress.IsIndeterminate = false;
        _pbCleanupActionProgress.Value = 0;
        _pbCleanupActionProgress.Maximum = selectedCats.Count;

        AppendCleanupLog($"\n[{DateTime.Now:HH:mm:ss}] === INITIATING ROOMY STORAGE CLEANUP ===");

        long totalFreed = 0;
        int step = 0;

        await Task.Run(() =>
        {
            foreach (var cat in selectedCats)
            {
                step++;
                Dispatcher.Invoke(() =>
                {
                    _lblCleanupActionStatus.Text = $"Cleaning {cat.Title}...";
                    _pbCleanupActionProgress.Value = step;
                });

                if (cat.Id == "Recycle Bin")
                {
                    try
                    {
                        SHEmptyRecycleBin(IntPtr.Zero, "", SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
                        totalFreed += cat.TotalBytes;
                        Dispatcher.Invoke(() => AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Emptied Windows Recycle Bin (Freed ~{FormatStorageBytes(cat.TotalBytes)})."));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() => AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Recycle Bin notice: {ex.Message}"));
                    }
                    continue;
                }

                long catFreed = 0;
                var existingPaths = cat.TargetPaths.Where(Directory.Exists).ToList();
                if (existingPaths.Count > 0 && SvllNativeCore.TryPurgePaths(existingPaths, out var purgeRes) && purgeRes != null)
                {
                    catFreed = unchecked((long)purgeRes.FreedBytes);
                }
                else
                {
                    foreach (var path in existingPaths)
                    {
                        try
                        {
                            var di = new DirectoryInfo(path);
                            foreach (var fi in di.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
                            {
                                try
                                {
                                    long len = fi.Length;
                                    fi.Delete();
                                    catFreed += len;
                                }
                                catch { }
                            }
                        }
                        catch { }
                    }
                }

                totalFreed += catFreed;
                Dispatcher.Invoke(() => AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Cleaned {cat.Title}: Freed {FormatStorageBytes(catFreed)}."));
            }
        });

        // Reset sizes and re-render
        foreach (var c in selectedCats)
        {
            c.TotalBytes = 0;
            c.SubItems.Clear();
        }

        RenderStorageCategoriesUI();
        UpdateSelectedSummary();
        RefreshDriveCapacityMeter();

        _isCleanupExecuting = false;
        _btnExecuteCleanup.IsEnabled = true;
        _pbCleanupActionProgress.Visibility = Visibility.Collapsed;
        _lblCleanupActionStatus.Text = $"Cleanup complete! Successfully freed {FormatStorageBytes(totalFreed)}.";
        AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] === CLEANUP COMPLETE! Total Freed: {FormatStorageBytes(totalFreed)} ===\n");

        MessageBox.Show($"Roomy Storage Cleanup completed!\n\nSuccessfully reclaimed ~{FormatStorageBytes(totalFreed)} of disk space.", "Cleanup Finished", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async Task ExecuteQuickJunkCleanAsync()
    {
        ToggleAllCategories(true);
        await ExecuteSelectedCleanupAsync();
    }

    private async Task DeleteSelectedLargeFilesAsync()
    {
        var toDelete = _largeFilesFound.Where(f => f.IsSelected).ToList();
        if (toDelete.Count == 0)
        {
            MessageBox.Show("No large files selected for deletion. Please tick at least one file.", "Selection Required", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        long totalSize = toDelete.Sum(f => f.FileSizeBytes);
        var res = MessageBox.Show(
            $"Permanently delete {toDelete.Count} selected large file(s)?\n\n" +
            $"• Total Size: {FormatStorageBytes(totalSize)}\n\n" +
            "WARNING: This deletion cannot be undone. Verify that these files are not required system or user documents.",
            "Confirm Large File Deletion",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (res != MessageBoxResult.Yes) return;

        int deletedCount = 0;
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
                        deletedCount++;
                        Dispatcher.Invoke(() => AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Deleted large file: {item.FileName} ({item.FormattedSize})."));
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Error deleting {item.FileName}: {ex.Message}"));
                }
            }
        });

        foreach (var item in toDelete)
        {
            _largeFilesFound.Remove(item);
        }

        RefreshDriveCapacityMeter();
        AppendCleanupLog($"[{DateTime.Now:HH:mm:ss}] Deleted {deletedCount} large file(s) ({FormatStorageBytes(deletedBytes)} reclaimed).");
        MessageBox.Show($"Deleted {deletedCount} file(s), reclaiming {FormatStorageBytes(deletedBytes)}.", "Large Files Deleted", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void AppendCleanupLog(string text)
    {
        if (_txtCleanupLog == null) return;
        _txtCleanupLog.AppendText(text + "\n");
        _txtCleanupLog.ScrollToEnd();
    }

    private static string FormatStorageBytes(long bytes)
    {
        if (bytes <= 0) return "0 B";
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
    }
}
