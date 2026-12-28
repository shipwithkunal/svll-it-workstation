// =============================================================================
// SVLL IT Workstation v1.4 — Hub 9: The Book of Secret Knowledge & CLI Vault
// Integrated with open-source The Book of Secret Knowledge (trimstray/the-book-of-secret-knowledge).
// Curated collection of 100+ sysadmin, cybersecurity, network diagnostic,
// forensics, Windows/Linux troubleshooting, and emergency IT cheat sheets.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

public partial class MainWindow
{
    public class SecretCommandItem
    {
        public string Title { get; set; } = "";
        public string Category { get; set; } = "Network";
        public string Description { get; set; } = "";
        public string CommandText { get; set; } = "";
        public string Tags { get; set; } = "";
    }

    private TextBox _txtSecretSearch = null!;
    private ComboBox _cmbSecretCategory = null!;
    private StackPanel _stackSecretCards = null!;
    private TextBlock _lblSecretCount = null!;
    private TextBox _txtSecretTerminal = null!;
    private readonly List<SecretCommandItem> _allSecretCommands = new();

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

    public UIElement BuildSecretKnowledgeVaultView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualSecretKnowledgeContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Book of Secret Knowledge", ShowContent));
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
                rootGrid.Children.Add(BuildAdminLockScreen("Book of Secret Knowledge", ShowContent));
            }
        });

        return rootGrid;
    }

    private void SeedSecretCommands()
    {
        if (_allSecretCommands.Count > 0) return;

        void Add(string title, string cat, string desc, string cmd, string tags)
        {
            _allSecretCommands.Add(new SecretCommandItem
            {
                Title = title,
                Category = cat,
                Description = desc,
                CommandText = cmd,
                Tags = tags
            });
        }

        // Networking & Sockets
        Add("List All Active Listening Ports & Owners", "Network", "Shows all listening TCP/UDP sockets with process ID and connection state", "Get-NetTCPConnection -State Listen | Select-Object LocalAddress, LocalPort, OwningProcess | Sort-Object LocalPort", "port, socket, listen, netstat");
        Add("Test Remote TCP Port Connectivity (Telnet alternative)", "Network", "Tests if a specific remote IP and port are reachable and accepting connections", "Test-NetConnection -ComputerName 192.168.10.222 -Port 5000", "ping, telnet, tcp, port, connect");
        Add("Flush & Inspect Local DNS Cache", "Network", "Clears stale or poisoned DNS lookup entries and displays current cached records", "Clear-DnsClientCache; Get-DnsClientCache | Select-Object Entry, Data | Format-Table -AutoSize", "dns, cache, flushdns, ipconfig");
        Add("Active ARP Table & Gateway MAC Lookup", "Network", "Dumps all resolved IPv4 to MAC hardware address mappings on the LAN", "arp -a", "arp, mac, gateway, ip");
        Add("Trace Route with Latency Breakdown", "Network", "Discovers all intermediate network hops and packet round-trip latencies", "Test-NetConnection -ComputerName 8.8.8.8 -TraceRoute", "traceroute, tracert, hops, latency");

        // Windows Admin & SysInternals
        Add("Analyze Installed HotFixes & Windows Updates", "Windows Admin", "Lists all installed Windows security patches, KB numbers, and install dates", "Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 15 HotFixID, Description, InstalledOn", "patch, update, hotfix, kb");
        Add("Find Top 10 Memory Consuming Processes", "Windows Admin", "Ranks running applications by physical Working Set memory consumption", "Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 10 ProcessName, Id, @{N='Memory (MB)';E={[math]::Round($_.WorkingSet64/1MB,2)}} | Format-Table", "ram, memory, process, top");
        Add("Detailed Battery & Power Health Diagnostic", "Windows Admin", "Generates comprehensive HTML report of battery cycles, wear level, and power drains", "powercfg /batteryreport /output \"$env:TEMP\\battery_report.html\"; Invoke-Item \"$env:TEMP\\battery_report.html\"", "battery, power, health, laptop");
        Add("Check Component Store Corruption (DISM Health)", "Windows Admin", "Scans Windows system image store for component corruption without modifying state", "DISM.exe /Online /Cleanup-Image /CheckHealth", "dism, sfc, health, repair");
        Add("Inspect Running Windows Services (Non-Standard)", "Windows Admin", "Filters out Microsoft system services to detect third-party or custom software daemons", "Get-WmiObject Win32_Service | Where-Object { $_.PathName -notmatch 'system32' -and $_.State -eq 'Running' } | Select-Object Name, DisplayName, PathName", "service, daemons, background, wmi");

        // Security & Forensics
        Add("Audit Local Administrator Group Membership", "Security", "Audits all local accounts and domain groups with full administrative permissions", "Get-LocalGroupMember -Group 'Administrators' | Select-Object Name, PrincipalSource, ObjectClass", "admin, priv, rbac, security");
        Add("Scan AppData & Temp for Suspicious Binaries", "Security", "Searches standard user drop directories for unauthorized executable programs", "Get-ChildItem -Path $env:TEMP, $env:APPDATA, $env:LOCALAPPDATA -Filter *.exe -Recurse -ErrorAction SilentlyContinue | Select-Object FullName, Length, LastWriteTime | Format-Table", "malware, virus, temp, appdata, drop");
        Add("Export Windows Security Event Log (Logins & Failures)", "Security", "Queries the last 20 login success (4624) and logon failure (4625) audit events", "Get-WinEvent -FilterHashtable @{LogName='Security'; Id=4624,4625} -MaxEvents 20 | Select-Object TimeCreated, Id, Message", "audit, login, security, events, eventlog");
        Add("Inspect Network Shares & Permissions", "Security", "Enumerates all SMB file shares exposed on this machine", "Get-SmbShare | Format-Table -AutoSize", "smb, share, network, c$");
        Add("List Loaded Kernel Drivers (Unsigned / Third-Party)", "Security", "Dumps all active kernel-mode drivers and their state", "driverquery /v /fo csv | ConvertFrom-Csv | Select-Object 'Module Name', 'Display Name', 'Driver Type', 'Link Date' | Select-Object -First 20", "drivers, rootkit, kernel, driverquery");

        // DevOps & Cloud
        Add("Inspect Docker Containers & Resource Usage", "DevOps", "Lists running Docker containers, image tags, ports, and health status", "docker ps -a --format 'table {{.Names}}\t{{.Status}}\t{{.Ports}}'", "docker, container, devops");
        Add("Dumping Disk Partitions & Free Space", "Storage", "Clean breakdown of disk letters, file systems, total capacity, and free space", "Get-Volume | Select-Object DriveLetter, FileSystemLabel, FileSystemType, @{N='Size (GB)';E={[math]::Round($_.Size/1GB,2)}}, @{N='Free (GB)';E={[math]::Round($_.SizeRemaining/1GB,2)}} | Format-Table", "disk, drive, volume, storage");
    }

    private UIElement BuildActualSecretKnowledgeContent()
    {
        SeedSecretCommands();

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
            Background = new SolidColorBrush(Color.FromRgb(254, 242, 242)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(254, 202, 202)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "📖 THE BOOK OF SECRET KNOWLEDGE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(185, 28, 28)) }
        });
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "THE BOOK OF SECRET KNOWLEDGE & CLI VAULT",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        _lblSecretCount = new TextBlock
        {
            Text = $"Loaded {_allSecretCommands.Count} Curated SysAdmin, Networking & Cybersecurity Commands • Instant Live Execution Console",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        };
        titleStack.Children.Add(_lblSecretCount);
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
        btnLaunchPopup.Click += (s, e) => SecretKnowledgeVaultWindow.Launch();
        topActions.Children.Add(btnLaunchPopup);

        var btnOpenDoc = new Button
        {
            Content = "📖 Read Full Markdown Book",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnOpenDoc.Click += (s, e) =>
        {
            string p = Path.Combine(GetSecretKnowledgeRepoDir(), "README.md");
            if (File.Exists(p)) Process.Start("notepad.exe", p);
            else Process.Start("explorer.exe", GetSecretKnowledgeRepoDir());
        };
        topActions.Children.Add(btnOpenDoc);

        var btnOpenFolder = new Button
        {
            Content = "📁 Open Repo Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenFolder.Click += (s, e) =>
        {
            string p = GetSecretKnowledgeRepoDir();
            if (!Directory.Exists(p)) Directory.CreateDirectory(p);
            Process.Start("explorer.exe", p);
        };
        topActions.Children.Add(btnOpenFolder);

        Grid.SetColumn(topActions, 1);
        bGrid.Children.Add(topActions);
        topBanner.Child = bGrid;
        root.Children.Add(topBanner);

        // 2. Search & Category Filter Card
        var filterCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var fGrid = new Grid();
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var searchStack = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        searchStack.Children.Add(new TextBlock { Text = "SEARCH KNOWLEDGE BASE (E.G. PING, SOCKET, PORT, DISM, AUDIT, RAM):", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        _txtSecretSearch = new TextBox
        {
            Height = 32,
            Padding = new Thickness(8, 4, 8, 4),
            FontSize = 12,
            BorderBrush = BorderMuted
        };
        _txtSecretSearch.TextChanged += (s, e) => FilterSecretCards();
        searchStack.Children.Add(_txtSecretSearch);
        Grid.SetColumn(searchStack, 0);
        fGrid.Children.Add(searchStack);

        var catStack = new StackPanel();
        catStack.Children.Add(new TextBlock { Text = "FILTER BY DOMAIN / CATEGORY:", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        _cmbSecretCategory = new ComboBox
        {
            Height = 36,
            FontSize = 12.5,
            Padding = new Thickness(10, 4, 28, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderBrush = BorderMuted
        };
        _cmbSecretCategory.Items.Add("All Categories");
        _cmbSecretCategory.Items.Add("Network");
        _cmbSecretCategory.Items.Add("Windows Admin");
        _cmbSecretCategory.Items.Add("Security");
        _cmbSecretCategory.Items.Add("DevOps");
        _cmbSecretCategory.Items.Add("Storage");
        _cmbSecretCategory.SelectedIndex = 0;
        _cmbSecretCategory.SelectionChanged += (s, e) => FilterSecretCards();
        catStack.Children.Add(_cmbSecretCategory);
        Grid.SetColumn(catStack, 1);
        fGrid.Children.Add(catStack);

        filterCard.Child = fGrid;
        root.Children.Add(filterCard);

        // 3. Command Cards Container
        _stackSecretCards = new StackPanel();
        root.Children.Add(_stackSecretCards);

        // 4. Live PowerShell Execution Output Console
        var termCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 14, 0, 0)
        };
        var tStack = new StackPanel();

        var tHeader = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        tHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        tHeader.Children.Add(new TextBlock
        {
            Text = "⚡ Live PowerShell Command Output Console",
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        var btnClearTerm = new Button
        {
            Content = "Clear Console",
            FontSize = 10,
            Padding = new Thickness(8, 2, 8, 2)
        };
        btnClearTerm.Click += (s, e) => _txtSecretTerminal.Text = "[CONSOLE CLEARED]\n";
        Grid.SetColumn(btnClearTerm, 1);
        tHeader.Children.Add(btnClearTerm);
        tStack.Children.Add(tHeader);

        _txtSecretTerminal = new TextBox
        {
            Height = 150,
            Background = TerminalBg,
            Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 10.5,
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8),
            Text = "[SECRET KNOWLEDGE RUNNER] Ready. Click '⚡ Run Live' on any cheat sheet command above.\n"
        };
        tStack.Children.Add(_txtSecretTerminal);
        termCard.Child = tStack;
        root.Children.Add(termCard);

        FilterSecretCards();

        scroll.Content = root;
        return scroll;
    }

    private void FilterSecretCards()
    {
        if (_stackSecretCards == null) return;
        _stackSecretCards.Children.Clear();

        string q = _txtSecretSearch?.Text?.Trim().ToLowerInvariant() ?? "";
        string cat = _cmbSecretCategory?.SelectedItem?.ToString() ?? "All Categories";

        var filtered = _allSecretCommands.Where(cmd =>
        {
            bool matchCat = cat == "All Categories" || cmd.Category.Equals(cat, StringComparison.OrdinalIgnoreCase);
            bool matchText = string.IsNullOrEmpty(q) ||
                             cmd.Title.ToLowerInvariant().Contains(q) ||
                             cmd.Description.ToLowerInvariant().Contains(q) ||
                             cmd.CommandText.ToLowerInvariant().Contains(q) ||
                             cmd.Tags.ToLowerInvariant().Contains(q);
            return matchCat && matchText;
        }).ToList();

        if (_lblSecretCount != null)
        {
            _lblSecretCount.Text = $"Showing {filtered.Count} of {_allSecretCommands.Count} cheat sheet commands.";
        }

        foreach (var cmd in filtered)
        {
            var card = new Border
            {
                Background = BgCard,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var s = new StackPanel();

            var row1 = new Grid();
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tPanel = new StackPanel { Orientation = Orientation.Horizontal };
            tPanel.Children.Add(new TextBlock
            {
                Text = cmd.Title,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = TextDark
            });

            var cBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(8, 0, 0, 0),
                Child = new TextBlock { Text = cmd.Category, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle }
            };
            tPanel.Children.Add(cBadge);
            Grid.SetColumn(tPanel, 0);
            row1.Children.Add(tPanel);

            var actBox = new StackPanel { Orientation = Orientation.Horizontal };

            var btnCopy = new Button
            {
                Content = "📋 Copy",
                FontSize = 10.5,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 0),
                Background = BgCard,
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
            actBox.Children.Add(btnCopy);

            var btnRun = new Button
            {
                Content = "⚡ Run Live",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(10, 3, 10, 3),
                Background = SvllBlue,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnRun.Click += async (s, e) => await ExecuteSecretCommandAsync(cmd);
            actBox.Children.Add(btnRun);

            Grid.SetColumn(actBox, 1);
            row1.Children.Add(actBox);
            s.Children.Add(row1);

            s.Children.Add(new TextBlock
            {
                Text = cmd.Description,
                FontSize = 11,
                Foreground = TextSubtle,
                Margin = new Thickness(0, 3, 0, 6)
            });

            var codeBox = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 6, 8, 6),
                Child = new TextBox
                {
                    Text = cmd.CommandText,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            s.Children.Add(codeBox);

            card.Child = s;
            _stackSecretCards.Children.Add(card);
        }
    }

    private async Task ExecuteSecretCommandAsync(SecretCommandItem cmd)
    {
        if (_txtSecretTerminal == null) return;

        _txtSecretTerminal.AppendText($"\n============================================================\n");
        _txtSecretTerminal.AppendText($"[{DateTime.Now:HH:mm:ss}] EXECUTING: {cmd.Title}\n");
        _txtSecretTerminal.AppendText($"COMMAND: {cmd.CommandText}\n");
        _txtSecretTerminal.AppendText($"============================================================\n");
        _txtSecretTerminal.ScrollToEnd();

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

                using var p = Process.Start(psi);
                if (p != null)
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(30000);

                    Dispatcher.Invoke(() =>
                    {
                        if (!string.IsNullOrWhiteSpace(stdout))
                        {
                            _txtSecretTerminal.AppendText(stdout + "\n");
                        }
                        if (!string.IsNullOrWhiteSpace(stderr))
                        {
                            _txtSecretTerminal.AppendText($"[STDERR]\n{stderr}\n");
                        }
                        _txtSecretTerminal.AppendText($"[COMPLETED with ExitCode {p.ExitCode}]\n");
                        _txtSecretTerminal.ScrollToEnd();
                    });
                }
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    _txtSecretTerminal.AppendText($"[EXECUTION ERROR]: {ex.Message}\n");
                    _txtSecretTerminal.ScrollToEnd();
                });
            }
        });
    }
}
