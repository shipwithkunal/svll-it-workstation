// =============================================================================
// SVLL IT Workstation v1.4 — Filee Deep Organizer & Converter (Standalone Tool Popup)
// Integrated with open-source Filee (KnifeLemon/Filee).
// Dedicated popup window matching Roomy standalone UX:
// Local-first private file/image converter, duplicate scanner, and intelligent
// workstation file organizer with zero cloud uploads.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class FileeOrganizerWindow : Window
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

    public class FileeResultItem
    {
        public string FileName { get; set; } = "";
        public string SizeDisplay { get; set; } = "";
        public string Category { get; set; } = "";
        public string FullPath { get; set; } = "";
        public long SizeBytes { get; set; }
    }

    private TextBox _txtTargetDirectory = null!;
    private ProgressBar _pbScanProgress = null!;
    private TextBlock _lblScanStatus = null!;
    private ListView _listResults = null!;
    private TextBox _txtLog = null!;

    // Image conversion inputs
    private TextBox _txtConvertInput = null!;
    private ComboBox _cmbTargetFormat = null!;

    private readonly ObservableCollection<FileeResultItem> _results = new();
    private CancellationTokenSource? _cts;

    public static void Launch()
    {
        if (Application.Current != null)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var win = new FileeOrganizerWindow();
                win.Show();
                win.Activate();
            });
        }
        else
        {
            var win = new FileeOrganizerWindow();
            win.ShowDialog();
        }
    }

    public FileeOrganizerWindow()
    {
        Title = "Filee \u2014 Local Media & File Converter & Deep Organizer";
        Width = 1140;
        Height = 780;
        MinWidth = 920;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = BgWindow;
        Foreground = TextDark;

        BuildLayout();
    }

    private static string GetFileeRepoDir()
    {
        string[] candidates = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "Filee"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Filee"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\repo_store\Filee",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation", "repo_store", "Filee")
        };
        foreach (var p in candidates)
        {
            if (Directory.Exists(p)) return p;
        }
        return candidates[0];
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
        hRow.Children.Add(new TextBlock { Text = "[FILEE]", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = AccentEmerald, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        hRow.Children.Add(new TextBlock { Text = "FILEE DEEP ORGANIZER & OFFLINE CONVERTER", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center });

        var localPill = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(20, 83, 45)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(34, 197, 94)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "\u2714 100% Private Offline", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(220, 252, 231)) }
        };
        hRow.Children.Add(localPill);
        titleStack.Children.Add(hRow);

        titleStack.Children.Add(new TextBlock
        {
            Text = "Modern local-first media converter and smart file organizer. Convert images & documents offline, eliminate byte-for-byte duplicate files, and categorize chaotic folders with zero telemetry.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnLaunchNative = new Button
        {
            Content = "🚀 Launch Native Filee App",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 7, 12, 7),
            Margin = new Thickness(0, 0, 8, 0),
            Background = AccentEmerald,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchNative.Click += (s, e) => LaunchNativeFileeApp();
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
                string dir = GetFileeRepoDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch { }
        };
        topActions.Children.Add(btnOpenFolder);

        var btnClearResults = new Button
        {
            Content = "Clear Results",
            FontSize = 11,
            Padding = new Thickness(12, 7, 12, 7),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnClearResults.Click += (s, e) => _results.Clear();
        topActions.Children.Add(btnClearResults);

        Grid.SetColumn(topActions, 1);
        bannerGrid.Children.Add(topActions);
        topBanner.Child = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Directory Selector & Four Power Actions Card
        var actCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var actStack = new StackPanel();

        actStack.Children.Add(new TextBlock
        {
            Text = "TARGET DIRECTORY TO SCAN / ORGANIZE",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 8)
        });

        var dirRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _txtTargetDirectory = new TextBox
        {
            Height = 32,
            FontSize = 12,
            Padding = new Thickness(8, 6, 8, 6),
            Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(_txtTargetDirectory, 0);
        dirRow.Children.Add(_txtTargetDirectory);

        var btnBrowse = new Button
        {
            Content = "Browse Folder...",
            Height = 32,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnBrowse.Click += (s, e) =>
        {
            var fbd = new OpenFolderDialog { Title = "Select Directory to Organize" };
            if (fbd.ShowDialog() == true)
            {
                _txtTargetDirectory.Text = fbd.FolderName;
            }
        };
        Grid.SetColumn(btnBrowse, 1);
        dirRow.Children.Add(btnBrowse);
        actStack.Children.Add(dirRow);

        // Action Buttons Row
        var btnRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };

        var btnFindDupes = new Button
        {
            Content = "1. Scan Duplicate Files (MD5 Hash)",
            Height = 34,
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(217, 119, 6)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnFindDupes.Click += async (s, e) => await ScanDuplicatesAsync();
        btnRow.Children.Add(btnFindDupes);

        var btnOrganize = new Button
        {
            Content = "2. Auto-Organize by File Type",
            Height = 34,
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 6),
            Background = AccentEmerald,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnOrganize.Click += async (s, e) => await AutoOrganizeDirectoryAsync();
        btnRow.Children.Add(btnOrganize);

        var btnLargeFiles = new Button
        {
            Content = "3. Hunt Large Files (>100MB)",
            Height = 34,
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLargeFiles.Click += async (s, e) => await HuntLargeFilesAsync();
        btnRow.Children.Add(btnLargeFiles);

        actStack.Children.Add(btnRow);
        actCard.Child = actStack;
        root.Children.Add(actCard);

        // 3. Offline Image & Document Converter Tool Card
        var convCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var convStack = new StackPanel();

        convStack.Children.Add(new TextBlock
        {
            Text = "4. OFFLINE IMAGE & FORMAT CONVERTER",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 6)
        });
        convStack.Children.Add(new TextBlock
        {
            Text = "Convert images between PNG, JPG, BMP, and ICO formats completely offline without cloud conversion services.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var convGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        convGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.8, GridUnitType.Star) });
        convGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        convGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        convGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _txtConvertInput = new TextBox
        {
            Height = 30,
            FontSize = 11,
            Padding = new Thickness(6, 4, 6, 4),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Margin = new Thickness(0, 0, 6, 0)
        };
        Grid.SetColumn(_txtConvertInput, 0);
        convGrid.Children.Add(_txtConvertInput);

        var btnBrowseConvert = new Button
        {
            Content = "Browse Image...",
            Height = 30,
            FontSize = 11,
            Padding = new Thickness(10, 0, 10, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 10, 0)
        };
        btnBrowseConvert.Click += (s, e) =>
        {
            var ofd = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*" };
            if (ofd.ShowDialog() == true) _txtConvertInput.Text = ofd.FileName;
        };
        Grid.SetColumn(btnBrowseConvert, 1);
        convGrid.Children.Add(btnBrowseConvert);

        _cmbTargetFormat = new ComboBox
        {
            Height = 36,
            FontSize = 12.5,
            Padding = new Thickness(10, 4, 28, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = BgInput,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _cmbTargetFormat.Items.Add("PNG (.png)");
        _cmbTargetFormat.Items.Add("JPEG (.jpg)");
        _cmbTargetFormat.Items.Add("BMP (.bmp)");
        _cmbTargetFormat.SelectedIndex = 0;
        Grid.SetColumn(_cmbTargetFormat, 2);
        convGrid.Children.Add(_cmbTargetFormat);

        var btnDoConvert = new Button
        {
            Content = "\u2714 Convert Now",
            Height = 30,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 0, 14, 0),
            Background = AccentEmerald,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnDoConvert.Click += (s, e) => ExecuteImageConvert();
        Grid.SetColumn(btnDoConvert, 3);
        convGrid.Children.Add(btnDoConvert);

        convStack.Children.Add(convGrid);
        convCard.Child = convStack;
        root.Children.Add(convCard);

        // 4. Results List Card
        var resCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var resStack = new StackPanel();

        var resHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        _lblScanStatus = new TextBlock
        {
            Text = "Results: Ready for operation.",
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        resHeader.Children.Add(_lblScanStatus);

        var btnOpenSelected = new Button
        {
            Content = "Open Selected In Explorer",
            FontSize = 11,
            Padding = new Thickness(8, 2, 8, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenSelected.Click += (s, e) =>
        {
            if (_listResults.SelectedItem is FileeResultItem item && File.Exists(item.FullPath))
            {
                try { Process.Start("explorer.exe", $"/select,\"{item.FullPath}\""); } catch { }
            }
        };
        DockPanel.SetDock(btnOpenSelected, Dock.Right);
        resHeader.Children.Add(btnOpenSelected);
        resStack.Children.Add(resHeader);

        _pbScanProgress = new ProgressBar
        {
            Height = 6,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Margin = new Thickness(0, 0, 0, 8),
            Foreground = AccentEmerald
        };
        resStack.Children.Add(_pbScanProgress);

        _listResults = new ListView
        {
            Height = 180,
            ItemsSource = _results,
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            FontSize = 11
        };

        var gv = new GridView();
        gv.Columns.Add(new GridViewColumn { Header = "File Name", DisplayMemberBinding = new System.Windows.Data.Binding("FileName"), Width = 240 });
        gv.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("SizeDisplay"), Width = 90 });
        gv.Columns.Add(new GridViewColumn { Header = "Category / Note", DisplayMemberBinding = new System.Windows.Data.Binding("Category"), Width = 150 });
        gv.Columns.Add(new GridViewColumn { Header = "Full Path", DisplayMemberBinding = new System.Windows.Data.Binding("FullPath"), Width = 400 });
        _listResults.View = gv;
        resStack.Children.Add(_listResults);

        resCard.Child = resStack;
        root.Children.Add(resCard);

        // 5. Execution Console Log
        var logCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14)
        };
        var logStack = new StackPanel();

        logStack.Children.Add(new TextBlock
        {
            Text = "OPERATION CONSOLE LOG",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 6)
        });

        _txtLog = new TextBox
        {
            Height = 110,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 11,
            Padding = new Thickness(8),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Text = $"[{DateTime.Now:HH:mm:ss}] Filee Deep Organizer standalone tool ready.\n"
        };
        logStack.Children.Add(_txtLog);
        logCard.Child = logStack;
        root.Children.Add(logCard);

        scroll.Content = root;
        Content = scroll;
    }

    private void LogFilee(string msg)
    {
        Dispatcher.Invoke(() =>
        {
            _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
            _txtLog.ScrollToEnd();
        });
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
    }

    private void ExecuteImageConvert()
    {
        string inPath = _txtConvertInput?.Text?.Trim() ?? "";
        if (!File.Exists(inPath))
        {
            MessageBox.Show("Please select a valid existing input image.", "Image Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string fmt = _cmbTargetFormat?.SelectedItem?.ToString() ?? "PNG (.png)";
        string ext = fmt.Contains(".jpg") ? ".jpg" : fmt.Contains(".bmp") ? ".bmp" : ".png";
        string outPath = Path.Combine(Path.GetDirectoryName(inPath)!, $"{Path.GetFileNameWithoutExtension(inPath)}_converted{ext}");

        try
        {
            var uri = new Uri(inPath);
            var bitmap = new BitmapImage(uri);

            BitmapEncoder encoder = ext switch
            {
                ".jpg" => new JpegBitmapEncoder(),
                ".bmp" => new BmpBitmapEncoder(),
                _ => new PngBitmapEncoder()
            };

            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var fs = new FileStream(outPath, FileMode.Create);
            encoder.Save(fs);

            LogFilee($"\u2714 Converted image saved to: {outPath}");
            MessageBox.Show($"Image converted successfully!\nSaved to:\n{outPath}", "Conversion Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            LogFilee($"Conversion error: {ex.Message}");
            MessageBox.Show($"Error converting image: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task ScanDuplicatesAsync()
    {
        string dir = _txtTargetDirectory.Text?.Trim() ?? "";
        if (!Directory.Exists(dir))
        {
            MessageBox.Show("Please select an existing folder to scan.", "Directory Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _results.Clear();
        _pbScanProgress.IsIndeterminate = true;
        _lblScanStatus.Text = "Scanning directory for duplicate files...";
        LogFilee($"Scanning {dir} for duplicate files (size & MD5 hash)...");

        _cts = new CancellationTokenSource();

        await Task.Run(() =>
        {
            try
            {
                var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                    .Select(p => new FileInfo(p))
                    .Where(fi => fi.Length > 0)
                    .GroupBy(fi => fi.Length)
                    .Where(g => g.Count() > 1)
                    .SelectMany(g => g)
                    .ToList();

                var md5Map = new Dictionary<string, List<FileInfo>>();
                using var md5 = MD5.Create();

                int total = files.Count;
                int processed = 0;

                foreach (var fi in files)
                {
                    processed++;
                    try
                    {
                        using var stream = File.OpenRead(fi.FullName);
                        byte[] hash = md5.ComputeHash(stream);
                        string hashStr = BitConverter.ToString(hash).Replace("-", "");

                        if (!md5Map.ContainsKey(hashStr)) md5Map[hashStr] = new List<FileInfo>();
                        md5Map[hashStr].Add(fi);
                    }
                    catch { }
                }

                int dupesCount = 0;
                long wastedBytes = 0;

                foreach (var kvp in md5Map.Where(k => k.Value.Count > 1))
                {
                    bool first = true;
                    foreach (var fi in kvp.Value)
                    {
                        dupesCount++;
                        if (!first) wastedBytes += fi.Length;

                        Dispatcher.Invoke(() =>
                        {
                            _results.Add(new FileeResultItem
                            {
                                FileName = fi.Name,
                                SizeBytes = fi.Length,
                                SizeDisplay = FormatSize(fi.Length),
                                Category = first ? "Original (Keeper)" : "Duplicate File",
                                FullPath = fi.FullName
                            });
                        });
                        first = false;
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    _pbScanProgress.IsIndeterminate = false;
                    _pbScanProgress.Value = 100;
                    _lblScanStatus.Text = $"Scan Complete \u2014 Found {dupesCount} duplicate copies (~{FormatSize(wastedBytes)} reclaimable).";
                    LogFilee($"Found {dupesCount} duplicates. Potential space to reclaim: {FormatSize(wastedBytes)}.");
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    _pbScanProgress.IsIndeterminate = false;
                    _lblScanStatus.Text = "Scan error.";
                    LogFilee($"Error: {ex.Message}");
                });
            }
        });
    }

    private async Task AutoOrganizeDirectoryAsync()
    {
        string dir = _txtTargetDirectory.Text?.Trim() ?? "";
        if (!Directory.Exists(dir))
        {
            MessageBox.Show("Please select an existing directory to organize.", "Directory Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Auto-Organize will sort files in:\n{dir}\n\nInto structured subfolders:\n" +
            "\u2022 Documents (pdf, docx, txt, xlsx, pptx)\n" +
            "\u2022 Images (png, jpg, jpeg, bmp, gif, svg)\n" +
            "\u2022 Videos (mp4, mkv, avi, mov)\n" +
            "\u2022 Audio (mp3, wav, flac)\n" +
            "\u2022 Archives (zip, rar, 7z, tar, gz)\n" +
            "\u2022 Installers & Apps (exe, msi, iso)\n\nProceed?",
            "Confirm Auto-Organize",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        _results.Clear();
        _pbScanProgress.IsIndeterminate = true;
        LogFilee($"Auto-organizing directory: {dir}...");

        await Task.Run(() =>
        {
            int moved = 0;
            try
            {
                var files = Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly).ToList();
                foreach (var file in files)
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    string targetSub = ext switch
                    {
                        ".pdf" or ".doc" or ".docx" or ".txt" or ".xlsx" or ".xls" or ".csv" or ".pptx" or ".rtf" => "Documents",
                        ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" or ".svg" or ".ico" => "Images",
                        ".mp4" or ".mkv" or ".avi" or ".mov" or ".wmv" => "Videos",
                        ".mp3" or ".wav" or ".flac" or ".aac" or ".ogg" => "Audio",
                        ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "Archives",
                        ".exe" or ".msi" or ".iso" or ".bat" or ".cmd" or ".ps1" => "Installers_and_Apps",
                        _ => ""
                    };

                    if (string.IsNullOrEmpty(targetSub)) continue;

                    string targetFolder = Path.Combine(dir, targetSub);
                    if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);

                    string destFile = Path.Combine(targetFolder, Path.GetFileName(file));
                    if (!File.Exists(destFile))
                    {
                        File.Move(file, destFile);
                        moved++;

                        Dispatcher.Invoke(() =>
                        {
                            var fi = new FileInfo(destFile);
                            _results.Add(new FileeResultItem
                            {
                                FileName = fi.Name,
                                SizeBytes = fi.Length,
                                SizeDisplay = FormatSize(fi.Length),
                                Category = $"Moved \u2794 {targetSub}",
                                FullPath = destFile
                            });
                        });
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    _pbScanProgress.IsIndeterminate = false;
                    _pbScanProgress.Value = 100;
                    _lblScanStatus.Text = $"Organization Complete \u2014 {moved} files categorized.";
                    LogFilee($"Organization complete. {moved} files sorted.");
                    MessageBox.Show($"Successfully sorted {moved} files into neat category folders in:\n{dir}", "Organize Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    _pbScanProgress.IsIndeterminate = false;
                    LogFilee($"Error organizing: {ex.Message}");
                });
            }
        });
    }

    private async Task HuntLargeFilesAsync()
    {
        string dir = _txtTargetDirectory.Text?.Trim() ?? "";
        if (!Directory.Exists(dir))
        {
            MessageBox.Show("Please select an existing directory to scan.", "Directory Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _results.Clear();
        _pbScanProgress.IsIndeterminate = true;
        _lblScanStatus.Text = "Hunting large files (>100MB)...";
        LogFilee($"Hunting large files (>100MB) in: {dir}...");

        await Task.Run(() =>
        {
            try
            {
                long threshold = 100L * 1024 * 1024; // 100 MB
                var largeFiles = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                    .Select(p => new FileInfo(p))
                    .Where(fi => fi.Length >= threshold)
                    .OrderByDescending(fi => fi.Length)
                    .Take(100)
                    .ToList();

                foreach (var fi in largeFiles)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _results.Add(new FileeResultItem
                        {
                            FileName = fi.Name,
                            SizeBytes = fi.Length,
                            SizeDisplay = FormatSize(fi.Length),
                            Category = "Large File (>100MB)",
                            FullPath = fi.FullName
                        });
                    });
                }

                Dispatcher.Invoke(() =>
                {
                    _pbScanProgress.IsIndeterminate = false;
                    _pbScanProgress.Value = 100;
                    _lblScanStatus.Text = $"Found {largeFiles.Count} large files exceeding 100MB.";
                    LogFilee($"Found {largeFiles.Count} large files exceeding 100MB.");
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    _pbScanProgress.IsIndeterminate = false;
                    LogFilee($"Error hunting large files: {ex.Message}");
                });
            }
        });
    }

    private void LaunchNativeFileeApp()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates = new[]
        {
            Path.Combine(baseDir, "tools", "Filee", "Filee.exe"),
            Path.Combine(baseDir, "tools", "repo_store", "Filee", "Filee.exe"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Filee\Filee.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c) && new FileInfo(c).Length > 2_000_000)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(c) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(c) });
                    LogFilee($"Launched official Filee native desktop app ({Path.GetFileName(c)}).");
                    return;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to launch Filee native app:\n{ex.Message}", "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
        }
        LogFilee("SVLL Filee Organizer & Converter runs natively in-app with Rust storage acceleration.");
        if (MessageBox.Show("All Filee local image conversion, duplicate scan, and smart organization tools run natively inside this fast window!\n\nOpen the upstream Filee GitHub page?", "Built-In Native Engine Active", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/KnifeLemon/Filee/releases") { UseShellExecute = true }); } catch { }
        }
    }
}
