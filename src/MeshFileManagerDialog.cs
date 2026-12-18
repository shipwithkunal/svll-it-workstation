// =============================================================================
// SVLL IT Workstation v1.2 — Inbuilt Remote File Manager Dialog
// Provides full remote filesystem traversal, download, upload, and folder management
// over AegisMesh TCP socket (Port 5055) without requiring SMB shares or blocked ports.
// =============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class RemoteFsItem
{
    public string Name { get; set; } = "";
    public string FullPath { get; set; } = "";
    public bool IsDirectory { get; set; }
    public long SizeBytes { get; set; }
    public string SizeDisplay => IsDirectory ? "--" : FormatFileSize(SizeBytes);
    public string TypeDisplay { get; set; } = "File";
    public string Modified { get; set; } = "";
    public string Icon => IsDirectory ? "📁" : GetFileIcon(Name);

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
    }

    private static string GetFileIcon(string name)
    {
        string ext = Path.GetExtension(name).ToLowerInvariant();
        return ext switch
        {
            ".exe" or ".msi" or ".bat" or ".cmd" or ".ps1" => "⚙️",
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "📦",
            ".txt" or ".log" or ".md" or ".ini" or ".json" or ".xml" => "📝",
            ".pdf" => "📕",
            ".doc" or ".docx" => "📘",
            ".xls" or ".xlsx" or ".csv" => "📊",
            ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" => "🖼️",
            ".mp4" or ".mkv" or ".avi" or ".mov" => "🎬",
            ".mp3" or ".wav" or ".flac" => "🎵",
            _ => "📄"
        };
    }
}

public class MeshFileManagerDialog : Window
{
    private readonly string _targetHost;
    private readonly string _targetIp;
    private TextBox _txtCurrentPath = null!;
    private ComboBox _cmbDrives = null!;
    private ListView _listFiles = null!;
    private TextBox _txtSearch = null!;
    private TextBlock _lblStatus = null!;
    private ProgressBar _progressBar = null!;
    private Button _btnUp = null!;
    private Button _btnRefresh = null!;

    private string _currentPath = "";
    private readonly List<RemoteFsItem> _allRemoteItems = new();

    public MeshFileManagerDialog(string targetHost, string targetIp = "")
    {
        _targetHost = targetHost;
        _targetIp = string.IsNullOrEmpty(targetIp) ? targetHost : targetIp;

        Title = $"📁 Remote File Manager — {_targetHost} ({_targetIp})";
        Width = 860;
        Height = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)); // Slate-900

        BuildLayout();

        Loaded += async (s, e) =>
        {
            await LoadDrivesAsync();
        };
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header bar
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Navigation & Breadcrumbs
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // File List
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Progress & Status
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Actions

        // 1. Top Header Bar
        var header = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 10, 14, 10)
        };
        var hGrid = new Grid();
        hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var hLeft = new StackPanel { Orientation = Orientation.Horizontal };
        hLeft.Children.Add(new TextBlock { Text = $"📁 Remote Filesystem  •  {_targetHost}", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        hLeft.Children.Add(new TextBlock { Text = $" ({_targetIp}:5055)", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        Grid.SetColumn(hLeft, 0);
        hGrid.Children.Add(hLeft);

        var hRight = new StackPanel { Orientation = Orientation.Horizontal };
        _txtSearch = new TextBox
        {
            Width = 180,
            Height = 26,
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 8, 0)
        };
        _txtSearch.TextChanged += (s, e) => FilterItems();
        hRight.Children.Add(_txtSearch);

        var btnSmbFallback = new Button
        {
            Content = "🌐 Open via SMB (C$)",
            FontSize = 10.5,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 3, 10, 3),
            Cursor = Cursors.Hand,
            ToolTip = "Attempt Windows Explorer UNC share (\\\\<ip>\\c$)"
        };
        btnSmbFallback.Click += (s, e) => FleetRegistryService.LaunchFileExplorer(_targetIp);
        hRight.Children.Add(btnSmbFallback);

        Grid.SetColumn(hRight, 1);
        hGrid.Children.Add(hRight);
        header.Child = hGrid;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // 2. Navigation Bar (Drive Dropdown, Up, Path Textbox, Refresh)
        var navBar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(24, 33, 47)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 6, 12, 6)
        };
        var navGrid = new Grid();
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Drive dropdown
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Up button
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Path textbox
        navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Go & Refresh

        _cmbDrives = new ComboBox
        {
            Width = 100,
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 24, 4),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _cmbDrives.SelectionChanged += (s, e) =>
        {
            if (_cmbDrives.SelectedItem is string drive && !string.IsNullOrEmpty(drive))
            {
                _ = NavigateToPathAsync(drive);
            }
        };
        Grid.SetColumn(_cmbDrives, 0);
        navGrid.Children.Add(_cmbDrives);

        _btnUp = new Button
        {
            Content = "⬆ Up",
            Height = 26,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        _btnUp.Click += (s, e) => NavigateUp();
        Grid.SetColumn(_btnUp, 1);
        navGrid.Children.Add(_btnUp);

        _txtCurrentPath = new TextBox
        {
            Height = 26,
            FontSize = 11.5,
            FontFamily = new FontFamily("Consolas, Segoe UI"),
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _txtCurrentPath.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                _ = NavigateToPathAsync(_txtCurrentPath.Text.Trim());
            }
        };
        Grid.SetColumn(_txtCurrentPath, 2);
        navGrid.Children.Add(_txtCurrentPath);

        var navRight = new StackPanel { Orientation = Orientation.Horizontal };
        var btnGo = new Button
        {
            Content = "➔ Go",
            Height = 26,
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnGo.Click += (s, e) => _ = NavigateToPathAsync(_txtCurrentPath.Text.Trim());
        navRight.Children.Add(btnGo);

        _btnRefresh = new Button
        {
            Content = "🔄",
            Height = 26,
            Width = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnRefresh.Click += (s, e) => _ = NavigateToPathAsync(_currentPath);
        navRight.Children.Add(_btnRefresh);

        Grid.SetColumn(navRight, 3);
        navGrid.Children.Add(navRight);

        navBar.Child = navGrid;
        Grid.SetRow(navBar, 1);
        root.Children.Add(navBar);

        // 3. Remote File List View
        _listFiles = new ListView
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontSize = 11.5,
            Margin = new Thickness(6)
        };

        var gv = new GridView();
        gv.Columns.Add(new GridViewColumn { Header = "Icon", DisplayMemberBinding = new System.Windows.Data.Binding("Icon"), Width = 40 });
        gv.Columns.Add(new GridViewColumn { Header = "Name", DisplayMemberBinding = new System.Windows.Data.Binding("Name"), Width = 320 });
        gv.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("SizeDisplay"), Width = 95 });
        gv.Columns.Add(new GridViewColumn { Header = "Type", DisplayMemberBinding = new System.Windows.Data.Binding("TypeDisplay"), Width = 90 });
        gv.Columns.Add(new GridViewColumn { Header = "Date Modified", DisplayMemberBinding = new System.Windows.Data.Binding("Modified"), Width = 150 });
        _listFiles.View = gv;

        _listFiles.MouseDoubleClick += (s, e) =>
        {
            if (_listFiles.SelectedItem is RemoteFsItem item)
            {
                if (item.IsDirectory)
                {
                    _ = NavigateToPathAsync(item.FullPath);
                }
                else
                {
                    _ = DownloadSelectedItemAsync(item);
                }
            }
        };

        Grid.SetRow(_listFiles, 2);
        root.Children.Add(_listFiles);

        // 4. Progress & Status Bar
        var statusGrid = new Grid { Margin = new Thickness(12, 4, 12, 4) };
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });

        _lblStatus = new TextBlock
        {
            Text = "Ready.",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_lblStatus, 0);
        statusGrid.Children.Add(_lblStatus);

        _progressBar = new ProgressBar
        {
            Height = 10,
            Visibility = Visibility.Collapsed,
            IsIndeterminate = true
        };
        Grid.SetColumn(_progressBar, 1);
        statusGrid.Children.Add(_progressBar);

        Grid.SetRow(statusGrid, 3);
        root.Children.Add(statusGrid);

        // 5. Bottom Actions Toolbar
        var footer = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 8, 12, 8)
        };
        var fGrid = new Grid();
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var fLeft = new StackPanel { Orientation = Orientation.Horizontal };

        var btnDownload = new Button
        {
            Content = "⬇ Download File",
            Height = 28,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Green
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnDownload.Click += async (s, e) =>
        {
            if (_listFiles.SelectedItem is RemoteFsItem item && !item.IsDirectory)
            {
                await DownloadSelectedItemAsync(item);
            }
            else
            {
                MessageBox.Show("Please select a file to download.", "Download", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        };
        fLeft.Children.Add(btnDownload);

        var btnUpload = new Button
        {
            Content = "⬆ Upload File",
            Height = 28,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)), // Blue
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnUpload.Click += async (s, e) => await UploadFileToCurrentDirAsync();
        fLeft.Children.Add(btnUpload);

        var btnNewFolder = new Button
        {
            Content = "➕ New Folder",
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnNewFolder.Click += async (s, e) => await PromptCreateFolderAsync();
        fLeft.Children.Add(btnNewFolder);

        var btnDelete = new Button
        {
            Content = "🗑 Delete",
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(220, 38, 38)), // Red
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnDelete.Click += async (s, e) =>
        {
            if (_listFiles.SelectedItem is RemoteFsItem item)
            {
                await DeleteSelectedItemAsync(item);
            }
            else
            {
                MessageBox.Show("Please select an item to delete.", "Delete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        };
        fLeft.Children.Add(btnDelete);

        Grid.SetColumn(fLeft, 0);
        fGrid.Children.Add(fLeft);

        var btnClose = new Button
        {
            Content = "Close",
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 0, 14, 0),
            Cursor = Cursors.Hand
        };
        btnClose.Click += (s, e) => Close();
        Grid.SetColumn(btnClose, 1);
        fGrid.Children.Add(btnClose);

        footer.Child = fGrid;
        Grid.SetRow(footer, 4);
        root.Children.Add(footer);

        Content = root;
    }

    private async Task LoadDrivesAsync()
    {
        SetBusy("Scanning drives on remote system...");
        try
        {
            string json = await SvllMeshListener.Instance.RequestDirectoryListingAsync(_targetIp, "");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("items", out var itemsElem) && itemsElem.ValueKind == JsonValueKind.Array)
            {
                _cmbDrives.Items.Clear();
                foreach (var item in itemsElem.EnumerateArray())
                {
                    string driveName = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    if (!string.IsNullOrEmpty(driveName))
                    {
                        _cmbDrives.Items.Add(driveName);
                    }
                }
                if (_cmbDrives.Items.Count > 0)
                {
                    _cmbDrives.SelectedIndex = 0;
                }
                else
                {
                    // Fallback to C:\
                    _cmbDrives.Items.Add(@"C:\");
                    _cmbDrives.SelectedIndex = 0;
                }
            }
            SetReady("Drives loaded.");
        }
        catch (Exception ex)
        {
            SetReady($"Error listing drives: {ex.Message}");
            // Fallback: Populate standard C:\ and D:\
            _cmbDrives.Items.Clear();
            _cmbDrives.Items.Add(@"C:\");
            _cmbDrives.Items.Add(@"D:\");
            _cmbDrives.SelectedIndex = 0;
        }
    }

    private async Task NavigateToPathAsync(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath)) return;

        SetBusy($"Loading {targetPath}...");
        try
        {
            string json = await SvllMeshListener.Instance.RequestDirectoryListingAsync(_targetIp, targetPath);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string? err = root.TryGetProperty("error", out var eElem) ? eElem.GetString() : null;
            if (!string.IsNullOrEmpty(err))
            {
                SetReady($"Access error: {err}");
                MessageBox.Show($"Could not open '{targetPath}':\n{err}", "Remote Folder Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _currentPath = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? targetPath : targetPath;
            _txtCurrentPath.Text = _currentPath;

            _allRemoteItems.Clear();
            if (root.TryGetProperty("items", out var itemsElem) && itemsElem.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in itemsElem.EnumerateArray())
                {
                    string name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    string path = item.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "";
                    bool isDir = item.TryGetProperty("isDir", out var id) && id.GetBoolean();
                    long size = item.TryGetProperty("size", out var s) ? s.GetInt64() : 0L;
                    string label = item.TryGetProperty("label", out var l) ? l.GetString() ?? "" : "";
                    string mod = item.TryGetProperty("modified", out var m) ? m.GetString() ?? "" : "";

                    _allRemoteItems.Add(new RemoteFsItem
                    {
                        Name = name,
                        FullPath = path,
                        IsDirectory = isDir,
                        SizeBytes = size,
                        TypeDisplay = isDir ? "Folder" : (string.IsNullOrEmpty(label) ? "File" : label),
                        Modified = mod
                    });
                }
            }

            // Sort: Directories first, then alphabetically
            var sorted = _allRemoteItems.OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Name).ToList();
            _listFiles.ItemsSource = sorted;

            int foldersCount = _allRemoteItems.Count(x => x.IsDirectory);
            int filesCount = _allRemoteItems.Count(x => !x.IsDirectory);
            SetReady($"{foldersCount} folders, {filesCount} files in {_currentPath}");
        }
        catch (Exception ex)
        {
            SetReady($"Failed: {ex.Message}");
            MessageBox.Show($"Communication error while reading '{targetPath}':\n{ex.Message}", "Connection Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateUp()
    {
        if (string.IsNullOrWhiteSpace(_currentPath)) return;
        try
        {
            var dir = new DirectoryInfo(_currentPath);
            if (dir.Parent != null)
            {
                _ = NavigateToPathAsync(dir.Parent.FullName);
            }
            else
            {
                // Top level drive, load drives
                _ = LoadDrivesAsync();
            }
        }
        catch { }
    }

    private void FilterItems()
    {
        string query = _txtSearch.Text.Trim();
        if (string.IsNullOrEmpty(query))
        {
            _listFiles.ItemsSource = _allRemoteItems.OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Name).ToList();
        }
        else
        {
            _listFiles.ItemsSource = _allRemoteItems
                .Where(x => x.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Name).ToList();
        }
    }

    private async Task DownloadSelectedItemAsync(RemoteFsItem item)
    {
        var sfd = new SaveFileDialog
        {
            FileName = item.Name,
            Title = $"Save {item.Name} from remote system"
        };
        if (sfd.ShowDialog() == true)
        {
            SetBusy($"Downloading {item.Name} ({item.SizeDisplay})...");
            try
            {
                byte[] data = await SvllMeshListener.Instance.DownloadFileAsync(_targetIp, item.FullPath);
                await File.WriteAllBytesAsync(sfd.FileName, data);
                SetReady($"Downloaded {item.Name} successfully ({data.Length:N0} bytes).");
                MessageBox.Show($"File successfully saved to:\n{sfd.FileName}", "Download Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SetReady($"Download failed: {ex.Message}");
                MessageBox.Show($"Download failed:\n{ex.Message}", "Download Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async Task UploadFileToCurrentDirAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentPath))
        {
            MessageBox.Show("Please navigate to a target folder first.", "Upload", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var ofd = new OpenFileDialog { Title = "Select file to upload to remote PC" };
        if (ofd.ShowDialog() == true)
        {
            string fileName = Path.GetFileName(ofd.FileName);
            string remoteTarget = Path.Combine(_currentPath, fileName);

            SetBusy($"Uploading {fileName} to remote PC...");
            try
            {
                byte[] bytes = await File.ReadAllBytesAsync(ofd.FileName);
                bool ok = await SvllMeshListener.Instance.UploadFileAsync(_targetIp, remoteTarget, bytes);
                if (ok)
                {
                    SetReady($"Uploaded {fileName} ({bytes.Length:N0} bytes).");
                    await NavigateToPathAsync(_currentPath); // Refresh view
                }
                else
                {
                    SetReady($"Upload failed for {fileName}.");
                    MessageBox.Show("Remote agent reported failure during upload.", "Upload Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                SetReady($"Upload failed: {ex.Message}");
                MessageBox.Show($"Upload error:\n{ex.Message}", "Upload Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async Task PromptCreateFolderAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentPath)) return;
        string folderName = Microsoft.VisualBasic.Interaction.InputBox("Enter new folder name:", "Create Remote Directory", "New_Folder");
        if (!string.IsNullOrWhiteSpace(folderName))
        {
            string fullPath = Path.Combine(_currentPath, folderName);
            SetBusy($"Creating folder '{folderName}'...");
            try
            {
                bool ok = await SvllMeshListener.Instance.CreateRemoteDirectoryAsync(_targetIp, fullPath);
                if (ok)
                {
                    SetReady($"Folder '{folderName}' created.");
                    await NavigateToPathAsync(_currentPath);
                }
                else
                {
                    SetReady("Failed to create folder.");
                }
            }
            catch (Exception ex)
            {
                SetReady($"Error: {ex.Message}");
            }
        }
    }

    private async Task DeleteSelectedItemAsync(RemoteFsItem item)
    {
        string prompt = item.IsDirectory
            ? $"Are you sure you want to delete the directory '{item.Name}' and all of its contents from the remote system?"
            : $"Are you sure you want to permanently delete '{item.Name}' from the remote system?";

        if (MessageBox.Show(prompt, "Confirm Remote Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            SetBusy($"Deleting {item.Name}...");
            try
            {
                bool ok = await SvllMeshListener.Instance.DeleteRemoteItemAsync(_targetIp, item.FullPath, item.IsDirectory);
                if (ok)
                {
                    SetReady($"Deleted {item.Name}.");
                    await NavigateToPathAsync(_currentPath);
                }
                else
                {
                    SetReady($"Failed to delete {item.Name}.");
                    MessageBox.Show("Could not delete item. It may be in use or require elevated rights.", "Delete Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                SetReady($"Delete error: {ex.Message}");
            }
        }
    }

    private void SetBusy(string msg)
    {
        _lblStatus.Text = msg;
        _progressBar.Visibility = Visibility.Visible;
        _btnUp.IsEnabled = false;
        _btnRefresh.IsEnabled = false;
    }

    private void SetReady(string msg)
    {
        _lblStatus.Text = msg;
        _progressBar.Visibility = Visibility.Collapsed;
        _btnUp.IsEnabled = true;
        _btnRefresh.IsEnabled = true;
    }
}
