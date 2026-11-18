// =============================================================================
// SVLL IT Workstation v1.1 — Inbuilt Remote Process Manager Dialog
// Inspects and terminates processes on remote User PC via AegisMesh socket.
// =============================================================================
#if BUILD_ADMIN

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public class RemoteProcessItem
{
    public int Pid { get; set; }
    public string Name { get; set; } = "";
    public double MemMb { get; set; }
    public bool Responding { get; set; }
}

public class MeshProcessManagerDialog : Window
{
    private readonly string _targetHost;
    private ListView _listProcesses = null!;
    private TextBox _txtSearch = null!;
    private TextBlock _lblCount = null!;
    private readonly List<RemoteProcessItem> _allProcesses = new();

    public MeshProcessManagerDialog(string targetHost)
    {
        _targetHost = targetHost;

        Title = $"📊 Remote Process Manager — {_targetHost}";
        Width = 720;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)); // Slate-900

        BuildLayout();

        SvllMeshListener.Instance.ProcessListReceived += OnProcessListReceived;
        Closing += (s, e) => SvllMeshListener.Instance.ProcessListReceived -= OnProcessListReceived;

        Loaded += (s, e) => RefreshProcesses();
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header & Search
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Process List
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Actions

        // 1. Header & Filter Bar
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
        hLeft.Children.Add(new TextBlock { Text = $"📊 Remote Task List  •  {_targetHost}", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        _lblCount = new TextBlock { Text = " (Loading...)", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), VerticalAlignment = VerticalAlignment.Center };
        hLeft.Children.Add(_lblCount);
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
        _txtSearch.TextChanged += (s, e) => FilterProcesses();
        hRight.Children.Add(_txtSearch);

        var btnRefresh = new Button
        {
            Content = "🔄 Refresh",
            FontSize = 10.5,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 3, 10, 3),
            Cursor = Cursors.Hand
        };
        btnRefresh.Click += (s, e) => RefreshProcesses();
        hRight.Children.Add(btnRefresh);

        Grid.SetColumn(hRight, 1);
        hGrid.Children.Add(hRight);
        header.Child = hGrid;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // 2. Process List
        _listProcesses = new ListView
        {
            Background = new SolidColorBrush(Color.FromRgb(11, 15, 25)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(8)
        };

        var gridView = new GridView();
        gridView.Columns.Add(new GridViewColumn { Header = "PID", DisplayMemberBinding = new System.Windows.Data.Binding("Pid"), Width = 70 });
        gridView.Columns.Add(new GridViewColumn { Header = "Process Name", DisplayMemberBinding = new System.Windows.Data.Binding("Name"), Width = 280 });
        gridView.Columns.Add(new GridViewColumn { Header = "Memory (MB)", DisplayMemberBinding = new System.Windows.Data.Binding("MemMb"), Width = 110 });
        gridView.Columns.Add(new GridViewColumn { Header = "Status", DisplayMemberBinding = new System.Windows.Data.Binding("Responding"), Width = 100 });
        _listProcesses.View = gridView;

        Grid.SetRow(_listProcesses, 1);
        root.Children.Add(_listProcesses);

        // 3. Bottom Actions
        var bottom = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 8, 12, 8)
        };
        var bGrid = new Grid();
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var bText = new TextBlock
        {
            Text = "Select any process above to terminate it remotely.",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(bText, 0);
        bGrid.Children.Add(bText);

        var btnKill = new Button
        {
            Content = "🛑 Terminate Process",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(225, 29, 72)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 5, 14, 5),
            Cursor = Cursors.Hand
        };
        btnKill.Click += async (s, e) =>
        {
            if (_listProcesses.SelectedItem is RemoteProcessItem item)
            {
                if (MessageBox.Show($"Are you sure you want to terminate '{item.Name}' (PID: {item.Pid}) on {_targetHost}?", "Kill Remote Process", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    await SvllMeshListener.Instance.KillRemoteProcessAsync(_targetHost, item.Pid);
                    RefreshProcesses();
                }
            }
            else
            {
                MessageBox.Show("Please select a process from the list first.", "Selection Required", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        };
        Grid.SetColumn(btnKill, 1);
        bGrid.Children.Add(btnKill);

        bottom.Child = bGrid;
        Grid.SetRow(bottom, 2);
        root.Children.Add(bottom);

        Content = root;
    }

    private void RefreshProcesses()
    {
        _lblCount.Text = " (Refreshing...)";
        _ = SvllMeshListener.Instance.RequestProcessListAsync(_targetHost);
    }

    private void OnProcessListReceived(string host, string rawJson)
    {
        if (!host.Equals(_targetHost, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("processes", out var pArray))
            {
                var list = new List<RemoteProcessItem>();
                foreach (var el in pArray.EnumerateArray())
                {
                    list.Add(new RemoteProcessItem
                    {
                        Pid = el.GetProperty("pid").GetInt32(),
                        Name = el.GetProperty("name").GetString() ?? "",
                        MemMb = el.GetProperty("memMb").GetDouble(),
                        Responding = el.GetProperty("responding").GetBoolean()
                    });
                }

                Dispatcher.Invoke(() =>
                {
                    _allProcesses.Clear();
                    _allProcesses.AddRange(list);
                    FilterProcesses();
                });
            }
        }
        catch { }
    }

    private void FilterProcesses()
    {
        string q = _txtSearch?.Text.Trim().ToLower() ?? "";
        var filtered = string.IsNullOrEmpty(q)
            ? _allProcesses
            : _allProcesses.Where(p => p.Name.ToLower().Contains(q) || p.Pid.ToString().Contains(q)).ToList();

        _listProcesses.ItemsSource = filtered;
        _lblCount.Text = $" ({filtered.Count} processes)";
    }
}
#endif
