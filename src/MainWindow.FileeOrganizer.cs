// =============================================================================
// SVLL IT Workstation v1.4 — Hub 9: Filee Deep Search & Disk Organizer
// Integrated with open-source Filee (KnifeLemon/Filee).
// High-speed filesystem indexer, duplicate hash detector, large file hunter,
// and automated extension-based directory organizer.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    public class FileeItem
    {
        public string FileName { get; set; } = "";
        public string FullPath { get; set; } = "";
        public string SizeDisplay { get; set; } = "";
        public long SizeBytes { get; set; }
        public string Category { get; set; } = "";
        public string Hash { get; set; } = "";
        public DateTime Modified { get; set; }
    }

    private TextBox _txtFileeTargetDir = null!;
    private ProgressBar _pbFileeProgress = null!;
    private TextBlock _lblFileeStatus = null!;
    private TextBox _txtFileeLog = null!;
    private ListView _listFileeResults = null!;
    private readonly ObservableCollection<FileeItem> _fileeResults = new();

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

    public UIElement BuildFileeOrganizerView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualFileeOrganizerContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Filee Deep Search & Organizer", ShowContent));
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
                rootGrid.Children.Add(BuildAdminLockScreen("Filee Deep Search & Organizer", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualFileeOrganizerContent()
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
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Child = new TextBlock { Text = "ADMIN COMMAND CENTER • HUB 9", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)) }
        });

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(238, 242, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(199, 210, 254)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "🔍 FILEE DEEP ORGANIZER", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(67, 56, 202)) }
        });
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "FILEE DEEP SEARCH & DISK ORGANIZER",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        titleStack.Children.Add(new TextBlock
        {
            Text = "High-speed filesystem indexer, duplicate hash detector, large file hunter, and automated extension-based directory organizer.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        });
        Grid.SetColumn(titleStack, 0);
        bGrid.Children.Add(titleStack);

        // Header Actions
        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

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
            string p = GetFileeRepoDir();
            if (!Directory.Exists(p)) Directory.CreateDirectory(p);
            Process.Start("explorer.exe", p);
        };
        topActions.Children.Add(btnOpenFolder);

        var btnLaunchApp = new Button
        {
            Content = "🚀 Launch Filee",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchApp.Click += (s, e) => LaunchFileeApp();
        topActions.Children.Add(btnLaunchApp);

        Grid.SetColumn(topActions, 1);
        bGrid.Children.Add(topActions);
        topBanner.Child = bGrid;
        root.Children.Add(topBanner);

        // 2. Target Directory & Actions Card
        var ctrlCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var cStack = new StackPanel();

        cStack.Children.Add(new TextBlock { Text = "TARGET DIRECTORY TO SCAN OR ORGANIZE:", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        var dirRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        string defaultTarget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        _txtFileeTargetDir = new TextBox
        {
            Height = 32,
            Padding = new Thickness(8, 4, 8, 4),
            FontSize = 12,
            BorderBrush = BorderMuted,
            Text = defaultTarget
        };
        Grid.SetColumn(_txtFileeTargetDir, 0);
        dirRow.Children.Add(_txtFileeTargetDir);

        var btnBrowse = new Button
        {
            Content = "Browse Folder...",
            Height = 32,
            FontSize = 11,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(6, 0, 0, 0)
        };
        btnBrowse.Click += (s, e) =>
        {
            var fbd = new OpenFolderDialog { Title = "Select Directory to Inspect or Organize" };
            if (fbd.ShowDialog() == true)
            {
                _txtFileeTargetDir.Text = fbd.FolderName;
            }
        };
        Grid.SetColumn(btnBrowse, 1);
        dirRow.Children.Add(btnBrowse);
        cStack.Children.Add(dirRow);

        // Action Buttons Row
        var actRow = new StackPanel { Orientation = Orientation.Horizontal };

        var btnFindDupes = new Button
        {
            Content = "🔍 Find Duplicate Files",
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        btnFindDupes.Click += async (s, e) => await ScanDuplicateFilesAsync();
        actRow.Children.Add(btnFindDupes);

        var btnOrganize = new Button
        {
            Content = "📦 Auto-Organize by File Type",
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 8, 0)
        };
        btnOrganize.Click += async (s, e) => await OrganizeFilesByTypeAsync();
        actRow.Children.Add(btnOrganize);

        var btnLargeFiles = new Button
        {
            Content = "💾 Hunt Large Files (>100MB)",
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnLargeFiles.Click += async (s, e) => await ScanLargeFilesAsync();
        actRow.Children.Add(btnLargeFiles);

        cStack.Children.Add(actRow);
        ctrlCard.Child = cStack;
        root.Children.Add(ctrlCard);

        // 3. Results Table Card
        var resCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var rStack = new StackPanel();

        var statusRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _lblFileeStatus = new TextBlock
        {
            Text = "Ready to scan or organize.",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark
        };
        Grid.SetColumn(_lblFileeStatus, 0);
        statusRow.Children.Add(_lblFileeStatus);

        _pbFileeProgress = new ProgressBar
        {
            Height = 12,
            Width = 140,
            IsIndeterminate = false,
            Visibility = Visibility.Collapsed
        };
        Grid.SetColumn(_pbFileeProgress, 1);
        statusRow.Children.Add(_pbFileeProgress);
        rStack.Children.Add(statusRow);

        _listFileeResults = new ListView
        {
            ItemsSource = _fileeResults,
            MaxHeight = 220,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent
        };
        var gv = new GridView();
        gv.Columns.Add(new GridViewColumn { Header = "File Name", DisplayMemberBinding = new System.Windows.Data.Binding("FileName"), Width = 220 });
        gv.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("SizeDisplay"), Width = 90 });
        gv.Columns.Add(new GridViewColumn { Header = "Category / Note", DisplayMemberBinding = new System.Windows.Data.Binding("Category"), Width = 150 });
        gv.Columns.Add(new GridViewColumn { Header = "Full Path", DisplayMemberBinding = new System.Windows.Data.Binding("FullPath"), Width = 320 });
        _listFileeResults.View = gv;

        _listFileeResults.MouseDoubleClick += (s, e) =>
        {
            if (_listFileeResults.SelectedItem is FileeItem item && File.Exists(item.FullPath))
            {
                Process.Start("explorer.exe", $"/select,\"{item.FullPath}\"");
            }
        };

        rStack.Children.Add(_listFileeResults);
        resCard.Child = rStack;
        root.Children.Add(resCard);

        // 4. Activity Log Card
        var logCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16)
        };
        var lStack = new StackPanel();

        lStack.Children.Add(new TextBlock { Text = "Activity Log Console", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 6) });
        _txtFileeLog = new TextBox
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
            Text = "[FILEE ORGANIZER] Engine ready. Target directory configured.\n"
        };
        lStack.Children.Add(_txtFileeLog);
        logCard.Child = lStack;
        root.Children.Add(logCard);

        scroll.Content = root;
        return scroll;
    }

    private void LogFilee(string msg)
    {
        Dispatcher.Invoke(() =>
        {
            if (_txtFileeLog != null)
            {
                _txtFileeLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
                _txtFileeLog.ScrollToEnd();
            }
        });
    }

    private void LaunchFileeApp()
    {
        try
        {
            string repoDir = GetFileeRepoDir();
            // Look for compiled Filee executable
            string[] candidates = new[]
            {
                Path.Combine(repoDir, "src", "Filee.App", "bin", "Release", "net9.0-windows", "Filee.App.exe"),
                Path.Combine(repoDir, "src", "Filee.App", "bin", "Debug", "net9.0-windows", "Filee.App.exe"),
                Path.Combine(repoDir, "Filee.exe"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Filee", "Filee.exe")
            };

            foreach (var c in candidates)
            {
                if (File.Exists(c))
                {
                    Process.Start(c);
                    LogFilee($"Launched Filee: {c}");
                    return;
                }
            }

            // Fallback: Open repo directory
            Process.Start("explorer.exe", repoDir);
            LogFilee($"Opened Filee repository directory: {repoDir}");
        }
        catch (Exception ex)
        {
            LogFilee($"Error launching Filee: {ex.Message}");
        }
    }

    private async Task ScanDuplicateFilesAsync()
    {
        string dir = _txtFileeTargetDir?.Text?.Trim() ?? "";
        if (!Directory.Exists(dir))
        {
            MessageBox.Show("Please select an existing folder to scan.", "Directory Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _fileeResults.Clear();
        _pbFileeProgress.Visibility = Visibility.Visible;
        _pbFileeProgress.IsIndeterminate = true;
        _lblFileeStatus.Text = "Scanning directory for files...";
        LogFilee($"Starting duplicate scan in: {dir}...");

        await Task.Run(() =>
        {
            try
            {
                var files = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                                     .Select(f => new FileInfo(f))
                                     .Where(fi => fi.Length > 0)
                                     .ToList();

                LogFilee($"Indexed {files.Count:N0} files. Grouping by exact byte length...");

                // Group by size first
                var sizeGroups = files.GroupBy(f => f.Length)
                                      .Where(g => g.Count() > 1)
                                      .ToList();

                int dupeCount = 0;
                long wastedBytes = 0;

                using var md5 = MD5.Create();

                foreach (var group in sizeGroups)
                {
                    // Compute hash for files sharing same size
                    var hashGroups = group.GroupBy(fi =>
                    {
                        try
                        {
                            using var s = File.OpenRead(fi.FullName);
                            byte[] h = md5.ComputeHash(s);
                            return BitConverter.ToString(h).Replace("-", "");
                        }
                        catch { return ""; }
                    }).Where(hg => !string.IsNullOrEmpty(hg.Key) && hg.Count() > 1);

                    foreach (var hg in hashGroups)
                    {
                        bool isFirst = true;
                        foreach (var fi in hg)
                        {
                            if (!isFirst)
                            {
                                dupeCount++;
                                wastedBytes += fi.Length;
                            }

                            string note = isFirst ? "Original File" : "⚠️ DUPLICATE";
                            isFirst = false;

                            Dispatcher.Invoke(() =>
                            {
                                _fileeResults.Add(new FileeItem
                                {
                                    FileName = fi.Name,
                                    FullPath = fi.FullName,
                                    SizeBytes = fi.Length,
                                    SizeDisplay = fi.Length < 1024 * 1024 ? $"{fi.Length / 1024.0:0.0} KB" : $"{fi.Length / (1024.0 * 1024.0):0.0} MB",
                                    Category = note,
                                    Hash = hg.Key,
                                    Modified = fi.LastWriteTime
                                });
                            });
                        }
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    _lblFileeStatus.Text = $"✔ Found {dupeCount} duplicates. Space wasted: {wastedBytes / (1024.0 * 1024.0):0.0} MB.";
                    LogFilee($"Duplicate scan complete. {dupeCount} duplicate copies detected, consuming {wastedBytes / (1024.0 * 1024.0):0.0} MB.");
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => LogFilee($"Error scanning duplicates: {ex.Message}"));
            }
            finally
            {
                Dispatcher.Invoke(() =>
                {
                    _pbFileeProgress.Visibility = Visibility.Collapsed;
                    _pbFileeProgress.IsIndeterminate = false;
                });
            }
        });
    }

    private async Task OrganizeFilesByTypeAsync()
    {
        string dir = _txtFileeTargetDir?.Text?.Trim() ?? "";
        if (!Directory.Exists(dir))
        {
            MessageBox.Show("Please select an existing directory to organize.", "Directory Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Are you sure you want to organize all loose files in:\n{dir}\n\nFiles will be sorted into subfolders: Documents, Images, Videos, Archives, Installers.",
            "Confirm Auto-Organize",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        _pbFileeProgress.Visibility = Visibility.Visible;
        _pbFileeProgress.IsIndeterminate = true;
        _lblFileeStatus.Text = "Organizing files into category folders...";
        LogFilee($"Starting automated file organization in: {dir}...");

        await Task.Run(() =>
        {
            try
            {
                var looseFiles = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
                int moved = 0;

                var categories = new Dictionary<string, string[]>
                {
                    { "Documents", new[] { ".pdf", ".docx", ".doc", ".xlsx", ".xls", ".pptx", ".txt", ".csv", ".rtf" } },
                    { "Images", new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg", ".bmp", ".ico" } },
                    { "Videos", new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm" } },
                    { "Archives", new[] { ".zip", ".rar", ".7z", ".tar", ".gz" } },
                    { "Installers", new[] { ".exe", ".msi", ".iso" } }
                };

                foreach (var f in looseFiles)
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    string targetFolder = "";

                    foreach (var kvp in categories)
                    {
                        if (kvp.Value.Contains(ext))
                        {
                            targetFolder = kvp.Key;
                            break;
                        }
                    }

                    if (!string.IsNullOrEmpty(targetFolder))
                    {
                        string destDir = Path.Combine(dir, targetFolder);
                        if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);

                        string destFile = Path.Combine(destDir, Path.GetFileName(f));
                        if (!File.Exists(destFile))
                        {
                            File.Move(f, destFile);
                            moved++;
                            LogFilee($"[SORTED] {Path.GetFileName(f)} → {targetFolder}/");
                        }
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    _lblFileeStatus.Text = $"✔ Organized {moved} files into neat category subfolders.";
                    LogFilee($"Organization complete. {moved} files sorted.");
                    MessageBox.Show($"Successfully sorted {moved} files into neat category folders in:\n{dir}", "Organize Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => LogFilee($"Error organizing files: {ex.Message}"));
            }
            finally
            {
                Dispatcher.Invoke(() =>
                {
                    _pbFileeProgress.Visibility = Visibility.Collapsed;
                    _pbFileeProgress.IsIndeterminate = false;
                });
            }
        });
    }

    private async Task ScanLargeFilesAsync()
    {
        string dir = _txtFileeTargetDir?.Text?.Trim() ?? "";
        if (!Directory.Exists(dir))
        {
            MessageBox.Show("Please select an existing directory to scan.", "Directory Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _fileeResults.Clear();
        _pbFileeProgress.Visibility = Visibility.Visible;
        _pbFileeProgress.IsIndeterminate = true;
        _lblFileeStatus.Text = "Hunting large files (>100 MB)...";
        LogFilee($"Searching for large files (>100 MB) in: {dir}...");

        await Task.Run(() =>
        {
            try
            {
                var files = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                                     .Select(f => new FileInfo(f))
                                     .Where(fi => fi.Length > 100 * 1024 * 1024)
                                     .OrderByDescending(fi => fi.Length)
                                     .Take(50)
                                     .ToList();

                foreach (var fi in files)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _fileeResults.Add(new FileeItem
                        {
                            FileName = fi.Name,
                            FullPath = fi.FullName,
                            SizeBytes = fi.Length,
                            SizeDisplay = $"{fi.Length / (1024.0 * 1024.0):0.0} MB",
                            Category = "Large Storage Item",
                            Modified = fi.LastWriteTime
                        });
                    });
                }

                Dispatcher.Invoke(() =>
                {
                    _lblFileeStatus.Text = $"✔ Found {files.Count} files exceeding 100 MB.";
                    LogFilee($"Large file hunt complete. Found {files.Count} files.");
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => LogFilee($"Error scanning large files: {ex.Message}"));
            }
            finally
            {
                Dispatcher.Invoke(() =>
                {
                    _pbFileeProgress.Visibility = Visibility.Collapsed;
                    _pbFileeProgress.IsIndeterminate = false;
                });
            }
        });
    }
}
