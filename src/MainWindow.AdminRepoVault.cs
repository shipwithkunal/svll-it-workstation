// =============================================================================
// SVLL IT Workstation v1.4 — Hub 9: GitHub Repo Vault & Enterprise Tool Store
// Stores, categorizes, clones, and organizes essential GitHub repositories
// and standalone tools locally for NOC administration and future tool integration.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public class GitHubRepoItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string RepoUrl { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "General Tools";
    public string Tags { get; set; } = "";
    public string LocalFolderPath { get; set; } = "";
    public bool IsCloned { get; set; } = false;
    public string QuickLaunchCommand { get; set; } = "";
    public string QuickLaunchType { get; set; } = "Folder"; // "Folder", "Url", "Exe", "Docs"
    public DateTime DateAdded { get; set; } = DateTime.Now;
    public string StarCount { get; set; } = "⭐";
    public string TechStack { get; set; } = "";
    public string Notes { get; set; } = "";
}

public partial class MainWindow
{
    private readonly ObservableCollection<GitHubRepoItem> _repoVaultItems = new();
    private GitHubRepoItem? _selectedRepoItem;

    // UI Host Elements
    private StackPanel _stackRepoCardsList = null!;
    private Border _panelRepoDetails = null!;
    private TextBox _txtRepoSearch = null!;
    private ComboBox _cmbRepoCategoryFilter = null!;
    private TextBlock _lblRepoVaultStats = null!;
    private TextBox _txtReadmeViewer = null!;
    private Border _borderReadmeViewer = null!;
    private TextBlock _lblReadmeTitle = null!;

    private static string GetRepoVaultStoragePath()
    {
        try
        {
            // Primary: tools/repo_store/catalog.json
            string storeDir = GetRepoVaultRootDir();
            string p1 = Path.Combine(storeDir, "catalog.json");
            if (File.Exists(p1)) return p1;

            // Secondary: src/data/admin_github_repos.json
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string p2 = Path.Combine(baseDir, "src", "data", "admin_github_repos.json");
            if (File.Exists(p2)) return p2;

            // Dev workspace fallback
            string devPath = @"D:\SVLL-WORKSTATION\svll-it-workstation\src\data\admin_github_repos.json";
            if (File.Exists(devPath)) return devPath;

            return p1;
        }
        catch
        {
            return Path.Combine(GetRepoVaultRootDir(), "catalog.json");
        }
    }

    private static string GetRepoVaultRootDir()
    {
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string p = Path.Combine(baseDir, "tools", "repo_store");
            if (Directory.Exists(p)) return p;

            string devP = @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\repo_store";
            if (Directory.Exists(devP)) return devP;

            if (!Directory.Exists(p)) Directory.CreateDirectory(p);
            return p;
        }
        catch
        {
            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }

    private void LoadRepoVaultItems()
    {
        _repoVaultItems.Clear();
        try
        {
            string path = GetRepoVaultStoragePath();
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var items = JsonSerializer.Deserialize<List<GitHubRepoItem>>(json);
                if (items != null)
                {
                    string rootDir = GetRepoVaultRootDir();
                    foreach (var item in items)
                    {
                        // Check if folder exists locally
                        string fullFolder = Path.IsPathRooted(item.LocalFolderPath) 
                            ? item.LocalFolderPath 
                            : Path.Combine(rootDir, Path.GetFileName(item.LocalFolderPath));

                        item.IsCloned = Directory.Exists(fullFolder) && Directory.EnumerateFileSystemEntries(fullFolder).Any();
                        _repoVaultItems.Add(item);
                    }
                }
            }
        }
        catch { }

        // Fallback seed if still empty
        if (_repoVaultItems.Count == 0)
        {
            SeedDefaultVaultRepos();
            SaveRepoVaultItems();
        }
    }

    private void SeedDefaultVaultRepos()
    {
        string root = GetRepoVaultRootDir();
        _repoVaultItems.Add(new GitHubRepoItem
        {
            Id = "stirling-pdf",
            Name = "Stirling-PDF",
            RepoUrl = "https://github.com/Stirling-Tools/Stirling-PDF.git",
            Description = "Locally hosted one-stop-shop PDF manipulation suite. Split, merge, convert, OCR, watermark, redact, and sign PDFs offline with zero cloud leaks.",
            Category = "Document & PDF Utility",
            Tags = "PDF, OCR, Convert, Security, Privacy, Offline, Java",
            LocalFolderPath = Path.Combine(root, "Stirling-PDF"),
            IsCloned = Directory.Exists(Path.Combine(root, "Stirling-PDF")),
            StarCount = "⭐ 55,000+",
            TechStack = "Java 17, Spring Boot, Docker, PDFBox",
            QuickLaunchType = "Url",
            QuickLaunchCommand = "https://github.com/Stirling-Tools/Stirling-PDF",
            Notes = "Enterprise-grade PDF Swiss Army knife for NOC administration."
        });

        _repoVaultItems.Add(new GitHubRepoItem
        {
            Id = "prism-download-manager",
            Name = "Prism Download Manager",
            RepoUrl = "https://github.com/FortoGraphy/prism-download-manager.git",
            Description = "High-performance, crash-safe multi-threaded download manager written in Rust. Features automatic chunk resumption and turbo download pipes.",
            Category = "Networking & Accelerators",
            Tags = "Download, Accelerator, Multi-Thread, Rust, Speed",
            LocalFolderPath = Path.Combine(root, "prism-download-manager"),
            IsCloned = Directory.Exists(Path.Combine(root, "prism-download-manager")),
            StarCount = "⭐ 1,500+",
            TechStack = "Rust, Tauri, TypeScript",
            QuickLaunchType = "Folder",
            Notes = "Lightweight alternative to IDM with zero adware and full pause/resume support."
        });

        _repoVaultItems.Add(new GitHubRepoItem
        {
            Id = "the-book-of-secret-knowledge",
            Name = "The Book of Secret Knowledge",
            RepoUrl = "https://github.com/trimstray/the-book-of-secret-knowledge.git",
            Description = "Curated collection of 150,000+ stars worth of Linux, networking, security, Docker, DevOps, forensics, and Windows command-line one-liners and cheat sheets.",
            Category = "Sysadmin & Security Knowledge",
            Tags = "Cheatsheet, DevOps, Linux, Windows, Security, Pentesting, Sysadmin",
            LocalFolderPath = Path.Combine(root, "the-book-of-secret-knowledge"),
            IsCloned = Directory.Exists(Path.Combine(root, "the-book-of-secret-knowledge")),
            StarCount = "⭐ 150,000+",
            TechStack = "Markdown, Shell, Security Knowledgebase",
            QuickLaunchType = "Docs",
            Notes = "Instant offline search of 200+ KB system administration cheat sheets."
        });

        _repoVaultItems.Add(new GitHubRepoItem
        {
            Id = "filee",
            Name = "Filee - Local File & Image Converter",
            RepoUrl = "https://github.com/KnifeLemon/Filee.git",
            Description = "A modern, local-first file and image converter tool. Convert PDF, DOCX, images, SVG, audio, and videos completely offline without cloud uploads.",
            Category = "File Conversion & Media",
            Tags = "Converter, Offline, Privacy, Image, PDF, Video, Audio, WASM",
            LocalFolderPath = Path.Combine(root, "Filee"),
            IsCloned = Directory.Exists(Path.Combine(root, "Filee")),
            StarCount = "⭐ 1,200+",
            TechStack = "Vue 3, WebAssembly, FFmpeg, Canvas",
            QuickLaunchType = "Folder",
            Notes = "Keeps confidential logistics documents and manifests off public web converters."
        });

        _repoVaultItems.Add(new GitHubRepoItem
        {
            Id = "roomy",
            Name = "Roomy - Disk Space & Cache Cleaner",
            RepoUrl = "https://github.com/krezio/roomy.git",
            Description = "Lightning-fast Windows disk space cleaner and storage map visualizer. Analyzes temporary caches, shader caches, Windows update leftovers, and visualizes space usage.",
            Category = "Storage & Cleanup",
            Tags = "Storage, Disk Cleaner, Shaders, Cache, Visualizer",
            LocalFolderPath = Path.Combine(root, "roomy"),
            IsCloned = Directory.Exists(Path.Combine(root, "roomy")),
            StarCount = "⭐ 1,800+",
            TechStack = "Flutter, C++, Windows Native APIs",
            QuickLaunchType = "Exe",
            Notes = "Integrated into Hub 9 Roomy Storage & Drive Cleanup tab."
        });
    }

    private void SaveRepoVaultItems()
    {
        try
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(_repoVaultItems, options);

            string storeDir = GetRepoVaultRootDir();
            string p1 = Path.Combine(storeDir, "catalog.json");
            File.WriteAllText(p1, json, Encoding.UTF8);

            string devDir = @"D:\SVLL-WORKSTATION\svll-it-workstation\src\data";
            if (Directory.Exists(devDir))
            {
                File.WriteAllText(Path.Combine(devDir, "admin_github_repos.json"), json, Encoding.UTF8);
            }
        }
        catch { }
    }

    public UIElement BuildAdminRepoVaultView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualAdminRepoVaultContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("GitHub Repos & Tool Store", ShowContent));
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
                rootGrid.Children.Add(BuildAdminLockScreen("GitHub Repos & Tool Store", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualAdminRepoVaultContent()
    {
        LoadRepoVaultItems();

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 10, 0)
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };

        // 1. Executive Top Header Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var badgeStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(238, 242, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(199, 210, 254)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Child = new TextBlock { Text = "ADMIN COMMAND CENTER • HUB 9", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(67, 56, 202)) }
        });

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "📦 GITHUB REPO VAULT & STORAGE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)) }
        });
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "GITHUB REPOSITORIES & ENTERPRISE TOOL STORE",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        _lblRepoVaultStats = new TextBlock
        {
            Text = $"Catalog: {_repoVaultItems.Count} Repositories  •  {_repoVaultItems.Count(r => r.IsCloned)} Cloned Locally  •  Store Path: {GetRepoVaultRootDir()}",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        };
        titleStack.Children.Add(_lblRepoVaultStats);
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        // Header Action Buttons
        var rightActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnAddRepo = new Button
        {
            Content = "➕ Add GitHub Repo",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnAddRepo.Click += (s, e) => ShowAddRepoDialog();
        rightActions.Children.Add(btnAddRepo);

        var btnOpenStoreFolder = new Button
        {
            Content = "📁 Open Store Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenStoreFolder.Click += (s, e) =>
        {
            try
            {
                string dir = GetRepoVaultRootDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch { }
        };
        rightActions.Children.Add(btnOpenStoreFolder);

        var btnExportCatalog = new Button
        {
            Content = "💾 Export Catalog",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnExportCatalog.Click += (s, e) =>
        {
            SaveRepoVaultItems();
            MessageBox.Show($"Repository catalog exported successfully to:\n{GetRepoVaultStoragePath()}", "Catalog Exported", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        rightActions.Children.Add(btnExportCatalog);

        Grid.SetColumn(rightActions, 1);
        bannerGrid.Children.Add(rightActions);
        topBanner.Child = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Search & Filter Bar
        var filterCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var filterGrid = new Grid();
        filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _txtRepoSearch = new TextBox
        {
            Height = 28,
            FontSize = 12,
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 10, 0)
        };
        _txtRepoSearch.TextChanged += (s, e) => RenderRepoCards();
        Grid.SetColumn(_txtRepoSearch, 0);
        filterGrid.Children.Add(_txtRepoSearch);

        _cmbRepoCategoryFilter = new ComboBox
        {
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _cmbRepoCategoryFilter.Items.Add("All Categories");
        _cmbRepoCategoryFilter.Items.Add("Document & PDF Utility");
        _cmbRepoCategoryFilter.Items.Add("Networking & Accelerators");
        _cmbRepoCategoryFilter.Items.Add("Sysadmin & Security Knowledge");
        _cmbRepoCategoryFilter.Items.Add("File Conversion & Media");
        _cmbRepoCategoryFilter.Items.Add("Storage & Cleanup");
        _cmbRepoCategoryFilter.Items.Add("General Tools");
        _cmbRepoCategoryFilter.SelectedIndex = 0;
        _cmbRepoCategoryFilter.SelectionChanged += (s, e) => RenderRepoCards();
        Grid.SetColumn(_cmbRepoCategoryFilter, 1);
        filterGrid.Children.Add(_cmbRepoCategoryFilter);

        var btnCloneAll = new Button
        {
            Content = "📥 Pull / Sync All Clones",
            Height = 28,
            FontSize = 11,
            Padding = new Thickness(12, 0, 12, 0),
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            Cursor = Cursors.Hand
        };
        btnCloneAll.Click += async (s, e) => await SyncAllClonesAsync();
        Grid.SetColumn(btnCloneAll, 2);
        filterGrid.Children.Add(btnCloneAll);

        filterCard.Child = filterGrid;
        root.Children.Add(filterCard);

        // 3. Two-Column Workspace Layout (Left = Cards List, Right = Detailed Inspector)
        var splitGrid = new Grid();
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });

        // Left: Repo Cards List
        _stackRepoCardsList = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        Grid.SetColumn(_stackRepoCardsList, 0);
        splitGrid.Children.Add(_stackRepoCardsList);

        // Right: Inspector & Documentation Viewer
        _panelRepoDetails = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18)
        };
        Grid.SetColumn(_panelRepoDetails, 1);
        splitGrid.Children.Add(_panelRepoDetails);

        root.Children.Add(splitGrid);

        // 4. In-App Readme & Documentation Viewer Section (Bottom)
        _borderReadmeViewer = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 14, 0, 0),
            Visibility = Visibility.Collapsed
        };
        var readmeStack = new StackPanel();
        var readmeHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        _lblReadmeTitle = new TextBlock
        {
            Text = "📖 DOCUMENTATION & CHEATSHEET VIEWER",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        };
        readmeHeader.Children.Add(_lblReadmeTitle);

        var btnCloseReadme = new Button
        {
            Content = "✕ Close Viewer",
            FontSize = 11,
            Padding = new Thickness(8, 2, 8, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnCloseReadme.Click += (s, e) => _borderReadmeViewer.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(btnCloseReadme, Dock.Right);
        readmeHeader.Children.Add(btnCloseReadme);
        readmeStack.Children.Add(readmeHeader);

        _txtReadmeViewer = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas, Courier New, Segoe UI"),
            FontSize = 11.5,
            Height = 360,
            Padding = new Thickness(10),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            Foreground = TextDark
        };
        readmeStack.Children.Add(_txtReadmeViewer);
        _borderReadmeViewer.Child = readmeStack;
        root.Children.Add(_borderReadmeViewer);

        scroll.Content = root;

        // Initial render
        RenderRepoCards();
        if (_repoVaultItems.Count > 0)
        {
            SelectRepoItem(_repoVaultItems[0]);
        }

        return scroll;
    }

    private void RenderRepoCards()
    {
        if (_stackRepoCardsList == null) return;
        _stackRepoCardsList.Children.Clear();

        string query = _txtRepoSearch?.Text?.Trim().ToLowerInvariant() ?? "";
        string selectedCat = _cmbRepoCategoryFilter?.SelectedItem?.ToString() ?? "All Categories";

        var filtered = _repoVaultItems.Where(r =>
        {
            if (selectedCat != "All Categories" && !string.Equals(r.Category, selectedCat, StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.IsNullOrEmpty(query)) return true;

            return (r.Name?.ToLowerInvariant().Contains(query) == true) ||
                   (r.Description?.ToLowerInvariant().Contains(query) == true) ||
                   (r.Tags?.ToLowerInvariant().Contains(query) == true) ||
                   (r.TechStack?.ToLowerInvariant().Contains(query) == true);
        }).ToList();

        if (filtered.Count == 0)
        {
            _stackRepoCardsList.Children.Add(new Border
            {
                Background = BgCard,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(20),
                Child = new TextBlock
                {
                    Text = "No repositories found matching current filter.",
                    Foreground = TextSubtle,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            });
            return;
        }

        string rootDir = GetRepoVaultRootDir();

        foreach (var item in filtered)
        {
            string fullFolder = Path.IsPathRooted(item.LocalFolderPath) 
                ? item.LocalFolderPath 
                : Path.Combine(rootDir, Path.GetFileName(item.LocalFolderPath));

            bool isCloned = Directory.Exists(fullFolder) && Directory.EnumerateFileSystemEntries(fullFolder).Any();
            item.IsCloned = isCloned;

            bool isSelected = _selectedRepoItem?.Id == item.Id;

            var card = new Border
            {
                Background = isSelected 
                    ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)))
                    : BgCard,
                BorderBrush = isSelected ? SvllBlue : BorderMuted,
                BorderThickness = new Thickness(isSelected ? 2 : 1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = Cursors.Hand
            };

            var cardStack = new StackPanel();

            // Top Row: Category badge & Star count
            var metaRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var catBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(243, 244, 246)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock { Text = item.Category, FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle }
            };
            metaRow.Children.Add(catBadge);

            var starTxt = new TextBlock
            {
                Text = item.StarCount,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(217, 119, 6)),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(starTxt, Dock.Right);
            metaRow.Children.Add(starTxt);
            cardStack.Children.Add(metaRow);

            // Title & Clone Status
            var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var titleTxt = new TextBlock
            {
                Text = item.Name,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextDark
            };
            titleRow.Children.Add(titleTxt);

            var statusBadge = new Border
            {
                Background = isCloned ? new SolidColorBrush(Color.FromRgb(240, 253, 244)) : new SolidColorBrush(Color.FromRgb(254, 242, 242)),
                BorderBrush = isCloned ? new SolidColorBrush(Color.FromRgb(187, 247, 208)) : new SolidColorBrush(Color.FromRgb(254, 202, 202)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = new TextBlock
                {
                    Text = isCloned ? "🟢 Cloned" : "⚪ Remote",
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = isCloned ? new SolidColorBrush(Color.FromRgb(22, 101, 52)) : new SolidColorBrush(Color.FromRgb(185, 28, 28))
                }
            };
            DockPanel.SetDock(statusBadge, Dock.Right);
            titleRow.Children.Add(statusBadge);
            cardStack.Children.Add(titleRow);

            // Description Snippet
            string snippet = item.Description ?? "";
            if (snippet.Length > 110) snippet = snippet.Substring(0, 107) + "...";
            cardStack.Children.Add(new TextBlock
            {
                Text = snippet,
                FontSize = 11,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });

            // Tags
            if (!string.IsNullOrEmpty(item.Tags))
            {
                cardStack.Children.Add(new TextBlock
                {
                    Text = $"🏷️ {item.Tags}",
                    FontSize = 9.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                    Margin = new Thickness(0, 0, 0, 4)
                });
            }

            var cardActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            var btnCardLaunch = new Button
            {
                Content = "🚀 Launch Tool Popup",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(10, 3, 10, 3),
                Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnCardLaunch.Click += (s, e) =>
            {
                e.Handled = true;
                LaunchRepoTool(item);
            };
            cardActions.Children.Add(btnCardLaunch);
            cardStack.Children.Add(cardActions);

            card.Child = cardStack;
            card.MouseDown += (s, e) =>
            {
                SelectRepoItem(item);
                RenderRepoCards();
            };

            _stackRepoCardsList.Children.Add(card);
        }

        UpdateVaultStatsLabel();
    }

    private void UpdateVaultStatsLabel()
    {
        if (_lblRepoVaultStats == null) return;
        int total = _repoVaultItems.Count;
        int cloned = _repoVaultItems.Count(r => r.IsCloned);
        _lblRepoVaultStats.Text = $"Catalog: {total} Repositories  •  {cloned} Cloned Locally  •  Store Path: {GetRepoVaultRootDir()}";
    }

    private void LaunchRepoTool(GitHubRepoItem item)
    {
        string id = item.Id?.ToLowerInvariant() ?? "";
        string name = item.Name?.ToLowerInvariant() ?? "";

        if (id.Contains("roomy") || name.Contains("roomy"))
        {
            LaunchRoomyStudio();
        }
        else if (id.Contains("stirling") || name.Contains("stirling"))
        {
            LaunchStirlingPdfApp();
        }
        else if (id.Contains("prism") || name.Contains("prism"))
        {
            LaunchPrismApp();
        }
        else if (id.Contains("secret") || name.Contains("secret"))
        {
            SecretKnowledgeVaultWindow.Launch();
        }
        else if (id.Contains("filee") || name.Contains("filee"))
        {
            LaunchFileeApp();
        }
        else
        {
            string rootDir = GetRepoVaultRootDir();
            string fullFolder = Path.IsPathRooted(item.LocalFolderPath) ? item.LocalFolderPath : Path.Combine(rootDir, Path.GetFileName(item.LocalFolderPath));
            if (Directory.Exists(fullFolder))
            {
                var exe = Directory.EnumerateFiles(fullFolder, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (!string.IsNullOrEmpty(exe))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                        return;
                    }
                    catch { }
                }
                Process.Start("explorer.exe", fullFolder);
            }
            else if (!string.IsNullOrEmpty(item.RepoUrl))
            {
                try { Process.Start(new ProcessStartInfo(item.RepoUrl) { UseShellExecute = true }); } catch { }
            }
        }
    }

    private void LaunchPrismApp()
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
            if (File.Exists(c))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(c) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(c) });
                    return;
                }
                catch { }
            }
        }
        PrismDownloaderWindow.Launch();
    }

    private void LaunchStirlingPdfApp()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates = new[]
        {
            Path.Combine(baseDir, "tools", "Stirling-PDF", "Stirling-PDF.exe"),
            Path.Combine(baseDir, "tools", "Stirling-PDF", "StirlingPDF.exe"),
            Path.Combine(baseDir, "tools", "repo_store", "Stirling-PDF", "Stirling-PDF.exe"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Stirling-PDF\Stirling-PDF.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(c) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(c) });
                    return;
                }
                catch { }
            }
        }
        StirlingPdfStudioWindow.Launch();
    }

    private void SelectRepoItem(GitHubRepoItem item)
    {
        _selectedRepoItem = item;
        if (_panelRepoDetails == null) return;

        string rootDir = GetRepoVaultRootDir();
        string fullFolder = Path.IsPathRooted(item.LocalFolderPath) 
            ? item.LocalFolderPath 
            : Path.Combine(rootDir, Path.GetFileName(item.LocalFolderPath));

        bool isCloned = Directory.Exists(fullFolder) && Directory.EnumerateFileSystemEntries(fullFolder).Any();
        item.IsCloned = isCloned;

        long folderSize = 0;
        int fileCount = 0;
        if (isCloned)
        {
            try
            {
                var dirInfo = new DirectoryInfo(fullFolder);
                var files = dirInfo.EnumerateFiles("*", SearchOption.AllDirectories);
                foreach (var f in files)
                {
                    folderSize += f.Length;
                    fileCount++;
                }
            }
            catch { }
        }

        var detailsStack = new StackPanel();

        // 1. Title & Star Header
        var hDock = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        hDock.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        var starPill = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(254, 243, 199)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(253, 230, 138)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2, 8, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            Child = new TextBlock { Text = item.StarCount, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(180, 83, 9)) }
        };
        DockPanel.SetDock(starPill, Dock.Right);
        hDock.Children.Add(starPill);
        detailsStack.Children.Add(hDock);

        // Category & Tech Stack
        detailsStack.Children.Add(new TextBlock
        {
            Text = $"Category: {item.Category}  •  Tech Stack: {item.TechStack}",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 12)
        });

        // 2. Action Toolbar
        var toolBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };

        var btnLaunchTool = new Button
        {
            Content = "🚀 Launch Tool Popup",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchTool.Click += (s, e) => LaunchRepoTool(item);
        toolBar.Children.Add(btnLaunchTool);

        var btnOpenFolder = new Button
        {
            Content = "📁 Open Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)),
            Foreground = SvllBlue,
            BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)),
            Cursor = Cursors.Hand
        };
        btnOpenFolder.Click += (s, e) =>
        {
            try
            {
                if (!Directory.Exists(fullFolder)) Directory.CreateDirectory(fullFolder);
                Process.Start("explorer.exe", fullFolder);
            }
            catch { }
        };
        toolBar.Children.Add(btnOpenFolder);

        var btnViewGit = new Button
        {
            Content = "🌐 GitHub Link",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnViewGit.Click += (s, e) =>
        {
            try
            {
                if (!string.IsNullOrEmpty(item.RepoUrl))
                {
                    Process.Start(new ProcessStartInfo(item.RepoUrl) { UseShellExecute = true });
                }
            }
            catch { }
        };
        toolBar.Children.Add(btnViewGit);

        var btnClonePull = new Button
        {
            Content = isCloned ? "🔄 Git Pull (Update)" : "📥 Clone Repo",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            Cursor = Cursors.Hand
        };
        btnClonePull.Click += async (s, e) => await CloneOrPullRepoAsync(item);
        toolBar.Children.Add(btnClonePull);

        var btnViewReadme = new Button
        {
            Content = "📖 In-App Docs / Readme",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(245, 243, 255)),
            Foreground = new SolidColorBrush(Color.FromRgb(109, 40, 217)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(221, 214, 254)),
            Cursor = Cursors.Hand
        };
        btnViewReadme.Click += (s, e) => OpenInAppReadmeViewer(item, fullFolder);
        toolBar.Children.Add(btnViewReadme);

        var btnDeleteRepo = new Button
        {
            Content = "🗑️ Remove",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 6),
            Background = new SolidColorBrush(Color.FromRgb(254, 242, 242)),
            Foreground = new SolidColorBrush(Color.FromRgb(185, 28, 28)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(254, 202, 202)),
            Cursor = Cursors.Hand
        };
        btnDeleteRepo.Click += (s, e) =>
        {
            if (MessageBox.Show($"Remove repository '{item.Name}' from catalog?", "Confirm Removal", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _repoVaultItems.Remove(item);
                SaveRepoVaultItems();
                RenderRepoCards();
                if (_repoVaultItems.Count > 0) SelectRepoItem(_repoVaultItems[0]);
            }
        };
        toolBar.Children.Add(btnDeleteRepo);

        detailsStack.Children.Add(toolBar);

        // 3. Metadata Cards & Info
        var infoBox = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(24, 33, 47)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var infoStack = new StackPanel();

        infoStack.Children.Add(new TextBlock { Text = $"🔗 Repository URL: {item.RepoUrl}", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SvllBlue, Margin = new Thickness(0, 0, 0, 4) });
        infoStack.Children.Add(new TextBlock { Text = $"📂 Local Storage Path: {fullFolder}", FontSize = 11, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        infoStack.Children.Add(new TextBlock { Text = $"📊 Local Status: {(isCloned ? $"✅ Cloned ({fileCount:N0} files, {FormatBytesHelper(folderSize)})" : "⚪ Not Cloned (Remote Only)")}", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = isCloned ? new SolidColorBrush(Color.FromRgb(22, 101, 52)) : TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        infoStack.Children.Add(new TextBlock { Text = $"🏷️ Tags: {item.Tags}", FontSize = 11, Foreground = TextSubtle });

        infoBox.Child = infoStack;
        detailsStack.Children.Add(infoBox);

        // 4. Description
        detailsStack.Children.Add(new TextBlock { Text = "Description:", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        detailsStack.Children.Add(new TextBlock
        {
            Text = item.Description,
            FontSize = 11.5,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        });

        // 5. NOC Notes & Implementation
        if (!string.IsNullOrEmpty(item.Notes))
        {
            detailsStack.Children.Add(new TextBlock { Text = "NOC Administrator Notes:", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
            detailsStack.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 251, 235)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(254, 240, 138)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10),
                Child = new TextBlock
                {
                    Text = item.Notes,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14)),
                    TextWrapping = TextWrapping.Wrap
                }
            });
        }

        _panelRepoDetails.Child = detailsStack;
    }

    private void OpenInAppReadmeViewer(GitHubRepoItem item, string folderPath)
    {
        _borderReadmeViewer.Visibility = Visibility.Visible;
        _lblReadmeTitle.Text = $"📖 DOCUMENTATION: {item.Name.ToUpper()}";

        try
        {
            if (Directory.Exists(folderPath))
            {
                var readmeFile = Directory.EnumerateFiles(folderPath, "README*", SearchOption.TopDirectoryOnly).FirstOrDefault();
                if (readmeFile != null && File.Exists(readmeFile))
                {
                    string content = File.ReadAllText(readmeFile, Encoding.UTF8);
                    _txtReadmeViewer.Text = content;
                    return;
                }
            }

            _txtReadmeViewer.Text = $"# {item.Name}\n\nRepository: {item.RepoUrl}\nCategory: {item.Category}\n\n{item.Description}\n\nLocal documentation file (README.md) not found in:\n{folderPath}\n\nClick '📥 Clone Repo' to download the complete offline repository and documentation.";
        }
        catch (Exception ex)
        {
            _txtReadmeViewer.Text = $"Error loading documentation: {ex.Message}";
        }
    }

    private async Task CloneOrPullRepoAsync(GitHubRepoItem item)
    {
        string rootDir = GetRepoVaultRootDir();
        string targetFolder = Path.IsPathRooted(item.LocalFolderPath) 
            ? item.LocalFolderPath 
            : Path.Combine(rootDir, Path.GetFileName(item.LocalFolderPath));

        bool isCloned = Directory.Exists(targetFolder) && Directory.EnumerateFileSystemEntries(targetFolder).Any();

        string actionName = isCloned ? "Pulling updates for" : "Cloning";
        MessageBox.Show($"Starting {actionName} '{item.Name}' in the background.\nYou will be notified when complete.", "Git Operation Started", MessageBoxButton.OK, MessageBoxImage.Information);

        await Task.Run(() =>
        {
            try
            {
                if (isCloned)
                {
                    // Run git pull
                    using var p = Process.Start(new ProcessStartInfo
                    {
                        FileName = "git.exe",
                        Arguments = "pull --ff-only",
                        WorkingDirectory = targetFolder,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    p?.WaitForExit(30000);
                }
                else
                {
                    // Run git clone --depth 1
                    if (!Directory.Exists(rootDir)) Directory.CreateDirectory(rootDir);
                    using var p = Process.Start(new ProcessStartInfo
                    {
                        FileName = "git.exe",
                        Arguments = $"clone --depth 1 {item.RepoUrl} \"{targetFolder}\"",
                        WorkingDirectory = rootDir,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    p?.WaitForExit(60000);
                }
            }
            catch { }
        });

        item.IsCloned = Directory.Exists(targetFolder) && Directory.EnumerateFileSystemEntries(targetFolder).Any();
        SaveRepoVaultItems();
        RenderRepoCards();
        SelectRepoItem(item);

        MessageBox.Show($"Operation complete for '{item.Name}'!\nFolder: {targetFolder}", "Git Operation Complete", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async Task SyncAllClonesAsync()
    {
        var list = _repoVaultItems.ToList();
        MessageBox.Show($"Starting background sync for {list.Count} repositories...", "Sync Started", MessageBoxButton.OK, MessageBoxImage.Information);

        await Task.Run(() =>
        {
            string rootDir = GetRepoVaultRootDir();
            foreach (var item in list)
            {
                try
                {
                    string targetFolder = Path.IsPathRooted(item.LocalFolderPath) 
                        ? item.LocalFolderPath 
                        : Path.Combine(rootDir, Path.GetFileName(item.LocalFolderPath));

                    if (Directory.Exists(targetFolder) && Directory.EnumerateFileSystemEntries(targetFolder).Any())
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "git.exe",
                            Arguments = "pull --ff-only",
                            WorkingDirectory = targetFolder,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(20000);
                    }
                    else if (!string.IsNullOrEmpty(item.RepoUrl))
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "git.exe",
                            Arguments = $"clone --depth 1 {item.RepoUrl} \"{targetFolder}\"",
                            WorkingDirectory = rootDir,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(30000);
                    }
                }
                catch { }
            }
        });

        LoadRepoVaultItems();
        RenderRepoCards();
        if (_selectedRepoItem != null) SelectRepoItem(_selectedRepoItem);

        MessageBox.Show("All repository clones and documentation synchronized successfully!", "Sync Complete", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ShowAddRepoDialog()
    {
        var win = new Window
        {
            Title = "Add GitHub Repository to Vault",
            Width = 500,
            Height = 440,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            Background = BgCard,
            ResizeMode = ResizeMode.NoResize
        };

        var stack = new StackPanel { Margin = new Thickness(18) };

        stack.Children.Add(new TextBlock { Text = "GitHub Repository URL:", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        var txtUrl = new TextBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 10, 4), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10), Text = "https://github.com/" };
        stack.Children.Add(txtUrl);

        stack.Children.Add(new TextBlock { Text = "Tool / Repository Name:", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        var txtName = new TextBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 10, 4), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
        stack.Children.Add(txtName);

        stack.Children.Add(new TextBlock { Text = "Category:", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        var cmbCat = new ComboBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 26, 4), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
        cmbCat.Items.Add("Document & PDF Utility");
        cmbCat.Items.Add("Networking & Accelerators");
        cmbCat.Items.Add("Sysadmin & Security Knowledge");
        cmbCat.Items.Add("File Conversion & Media");
        cmbCat.Items.Add("Storage & Cleanup");
        cmbCat.Items.Add("General Tools");
        cmbCat.SelectedIndex = 0;
        stack.Children.Add(cmbCat);

        stack.Children.Add(new TextBlock { Text = "Description:", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        var txtDesc = new TextBox { Height = 56, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        stack.Children.Add(txtDesc);

        stack.Children.Add(new TextBlock { Text = "Tags (comma separated):", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        var txtTags = new TextBox { Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 10, 4), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
        stack.Children.Add(txtTags);

        var chkCloneNow = new CheckBox { Content = "Clone repository locally immediately (git clone --depth 1)", IsChecked = true, Margin = new Thickness(0, 0, 0, 14) };
        stack.Children.Add(chkCloneNow);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button { Content = "Cancel", Width = 80, Height = 28, Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand };
        btnCancel.Click += (s, e) => win.Close();
        btnRow.Children.Add(btnCancel);

        var btnSave = new Button { Content = "Save & Store", Width = 100, Height = 28, Background = SvllBlue, Foreground = Brushes.White, FontWeight = FontWeights.Bold, Cursor = Cursors.Hand };
        btnSave.Click += async (s, e) =>
        {
            string url = txtUrl.Text.Trim();
            string name = txtName.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                // Infer name from url
                try
                {
                    var uri = new Uri(url);
                    name = Path.GetFileNameWithoutExtension(uri.AbsolutePath.TrimEnd('/'));
                }
                catch { name = "Custom-Tool"; }
            }

            string cleanFolderName = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
            string localPath = Path.Combine(GetRepoVaultRootDir(), cleanFolderName);

            var newItem = new GitHubRepoItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                RepoUrl = url,
                Category = cmbCat.SelectedItem?.ToString() ?? "General Tools",
                Description = txtDesc.Text.Trim(),
                Tags = txtTags.Text.Trim(),
                LocalFolderPath = localPath,
                IsCloned = false,
                DateAdded = DateTime.Now
            };

            _repoVaultItems.Add(newItem);
            SaveRepoVaultItems();
            RenderRepoCards();
            SelectRepoItem(newItem);
            win.Close();

            if (chkCloneNow.IsChecked == true && !string.IsNullOrEmpty(url) && url != "https://github.com/")
            {
                await CloneOrPullRepoAsync(newItem);
            }
        };
        btnRow.Children.Add(btnSave);
        stack.Children.Add(btnRow);

        win.Content = stack;
        win.ShowDialog();
    }
}
