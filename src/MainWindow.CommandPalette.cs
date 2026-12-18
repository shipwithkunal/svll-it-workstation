using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private List<PaletteCommandItem> _paletteCommands = new();

    public void OpenCommandPalette(string? initialQuery = null)
    {
        InitializePaletteCommands();

        var dlg = new Window
        {
            Title = "SVLL Problem Solver & Command Search (Ctrl+K)",
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Width = 680,
            Height = 490,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ShowInTaskbar = false
        };

        var outerBorder = new Border
        {
            Background = BgCard,
            BorderBrush = SvllBlue,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(0),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 24,
                ShadowDepth = 6,
                Opacity = 0.35,
                Color = Colors.Black
            }
        };

        var mainLayout = new Grid();
        mainLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search Box
        mainLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Results
        mainLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer / Instructions

        // 1. Search Box Header
        var searchBorder = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(14, 14, 0, 0),
            Padding = new Thickness(16, 12, 16, 12)
        };
        var searchGrid = new Grid();
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new TextBlock
        {
            Text = "🔍",
            FontSize = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        Grid.SetColumn(icon, 0);
        searchGrid.Children.Add(icon);

        var txtSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Search any problem or tool (e.g. 'printer stuck', 'pc slow', 'wifi down', 'disk full', 'packet loss')...",
            Text = initialQuery ?? "",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(txtSearch, 1);
        searchGrid.Children.Add(txtSearch);

        var kbdEsc = new Border
        {
            Background = BgBtn,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "ESC", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle }
        };
        Grid.SetColumn(kbdEsc, 2);
        searchGrid.Children.Add(kbdEsc);

        searchBorder.Child = searchGrid;
        Grid.SetRow(searchBorder, 0);
        mainLayout.Children.Add(searchBorder);

        // 2. Results List
        var lbCommands = new ListBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(6)
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(lbCommands, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(lbCommands, ScrollBarVisibility.Auto);

        void RefreshList(string query)
        {
            lbCommands.Items.Clear();
            var matches = string.IsNullOrWhiteSpace(query)
                ? _paletteCommands
                : MatchProblemSolutions(query, 20);

            foreach (var cmd in matches)
            {
                var itemGrid = new Grid { Margin = new Thickness(8, 6, 8, 6) };
                itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var cmdIcon = new TextBlock
                {
                    Text = cmd.Icon,
                    FontSize = 17,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(cmdIcon, 0);
                itemGrid.Children.Add(cmdIcon);

                var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                textStack.Children.Add(new TextBlock
                {
                    Text = cmd.Title,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = TextDark,
                    TextWrapping = TextWrapping.Wrap
                });
                string displaySub = !string.IsNullOrEmpty(cmd.SolutionGuidance)
                    ? $"Solution: {cmd.SolutionGuidance}"
                    : cmd.Subtitle;
                textStack.Children.Add(new TextBlock
                {
                    Text = displaySub,
                    FontSize = 11.5,
                    Foreground = !string.IsNullOrEmpty(cmd.SolutionGuidance) ? InfoText : TextSubtle,
                    Margin = new Thickness(0, 2, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                });
                Grid.SetColumn(textStack, 1);
                itemGrid.Children.Add(textStack);

                var toolLabel = !string.IsNullOrEmpty(cmd.RecommendedToolLabel) ? cmd.RecommendedToolLabel : cmd.Category;
                var catBadge = new Border
                {
                    Background = InfoBg,
                    BorderBrush = InfoBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 4, 10, 4),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = toolLabel, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = InfoText }
                };
                Grid.SetColumn(catBadge, 2);
                itemGrid.Children.Add(catBadge);

                var lbi = new ListBoxItem
                {
                    Content = itemGrid,
                    Tag = cmd,
                    Padding = new Thickness(4),
                    Cursor = Cursors.Hand
                };
                lbCommands.Items.Add(lbi);
            }

            if (lbCommands.Items.Count > 0)
                lbCommands.SelectedIndex = 0;
        }

        txtSearch.TextChanged += (s, e) => RefreshList(txtSearch.Text ?? "");
        RefreshList(initialQuery ?? "");

        void ExecuteSelected()
        {
            if (lbCommands.SelectedItem is ListBoxItem lbi && lbi.Tag is PaletteCommandItem selected)
            {
                dlg.Close();
                ExecutePaletteCommand(selected);
            }
        }

        lbCommands.MouseDoubleClick += (s, e) => ExecuteSelected();

        dlg.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                dlg.Close();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                ExecuteSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                if (lbCommands.SelectedIndex < lbCommands.Items.Count - 1)
                    lbCommands.SelectedIndex++;
                lbCommands.ScrollIntoView(lbCommands.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (lbCommands.SelectedIndex > 0)
                    lbCommands.SelectedIndex--;
                lbCommands.ScrollIntoView(lbCommands.SelectedItem);
                e.Handled = true;
            }
        };

        Grid.SetRow(lbCommands, 1);
        mainLayout.Children.Add(lbCommands);

        // 3. Footer
        var footerBorder = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 14, 14),
            Padding = new Thickness(16, 8, 16, 8)
        };
        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var footerHint = new TextBlock
        {
            Text = "Type a PC, Network, Printer, or App problem • ↵ Enter to open/run recommended tool • ESC to close",
            FontSize = 11,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(footerHint, 0);
        footerGrid.Children.Add(footerHint);

        var svllTag = new TextBlock
        {
            Text = "Shree Vasu Logistics Limited",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(svllTag, 1);
        footerGrid.Children.Add(svllTag);

        footerBorder.Child = footerGrid;
        Grid.SetRow(footerBorder, 2);
        mainLayout.Children.Add(footerBorder);

        outerBorder.Child = mainLayout;
        dlg.Content = outerBorder;

        dlg.Loaded += (s, e) =>
        {
            txtSearch.Focus();
            txtSearch.CaretIndex = (txtSearch.Text ?? "").Length;
        };
        dlg.ShowDialog();
    }

    private void ExecutePaletteCommand(PaletteCommandItem selected)
    {
        if (selected.CustomAction != null)
        {
            selected.CustomAction.Invoke();
        }
        else if (!string.IsNullOrEmpty(selected.TargetTag))
        {
            NavigateTo(selected.TargetTag);
        }
    }

    internal List<PaletteCommandItem> MatchProblemSolutions(string? query, int maxResults = 6)
    {
        InitializePaletteCommands();
        string q = (query ?? "").Trim();
        if (string.IsNullOrEmpty(q))
            return [];

        string[] tokens = q.ToLowerInvariant().Split(new[] { ' ', ',', ';', '/', '-' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return [];

        var scored = new List<(PaletteCommandItem Item, int Score)>();
        foreach (var item in _paletteCommands)
        {
            string title = item.Title.ToLowerInvariant();
            string kw = item.ProblemKeywords.ToLowerInvariant();
            string sol = item.SolutionGuidance.ToLowerInvariant();
            string sub = item.Subtitle.ToLowerInvariant();
            string cat = item.Category.ToLowerInvariant();

            int score = 0;
            string fullQuery = q.ToLowerInvariant();
            if (title.Contains(fullQuery)) score += 16;
            if (kw.Contains(fullQuery)) score += 18;
            if (sol.Contains(fullQuery)) score += 10;

            int matchedTokens = 0;
            foreach (var tok in tokens)
            {
                if (tok.Length < 2) continue;
                int tScore = 0;
                if (kw.Contains(tok)) tScore += 10;
                if (title.Contains(tok)) tScore += 8;
                if (sol.Contains(tok)) tScore += 5;
                if (sub.Contains(tok)) tScore += 3;
                if (cat.Contains(tok)) tScore += 2;
                if (tScore > 0)
                {
                    score += tScore;
                    matchedTokens++;
                }
            }

            if (score > 0 && (matchedTokens >= Math.Min(tokens.Length, 2) || matchedTokens == tokens.Length || score >= 10))
            {
                scored.Add((item, score));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => string.IsNullOrEmpty(x.Item.SolutionGuidance) ? 1 : 0)
            .Take(maxResults)
            .Select(x => x.Item)
            .ToList();
    }

    private void InitializePaletteCommands()
    {
        if (_paletteCommands.Count > 0) return;

        _paletteCommands = new List<PaletteCommandItem>
        {
            // Problem-Focused Instant Solutions (mapped directly to appropriate built-in tools)
            new()
            {
                Title = "Problem: PC Slow, Laggy, Freezing, or High RAM/CPU Usage",
                Subtitle = "Free RAM working sets, terminate background bloatware, and enable Ultimate Performance",
                ProblemKeywords = "slow lag laggy freeze hang stuck performance ram memory cpu high usage sluggish",
                SolutionGuidance = "Run 1-Click Turbo Booster to free memory & inspect heavy apps in Task Manager.",
                RecommendedToolLabel = "Run Turbo Booster ➔",
                Category = "PROBLEM SOLVER",
                Icon = "⚡",
                TargetTag = "TurboBooster"
            },
            new()
            {
                Title = "Problem: Specific App Not Responding / Frozen Window",
                Subtitle = "Inspect CPU/Memory per process and force-close frozen tasks",
                ProblemKeywords = "app hang hung not responding frozen crash kill process task chrome excel outlook freeze",
                SolutionGuidance = "Open Task Manager & Processes, sort by Memory/CPU, and click End Task.",
                RecommendedToolLabel = "Open Task Manager ➔",
                Category = "PROBLEM SOLVER",
                Icon = "⚡",
                TargetTag = "TaskManager"
            },
            new()
            {
                Title = "Problem: Printer Stuck, Offline, or Print Queue Not Clearing",
                Subtitle = "Restart Windows Print Spooler service and flush stuck print queue jobs",
                ProblemKeywords = "printer print spooler queue stuck offline not printing paper jam laser thermal barcode",
                SolutionGuidance = "Use Print Spooler Fix to stop Spooler, clear C:\\Windows\\System32\\Spool\\Printers, and restart.",
                RecommendedToolLabel = "Open Printer Fix ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🖨️",
                TargetTag = "Printer"
            },
            new()
            {
                Title = "Problem: No Internet, Wi-Fi Disconnected, or Websites/DNS Not Opening",
                Subtitle = "Flush DNS resolver cache, renew DHCP lease, and reset Winsock/IP stack",
                ProblemKeywords = "wifi wi-fi internet no connection disconnected dns not working web page fail network adapter offline",
                SolutionGuidance = "Flush DNS cache and renew DHCP lease via IPConfig & Netsh Suite or Wi-Fi Diagnostics.",
                RecommendedToolLabel = "Open IPConfig & Netsh ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🌐",
                TargetTag = "NetshSuite"
            },
            new()
            {
                Title = "Problem: Slow Internet, High Ping, or Video Call Buffering",
                Subtitle = "Measure download Mbps, gateway ping RTT, and latency jitter",
                ProblemKeywords = "slow internet bandwidth speed buffering ping latency jitter zoom teams upload download",
                SolutionGuidance = "Run the Enterprise Internet Speed Test to check Mbps throughput and ping stability.",
                RecommendedToolLabel = "Open Speed Test ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🚀",
                TargetTag = "SpeedTest"
            },
            new()
            {
                Title = "Problem: ERP / WMS / Boss Portal Not Opening or Timing Out",
                Subtitle = "Diagnose logistics ERP server reachability, port response, and DNS path",
                ProblemKeywords = "erp wms boss portal timeout server unreachable slow loading dispatch billing",
                SolutionGuidance = "Check live ERP endpoint health & latency using ERP Connection Check.",
                RecommendedToolLabel = "Check ERP Latency ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🏢",
                TargetTag = "WmsLatency"
            },
            new()
            {
                Title = "Problem: C: Drive Full / Low Disk Space Warning",
                Subtitle = "Clean Windows temp files, Recycle Bin, browser caches, and large leftover folders",
                ProblemKeywords = "disk full storage low space c drive temp junk clean cleanup recycle bin cache",
                SolutionGuidance = "Run Disk & Temp Purge to safely reclaim GBs of temp & cache storage.",
                RecommendedToolLabel = "Open Disk Cleanup ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🧹",
                TargetTag = "Cleanup"
            },
            new()
            {
                Title = "Problem: Windows Corrupted Files, Blue Screen (BSOD), or Update Errors",
                Subtitle = "Run SFC /scannow, DISM image repair, and inspect Windows crash logs",
                ProblemKeywords = "bsod blue screen windows crash corrupt dll error sfc dism update fail reboot",
                SolutionGuidance = "Launch Windows OS Repair to scan and restore corrupted system files cleanly.",
                RecommendedToolLabel = "Open OS Repair ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🩺",
                TargetTag = "Repair"
            },
            new()
            {
                Title = "Problem: Laptop Battery Draining Fast or Hardware Check Needed",
                Subtitle = "Inspect battery wear capacity, thermal status, and S.M.A.R.T. SSD/HDD health",
                ProblemKeywords = "battery drain overheat laptop hardware check ssd hdd smart fail drive health power",
                SolutionGuidance = "Inspect battery wear & SSD health in PC Health or S.M.A.R.T. Drive Check.",
                RecommendedToolLabel = "Open PC Health ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🔋",
                TargetTag = "Health"
            },
            new()
            {
                Title = "Problem: Outlook, Excel, Audio/Mic, Display, or Password Issues",
                Subtitle = "Step-by-step guided fixes with 1-click auto-remediation scripts",
                ProblemKeywords = "outlook email pst excel hang audio sound mic microphone speaker second screen monitor display projector password locked usb",
                SolutionGuidance = "Open Daily PC & Network Solutions for instant step-by-step guides & auto-fixes.",
                RecommendedToolLabel = "Open Self-Help Guides ➔",
                Category = "PROBLEM SOLVER",
                Icon = "💡",
                TargetTag = "UserFixesGuide"
            },
            new()
            {
                Title = "Problem: Need IT Engineer Screen Share / Support Ticket",
                Subtitle = "Notify IT Admin with diagnostics attached or start remote help session",
                ProblemKeywords = "help engineer ticket complaint remote support share screen assistance technician",
                SolutionGuidance = "File an IT Support Ticket (with auto-diagnostics) or request Live Remote Assistance.",
                RecommendedToolLabel = "Submit IT Ticket ➔",
                Category = "PROBLEM SOLVER",
                Icon = "📝",
                TargetTag = "SubmitComplaint"
            },
            new()
            {
                Title = "Problem: Ask AI IT Assistant About Any Error Message",
                Subtitle = "Describe an error or issue and get instant AI triage & 1-click tool launch",
                ProblemKeywords = "ai chat bot error ask troubleshoot help copilot explain",
                SolutionGuidance = "Open AI IT Copilot to diagnose custom error messages automatically.",
                RecommendedToolLabel = "Open AI Copilot ➔",
                Category = "PROBLEM SOLVER",
                Icon = "🤖",
                TargetTag = "AiComplaintBot"
            },
            new()
            {
                Title = "Problem: Transfer Large Files Between Office PCs Quickly",
                Subtitle = "Send/receive files at Gigabit speed on LAN TCP Port 5056",
                ProblemKeywords = "send file transfer large share lan network folder copy fast",
                SolutionGuidance = "Open Fast LAN File Share to send files directly over office LAN without USB drives.",
                RecommendedToolLabel = "Open Fast File Share ➔",
                Category = "PROBLEM SOLVER",
                Icon = "⚡",
                TargetTag = "FastFileShare"
            },

            // Standard Navigation & Tool Index
            new() { Title = "1-Click RAM & CPU Turbo Booster", Subtitle = "Free memory working sets and speed up PC performance", Category = "OPTIMIZATION", Icon = "⚡", TargetTag = "TurboBooster", ProblemKeywords = "boost optimize memory", SolutionGuidance = "Release RAM working sets & trim idle tasks." },
            new() { Title = "Drive Health Check (S.M.A.R.T.)", Subtitle = "Check SSD / HDD health and available storage space", Category = "STORAGE", Icon = "💾", TargetTag = "StorageSmart", ProblemKeywords = "smart disk failure ssd health wear", SolutionGuidance = "Verify NVMe/SATA wear levels & bad sectors." },
            new() { Title = "Executive Telemetry Dashboard", Subtitle = "Live CPU, RAM, disk, health status and quick problem solvers", Category = "MONITORING", Icon = "📊", TargetTag = "Dashboard", ProblemKeywords = "home overview status", SolutionGuidance = "View system vitals & 1-click remediation tiles." },
            new() { Title = "Argus Task Manager & System Monitor", Subtitle = "Apps/Tree/List processes, per-core CPU, handle leaks, TCP/UDP sockets, file locks & 30d history", Category = "MONITORING", Icon = "👁️", TargetTag = "TaskManager", ProblemKeywords = "argus task manager processes memory hog leak handle file lock connection port service startup kill app", SolutionGuidance = "Open Argus Task Manager to inspect CPU/GPU/Memory curves, detect handle leaks, close sockets, or unlock locked files." },
#if BUILD_ADMIN
            new()
            {
                Title = "Problem: Office Network Drops, Packet Loss, Uptime/Downtime & 24/7 Selective Ping",
                Subtitle = "24/7 selective ping monitoring, machine-type charts & Day/Week/Month exports in Sniffnet (Admin)",
                ProblemKeywords = "packet loss outage drop downtime uptime yesterday previous day report weekly monthly switch router gateway offline selective ping",
                SolutionGuidance = "Open Hub 1 → Sniffnet → 24/7 Selective Ping for selective machine sweeps, graphs & Day/Week/Month reports.",
                RecommendedToolLabel = "Open 24/7 Selective Ping ➔",
                Category = "MONITORING",
                Icon = "📡",
                TargetTag = "PingMonitor"
            },
            new() { Title = "Bandwidth Hog & Socket Hunter", Subtitle = "Inspect active TCP ports & bandwidth-heavy processes", ProblemKeywords = "bandwidth slow network socket port connection download hog", SolutionGuidance = "Identify which process is saturating office bandwidth.", RecommendedToolLabel = "Open Socket Hunter ➔", Category = "NETWORK", Icon = "📡", TargetTag = "SocketInspector" },
            new()
            {
                Title = "Sniffnet Live Packet Monitor, 3-ISP & 24/7 Selective Ping (Hub 1)",
                Subtitle = "Live raw packet capture, protocol breakdown, 3-ISP WAN downs, custom machines & selective ping (Admin)",
                ProblemKeywords = "sniffnet packet capture wireshark pcap 3 isp internet down wan failover custom machine traffic hub 1",
                SolutionGuidance = "Open Hub 1 → Sniffnet & 24/7 Selective Ping to inspect live traffic, 3 ISPs, custom machines & selective ping.",
                RecommendedToolLabel = "Open Sniffnet Monitor ➔",
                Category = "MONITORING",
                Icon = "🌊",
                TargetTag = "SniffnetLiveMonitor"
            },
            new()
            {
                Title = "Pop Out Standalone Sniffnet Live GUI Window",
                Subtitle = "Open Sniffnet Live Traffic & 3-ISP Monitor in its own dedicated window (Admin)",
                ProblemKeywords = "sniffnet standalone window popup live packet monitor",
                SolutionGuidance = "Launch Sniffnet Live Monitor in its own independent desktop GUI window.",
                RecommendedToolLabel = "Open Sniffnet Window ➔",
                Category = "MONITORING",
                Icon = "🪟",
                CustomAction = () => OpenStandaloneSniffnetWindow()
            },
            new()
            {
                Title = "Obscura Headless Browser, Screenshot, CDP & MCP Studio",
                Subtitle = "Render JS web pages without Chromium, capture screenshots/Markdown, run Playwright CDP (:9222) or AI MCP (:8080)",
                ProblemKeywords = "obscura headless browser screenshot scrape javascript v8 cdp playwright puppeteer mcp web render",
                SolutionGuidance = "Open Hub 10 → Obscura Headless Browser to render pages, run parallel scrapes, or launch CDP/MCP servers.",
                RecommendedToolLabel = "Open Obscura Studio ➔",
                Category = "ADMIN TOOLS",
                Icon = "🕸️",
                TargetTag = "ObscuraStudio"
            },
#endif
            new() { Title = "ERP Connection Check", Subtitle = "Test connection response to logistics ERP portals", Category = "MONITORING", Icon = "🏢", TargetTag = "WmsLatency" },
            new() { Title = "LibreSpeed Multi-Stream Internet & LAN Speedtest", Subtitle = "Download/Upload radial gauges, Ping/Jitter, nearest server probe, stability monitor & PNG export", Category = "MONITORING", Icon = "🚀", TargetTag = "SpeedTest", ProblemKeywords = "librespeed internet speed test download upload ping jitter stability bandwidth", SolutionGuidance = "Run multi-stream LibreSpeed download/upload & connection stability benchmarks." },
            new() { Title = "IPConfig & Netsh Network Suite", Subtitle = "Network adapter diagnostics and quick connection reset", Category = "NETWORK", Icon = "📋", TargetTag = "NetshSuite" },
            new() { Title = "Network & DNS Profiles Switcher", Subtitle = "Switch between automatic DHCP and DNS speed presets", Category = "NETWORK", Icon = "🌐", TargetTag = "Network", ProblemKeywords = "ip address static dhcp gateway dns switch", SolutionGuidance = "Apply branch IP or Google/Cloudflare DNS preset." },
            new() { Title = "Subnet IP Scanner", Subtitle = "Scan local subnet to check online devices", Category = "NETWORK", Icon = "🔍", TargetTag = "SubnetScanner", ProblemKeywords = "find device ip mac lan scan", SolutionGuidance = "Scan active IPs across local subnet." },
            new() { Title = "Wi-Fi Diagnostics", Subtitle = "Inspect Wi-Fi signal strength and saved wireless profiles", Category = "NETWORK", Icon = "📶", TargetTag = "Wifi", ProblemKeywords = "wireless password ssid signal weak", SolutionGuidance = "Inspect Wi-Fi signal strength & saved profiles." },
            new() { Title = "LAN File Shares", Subtitle = "View accessible shared folders on the local network", Category = "NETWORK", Icon = "📂", TargetTag = "LanShares", ProblemKeywords = "smb shared folder drive map access", SolutionGuidance = "Browse or repair SMB LAN shared folders." },
            new() { Title = "Disk Cleanup & Temp File Purge", Subtitle = "Safely clear temporary files and empty Recycle Bin", Category = "OPTIMIZATION", Icon = "🧹", TargetTag = "Cleanup" },
            new() { Title = "Storage Drive Optimization & TRIM", Subtitle = "Optimize SSD/HDD performance", Category = "OPTIMIZATION", Icon = "💾", TargetTag = "Disk" },
            new() { Title = "Windows Update Check & Settings", Subtitle = "Manage Windows update schedule and check status", Category = "OPTIMIZATION", Icon = "🔄", TargetTag = "WinUpdateConfig", ProblemKeywords = "windows update stuck reboot patch", SolutionGuidance = "Inspect or pause pending Windows Updates." },
            new() { Title = "Windows OS Repair (SFC & DISM)", Subtitle = "Check and repair corrupted Windows system files", Category = "DIAGNOSTICS", Icon = "🩺", TargetTag = "Repair" },
            new() { Title = "Print Spooler Fix & Queue Reset", Subtitle = "Restart printer spooler service and clear stuck print jobs", Category = "DIAGNOSTICS", Icon = "🖨️", TargetTag = "Printer" },
            new() { Title = "PC Health & Battery Diagnostics", Subtitle = "Check battery wear and overall workstation health", Category = "DIAGNOSTICS", Icon = "🔋", TargetTag = "Health" },
            new() { Title = "IT Remote Assistance Status", Subtitle = "Check remote support readiness or notify IT helpdesk", Category = "DIAGNOSTICS", Icon = "🛟", TargetTag = "RemoteClient" },
            new() { Title = "Create IT Support Bundle (ZIP)", Subtitle = "Package diagnostic info into a zip for IT helpdesk", Category = "DIAGNOSTICS", Icon = "📦", TargetTag = "SupportBundle", ProblemKeywords = "logs export zip support info", SolutionGuidance = "Generate complete diagnostics ZIP bundle for IT." },
            new() { Title = "Submit IT Helpdesk Complaint", Subtitle = "Log a new IT ticket with automatic diagnostics attached", Category = "HELPDESK", Icon = "📝", TargetTag = "SubmitComplaint" },
            new() { Title = "My Support Tickets", Subtitle = "Track open and resolved tickets for this workstation", Category = "HELPDESK", Icon = "📋", TargetTag = "MyTickets" },
            new() { Title = "AI IT Copilot", Subtitle = "Ask troubleshooting questions and get instant guided help", Category = "HELPDESK", Icon = "🤖", TargetTag = "AiComplaintBot" },
            new() { Title = "Daily PC & Network Solutions", Subtitle = "Browse easy self-service guides for common problems", Category = "HELP", Icon = "💡", TargetTag = "UserFixesGuide" },
            new() { Title = "Approved Software Store (WinGet)", Subtitle = "Search and install verified corporate applications", ProblemKeywords = "install app chrome adobe vlc 7zip teams office software", SolutionGuidance = "Install verified corporate apps with 1 click via Approved Software Store.", RecommendedToolLabel = "Open Software Store ➔", Category = "APPS", Icon = "📦", TargetTag = "WinGetSoftware" },
            new() { Title = "Fast LAN File Share", Subtitle = "Send or receive files quickly on local LAN", Category = "APPS", Icon = "⚡", TargetTag = "FastFileShare" },
            new() { Title = "Updates & About SVLL Workstation", Subtitle = "View app version and check for updates", Category = "SYSTEM", Icon = "ℹ️", TargetTag = "About" },

#if BUILD_ADMIN
            new() { Title = "Zero-Trust Process & Ransomware Shield", Subtitle = "Heuristic memory scanner, temp binary termination & hash lookup", ProblemKeywords = "virus malware ransomware suspicious exe security threat", SolutionGuidance = "Scan active unsigned/temp processes using Process & Ransomware Shield.", RecommendedToolLabel = "Open Process Shield ➔", Category = "SECURITY", Icon = "🛡️", TargetTag = "ProcessShield" },
            new() { Title = "CIS Windows Enterprise Security Hardening", Subtitle = "10 enterprise compliance benchmarks: UAC, SMBv1, LLMNR, Firewall", Category = "SECURITY", Icon = "⚡", TargetTag = "SecurityHardening" },
            new() { Title = "USB Endpoint DLP & Device Guardian", Subtitle = "Hardware mass storage lock, Read-Only enforcement & pen drive audit", ProblemKeywords = "usb blocked pen drive access denied read only", SolutionGuidance = "Manage USB mass-storage DLP locks via USB Endpoint Guardian.", RecommendedToolLabel = "Open USB DLP ➔", Category = "SECURITY", Icon = "🔒", TargetTag = "UsbDlpGuardian" },
            new() { Title = "Active Socket & Network Port Threat Hunter", Subtitle = "Map active TCP connections, reverse shells & block remote IPs", Category = "SECURITY", Icon = "📡", TargetTag = "SocketInspector" },
            new() { Title = "Emergency Incident Forensics & Triage Collector", Subtitle = "1-click forensic package: processes, sockets, event logs, autoruns", Category = "SECURITY", Icon = "📦", TargetTag = "ForensicsCollector" },
            new() { Title = "SSL/TLS & Corporate Domain Health Inspector", Subtitle = "Live certificate expiry, TLS protocol and latency for svll.in & APIs", Category = "SECURITY", Icon = "🌐", TargetTag = "CertHealthInspector" },
            new() { Title = "WinUtil Enterprise Debloat & Tweaks", Subtitle = "Remove consumer bloat and disable telemetry", Category = "OPTIMIZATION", Icon = "⚙️", TargetTag = "WinUtilTweaks" },
            new() { Title = "Windows Optional Features Manager", Subtitle = "Enable/disable Hyper-V, WSL, Sandbox and legacy components", Category = "OPTIMIZATION", Icon = "🧩", TargetTag = "WinFeatures" },
            new() { Title = "Baseline Profile Configuration Manager", Subtitle = "Save and import standardized workstation baseline settings", Category = "OPTIMIZATION", Icon = "📋", TargetTag = "ConfigManager" },
            new() { Title = "Services & Process Controller", Subtitle = "Inspect running services and startup programs", Category = "DIAGNOSTICS", Icon = "⚙️", TargetTag = "Services" },
            new() { Title = "Windows Event Log Analyzer", Subtitle = "Inspect System and Application critical errors and crash logs", Category = "DIAGNOSTICS", Icon = "⚠️", TargetTag = "EventLog" },
            new() { Title = "Hardware Asset Passport & QR Code", Subtitle = "View motherboard, BIOS, MAC addresses and export QR passport", Category = "DIAGNOSTICS", Icon = "🛡️", TargetTag = "AssetPassport" },
            new() { Title = "37 IT Dual-Syntax Command Playbook", Subtitle = "PowerShell & CMD recipes for 37 common enterprise fixes", Category = "PLAYBOOK", Icon = "📖", TargetTag = "Library" },
            new() { Title = "Offline USB Software & Driver Depot", Subtitle = "Auto-scan USB drives for software packages and WHQL drivers", Category = "DEPLOYMENT", Icon = "🔌", TargetTag = "UsbDepot" },
            new() { Title = "App Uninstaller & Nuclear Force Purge", Subtitle = "Bypass uninstall passwords, take ownership and wipe stubborn apps", ProblemKeywords = "uninstall remove stubborn program locked delete app", SolutionGuidance = "Force-uninstall locked apps safely with App Uninstaller.", RecommendedToolLabel = "Open Uninstaller ➔", Category = "DEPLOYMENT", Icon = "🗑️", TargetTag = "AppUninstaller" },
            new() { Title = "Local Users & Windows Vault Manager", Subtitle = "Audit local user accounts, reset passwords and query credential vault", Category = "SECURITY", Icon = "👤", TargetTag = "Users" },
#endif
            new() { Title = "Fleet Device Management & Admin Console", Subtitle = "Password protected — live fleet monitor and 1-click AegisMesh remote control", ProblemKeywords = "remote desktop fleet admin monitor control pc", SolutionGuidance = "Connect via 60 FPS Remote Desktop or inspect branch PCs in Fleet Command Center.", RecommendedToolLabel = "Open Fleet Console ➔", Category = "ADMIN", Icon = "👑", TargetTag = "AdminCommandCenter" },
            new() { Title = "CCTV & NVR Camera Surveillance Monitor", Subtitle = "Password protected — live multi-view camera feeds across 46 NVRs/DVRs", ProblemKeywords = "cctv camera nvr dvr playback recording offline stream", SolutionGuidance = "Inspect live NVR feeds or run diagnostics in CCTV Video Wall.", RecommendedToolLabel = "Open CCTV Wall ➔", Category = "ADMIN", Icon = "📹", TargetTag = "CctvNvrMonitor" },
            new() { Title = "Deep OS & System Repair Studio", Subtitle = "Password protected — DISM scan/restore, SFC scannow, Windows Update cache purge", Category = "ADMIN", Icon = "🩺", TargetTag = "AdminSystemRepairs" },
            new() { Title = "Roomy Storage & Drive Cleanup", Subtitle = "Password protected — disk space analyzer, cache purge, temp clean & space map", ProblemKeywords = "large folders space analyzer cleanup disk full", SolutionGuidance = "Analyze folder sizes visually and reclaim storage via Roomy Cleanup.", RecommendedToolLabel = "Open Roomy Cleanup ➔", Category = "ADMIN", Icon = "🧹", TargetTag = "AdvanceDriveCleanup" },
            new() { Title = "Stirling-PDF Document Studio", Subtitle = "Password protected — merge, split, convert, encrypt, OCR and compress PDFs locally", ProblemKeywords = "pdf merge split compress watermark rotate convert ocr", SolutionGuidance = "Process PDFs completely offline in Stirling-PDF Document Studio.", RecommendedToolLabel = "Open PDF Studio ➔", Category = "ADMIN", Icon = "📄", TargetTag = "StirlingPdfStudio" },
            new() { Title = "Prism Turbo Download Manager", Subtitle = "Password protected — multi-threaded segmented download accelerator", Category = "ADMIN", Icon = "⚡", TargetTag = "PrismDownloader" },
            new() { Title = "The Book of Secret Knowledge & CLI Vault", Subtitle = "Password protected — 100+ curated sysadmin, security, network & forensic cheat sheets", Category = "ADMIN", Icon = "📖", TargetTag = "SecretKnowledgeVault" },
            new() { Title = "Filee Deep Search & Disk Organizer", Subtitle = "Password protected — duplicate file detector, large file hunter & type sorter", ProblemKeywords = "duplicate files search find big files sort organizer", SolutionGuidance = "Locate duplicate or oversized files instantly using Filee Organizer.", RecommendedToolLabel = "Open Filee Search ➔", Category = "ADMIN", Icon = "🔍", TargetTag = "FileeOrganizer" },
            new() { Title = "GitHub Repo Vault & Tool Store", Subtitle = "Password protected — catalog, clone and manage enterprise GitHub repositories", Category = "ADMIN", Icon = "📦", TargetTag = "AdminRepoVault" },

            // Fast Instant Actions
            new()
            {
                Title = "Quick Fix: Flush DNS Resolver Cache",
                Subtitle = "Executes Clear-DnsClientCache to clear stale DNS lookups",
                ProblemKeywords = "dns cache flush internet site not loading erp",
                SolutionGuidance = "Click to flush Windows DNS client resolver cache immediately.",
                RecommendedToolLabel = "Execute Fix ➔",
                Category = "QUICK ACTION",
                Icon = "⚡",
                CustomAction = () =>
                {
                    ExecutePowerShellScript("Clear-DnsClientCache");
                    Log("[COMMAND PALETTE] DNS resolver cache flushed successfully.");
                    MessageBox.Show("✔ DNS Resolver Cache successfully flushed.", "DNS Flushed", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            },
            new()
            {
                Title = "Quick Fix: Purge Temp Directory & Recycle Bin",
                Subtitle = "Instantly clears user temp directory and empties Windows Recycle Bin",
                ProblemKeywords = "clean temp junk recycle bin disk space",
                SolutionGuidance = "Click to clean Windows %TEMP% and empty Recycle Bin immediately.",
                RecommendedToolLabel = "Execute Clean ➔",
                Category = "QUICK ACTION",
                Icon = "🧹",
                CustomAction = async () =>
                {
                    await Task.Run(() =>
                    {
                        try { CleanDirectory(System.IO.Path.GetTempPath()); } catch { }
                        try { SHEmptyRecycleBin(IntPtr.Zero, null!, 7); } catch { }
                    });
                    Log("[COMMAND PALETTE] Temp files and Recycle Bin purged.");
                    MessageBox.Show("✔ Temp directory and Recycle Bin purged.", "Junk Cleared", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            },
            new()
            {
                Title = "Check for Application Updates",
                Subtitle = $"Check for latest workstation updates (Installed: v{CurrentVersion})",
                ProblemKeywords = "update upgrade new version",
                SolutionGuidance = "Check Relay server for newer Admin/User workstation releases.",
                RecommendedToolLabel = "Check Now ➔",
                Category = "QUICK ACTION",
                Icon = "\U0001F504",
                CustomAction = async () => await CheckForAppUpdatesAsync(showPromptIfLatest: true)
            }
        };
    }
}
