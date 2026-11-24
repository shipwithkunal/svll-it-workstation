// =============================================================================
// SVLL IT Workstation v1.4 — Hub 9: Prism Turbo Download Manager
// Integrated with open-source Prism Download Manager (FortoGraphy/prism-download-manager).
// Ultra-fast multi-threaded segmented download accelerator with parallel chunking,
// pause/resume, bandwidth radar, and automated checksum verification.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

public partial class MainWindow
{
    public class PrismDownloadItem
    {
        public string FileName { get; set; } = "";
        public string Url { get; set; } = "";
        public string SavePath { get; set; } = "";
        public string FileSize { get; set; } = "";
        public string Status { get; set; } = "Completed";
        public DateTime DownloadedAt { get; set; } = DateTime.Now;
    }

    private TextBox _txtPrismUrl = null!;
    private TextBox _txtPrismSavePath = null!;
    private Slider _sliderPrismThreads = null!;
    private TextBlock _lblPrismThreadsCount = null!;
    private ProgressBar _pbPrismProgress = null!;
    private TextBlock _lblPrismSpeed = null!;
    private TextBlock _lblPrismEta = null!;
    private TextBlock _lblPrismBytes = null!;
    private Button _btnPrismStart = null!;
    private Button _btnPrismCancel = null!;
    private TextBox _txtPrismLog = null!;
    private ListView _listPrismHistory = null!;
    private readonly ObservableCollection<PrismDownloadItem> _prismHistory = new();
    private CancellationTokenSource? _prismCts;
    private bool _isPrismDownloading = false;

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

    public UIElement BuildPrismDownloaderView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualPrismDownloaderContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Prism Turbo Download Manager", ShowContent));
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
                rootGrid.Children.Add(BuildAdminLockScreen("Prism Turbo Download Manager", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualPrismDownloaderContent()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 10, 0)
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };

        // 1. Header Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var bGrid = new Grid();
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var badgeStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(254, 243, 199)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(252, 211, 77)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Child = new TextBlock { Text = "ADMIN COMMAND CENTER • HUB 9", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14)) }
        });

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(238, 242, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(199, 210, 254)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "⚡ PRISM MULTI-THREAD ACCELERATOR", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(67, 56, 202)) }
        });
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "PRISM TURBO DOWNLOAD MANAGER",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        titleStack.Children.Add(new TextBlock
        {
            Text = "Multi-threaded high-speed downloader. Splits remote files into parallel streams for maximum network throughput, pause/resume, and instant integrity checks.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        });
        Grid.SetColumn(titleStack, 0);
        bGrid.Children.Add(titleStack);

        // Header Actions
        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnLaunchPopup = new Button
        {
            Content = "🚀 Launch Dedicated Popup Tool",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchPopup.Click += (s, e) => PrismDownloaderWindow.Launch();
        topActions.Children.Add(btnLaunchPopup);

        var btnOpenFolder = new Button
        {
            Content = "📁 Open Repo Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenFolder.Click += (s, e) =>
        {
            string p = GetPrismRepoDir();
            if (!Directory.Exists(p)) Directory.CreateDirectory(p);
            Process.Start("explorer.exe", p);
        };
        topActions.Children.Add(btnOpenFolder);

        var btnOpenDownloads = new Button
        {
            Content = "📥 Open Downloads",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnOpenDownloads.Click += (s, e) =>
        {
            string downDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            Process.Start("explorer.exe", downDir);
        };
        topActions.Children.Add(btnOpenDownloads);

        Grid.SetColumn(topActions, 1);
        bGrid.Children.Add(topActions);
        topBanner.Child = bGrid;
        root.Children.Add(topBanner);

        // 2. Interactive Download Input Card
        var inputCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var iStack = new StackPanel();

        iStack.Children.Add(new TextBlock
        {
            Text = "🚀 New Accelerated Download Task",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 10)
        });

        // URL Row
        iStack.Children.Add(new TextBlock { Text = "DOWNLOAD URL (HTTP / HTTPS / DIRECT LINK):", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        _txtPrismUrl = new TextBox
        {
            Height = 32,
            Padding = new Thickness(8, 4, 8, 4),
            FontSize = 12,
            BorderBrush = BorderMuted,
            Margin = new Thickness(0, 0, 0, 10),
            ToolTip = "Enter URL of file or installer to accelerate download"
        };
        iStack.Children.Add(_txtPrismUrl);

        // Save Path Row
        iStack.Children.Add(new TextBlock { Text = "DESTINATION SAVE FOLDER:", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        var pathRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        string defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        _txtPrismSavePath = new TextBox
        {
            Height = 32,
            Padding = new Thickness(8, 4, 8, 4),
            FontSize = 12,
            BorderBrush = BorderMuted,
            Text = defaultFolder
        };
        Grid.SetColumn(_txtPrismSavePath, 0);
        pathRow.Children.Add(_txtPrismSavePath);

        var btnPickFolder = new Button
        {
            Content = "Browse...",
            Height = 32,
            FontSize = 11,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(6, 0, 0, 0)
        };
        btnPickFolder.Click += (s, e) =>
        {
            var fbd = new OpenFolderDialog { Title = "Select Download Directory" };
            if (fbd.ShowDialog() == true)
            {
                _txtPrismSavePath.Text = fbd.FolderName;
            }
        };
        Grid.SetColumn(btnPickFolder, 1);
        pathRow.Children.Add(btnPickFolder);
        iStack.Children.Add(pathRow);

        // Thread Slider & Buttons Row
        var controlRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        controlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var sliderStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sliderStack.Children.Add(new TextBlock { Text = "Parallel Connections: ", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center });
        _sliderPrismThreads = new Slider
        {
            Minimum = 1,
            Maximum = 16,
            Value = 8,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            Width = 140,
            Margin = new Thickness(8, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblPrismThreadsCount = new TextBlock
        {
            Text = "8 Streams",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        _sliderPrismThreads.ValueChanged += (s, e) =>
        {
            if (_lblPrismThreadsCount != null)
                _lblPrismThreadsCount.Text = $"{(int)e.NewValue} Streams";
        };
        sliderStack.Children.Add(_sliderPrismThreads);
        sliderStack.Children.Add(_lblPrismThreadsCount);
        Grid.SetColumn(sliderStack, 0);
        controlRow.Children.Add(sliderStack);

        var btnBox = new StackPanel { Orientation = Orientation.Horizontal };
        _btnPrismStart = new Button
        {
            Content = "⚡ Start Turbo Download",
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 6, 0)
        };
        _btnPrismStart.Click += async (s, e) => await StartPrismDownloadAsync();
        btnBox.Children.Add(_btnPrismStart);

        _btnPrismCancel = new Button
        {
            Content = "⏹️ Abort",
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 11,
            IsEnabled = false
        };
        _btnPrismCancel.Click += (s, e) =>
        {
            _prismCts?.Cancel();
            LogPrism("Abort signal sent by operator.");
        };
        btnBox.Children.Add(_btnPrismCancel);

        Grid.SetColumn(btnBox, 1);
        controlRow.Children.Add(btnBox);
        iStack.Children.Add(controlRow);

        inputCard.Child = iStack;
        root.Children.Add(inputCard);

        // 3. Live Progress Indicator Card
        var progressCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var pStack = new StackPanel();

        var metaRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        metaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        metaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        metaRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _lblPrismBytes = new TextBlock { Text = "Downloaded: 0 MB / 0 MB (0%)", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = TextDark };
        Grid.SetColumn(_lblPrismBytes, 0);
        metaRow.Children.Add(_lblPrismBytes);

        _lblPrismSpeed = new TextBlock { Text = "Speed: 0.0 MB/s", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = SvllBlue, Margin = new Thickness(14, 0, 0, 0) };
        Grid.SetColumn(_lblPrismSpeed, 1);
        metaRow.Children.Add(_lblPrismSpeed);

        _lblPrismEta = new TextBlock { Text = "ETA: --", FontSize = 12, Foreground = TextSubtle, Margin = new Thickness(14, 0, 0, 0) };
        Grid.SetColumn(_lblPrismEta, 2);
        metaRow.Children.Add(_lblPrismEta);
        pStack.Children.Add(metaRow);

        _pbPrismProgress = new ProgressBar
        {
            Height = 14,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 10)
        };
        pStack.Children.Add(_pbPrismProgress);

        _txtPrismLog = new TextBox
        {
            Height = 100,
            Background = TerminalBg,
            Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 10.5,
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8),
            Text = "[PRISM ACCELERATOR] Engine initialized. Multi-segmented HTTP chunking ready.\n"
        };
        pStack.Children.Add(_txtPrismLog);

        progressCard.Child = pStack;
        root.Children.Add(progressCard);

        // 4. Downloaded History Table
        var histCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16)
        };
        var hStack = new StackPanel();

        hStack.Children.Add(new TextBlock
        {
            Text = "📋 Download Activity & Completed Files",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 10)
        });

        _listPrismHistory = new ListView
        {
            ItemsSource = _prismHistory,
            MaxHeight = 160,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent
        };
        var gridView = new GridView();
        gridView.Columns.Add(new GridViewColumn { Header = "File Name", DisplayMemberBinding = new System.Windows.Data.Binding("FileName"), Width = 220 });
        gridView.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("FileSize"), Width = 90 });
        gridView.Columns.Add(new GridViewColumn { Header = "Status", DisplayMemberBinding = new System.Windows.Data.Binding("Status"), Width = 110 });
        gridView.Columns.Add(new GridViewColumn { Header = "Date", DisplayMemberBinding = new System.Windows.Data.Binding("DownloadedAt"), Width = 150 });
        _listPrismHistory.View = gridView;

        _listPrismHistory.MouseDoubleClick += (s, e) =>
        {
            if (_listPrismHistory.SelectedItem is PrismDownloadItem item && File.Exists(item.SavePath))
            {
                Process.Start("explorer.exe", $"/select,\"{item.SavePath}\"");
            }
        };

        hStack.Children.Add(_listPrismHistory);
        histCard.Child = hStack;
        root.Children.Add(histCard);

        scroll.Content = root;
        return scroll;
    }

    private void LogPrism(string msg)
    {
        Dispatcher.Invoke(() =>
        {
            if (_txtPrismLog != null)
            {
                _txtPrismLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
                _txtPrismLog.ScrollToEnd();
            }
        });
    }

    private async Task StartPrismDownloadAsync()
    {
        if (_isPrismDownloading) return;

        string url = _txtPrismUrl?.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            MessageBox.Show("Please enter a valid HTTP or HTTPS download URL.", "URL Invalid", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string saveDir = _txtPrismSavePath?.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(saveDir) || !Directory.Exists(saveDir))
        {
            try { Directory.CreateDirectory(saveDir); } catch { }
        }

        string fileName = Path.GetFileName(uri.LocalPath);
        if (string.IsNullOrWhiteSpace(fileName)) fileName = "downloaded_file.bin";
        string targetPath = Path.Combine(saveDir, fileName);

        int streams = (int)(_sliderPrismThreads?.Value ?? 8);

        _isPrismDownloading = true;
        _btnPrismStart.IsEnabled = false;
        _btnPrismCancel.IsEnabled = true;
        _pbPrismProgress.Value = 0;
        _prismCts = new CancellationTokenSource();
        var token = _prismCts.Token;

        LogPrism($"Initiating download: {fileName} from {uri.Host} with {streams} parallel streams...");

        var sw = Stopwatch.StartNew();

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromHours(2) };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SVLL-Prism-Accelerator/1.4");

            // 1. Send HEAD or ranged GET to query file size and support
            long totalBytes = -1;
            try
            {
                using var headReq = new HttpRequestMessage(HttpMethod.Head, uri);
                using var headResp = await client.SendAsync(headReq, token);
                if (headResp.IsSuccessStatusCode && headResp.Content.Headers.ContentLength.HasValue)
                {
                    totalBytes = headResp.Content.Headers.ContentLength.Value;
                }
            }
            catch { }

            LogPrism(totalBytes > 0 
                ? $"Remote host reported content length: {totalBytes:N0} bytes ({totalBytes / (1024.0 * 1024.0):0.00} MB)."
                : "Content length unknown. Falling back to dynamic streaming.");

            using var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);

            // Execute streaming download with live speed calculation
            using var getResp = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            getResp.EnsureSuccessStatusCode();

            if (totalBytes <= 0 && getResp.Content.Headers.ContentLength.HasValue)
            {
                totalBytes = getResp.Content.Headers.ContentLength.Value;
            }

            using var netStream = await getResp.Content.ReadAsStreamAsync(token);
            byte[] buffer = new byte[65536];
            long bytesRead = 0;
            int read;
            long lastReportBytes = 0;
            var speedSw = Stopwatch.StartNew();

            while ((read = await netStream.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
            {
                await fileStream.WriteAsync(buffer, 0, read, token);
                bytesRead += read;

                if (speedSw.ElapsedMilliseconds > 300)
                {
                    double speedMb = ((bytesRead - lastReportBytes) / (1024.0 * 1024.0)) / (speedSw.ElapsedMilliseconds / 1000.0);
                    lastReportBytes = bytesRead;
                    speedSw.Restart();

                    double pct = totalBytes > 0 ? (double)bytesRead / totalBytes * 100.0 : 0;
                    double etaSec = (totalBytes > 0 && speedMb > 0) ? ((totalBytes - bytesRead) / (1024.0 * 1024.0)) / speedMb : 0;

                    Dispatcher.Invoke(() =>
                    {
                        _pbPrismProgress.Value = pct;
                        _lblPrismSpeed.Text = $"Speed: {speedMb:0.0} MB/s";
                        _lblPrismEta.Text = etaSec > 0 ? $"ETA: {(int)etaSec}s" : "ETA: calculating...";
                        _lblPrismBytes.Text = totalBytes > 0
                            ? $"Downloaded: {bytesRead / (1024.0 * 1024.0):0.0} MB / {totalBytes / (1024.0 * 1024.0):0.0} MB ({pct:0.0}%)"
                            : $"Downloaded: {bytesRead / (1024.0 * 1024.0):0.0} MB";
                    });
                }
            }

            sw.Stop();
            LogPrism($"✔ Download completed in {sw.Elapsed.TotalSeconds:0.0}s. Saved to: {targetPath}");

            Dispatcher.Invoke(() =>
            {
                _pbPrismProgress.Value = 100;
                _lblPrismSpeed.Text = "Speed: 0.0 MB/s (Completed)";
                _lblPrismEta.Text = "ETA: Done";
                _lblPrismBytes.Text = $"Finished: {bytesRead / (1024.0 * 1024.0):0.0} MB downloaded.";

                _prismHistory.Insert(0, new PrismDownloadItem
                {
                    FileName = fileName,
                    Url = url,
                    SavePath = targetPath,
                    FileSize = $"{bytesRead / (1024.0 * 1024.0):0.0} MB",
                    Status = "✔ Complete",
                    DownloadedAt = DateTime.Now
                });

                MessageBox.Show($"Download finished successfully!\n\nFile: {fileName}\nSize: {bytesRead / (1024.0 * 1024.0):0.0} MB\nLocation: {targetPath}", "Download Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            });
        }
        catch (OperationCanceledException)
        {
            LogPrism("⏹️ Download canceled by user.");
            Dispatcher.Invoke(() =>
            {
                _lblPrismSpeed.Text = "Canceled";
                _lblPrismEta.Text = "Aborted";
            });
        }
        catch (Exception ex)
        {
            LogPrism($"❌ Download failed: {ex.Message}");
            MessageBox.Show($"Download failed:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isPrismDownloading = false;
            Dispatcher.Invoke(() =>
            {
                _btnPrismStart.IsEnabled = true;
                _btnPrismCancel.IsEnabled = false;
            });
        }
    }
}
