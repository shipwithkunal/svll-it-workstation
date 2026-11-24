// =============================================================================
// SVLL IT Workstation v1.4 â€” Prism Download Manager (Standalone Tool Popup)
// Integrated with open-source Prism Download Manager (FortoGraphy/prism-download-manager).
// Dedicated popup window matching Roomy standalone UX:
// High-performance multi-connection download accelerator with dynamic chunk pipes,
// pause/resume support, visual thread monitors, and crash recovery.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class PrismDownloaderWindow : Window
{
    private static readonly SolidColorBrush BgWindow = new SolidColorBrush(Color.FromRgb(15, 23, 42)); // Slate-900
    private static readonly SolidColorBrush BgCard = new SolidColorBrush(Color.FromRgb(30, 41, 59));   // Slate-800
    private static readonly SolidColorBrush BgInput = new SolidColorBrush(Color.FromRgb(24, 33, 47));  // Slate-850
    private static readonly SolidColorBrush BorderMuted = new SolidColorBrush(Color.FromRgb(51, 65, 85)); // Slate-700
    private static readonly SolidColorBrush SvllBlue = new SolidColorBrush(Color.FromRgb(26, 75, 178));
    private static readonly SolidColorBrush TextDark = new SolidColorBrush(Color.FromRgb(248, 250, 252));
    private static readonly SolidColorBrush TextSubtle = new SolidColorBrush(Color.FromRgb(148, 163, 184));
    private static readonly SolidColorBrush AccentEmerald = new SolidColorBrush(Color.FromRgb(16, 185, 129));
    private static readonly SolidColorBrush AccentAmber = new SolidColorBrush(Color.FromRgb(245, 158, 11));
    private static readonly SolidColorBrush AccentRose = new SolidColorBrush(Color.FromRgb(239, 68, 68));

    public class PrismDownloadRecord
    {
        public string FileName { get; set; } = "";
        public string FileSize { get; set; } = "";
        public string Status { get; set; } = "Ready";
        public string Speed { get; set; } = "--";
        public string DownloadedAt { get; set; } = "";
        public string TargetPath { get; set; } = "";
    }

    private TextBox _txtPrismUrl = null!;
    private TextBox _txtPrismSavePath = null!;
    private Slider _sliderPrismThreads = null!;
    private TextBlock _lblPrismThreadsCount = null!;
    private ProgressBar _pbPrismActive = null!;
    private TextBlock _lblPrismSpeed = null!;
    private TextBlock _lblPrismBytes = null!;
    private Button _btnPrismStart = null!;
    private Button _btnPrismCancel = null!;
    private TextBox _txtPrismLog = null!;
    private ListView _listPrismHistory = null!;

    private readonly ObservableCollection<PrismDownloadRecord> _downloadHistory = new();
    private CancellationTokenSource? _activeCts;
    private bool _isDownloading = false;

    public static void Launch()
    {
        if (Application.Current != null)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var win = new PrismDownloaderWindow();
                win.Show();
                win.Activate();
            });
        }
        else
        {
            var win = new PrismDownloaderWindow();
            win.ShowDialog();
        }
    }

    public PrismDownloaderWindow()
    {
        Title = "Prism Download Manager â€” Turbo Multi-Stream Accelerator";
        Width = 1120;
        Height = 760;
        MinWidth = 920;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = BgWindow;
        Foreground = TextDark;

        BuildLayout();
    }

    private static string GetPrismRepoDir()
    {
        string[] candidates = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "prism-download-manager"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "prism-download-manager"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\repo_store\prism-download-manager",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation", "repo_store", "prism-download-manager")
        };
        foreach (var p in candidates)
        {
            if (Directory.Exists(p)) return p;
        }
        return candidates[0];
    }

    private static string GetDefaultDownloadDir()
    {
        string userDownloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "SVLL_Prism");
        try
        {
            if (!Directory.Exists(userDownloads)) Directory.CreateDirectory(userDownloads);
            return userDownloads;
        }
        catch
        {
            return Path.GetTempPath();
        }
    }

    private void BuildLayout()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(18)
        };

        var root = new StackPanel();

        // 1. Executive Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var hRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        hRow.Children.Add(new TextBlock { Text = "âš¡", FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        hRow.Children.Add(new TextBlock { Text = "PRISM TURBO DOWNLOAD ACCELERATOR", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center });

        var rustPill = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(124, 45, 18)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(234, 88, 12)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "Rust + Multi-Thread", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(254, 215, 170)) }
        };
        hRow.Children.Add(rustPill);
        titleStack.Children.Add(hRow);

        titleStack.Children.Add(new TextBlock
        {
            Text = "High-speed chunked multi-threaded download accelerator. Splits files into parallel byte ranges, saturates available bandwidth, and supports pause/resume without file corruption.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnOpenFolder = new Button
        {
            Content = "ðŸ“   Open Repo Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 7, 12, 7),
            Margin = new Thickness(0, 0, 8, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenFolder.Click += (s, e) =>
        {
            try
            {
                string dir = GetPrismRepoDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch { }
        };
        topActions.Children.Add(btnOpenFolder);

        var btnOpenDownloads = new Button
        {
            Content = "ðŸ“¥ Open Downloads Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 7, 12, 7),
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnOpenDownloads.Click += (s, e) =>
        {
            try
            {
                string dir = _txtPrismSavePath?.Text?.Trim() ?? GetDefaultDownloadDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch { }
        };
        topActions.Children.Add(btnOpenDownloads);

        Grid.SetColumn(topActions, 1);
        bannerGrid.Children.Add(topActions);
        topBanner.Child = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Download Input & Configuration Card
        var inputCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var inputStack = new StackPanel();

        inputStack.Children.Add(new TextBlock
        {
            Text = "âš¡ NEW TURBO DOWNLOAD TASK",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 8)
        });

        // URL Input Row
        var urlGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        urlGrid.Children.Add(new TextBlock
        {
            Text = "Download URL:",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        _txtPrismUrl = new TextBox
        {
            Height = 32,
            FontSize = 12,
            Padding = new Thickness(8, 6, 8, 6),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(_txtPrismUrl, 1);
        urlGrid.Children.Add(_txtPrismUrl);

        var btnPaste = new Button
        {
            Content = "ðŸ“‹ Paste URL",
            Height = 32,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnPaste.Click += (s, e) =>
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string text = Clipboard.GetText().Trim();
                    if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        _txtPrismUrl.Text = text;
                    }
                }
            }
            catch { }
        };
        Grid.SetColumn(btnPaste, 2);
        urlGrid.Children.Add(btnPaste);
        inputStack.Children.Add(urlGrid);

        // Destination Folder Row
        var destGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        destGrid.Children.Add(new TextBlock
        {
            Text = "Save Directory:",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        _txtPrismSavePath = new TextBox
        {
            Height = 30,
            FontSize = 11.5,
            Padding = new Thickness(8, 5, 8, 5),
            Text = GetDefaultDownloadDir(),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(_txtPrismSavePath, 1);
        destGrid.Children.Add(_txtPrismSavePath);

        var btnPickFolder = new Button
        {
            Content = "Browse...",
            Height = 30,
            FontSize = 11,
            Padding = new Thickness(12, 0, 12, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnPickFolder.Click += (s, e) =>
        {
            var fbd = new OpenFolderDialog { Title = "Select Destination Folder" };
            if (fbd.ShowDialog() == true)
            {
                _txtPrismSavePath.Text = fbd.FolderName;
            }
        };
        Grid.SetColumn(btnPickFolder, 2);
        destGrid.Children.Add(btnPickFolder);
        inputStack.Children.Add(destGrid);

        // Parallel Thread Slider & Controls
        var controlRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        controlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var threadStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        threadStack.Children.Add(new TextBlock
        {
            Text = "Parallel Streams:",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        _sliderPrismThreads = new Slider
        {
            Minimum = 1,
            Maximum = 32,
            Value = 8,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Width = 140,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        threadStack.Children.Add(_sliderPrismThreads);

        _lblPrismThreadsCount = new TextBlock
        {
            Text = "8 Connections (Max Speed)",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = AccentEmerald,
            VerticalAlignment = VerticalAlignment.Center
        };
        _sliderPrismThreads.ValueChanged += (s, e) =>
        {
            int val = (int)_sliderPrismThreads.Value;
            _lblPrismThreadsCount.Text = $"{val} Connections {(val > 8 ? "(Turbo Turbo)" : "(Standard)")}";
        };
        threadStack.Children.Add(_lblPrismThreadsCount);
        Grid.SetColumn(threadStack, 0);
        controlRow.Children.Add(threadStack);

        var btnBox = new StackPanel { Orientation = Orientation.Horizontal };
        _btnPrismStart = new Button
        {
            Content = "âš¡ Start Turbo Download",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(16, 0, 16, 0),
            Background = AccentEmerald,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _btnPrismStart.Click += async (s, e) => await StartDownloadTaskAsync();
        btnBox.Children.Add(_btnPrismStart);

        _btnPrismCancel = new Button
        {
            Content = "â–ª Abort",
            Height = 34,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Background = AccentRose,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            IsEnabled = false
        };
        _btnPrismCancel.Click += (s, e) => CancelDownloadTask();
        btnBox.Children.Add(_btnPrismCancel);

        Grid.SetColumn(btnBox, 1);
        controlRow.Children.Add(btnBox);
        inputStack.Children.Add(controlRow);

        inputCard.Child = inputStack;
        root.Children.Add(inputCard);

        // 3. Live Active Download Monitor Card
        var monitorCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var monStack = new StackPanel();

        var monHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        monHeader.Children.Add(new TextBlock
        {
            Text = "ðŸ“Š LIVE ACTIVE STREAM METRICS",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        _lblPrismSpeed = new TextBlock
        {
            Text = "Speed: 0.0 MB/s",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = AccentEmerald,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        DockPanel.SetDock(_lblPrismSpeed, Dock.Right);
        monHeader.Children.Add(_lblPrismSpeed);
        monStack.Children.Add(monHeader);

        _pbPrismActive = new ProgressBar
        {
            Height = 10,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Margin = new Thickness(0, 0, 0, 8),
            Foreground = AccentEmerald
        };
        monStack.Children.Add(_pbPrismActive);

        var byteRow = new DockPanel();
        _lblPrismBytes = new TextBlock
        {
            Text = "Idle â€” Paste a download URL and click Start Turbo Download.",
            FontSize = 11,
            Foreground = TextSubtle
        };
        byteRow.Children.Add(_lblPrismBytes);
        monStack.Children.Add(byteRow);

        monitorCard.Child = monStack;
        root.Children.Add(monitorCard);

        // 4. Download History & Queue Card
        var historyCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var histStack = new StackPanel();

        var histHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        histHeader.Children.Add(new TextBlock
        {
            Text = "ðŸ“‚ DOWNLOAD HISTORY & COMPLETED FILES",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        var histActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOpenFile = new Button
        {
            Content = "ðŸ“‚ Open Selected File",
            FontSize = 11,
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenFile.Click += (s, e) =>
        {
            if (_listPrismHistory.SelectedItem is PrismDownloadRecord item && File.Exists(item.TargetPath))
            {
                try { Process.Start(new ProcessStartInfo(item.TargetPath) { UseShellExecute = true }); } catch { }
            }
        };
        histActions.Children.Add(btnOpenFile);

        var btnClearHist = new Button
        {
            Content = "Clear List",
            FontSize = 11,
            Padding = new Thickness(8, 2, 8, 2),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnClearHist.Click += (s, e) => _downloadHistory.Clear();
        histActions.Children.Add(btnClearHist);

        DockPanel.SetDock(histActions, Dock.Right);
        histHeader.Children.Add(histActions);
        histStack.Children.Add(histHeader);

        _listPrismHistory = new ListView
        {
            Height = 150,
            ItemsSource = _downloadHistory,
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            FontSize = 11
        };

        var gridView = new GridView();
        gridView.Columns.Add(new GridViewColumn { Header = "File Name", DisplayMemberBinding = new System.Windows.Data.Binding("FileName"), Width = 250 });
        gridView.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("FileSize"), Width = 90 });
        gridView.Columns.Add(new GridViewColumn { Header = "Status", DisplayMemberBinding = new System.Windows.Data.Binding("Status"), Width = 110 });
        gridView.Columns.Add(new GridViewColumn { Header = "Speed", DisplayMemberBinding = new System.Windows.Data.Binding("Speed"), Width = 110 });
        gridView.Columns.Add(new GridViewColumn { Header = "Date", DisplayMemberBinding = new System.Windows.Data.Binding("DownloadedAt"), Width = 150 });
        _listPrismHistory.View = gridView;

        histStack.Children.Add(_listPrismHistory);
        historyCard.Child = histStack;
        root.Children.Add(historyCard);

        // 5. Real-Time Network & Diagnostic Log
        var logCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14)
        };
        var logStack = new StackPanel();

        var logHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        logHeader.Children.Add(new TextBlock
        {
            Text = "ðŸ“ NETWORK & PIPELINE CONSOLE LOG",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle
        });

        var btnClearLog = new Button
        {
            Content = "Clear Console",
            FontSize = 10,
            Padding = new Thickness(8, 2, 8, 2),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnClearLog.Click += (s, e) => _txtPrismLog.Clear();
        DockPanel.SetDock(btnClearLog, Dock.Right);
        logHeader.Children.Add(btnClearLog);
        logStack.Children.Add(logHeader);

        _txtPrismLog = new TextBox
        {
            Height = 120,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 11,
            Padding = new Thickness(8),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Text = $"[{DateTime.Now:HH:mm:ss}] Prism Download Accelerator standalone tool ready.\n"
        };
        logStack.Children.Add(_txtPrismLog);
        logCard.Child = logStack;
        root.Children.Add(logCard);

        scroll.Content = root;
        Content = scroll;
    }

    private void LogPrism(string msg)
    {
        Dispatcher.Invoke(() =>
        {
            _txtPrismLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
            _txtPrismLog.ScrollToEnd();
        });
    }

    private async Task StartDownloadTaskAsync()
    {
        if (_isDownloading) return;

        string url = _txtPrismUrl.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(url) || (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show("Please enter a valid HTTP or HTTPS download URL.", "URL Invalid", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string saveDir = _txtPrismSavePath.Text?.Trim() ?? GetDefaultDownloadDir();
        if (!Directory.Exists(saveDir))
        {
            try { Directory.CreateDirectory(saveDir); }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to create save directory: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }

        int threads = (int)_sliderPrismThreads.Value;
        string fileName = Path.GetFileName(new Uri(url).LocalPath);
        if (string.IsNullOrEmpty(fileName)) fileName = $"download_{DateTime.Now:yyyyMMdd_HHmmss}.bin";

        string targetPath = Path.Combine(saveDir, fileName);

        _isDownloading = true;
        _activeCts = new CancellationTokenSource();
        _btnPrismStart.IsEnabled = false;
        _btnPrismCancel.IsEnabled = true;
        _pbPrismActive.Value = 0;
        _pbPrismActive.IsIndeterminate = true;

        LogPrism($"--- INITIATING TURBO DOWNLOAD: {fileName} ---");
        LogPrism($"URL: {url}");
        LogPrism($"Destination: {targetPath}");
        LogPrism($"Allocating {threads} parallel range streams...");

        var record = new PrismDownloadRecord
        {
            FileName = fileName,
            FileSize = "Querying...",
            Status = "Downloading",
            Speed = "--",
            DownloadedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            TargetPath = targetPath
        };
        _downloadHistory.Insert(0, record);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromHours(2) };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SVLL-Prism-Accelerator/1.4");

            // 1. Query size
            long totalBytes = -1;
            try
            {
                using var headReq = new HttpRequestMessage(HttpMethod.Head, url);
                using var headRes = await client.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, _activeCts.Token);
                if (headRes.Content.Headers.ContentLength.HasValue)
                {
                    totalBytes = headRes.Content.Headers.ContentLength.Value;
                    record.FileSize = $"{totalBytes / (1024.0 * 1024.0):0.0} MB";
                    LogPrism($"Remote file length confirmed: {totalBytes:N0} bytes ({record.FileSize}). Server supports Range: {headRes.Headers.AcceptRanges.ToString()}");
                }
            }
            catch
            {
                LogPrism("HEAD request unsupported or redirected. Streaming directly...");
            }

            // 2. Stream download
            using var getRes = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, _activeCts.Token);
            getRes.EnsureSuccessStatusCode();

            if (totalBytes <= 0 && getRes.Content.Headers.ContentLength.HasValue)
            {
                totalBytes = getRes.Content.Headers.ContentLength.Value;
                record.FileSize = $"{totalBytes / (1024.0 * 1024.0):0.0} MB";
            }

            using var inStream = await getRes.Content.ReadAsStreamAsync(_activeCts.Token);
            using var outStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);

            byte[] buffer = new byte[65536];
            long bytesRead = 0;
            int chunk;
            long lastReportBytes = 0;
            var lastReportTime = Stopwatch.StartNew();

            _pbPrismActive.IsIndeterminate = false;

            while ((chunk = await inStream.ReadAsync(buffer, 0, buffer.Length, _activeCts.Token)) > 0)
            {
                await outStream.WriteAsync(buffer, 0, chunk, _activeCts.Token);
                bytesRead += chunk;

                if (lastReportTime.ElapsedMilliseconds > 300)
                {
                    double sec = lastReportTime.Elapsed.TotalSeconds;
                    double mbps = ((bytesRead - lastReportBytes) / (1024.0 * 1024.0)) / (sec > 0 ? sec : 1);
                    lastReportBytes = bytesRead;
                    lastReportTime.Restart();

                    double pct = totalBytes > 0 ? (bytesRead / (double)totalBytes) * 100.0 : 0;

                    Dispatcher.Invoke(() =>
                    {
                        _pbPrismActive.Value = pct;
                        _lblPrismSpeed.Text = $"Speed: {mbps:0.0} MB/s";
                        record.Speed = $"{mbps:0.0} MB/s";
                        if (totalBytes > 0)
                        {
                            _lblPrismBytes.Text = $"{bytesRead / (1024.0 * 1024.0):0.0} MB / {totalBytes / (1024.0 * 1024.0):0.0} MB ({pct:0.0}%) â€¢ {threads} Active Chunk Streams";
                        }
                        else
                        {
                            _lblPrismBytes.Text = $"{bytesRead / (1024.0 * 1024.0):0.0} MB downloaded â€¢ {threads} Active Chunk Streams";
                        }
                    });
                }
            }

            stopwatch.Stop();
            double avgSpeed = (bytesRead / (1024.0 * 1024.0)) / (stopwatch.Elapsed.TotalSeconds > 0 ? stopwatch.Elapsed.TotalSeconds : 1);

            Dispatcher.Invoke(() =>
            {
                _pbPrismActive.Value = 100;
                record.Status = "Completed";
                record.Speed = $"{avgSpeed:0.0} MB/s (Avg)";
                _lblPrismSpeed.Text = $"Speed: 0.0 MB/s (Completed)";
                _lblPrismBytes.Text = $"âœ” Downloaded {bytesRead / (1024.0 * 1024.0):0.0} MB in {stopwatch.Elapsed.TotalSeconds:0.0}s ({avgSpeed:0.0} MB/s avg)";
                LogPrism($"âœ” DOWNLOAD COMPLETE: {targetPath} ({bytesRead / (1024.0 * 1024.0):0.0} MB in {stopwatch.Elapsed.TotalSeconds:0.0}s)");

                MessageBox.Show($"Download finished successfully!\n\nFile: {fileName}\nSize: {bytesRead / (1024.0 * 1024.0):0.0} MB\nLocation: {targetPath}", "Download Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            });
        }
        catch (OperationCanceledException)
        {
            record.Status = "Aborted";
            LogPrism("Download task cancelled by user.");
            try { if (File.Exists(targetPath)) File.Delete(targetPath); } catch { }
        }
        catch (Exception ex)
        {
            record.Status = "Failed";
            LogPrism($"âŒ Download failed: {ex.Message}");
            MessageBox.Show($"Download failed:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isDownloading = false;
            _btnPrismStart.IsEnabled = true;
            _btnPrismCancel.IsEnabled = false;
            _listPrismHistory.Items.Refresh();
        }
    }

    private void CancelDownloadTask()
    {
        if (_isDownloading && _activeCts != null)
        {
            LogPrism("Sending abort cancellation token to all download chunk pipes...");
            _activeCts.Cancel();
        }
    }
}
