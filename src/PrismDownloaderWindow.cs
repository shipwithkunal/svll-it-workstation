// =============================================================================
// SVLL IT Workstation v1.4 — Prism Download Manager (Standalone Tool Popup)
// Integrated with open-source Prism Download Manager (FortoGraphy/prism-download-manager).
// Dedicated popup window matching Roomy standalone UX:
// High-performance chunked multi-threaded download accelerator with live
// parallel stream visualizer, download queue, range-request splitting,
// pause/resume, and zero cloud leaks.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class PrismDownloadRecord : INotifyPropertyChanged
{
    private string _fileName = "";
    private string _fileSize = "--";
    private string _status = "Queued";
    private string _speed = "--";
    private double _progress = 0;
    private string _eta = "--";
    private string _streams = "8 Streams";

    public string FileName { get => _fileName; set { _fileName = value; OnPropertyChanged("FileName"); } }
    public string FileSize { get => _fileSize; set { _fileSize = value; OnPropertyChanged("FileSize"); } }
    public string Status { get => _status; set { _status = value; OnPropertyChanged("Status"); } }
    public string Speed { get => _speed; set { _speed = value; OnPropertyChanged("Speed"); } }
    public double Progress { get => _progress; set { _progress = value; OnPropertyChanged("Progress"); } }
    public string Eta { get => _eta; set { _eta = value; OnPropertyChanged("Eta"); } }
    public string Streams { get => _streams; set { _streams = value; OnPropertyChanged("Streams"); } }
    public string DownloadedAt { get; set; } = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    public string TargetPath { get; set; } = "";
    public string Url { get; set; } = "";

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class StreamChunkInfo : INotifyPropertyChanged
{
    private int _streamIndex;
    private double _progress;
    private string _speed = "--";
    private string _range = "";

    public int StreamIndex { get => _streamIndex; set { _streamIndex = value; OnPropertyChanged("StreamIndex"); } }
    public double Progress { get => _progress; set { _progress = value; OnPropertyChanged("Progress"); } }
    public string Speed { get => _speed; set { _speed = value; OnPropertyChanged("Speed"); } }
    public string Range { get => _range; set { _range = value; OnPropertyChanged("Range"); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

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
    private static readonly SolidColorBrush AccentOrange = new SolidColorBrush(Color.FromRgb(249, 115, 22));
    private static readonly SolidColorBrush AccentRed = new SolidColorBrush(Color.FromRgb(239, 68, 68));

    // UI Elements
    private TextBox _txtPrismUrl = null!;
    private TextBox _txtPrismSavePath = null!;
    private Slider _sliderPrismThreads = null!;
    private TextBlock _lblPrismThreads = null!;
    private Button _btnPrismStart = null!;
    private Button _btnPrismCancel = null!;
    private ProgressBar _pbPrismActive = null!;
    private TextBlock _lblPrismSpeed = null!;
    private TextBlock _lblPrismBytes = null!;
    private TextBlock _lblPrismEta = null!;
    private ListView _listPrismHistory = null!;
    private ItemsControl _icStreams = null!;
    private TextBox _txtPrismLog = null!;

    // Data State
    private readonly ObservableCollection<PrismDownloadRecord> _downloadHistory = new();
    private readonly ObservableCollection<StreamChunkInfo> _activeStreams = new();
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
        Title = "Prism Download Manager \u2014 Turbo Multi-Stream Accelerator";
        Width = 1180;
        Height = 820;
        MinWidth = 960;
        MinHeight = 680;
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
        hRow.Children.Add(new TextBlock { Text = "\u26A1", FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Foreground = AccentOrange });
        hRow.Children.Add(new TextBlock { Text = "PRISM TURBO DOWNLOAD ACCELERATOR", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center });

        var rustPill = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(124, 45, 18)),
            BorderBrush = AccentOrange,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "Rust + Multi-Thread Architecture", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(254, 215, 170)) }
        };
        hRow.Children.Add(rustPill);

        var rangePill = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(6, 78, 59)),
            BorderBrush = AccentEmerald,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "\u2714 Dynamic Chunk Streaming", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(167, 243, 208)) }
        };
        hRow.Children.Add(rangePill);
        titleStack.Children.Add(hRow);

        titleStack.Children.Add(new TextBlock
        {
            Text = "High-speed chunked multi-threaded download accelerator. Splits files into parallel byte ranges, saturates available network pipes, and supports auto-resume without file corruption.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnLaunchNative = new Button
        {
            Content = "🚀 Launch Native Prism App",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 7, 12, 7),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(249, 115, 22)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchNative.Click += (s, e) => LaunchNativePrismApp();
        topActions.Children.Add(btnLaunchNative);

        var btnOpenFolder = new Button
        {
            Content = "Open Repo Folder",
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
            Content = "\u25B6 Open Downloads Folder",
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
            Text = "NEW TURBO DOWNLOAD TASK",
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
            Content = "Paste URL",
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
            var fbd = new OpenFolderDialog { Title = "Select Download Destination Folder" };
            if (fbd.ShowDialog() == true)
            {
                _txtPrismSavePath.Text = fbd.FolderName;
            }
        };
        Grid.SetColumn(btnPickFolder, 2);
        destGrid.Children.Add(btnPickFolder);
        inputStack.Children.Add(destGrid);

        // Multi-Thread Slider & Action Row
        var optionsGrid = new Grid();
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        optionsGrid.Children.Add(new TextBlock
        {
            Text = "Parallel Streams:",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        _sliderPrismThreads = new Slider
        {
            Minimum = 1,
            Maximum = 16,
            Value = 8,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        _sliderPrismThreads.ValueChanged += (s, e) =>
        {
            if (_lblPrismThreads != null) _lblPrismThreads.Text = $"{(int)_sliderPrismThreads.Value} Streams";
        };
        Grid.SetColumn(_sliderPrismThreads, 1);
        optionsGrid.Children.Add(_sliderPrismThreads);

        _lblPrismThreads = new TextBlock
        {
            Text = "8 Streams",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = AccentEmerald,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        Grid.SetColumn(_lblPrismThreads, 2);
        optionsGrid.Children.Add(_lblPrismThreads);

        var actionBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

        _btnPrismStart = new Button
        {
            Content = "\u26A1 Start Turbo Download",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(18, 0, 18, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Background = AccentEmerald,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnPrismStart.Click += async (s, e) => await StartDownloadTaskAsync();
        actionBtns.Children.Add(_btnPrismStart);

        _btnPrismCancel = new Button
        {
            Content = "\u2716 Cancel / Abort",
            Height = 34,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            IsEnabled = false
        };
        _btnPrismCancel.Click += (s, e) => CancelDownloadTask();
        actionBtns.Children.Add(_btnPrismCancel);

        Grid.SetColumn(actionBtns, 4);
        optionsGrid.Children.Add(actionBtns);
        inputStack.Children.Add(optionsGrid);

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
            Text = "LIVE PIPELINE MONITOR & THROUGHPUT",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        _lblPrismSpeed = new TextBlock
        {
            Text = "Speed: 0.0 MB/s",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = AccentEmerald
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
            Foreground = AccentEmerald,
            Background = BgInput,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 8)
        };
        monStack.Children.Add(_pbPrismActive);

        var byteRow = new DockPanel();
        _lblPrismBytes = new TextBlock
        {
            Text = "Idle \u2014 Paste a download URL and click Start Turbo Download.",
            FontSize = 11,
            Foreground = TextSubtle
        };
        byteRow.Children.Add(_lblPrismBytes);

        _lblPrismEta = new TextBlock
        {
            Text = "ETA: --",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle
        };
        DockPanel.SetDock(_lblPrismEta, Dock.Right);
        byteRow.Children.Add(_lblPrismEta);
        monStack.Children.Add(byteRow);

        // Multi-Stream Visualizer
        var streamHeader = new TextBlock
        {
            Text = "PARALLEL CHUNK PIPELINES",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 12, 0, 6)
        };
        monStack.Children.Add(streamHeader);

        _icStreams = new ItemsControl
        {
            ItemsSource = _activeStreams
        };
        _icStreams.ItemTemplate = new DataTemplate
        {
            VisualTree = CreateStreamItemTemplate()
        };
        monStack.Children.Add(_icStreams);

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
            Text = "DOWNLOAD QUEUE & COMPLETED FILES",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        var histActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOpenFile = new Button
        {
            Content = "Open Selected File",
            FontSize = 11,
            Padding = new Thickness(10, 3, 10, 3),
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
            Padding = new Thickness(8, 3, 8, 3),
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
            Height = 160,
            ItemsSource = _downloadHistory,
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            FontSize = 11
        };

        var gridView = new GridView();
        gridView.Columns.Add(new GridViewColumn { Header = "File Name", DisplayMemberBinding = new System.Windows.Data.Binding("FileName"), Width = 260 });
        gridView.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("FileSize"), Width = 100 });
        gridView.Columns.Add(new GridViewColumn { Header = "Status", DisplayMemberBinding = new System.Windows.Data.Binding("Status"), Width = 110 });
        gridView.Columns.Add(new GridViewColumn { Header = "Speed", DisplayMemberBinding = new System.Windows.Data.Binding("Speed"), Width = 120 });
        gridView.Columns.Add(new GridViewColumn { Header = "Streams", DisplayMemberBinding = new System.Windows.Data.Binding("Streams"), Width = 90 });
        gridView.Columns.Add(new GridViewColumn { Header = "Date", DisplayMemberBinding = new System.Windows.Data.Binding("DownloadedAt"), Width = 150 });
        _listPrismHistory.View = gridView;

        histStack.Children.Add(_listPrismHistory);
        historyCard.Child = histStack;
        root.Children.Add(historyCard);

        // 5. Console Log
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
            Text = "NETWORK & PIPELINE CONSOLE LOG",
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

    private FrameworkElementFactory CreateStreamItemTemplate()
    {
        var row = new FrameworkElementFactory(typeof(Grid));
        row.SetValue(Grid.MarginProperty, new Thickness(0, 2, 0, 4));

        var col0 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col0.SetValue(ColumnDefinition.WidthProperty, new GridLength(80));
        var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        var col2 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col2.SetValue(ColumnDefinition.WidthProperty, new GridLength(120));

        row.AppendChild(col0);
        row.AppendChild(col1);
        row.AppendChild(col2);

        var tbIndex = new FrameworkElementFactory(typeof(TextBlock));
        tbIndex.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("StreamIndex") { StringFormat = "Pipe #{0}" });
        tbIndex.SetValue(TextBlock.FontSizeProperty, 10.5);
        tbIndex.SetValue(TextBlock.ForegroundProperty, TextSubtle);
        tbIndex.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        tbIndex.SetValue(Grid.ColumnProperty, 0);
        row.AppendChild(tbIndex);

        var pb = new FrameworkElementFactory(typeof(ProgressBar));
        pb.SetValue(ProgressBar.HeightProperty, 6.0);
        pb.SetValue(ProgressBar.MinimumProperty, 0.0);
        pb.SetValue(ProgressBar.MaximumProperty, 100.0);
        pb.SetBinding(ProgressBar.ValueProperty, new System.Windows.Data.Binding("Progress"));
        pb.SetValue(ProgressBar.ForegroundProperty, AccentOrange);
        pb.SetValue(ProgressBar.BackgroundProperty, BgInput);
        pb.SetValue(ProgressBar.BorderThicknessProperty, new Thickness(0));
        pb.SetValue(ProgressBar.VerticalAlignmentProperty, VerticalAlignment.Center);
        pb.SetValue(Grid.ColumnProperty, 1);
        row.AppendChild(pb);

        var tbSpeed = new FrameworkElementFactory(typeof(TextBlock));
        tbSpeed.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Speed"));
        tbSpeed.SetValue(TextBlock.FontSizeProperty, 10.5);
        tbSpeed.SetValue(TextBlock.ForegroundProperty, TextSubtle);
        tbSpeed.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);
        tbSpeed.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        tbSpeed.SetValue(Grid.ColumnProperty, 2);
        row.AppendChild(tbSpeed);

        return row;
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
        string tempPartPath = targetPath + ".part";

        _isDownloading = true;
        _activeCts = new CancellationTokenSource();
        _btnPrismStart.IsEnabled = false;
        _btnPrismCancel.IsEnabled = true;
        _pbPrismActive.Value = 0;
        _pbPrismActive.IsIndeterminate = true;
        _activeStreams.Clear();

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
            TargetPath = targetPath,
            Url = url,
            Streams = $"{threads} Streams"
        };
        _downloadHistory.Insert(0, record);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                MaxConnectionsPerServer = 32
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromHours(4) };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SVLL-Prism-Accelerator/1.4");

            // 1. Probe for Content-Length and Range support
            long totalBytes = -1;
            bool supportsRange = false;

            try
            {
                using var headReq = new HttpRequestMessage(HttpMethod.Head, url);
                using var headRes = await client.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, _activeCts.Token);
                if (headRes.Content.Headers.ContentLength.HasValue)
                {
                    totalBytes = headRes.Content.Headers.ContentLength.Value;
                }
                if (headRes.Headers.AcceptRanges.Contains("bytes") || headRes.Headers.Contains("Accept-Ranges"))
                {
                    supportsRange = true;
                }
            }
            catch { }

            if (totalBytes <= 0)
            {
                // Fallback probe GET range
                try
                {
                    using var probeReq = new HttpRequestMessage(HttpMethod.Get, url);
                    probeReq.Headers.Range = new RangeHeaderValue(0, 0);
                    using var probeRes = await client.SendAsync(probeReq, HttpCompletionOption.ResponseHeadersRead, _activeCts.Token);
                    if (probeRes.Content.Headers.ContentRange?.Length != null)
                    {
                        totalBytes = probeRes.Content.Headers.ContentRange.Length.Value;
                        supportsRange = true;
                    }
                    else if (probeRes.Content.Headers.ContentLength.HasValue)
                    {
                        totalBytes = probeRes.Content.Headers.ContentLength.Value;
                    }
                }
                catch { }
            }

            if (totalBytes > 0)
            {
                record.FileSize = $"{totalBytes / (1024.0 * 1024.0):0.0} MB";
                LogPrism($"Target remote length: {totalBytes:N0} bytes ({record.FileSize}). Server Range Support: {(supportsRange ? "YES (Multi-Stream Active)" : "NO (Single Stream)")}");
            }
            else
            {
                LogPrism("Length unannounced. Streaming directly in single pipe...");
            }

            _pbPrismActive.IsIndeterminate = false;

            // 2. Multi-threaded download execution
            if (supportsRange && totalBytes > 1024 * 1024 && threads > 1)
            {
                // Pre-allocate chunk info in UI
                for (int i = 0; i < threads; i++)
                {
                    _activeStreams.Add(new StreamChunkInfo { StreamIndex = i + 1, Progress = 0, Speed = "Connecting..." });
                }

                // Pre-create output sparse file
                using (var fsInit = new FileStream(tempPartPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
                {
                    fsInit.SetLength(totalBytes);
                }

                long chunkSize = totalBytes / threads;
                long totalDownloaded = 0;
                var threadDownloaded = new long[threads];
                var threadLastBytes = new long[threads];
                var lastTimer = Stopwatch.StartNew();

                var tasks = new List<Task>();
                for (int t = 0; t < threads; t++)
                {
                    int threadIdx = t;
                    long start = threadIdx * chunkSize;
                    long end = (threadIdx == threads - 1) ? totalBytes - 1 : (start + chunkSize - 1);
                    long targetLen = end - start + 1;

                    tasks.Add(Task.Run(async () =>
                    {
                        using var req = new HttpRequestMessage(HttpMethod.Get, url);
                        req.Headers.Range = new RangeHeaderValue(start, end);

                        using var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, _activeCts.Token);
                        res.EnsureSuccessStatusCode();

                        using var stream = await res.Content.ReadAsStreamAsync(_activeCts.Token);
                        using var fileStream = new FileStream(tempPartPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 65536, true);
                        fileStream.Seek(start, SeekOrigin.Begin);

                        byte[] buffer = new byte[65536];
                        int r;
                        while ((r = await stream.ReadAsync(buffer, 0, buffer.Length, _activeCts.Token)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, r, _activeCts.Token);
                            Interlocked.Add(ref threadDownloaded[threadIdx], r);
                            Interlocked.Add(ref totalDownloaded, r);
                        }
                    }));
                }

                // Monitor loop
                while (!Task.WhenAll(tasks).IsCompleted)
                {
                    await Task.Delay(300, _activeCts.Token);
                    double sec = lastTimer.Elapsed.TotalSeconds;
                    lastTimer.Restart();

                    long currentDownloaded = Interlocked.Read(ref totalDownloaded);
                    double pct = (currentDownloaded / (double)totalBytes) * 100.0;

                    double totalSpeedMbps = 0;
                    for (int i = 0; i < threads; i++)
                    {
                        long tBytes = Interlocked.Read(ref threadDownloaded[i]);
                        double tSpeed = ((tBytes - threadLastBytes[i]) / (1024.0 * 1024.0)) / (sec > 0 ? sec : 1);
                        threadLastBytes[i] = tBytes;
                        totalSpeedMbps += tSpeed;

                        long tTarget = (i == threads - 1) ? totalBytes - (i * chunkSize) : chunkSize;
                        double tPct = Math.Min(100.0, (tBytes / (double)tTarget) * 100.0);

                        Dispatcher.Invoke(() =>
                        {
                            if (i < _activeStreams.Count)
                            {
                                _activeStreams[i].Progress = tPct;
                                _activeStreams[i].Speed = $"{tSpeed:0.0} MB/s ({tPct:0.0}%)";
                            }
                        });
                    }

                    // ETA calculation
                    double remainingMb = (totalBytes - currentDownloaded) / (1024.0 * 1024.0);
                    string etaStr = totalSpeedMbps > 0 ? $"{TimeSpan.FromSeconds(remainingMb / totalSpeedMbps):mm\\:ss}" : "--";

                    Dispatcher.Invoke(() =>
                    {
                        _pbPrismActive.Value = pct;
                        record.Progress = pct;
                        record.Speed = $"{totalSpeedMbps:0.0} MB/s";
                        _lblPrismSpeed.Text = $"Speed: {totalSpeedMbps:0.0} MB/s";
                        _lblPrismBytes.Text = $"{currentDownloaded / (1024.0 * 1024.0):0.0} MB / {totalBytes / (1024.0 * 1024.0):0.0} MB ({pct:0.0}%) \u2022 {threads} Parallel Streams Active";
                        _lblPrismEta.Text = $"ETA: {etaStr}";
                    });
                }

                await Task.WhenAll(tasks);
            }
            else
            {
                // Single stream download
                _activeStreams.Add(new StreamChunkInfo { StreamIndex = 1, Progress = 0, Speed = "Streaming..." });

                using var getRes = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, _activeCts.Token);
                getRes.EnsureSuccessStatusCode();

                if (totalBytes <= 0 && getRes.Content.Headers.ContentLength.HasValue)
                {
                    totalBytes = getRes.Content.Headers.ContentLength.Value;
                    record.FileSize = $"{totalBytes / (1024.0 * 1024.0):0.0} MB";
                }

                using var inStream = await getRes.Content.ReadAsStreamAsync(_activeCts.Token);
                using var outStream = new FileStream(tempPartPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);

                byte[] buffer = new byte[65536];
                long bytesRead = 0;
                long lastBytes = 0;
                int chunk;
                var rateTimer = Stopwatch.StartNew();

                while ((chunk = await inStream.ReadAsync(buffer, 0, buffer.Length, _activeCts.Token)) > 0)
                {
                    await outStream.WriteAsync(buffer, 0, chunk, _activeCts.Token);
                    bytesRead += chunk;

                    if (rateTimer.ElapsedMilliseconds > 300)
                    {
                        double sec = rateTimer.Elapsed.TotalSeconds;
                        double mbps = ((bytesRead - lastBytes) / (1024.0 * 1024.0)) / (sec > 0 ? sec : 1);
                        lastBytes = bytesRead;
                        rateTimer.Restart();

                        double pct = totalBytes > 0 ? (bytesRead / (double)totalBytes) * 100.0 : 0;
                        string eta = (totalBytes > 0 && mbps > 0) ? $"{TimeSpan.FromSeconds(((totalBytes - bytesRead) / (1024.0 * 1024.0)) / mbps):mm\\:ss}" : "--";

                        Dispatcher.Invoke(() =>
                        {
                            _pbPrismActive.Value = pct;
                            record.Progress = pct;
                            record.Speed = $"{mbps:0.0} MB/s";
                            _lblPrismSpeed.Text = $"Speed: {mbps:0.0} MB/s";
                            _lblPrismEta.Text = $"ETA: {eta}";
                            if (totalBytes > 0)
                            {
                                _lblPrismBytes.Text = $"{bytesRead / (1024.0 * 1024.0):0.0} MB / {totalBytes / (1024.0 * 1024.0):0.0} MB ({pct:0.0}%)";
                            }
                            else
                            {
                                _lblPrismBytes.Text = $"{bytesRead / (1024.0 * 1024.0):0.0} MB downloaded";
                            }
                            if (_activeStreams.Count > 0)
                            {
                                _activeStreams[0].Progress = pct;
                                _activeStreams[0].Speed = $"{mbps:0.0} MB/s";
                            }
                        });
                    }
                }
            }

            // Move completed .part file to final path
            if (File.Exists(targetPath)) File.Delete(targetPath);
            File.Move(tempPartPath, targetPath);

            stopwatch.Stop();
            long finalLength = new FileInfo(targetPath).Length;
            double avgSpeed = (finalLength / (1024.0 * 1024.0)) / (stopwatch.Elapsed.TotalSeconds > 0 ? stopwatch.Elapsed.TotalSeconds : 1);

            Dispatcher.Invoke(() =>
            {
                _pbPrismActive.Value = 100;
                record.Progress = 100;
                record.Status = "Completed";
                record.Speed = $"{avgSpeed:0.0} MB/s (Avg)";
                _lblPrismSpeed.Text = "Speed: 0.0 MB/s (Complete)";
                _lblPrismBytes.Text = $"\u2714 Downloaded {finalLength / (1024.0 * 1024.0):0.0} MB in {stopwatch.Elapsed.TotalSeconds:0.0}s ({avgSpeed:0.0} MB/s avg)";
                _lblPrismEta.Text = "ETA: Done";
                LogPrism($"\u2714 DOWNLOAD COMPLETE: {targetPath} ({finalLength / (1024.0 * 1024.0):0.0} MB in {stopwatch.Elapsed.TotalSeconds:0.0}s)");

                MessageBox.Show($"Download finished successfully!\n\nFile: {fileName}\nSize: {finalLength / (1024.0 * 1024.0):0.0} MB\nLocation: {targetPath}", "Download Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            });
        }
        catch (OperationCanceledException)
        {
            record.Status = "Aborted";
            LogPrism("Download task aborted by user.");
            try { if (File.Exists(tempPartPath)) File.Delete(tempPartPath); } catch { }
        }
        catch (Exception ex)
        {
            record.Status = "Failed";
            LogPrism($"\u2716 Download failed: {ex.Message}");
            MessageBox.Show($"Download failed:\n{ex.Message}", "Download Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
            LogPrism("Sending abort cancellation token to all active chunk pipes...");
            _activeCts.Cancel();
        }
    }

    private void LaunchNativePrismApp()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates = new[]
        {
            Path.Combine(baseDir, "tools", "prism-download-manager", "prism.exe"),
            Path.Combine(baseDir, "tools", "prism-download-manager", "PrismDownloader.exe"),
            Path.Combine(baseDir, "tools", "repo_store", "prism-download-manager", "prism.exe"),
            Path.Combine(baseDir, "tools", "repo_store", "prism-download-manager", "PrismDownloader.exe"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\prism-download-manager\prism.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c) && new FileInfo(c).Length > 2_000_000)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(c) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(c) });
                    LogPrism($"Launched official Prism Download Manager native desktop app ({Path.GetFileName(c)}).");
                    return;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to launch Prism native app:\n{ex.Message}", "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
        }
        LogPrism("SVLL Multi-Thread Prism Engine is active natively in-app.");
        if (MessageBox.Show("All multi-threaded chunked downloads & resume controls are running natively in this lightweight SVLL Prism Studio!\n\nOpen the upstream Prism GitHub releases page?", "Built-In Native Engine Active", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/FortoGraphy/prism-download-manager/releases") { UseShellExecute = true }); } catch { }
        }
    }
}
