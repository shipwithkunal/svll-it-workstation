// =============================================================================
// SVLL IT Workstation v1.1 — Inbuilt Remote Interactive Terminal Dialog
// Runs interactive PowerShell/CMD commands on remote User PC via AegisMesh socket.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public class MeshRemoteTerminalDialog : Window
{
    private readonly string _targetHost;
    private TextBox _txtTerminal = null!;
    private TextBox _txtInput = null!;
    private ComboBox _cmbShell = null!;
    private readonly List<string> _history = new();
    private int _historyIndex = -1;

    public MeshRemoteTerminalDialog(string targetHost)
    {
        _targetHost = targetHost;

        Title = $"💻 Inbuilt Remote Terminal — {_targetHost} (PowerShell & CMD)";
        Width = 880;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)); // Slate-900

        BuildLayout();

        SvllMeshListener.Instance.CommandOutputReceived += OnCommandOutputReceived;
        Closing += (s, e) => SvllMeshListener.Instance.CommandOutputReceived -= OnCommandOutputReceived;
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Quick Presets
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Terminal Output
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Command Input

        // 1. Header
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
        hLeft.Children.Add(new TextBlock { Text = $"💻 Remote PowerShell Console  •  Target: {_targetHost}", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        Grid.SetColumn(hLeft, 0);
        hGrid.Children.Add(hLeft);

        var hRight = new StackPanel { Orientation = Orientation.Horizontal };
        _cmbShell = new ComboBox { Width = 120, Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 24, 4), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        _cmbShell.Items.Add("powershell");
        _cmbShell.Items.Add("cmd");
        _cmbShell.SelectedIndex = 0;
        hRight.Children.Add(_cmbShell);

        var btnClear = new Button
        {
            Content = "🧹 Clear",
            FontSize = 10.5,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 3, 10, 3),
            Cursor = Cursors.Hand
        };
        btnClear.Click += (s, e) => _txtTerminal.Text = $"[Connected to remote host: {_targetHost}]\nReady.\n";
        hRight.Children.Add(btnClear);

        Grid.SetColumn(hRight, 1);
        hGrid.Children.Add(hRight);
        header.Child = hGrid;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // 2. Quick Presets Bar
        var presets = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(20, 29, 47)),
            Padding = new Thickness(10, 6, 10, 6)
        };
        var pWrap = new WrapPanel();
        string[] commonCmds = new[]
        {
            "ipconfig /all",
            "netstat -ano",
            "Get-Process | Sort -Descending WS | Select -First 10",
            "Get-Service | Where Status -eq 'Running'",
            "sfc /verifyonly",
            "gpupdate /force"
        };
        foreach (var cmd in commonCmds)
        {
            var btn = new Button
            {
                Content = cmd,
                FontSize = 9.5,
                FontFamily = new FontFamily("Consolas"),
                Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 6, 4),
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) => ExecuteCommand(cmd);
            pWrap.Children.Add(btn);
        }
        presets.Child = pWrap;
        Grid.SetRow(presets, 1);
        root.Children.Add(presets);

        // 3. Terminal Output Box
        _txtTerminal = new TextBox
        {
            Background = new SolidColorBrush(Color.FromRgb(11, 15, 25)),
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)), // Emerald Green terminal
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 12,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(12),
            BorderThickness = new Thickness(0),
            Text = $"=======================================================================\n" +
                   $"⚡ SVLL Inbuilt Remote Interactive Shell — Target Host: {_targetHost}\n" +
                   $"   All commands execute with system privileges on the remote endpoint.\n" +
                   $"=======================================================================\n\n"
        };
        Grid.SetRow(_txtTerminal, 2);
        root.Children.Add(_txtTerminal);

        // 4. Command Input Bar
        var inputBar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 8, 10, 8)
        };
        var iGrid = new Grid();
        iGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        iGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        iGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var prompt = new TextBlock
        {
            Text = "PS > ",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        Grid.SetColumn(prompt, 0);
        iGrid.Children.Add(prompt);

        _txtInput = new TextBox
        {
            Height = 32,
            FontSize = 12.5,
            FontFamily = new FontFamily("Consolas"),
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            Padding = new Thickness(8, 4, 8, 4),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _txtInput.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                string cmd = _txtInput.Text.Trim();
                if (!string.IsNullOrEmpty(cmd))
                {
                    _history.Add(cmd);
                    _historyIndex = _history.Count;
                    _txtInput.Text = "";
                    ExecuteCommand(cmd);
                }
            }
            else if (e.Key == Key.Up && _history.Count > 0)
            {
                if (_historyIndex > 0) _historyIndex--;
                _txtInput.Text = _history[_historyIndex];
                _txtInput.CaretIndex = _txtInput.Text.Length;
                e.Handled = true;
            }
            else if (e.Key == Key.Down && _history.Count > 0)
            {
                if (_historyIndex < _history.Count - 1)
                {
                    _historyIndex++;
                    _txtInput.Text = _history[_historyIndex];
                }
                else
                {
                    _historyIndex = _history.Count;
                    _txtInput.Text = "";
                }
                _txtInput.CaretIndex = _txtInput.Text.Length;
                e.Handled = true;
            }
        };
        Grid.SetColumn(_txtInput, 1);
        iGrid.Children.Add(_txtInput);

        var btnRun = new Button
        {
            Content = "▶ Execute",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 4, 14, 4),
            Margin = new Thickness(8, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        btnRun.Click += (s, e) =>
        {
            string cmd = _txtInput.Text.Trim();
            if (!string.IsNullOrEmpty(cmd))
            {
                _history.Add(cmd);
                _historyIndex = _history.Count;
                _txtInput.Text = "";
                ExecuteCommand(cmd);
            }
        };
        Grid.SetColumn(btnRun, 2);
        iGrid.Children.Add(btnRun);

        inputBar.Child = iGrid;
        Grid.SetRow(inputBar, 3);
        root.Children.Add(inputBar);

        Content = root;
    }

    private void ExecuteCommand(string cmd)
    {
        string shell = _cmbShell.SelectedItem?.ToString() ?? "powershell";
        _txtTerminal.AppendText($"PS {_targetHost}> {cmd}\n");
        _txtTerminal.ScrollToEnd();

        string cmdId = Guid.NewGuid().ToString("N")[..8];
        _ = SvllMeshListener.Instance.ExecuteRemoteCommandAsync(_targetHost, cmdId, cmd, shell);
    }

    private void OnCommandOutputReceived(string cmdId, string stdout, string stderr, int exitCode)
    {
        Dispatcher.Invoke(() =>
        {
            if (!string.IsNullOrEmpty(stdout))
            {
                _txtTerminal.AppendText(stdout);
                if (!stdout.EndsWith("\n")) _txtTerminal.AppendText("\n");
            }

            if (!string.IsNullOrEmpty(stderr))
            {
                _txtTerminal.AppendText($"[ERROR: ExitCode {exitCode}]\n{stderr}\n");
            }

            _txtTerminal.AppendText("\n");
            _txtTerminal.ScrollToEnd();
        });
    }
}
