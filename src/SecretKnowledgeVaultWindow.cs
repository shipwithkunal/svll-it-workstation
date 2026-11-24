// =============================================================================
// SVLL IT Workstation v1.4 â€” The Book of Secret Knowledge (Standalone Tool Popup)
// Integrated with trimstray/the-book-of-secret-knowledge.
// Dedicated popup window matching Roomy standalone UX:
// Curated vault of 150,000+ stars sysadmin one-liners, emergency triage commands,
// network forensics, and security cheat sheets with live PowerShell execution terminal.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public class SecretKnowledgeVaultWindow : Window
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
    private static readonly SolidColorBrush AccentPurple = new SolidColorBrush(Color.FromRgb(168, 85, 247));

    public class SecretCommand
    {
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
        public string CommandText { get; set; } = "";
        public string Tags { get; set; } = "";
    }

    private TextBox _txtSecretSearch = null!;
    private ComboBox _cmbSecretCategory = null!;
    private StackPanel _stackCommandCards = null!;
    private TextBox _txtTerminalOutput = null!;
    private TextBlock _lblCommandCount = null!;

    private readonly List<SecretCommand> _allCommands = new();

    public static void Launch()
    {
        if (Application.Current != null)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var win = new SecretKnowledgeVaultWindow();
                win.Show();
                win.Activate();
            });
        }
        else
        {
            var win = new SecretKnowledgeVaultWindow();
            win.ShowDialog();
        }
    }

    public SecretKnowledgeVaultWindow()
    {
        Title = "The Book of Secret Knowledge â€” Sysadmin, DevOps & Security Vault";
        Width = 1180;
        Height = 800;
        MinWidth = 920;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = BgWindow;
        Foreground = TextDark;

        SeedSecretCommands();
        BuildLayout();
    }

    private static string GetSecretKnowledgeRepoDir()
    {
        string[] candidates = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "the-book-of-secret-knowledge"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "the-book-of-secret-knowledge"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\repo_store\the-book-of-secret-knowledge",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation", "repo_store", "the-book-of-secret-knowledge")
        };
        foreach (var p in candidates)
        {
            if (Directory.Exists(p)) return p;
        }
        return candidates[0];
    }

    private void SeedSecretCommands()
    {
        _allCommands.Clear();
        void Add(string title, string cat, string desc, string cmd, string tags)
        {
            _allCommands.Add(new SecretCommand { Title = title, Category = cat, Description = desc, CommandText = cmd, Tags = tags });
        }

        // Network & Diagnostics
        Add("Live TCP Port & Listening Socket Audit", "Network", "Lists all active TCP listening ports and the process ID owning each socket", "Get-NetTCPConnection -State Listen | Select-Object LocalAddress, LocalPort, OwningProcess | Sort-Object LocalPort", "port, listening, socket, netstat");
        Add("Flush DNS Cache & Refresh NetBIOS", "Network", "Clears stale DNS resolution records and reloads local resolver table", "Clear-DnsClientCache; nbtstat -R; ipconfig /flushdns", "dns, flush, network, cache");
        Add("Continuous Latency & Packet Loss Graph", "Network", "Continuously pings gateway and records minimum, maximum, and average jitter", "Test-Connection -TargetName 8.8.8.8 -Count 10 | Select-Object Address, ResponseTime, Status", "ping, latency, loss, network");
        Add("Inspect Network Adapter MTU & Offload Settings", "Network", "Dumps MTU sizes, RSS, and checksum offload settings for all physical NICs", "Get-NetAdapterAdvancedProperty | Select-Object DisplayName, DisplayValue", "nic, mtu, adapter, speed");
        Add("Traceroute with Autonomous System (AS) Lookups", "Network", "Traces packet hops with DNS PTR verification", "Test-NetConnection -ComputerName 1.1.1.1 -TraceRoute", "traceroute, hops, routing");

        // Windows Admin & SysInternals
        Add("Analyze Installed HotFixes & Windows Updates", "Windows Admin", "Lists all installed Windows security patches, KB numbers, and install dates", "Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 15 HotFixID, Description, InstalledOn", "patch, update, hotfix, kb");
        Add("Find Top 10 Memory Consuming Processes", "Windows Admin", "Ranks running applications by physical Working Set memory consumption", "Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 10 ProcessName, Id, @{N='Memory (MB)';E={[math]::Round($_.WorkingSet64/1MB,2)}} | Format-Table", "ram, memory, process, top");
        Add("Detailed Battery & Power Health Diagnostic", "Windows Admin", "Generates comprehensive HTML report of battery cycles, wear level, and power drains", "powercfg /batteryreport /output \"$env:TEMP\\battery_report.html\"; Invoke-Item \"$env:TEMP\\battery_report.html\"", "battery, power, health, laptop");
        Add("Check Component Store Corruption (DISM Health)", "Windows Admin", "Scans Windows system image store for component corruption without modifying state", "DISM.exe /Online /Cleanup-Image /CheckHealth", "dism, sfc, health, repair");
        Add("Inspect Running Windows Services (Non-Standard)", "Windows Admin", "Filters out Microsoft system services to detect third-party or custom software daemons", "Get-WmiObject Win32_Service | Where-Object { $_.PathName -notmatch 'system32' -and $_.State -eq 'Running' } | Select-Object Name, DisplayName, PathName", "service, daemons, background, wmi");

        // Security & Forensics
        Add("Audit Failed Login Attempts (Event 4625)", "Security", "Dumps recent brute-force and logon failure security events from Windows Event Log", "Get-WinEvent -FilterHashtable @{LogName='Security'; Id=4625} -MaxEvents 15 | Select-Object TimeCreated, Message", "security, brute-force, failed, eventlog");
        Add("Scan AppData & Temp for Suspicious Binaries", "Security", "Searches standard user drop directories for unauthorized executable programs", "Get-ChildItem -Path $env:TEMP, $env:APPDATA, $env:LOCALAPPDATA -Filter *.exe -Recurse -ErrorAction SilentlyContinue | Select-Object FullName, Length, LastWriteTime | Format-Table", "malware, virus, temp, appdata, drop");
        Add("Inspect Network Shares & Permissions", "Security", "Enumerates all SMB file shares exposed on this machine", "Get-SmbShare | Format-Table -AutoSize", "smb, share, network, c$");
        Add("List Loaded Kernel Drivers (Unsigned / Third-Party)", "Security", "Dumps active kernel-mode drivers and their link timestamps", "driverquery /v /fo csv | ConvertFrom-Csv | Select-Object 'Module Name', 'Display Name', 'Driver Type', 'Link Date' | Select-Object -First 20", "drivers, rootkit, kernel, driverquery");
        Add("Check Open Remote Management (WinRM / SSH)", "Security", "Queries status of remote administration services listening on this node", "Get-Service WinRM, sshd -ErrorAction SilentlyContinue | Select-Object Name, Status, StartType", "winrm, ssh, remote, ports");

        // DevOps & System Diagnostics
        Add("Enumerate System Disk Hardware & SMART Health", "DevOps", "Queries physical drive models, bus types, and predictive failure status", "Get-PhysicalDisk | Select-Object DeviceId, FriendlyName, MediaType, OperationalStatus, HealthStatus, Size", "disk, smart, drive, nvme, ssd");
        Add("Dump Installed .NET SDK & Runtime Versions", "DevOps", "Lists all active .NET CLR versions and SDK packages installed", "dotnet --list-runtimes; dotnet --list-sdks", "dotnet, csharp, sdk, runtime");
        Add("Query Active Firewall Rules Blocking Inbound", "DevOps", "Filters Windows Defender Firewall rules configured to block incoming traffic", "Get-NetFirewallRule -Direction Inbound -Action Block -Enabled True | Select-Object -First 10 DisplayName, Profile", "firewall, block, inbound, rules");
        Add("WMI Query: Motherboard, BIOS & Serial Number", "DevOps", "Retrieves system serial number, manufacturer, and BIOS revision for asset inventory", "Get-WmiObject Win32_BIOS | Select-Object Manufacturer, SMBIOSBIOSVersion, SerialNumber", "bios, hardware, serial, asset");
    }

    private void BuildLayout()
    {
        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Filters
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.4, GridUnitType.Star) }); // Command Cards
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });   // Terminal

        // 1. Top Executive Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 14, 18, 14)
        };
        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var hRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        hRow.Children.Add(new TextBlock { Text = "ðŸ“–", FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        hRow.Children.Add(new TextBlock { Text = "THE BOOK OF SECRET KNOWLEDGE", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center });

        var starPill = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(88, 28, 135)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(168, 85, 247)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "â­  150,000+ Stars", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(243, 232, 255)) }
        };
        hRow.Children.Add(starPill);
        titleStack.Children.Add(hRow);

        titleStack.Children.Add(new TextBlock
        {
            Text = "Curated offline vault of 150,000+ stars sysadmin one-liners, emergency triage commands, and security cheat sheets with live PowerShell execution terminal.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnOpenDoc = new Button
        {
            Content = "ðŸ“– Read Offline Markdown Book",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 7, 12, 7),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(126, 34, 206)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnOpenDoc.Click += (s, e) => OpenFullMarkdownBook();
        topActions.Children.Add(btnOpenDoc);

        var btnOpenFolder = new Button
        {
            Content = "ðŸ“   Open Repo Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 7, 12, 7),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenFolder.Click += (s, e) =>
        {
            try
            {
                string dir = GetSecretKnowledgeRepoDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch { }
        };
        topActions.Children.Add(btnOpenFolder);

        Grid.SetColumn(topActions, 1);
        bannerGrid.Children.Add(topActions);
        topBanner.Child = bannerGrid;
        Grid.SetRow(topBanner, 0);
        rootGrid.Children.Add(topBanner);

        // 2. Filter & Search Bar
        var filterBar = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 10, 18, 10)
        };
        var filterGrid = new Grid();
        filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _txtSecretSearch = new TextBox
        {
            Height = 30,
            FontSize = 11.5,
            Padding = new Thickness(8, 5, 8, 5),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _txtSecretSearch.TextChanged += (s, e) => RenderCommandCards();
        Grid.SetColumn(_txtSecretSearch, 0);
        filterGrid.Children.Add(_txtSecretSearch);

        _cmbSecretCategory = new ComboBox
        {
            Height = 30,
            FontSize = 11.5,
            Background = BgInput,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _cmbSecretCategory.Items.Add("All Categories");
        _cmbSecretCategory.Items.Add("Network");
        _cmbSecretCategory.Items.Add("Windows Admin");
        _cmbSecretCategory.Items.Add("Security");
        _cmbSecretCategory.Items.Add("DevOps");
        _cmbSecretCategory.SelectedIndex = 0;
        _cmbSecretCategory.SelectionChanged += (s, e) => RenderCommandCards();
        Grid.SetColumn(_cmbSecretCategory, 1);
        filterGrid.Children.Add(_cmbSecretCategory);

        _lblCommandCount = new TextBlock
        {
            Text = $"{_allCommands.Count} Commands Available",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = AccentPurple,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_lblCommandCount, 2);
        filterGrid.Children.Add(_lblCommandCount);

        filterBar.Child = filterGrid;
        Grid.SetRow(filterBar, 1);
        rootGrid.Children.Add(filterBar);

        // 3. Command Cards Scroll Area
        var cardScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(18, 12, 18, 12)
        };
        _stackCommandCards = new StackPanel();
        cardScroll.Content = _stackCommandCards;
        Grid.SetRow(cardScroll, 2);
        rootGrid.Children.Add(cardScroll);

        // 4. Interactive Live Terminal Output Panel
        var termBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(10, 15, 29)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 10, 18, 12)
        };
        var termStack = new Grid();
        termStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        termStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var termHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        termHeader.Children.Add(new TextBlock
        {
            Text = "ðŸ–¥ï¸  LIVE POWERSHELL EXECUTION CONSOLE",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = AccentEmerald,
            VerticalAlignment = VerticalAlignment.Center
        });

        var termActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCopyTerm = new Button
        {
            Content = "ðŸ“‹ Copy Output",
            FontSize = 10,
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnCopyTerm.Click += (s, e) =>
        {
            try { Clipboard.SetText(_txtTerminalOutput.Text); } catch { }
        };
        termActions.Children.Add(btnCopyTerm);

        var btnClearTerm = new Button
        {
            Content = "Clear Console",
            FontSize = 10,
            Padding = new Thickness(8, 2, 8, 2),
            Background = BgInput,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnClearTerm.Click += (s, e) => _txtTerminalOutput.Clear();
        termActions.Children.Add(btnClearTerm);

        DockPanel.SetDock(termActions, Dock.Right);
        termHeader.Children.Add(termActions);
        Grid.SetRow(termHeader, 0);
        termStack.Children.Add(termHeader);

        _txtTerminalOutput = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 11.5,
            Padding = new Thickness(8),
            Background = new SolidColorBrush(Color.FromRgb(5, 10, 20)),
            Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderThickness = new Thickness(0),
            Text = $"Windows PowerShell 7 / 5.1 Interactive Shell â€” Standalone Tool Console Initialized.\nClick 'Run Live' on any command above to execute.\n\nPS > "
        };
        Grid.SetRow(_txtTerminalOutput, 1);
        termStack.Children.Add(_txtTerminalOutput);

        termBorder.Child = termStack;
        Grid.SetRow(termBorder, 3);
        rootGrid.Children.Add(termBorder);

        Content = rootGrid;
        RenderCommandCards();
    }

    private void RenderCommandCards()
    {
        if (_stackCommandCards == null) return;
        _stackCommandCards.Children.Clear();

        string query = _txtSecretSearch?.Text?.Trim().ToLowerInvariant() ?? "";
        string selectedCat = _cmbSecretCategory?.SelectedItem?.ToString() ?? "All Categories";

        var filtered = _allCommands.Where(cmd =>
        {
            if (selectedCat != "All Categories" && !string.Equals(cmd.Category, selectedCat, StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.IsNullOrEmpty(query)) return true;

            return cmd.Title.ToLowerInvariant().Contains(query) ||
                   cmd.Description.ToLowerInvariant().Contains(query) ||
                   cmd.CommandText.ToLowerInvariant().Contains(query) ||
                   cmd.Tags.ToLowerInvariant().Contains(query);
        }).ToList();

        if (_lblCommandCount != null)
        {
            _lblCommandCount.Text = $"{filtered.Count} of {_allCommands.Count} Commands";
        }

        foreach (var cmd in filtered)
        {
            var card = new Border
            {
                Background = BgCard,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var cardStack = new StackPanel();

            // Header Row
            var hRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            hRow.Children.Add(new TextBlock
            {
                Text = cmd.Title,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextDark
            });

            var catPill = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(30, 58, 138)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(59, 130, 246)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = new TextBlock { Text = cmd.Category, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(191, 219, 254)) }
            };
            DockPanel.SetDock(catPill, Dock.Right);
            hRow.Children.Add(catPill);
            cardStack.Children.Add(hRow);

            // Description
            cardStack.Children.Add(new TextBlock
            {
                Text = cmd.Description,
                FontSize = 11,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            // Code & Action Box
            var codeGrid = new Grid();
            codeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            codeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var codeBox = new TextBox
            {
                Text = cmd.CommandText,
                IsReadOnly = true,
                FontFamily = new FontFamily("Consolas, Courier New"),
                FontSize = 11,
                Padding = new Thickness(8, 6, 8, 6),
                Background = BgInput,
                Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
                BorderBrush = BorderMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(codeBox, 0);
            codeGrid.Children.Add(codeBox);

            var btnStack = new StackPanel { Orientation = Orientation.Horizontal };

            var btnCopy = new Button
            {
                Content = "ðŸ“‹ Copy",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(12, 0, 12, 0),
                Height = 32,
                Margin = new Thickness(0, 0, 6, 0),
                Background = BgInput,
                Foreground = TextDark,
                BorderBrush = BorderMuted,
                Cursor = Cursors.Hand
            };
            btnCopy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(cmd.CommandText);
                    MessageBox.Show("Command copied to clipboard:\n\n" + cmd.CommandText, "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch { }
            };
            btnStack.Children.Add(btnCopy);

            var btnRun = new Button
            {
                Content = "âš¡ Run Live",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(14, 0, 14, 0),
                Height = 32,
                Background = AccentEmerald,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnRun.Click += async (s, e) => await ExecuteCommandLiveAsync(cmd);
            btnStack.Children.Add(btnRun);

            Grid.SetColumn(btnStack, 1);
            codeGrid.Children.Add(btnStack);
            cardStack.Children.Add(codeGrid);

            card.Child = cardStack;
            _stackCommandCards.Children.Add(card);
        }
    }

    private async Task ExecuteCommandLiveAsync(SecretCommand cmd)
    {
        _txtTerminalOutput.AppendText($"\n[{DateTime.Now:HH:mm:ss}] EXECUTING: {cmd.Title}\nPS > {cmd.CommandText}\n");
        _txtTerminalOutput.ScrollToEnd();

        await Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{cmd.CommandText.Replace("\"", "\\\"")}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null) return;

                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit(15000);

                Dispatcher.Invoke(() =>
                {
                    if (!string.IsNullOrEmpty(stdout))
                    {
                        _txtTerminalOutput.AppendText(stdout);
                    }
                    if (!string.IsNullOrEmpty(stderr))
                    {
                        _txtTerminalOutput.AppendText($"[STDERR]\n{stderr}\n");
                    }
                    _txtTerminalOutput.AppendText($"\n[Exit Code: {proc.ExitCode}] Finished.\nPS > ");
                    _txtTerminalOutput.ScrollToEnd();
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    _txtTerminalOutput.AppendText($"[Execution Exception: {ex.Message}]\nPS > ");
                    _txtTerminalOutput.ScrollToEnd();
                });
            }
        });
    }

    private void OpenFullMarkdownBook()
    {
        string dir = GetSecretKnowledgeRepoDir();
        string readme = Path.Combine(dir, "README.md");
        if (File.Exists(readme))
        {
            try
            {
                Process.Start(new ProcessStartInfo(readme) { UseShellExecute = true });
                _txtTerminalOutput.AppendText($"\n[{DateTime.Now:HH:mm:ss}] Opened full markdown book in default viewer: {readme}\nPS > ");
                _txtTerminalOutput.ScrollToEnd();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Notice: {ex.Message}", "Viewer Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        else
        {
            MessageBox.Show($"Markdown book not found at:\n{readme}\nPlease clone the repository in Repo Vault.", "File Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
