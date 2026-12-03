using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private List<PaletteCommandItem> _paletteCommands = new();

    public void OpenCommandPalette()
    {
        InitializePaletteCommands();

        var dlg = new Window
        {
            Title = "SVLL Command Palette (Ctrl+K)",
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Width = 620,
            Height = 440,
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

        var txtSearch = new TextBox
        {
            FontSize = 14,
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
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "ESC", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle }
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
            string q = query.Trim().ToLowerInvariant();
            var matches = string.IsNullOrEmpty(q)
                ? _paletteCommands
                : _paletteCommands.Where(c =>
                    c.Title.ToLowerInvariant().Contains(q) ||
                    c.Subtitle.ToLowerInvariant().Contains(q) ||
                    c.Category.ToLowerInvariant().Contains(q)).ToList();

            foreach (var cmd in matches)
            {
                var itemGrid = new Grid { Margin = new Thickness(8, 4, 8, 4) };
                itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var cmdIcon = new TextBlock
                {
                    Text = cmd.Icon,
                    FontSize = 16,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(cmdIcon, 0);
                itemGrid.Children.Add(cmdIcon);

                var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textStack.Children.Add(new TextBlock
                {
                    Text = cmd.Title,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = TextDark
                });
                textStack.Children.Add(new TextBlock
                {
                    Text = cmd.Subtitle,
                    FontSize = 10,
                    Foreground = TextSubtle,
                    Margin = new Thickness(0, 1, 0, 0)
                });
                Grid.SetColumn(textStack, 1);
                itemGrid.Children.Add(textStack);

                var catBadge = new Border
                {
                    Background = BgCardAlt,
                    BorderBrush = BorderMuted,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2, 6, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = cmd.Category, FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle }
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

        txtSearch.TextChanged += (s, e) => RefreshList(txtSearch.Text);
        RefreshList("");

        void ExecuteSelected()
        {
            if (lbCommands.SelectedItem is ListBoxItem lbi && lbi.Tag is PaletteCommandItem selected)
            {
                dlg.Close();
                if (selected.CustomAction != null)
                {
                    selected.CustomAction.Invoke();
                }
                else if (!string.IsNullOrEmpty(selected.TargetTag))
                {
                    NavigateTo(selected.TargetTag);
                }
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
            Text = "↑↓ to navigate • ↵ Enter to execute • ESC to dismiss",
            FontSize = 10,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(footerHint, 0);
        footerGrid.Children.Add(footerHint);

        var svllTag = new TextBlock
        {
            Text = "Shree Vasu Logistics Limited",
            FontSize = 10,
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

        dlg.Loaded += (s, e) => txtSearch.Focus();
        dlg.ShowDialog();
    }

    private void InitializePaletteCommands()
    {
        if (_paletteCommands.Count > 0) return;

        _paletteCommands = new List<PaletteCommandItem>
        {
            // Core User & System Tools
            new() { Title = "1-Click RAM & CPU Turbo Booster", Subtitle = "Free memory working sets and speed up PC performance", Category = "OPTIMIZATION", Icon = "⚡", TargetTag = "TurboBooster" },
            new() { Title = "Drive Health Check (S.M.A.R.T.)", Subtitle = "Check SSD / HDD health and available storage space", Category = "STORAGE", Icon = "💾", TargetTag = "StorageSmart" },

            // Hub 1: Live Monitoring
            new() { Title = "Executive Telemetry Dashboard", Subtitle = "Live CPU, RAM, disk, health status and quick problem solvers", Category = "MONITORING", Icon = "📊", TargetTag = "Dashboard" },
            new() { Title = "Interactive Task Manager & Process Controller", Subtitle = "View running apps, memory usage, sort columns & end frozen tasks", Category = "MONITORING", Icon = "⚡", TargetTag = "TaskManager" },
            new() { Title = "Network Ping Watchdog", Subtitle = "Check live connectivity stability", Category = "MONITORING", Icon = "📶", TargetTag = "PingMonitor" },
            new() { Title = "ERP Connection Check", Subtitle = "Test connection response to logistics ERP portals", Category = "MONITORING", Icon = "🏢", TargetTag = "WmsLatency" },
            new() { Title = "Internet Speed & Bandwidth Test", Subtitle = "Measure download speed and network latency", Category = "MONITORING", Icon = "🚀", TargetTag = "SpeedTest" },

            // Hub 2: Network Support
            new() { Title = "IPConfig & Netsh Network Suite", Subtitle = "Network adapter diagnostics and quick connection reset", Category = "NETWORK", Icon = "📋", TargetTag = "NetshSuite" },
            new() { Title = "Network & DNS Profiles Switcher", Subtitle = "Switch between automatic DHCP and DNS speed presets", Category = "NETWORK", Icon = "🌐", TargetTag = "Network" },
            new() { Title = "Subnet IP Scanner", Subtitle = "Scan local subnet to check online devices", Category = "NETWORK", Icon = "🔍", TargetTag = "SubnetScanner" },
            new() { Title = "Wi-Fi Diagnostics", Subtitle = "Inspect Wi-Fi signal strength and saved wireless profiles", Category = "NETWORK", Icon = "📶", TargetTag = "Wifi" },
            new() { Title = "LAN File Shares", Subtitle = "View accessible shared folders on the local network", Category = "NETWORK", Icon = "📂", TargetTag = "LanShares" },

            // Hub 3: Speed & Cleanup
            new() { Title = "Disk Cleanup & Temp File Purge", Subtitle = "Safely clear temporary files and empty Recycle Bin", Category = "OPTIMIZATION", Icon = "🧹", TargetTag = "Cleanup" },
            new() { Title = "Storage Drive Optimization & TRIM", Subtitle = "Optimize SSD/HDD performance", Category = "OPTIMIZATION", Icon = "💾", TargetTag = "Disk" },
            new() { Title = "Windows Update Check & Settings", Subtitle = "Manage Windows update schedule and check status", Category = "OPTIMIZATION", Icon = "🔄", TargetTag = "WinUpdateConfig" },

            // Hub 4: Self-Service Diagnostics
            new() { Title = "Windows OS Repair (SFC & DISM)", Subtitle = "Check and repair corrupted Windows system files", Category = "DIAGNOSTICS", Icon = "🩺", TargetTag = "Repair" },
            new() { Title = "Print Spooler Fix & Queue Reset", Subtitle = "Restart printer spooler service and clear stuck print jobs", Category = "DIAGNOSTICS", Icon = "🖨️", TargetTag = "Printer" },
            new() { Title = "PC Health & Battery Diagnostics", Subtitle = "Check battery wear and overall workstation health", Category = "DIAGNOSTICS", Icon = "🔋", TargetTag = "Health" },
            new() { Title = "IT Remote Assistance Status", Subtitle = "Check remote support readiness or notify IT helpdesk", Category = "DIAGNOSTICS", Icon = "🛟", TargetTag = "RemoteClient" },
            new() { Title = "Create IT Support Bundle (ZIP)", Subtitle = "Package diagnostic info into a zip for IT helpdesk", Category = "DIAGNOSTICS", Icon = "📦", TargetTag = "SupportBundle" },

            // Helpdesk & Daily Help
            new() { Title = "Submit IT Helpdesk Complaint", Subtitle = "Log a new IT ticket with automatic diagnostics attached", Category = "HELPDESK", Icon = "📝", TargetTag = "SubmitComplaint" },
            new() { Title = "My Support Tickets", Subtitle = "Track open and resolved tickets for this workstation", Category = "HELPDESK", Icon = "📋", TargetTag = "MyTickets" },
            new() { Title = "AI IT Copilot", Subtitle = "Ask troubleshooting questions and get instant guided help", Category = "HELPDESK", Icon = "🤖", TargetTag = "AiComplaintBot" },
            new() { Title = "Daily PC & Network Solutions", Subtitle = "Browse easy self-service guides for common problems", Category = "HELP", Icon = "💡", TargetTag = "UserFixesGuide" },
            new() { Title = "Approved Software Store (WinGet)", Subtitle = "Search and install verified corporate applications", Category = "APPS", Icon = "📦", TargetTag = "WinGetSoftware" },
            new() { Title = "Fast LAN File Share", Subtitle = "Send or receive files quickly on local LAN", Category = "APPS", Icon = "⚡", TargetTag = "FastFileShare" },
            new() { Title = "Updates & About SVLL Workstation", Subtitle = "View app version and check for updates", Category = "SYSTEM", Icon = "ℹ️", TargetTag = "About" },

#if BUILD_ADMIN
            // Admin & Infrastructure Commands (Strictly Admin Edition Only)
            new() { Title = "Zero-Trust Process & Ransomware Shield", Subtitle = "Heuristic memory scanner, temp binary termination & hash lookup", Category = "SECURITY", Icon = "🛡️", TargetTag = "ProcessShield" },
            new() { Title = "CIS Windows Enterprise Security Hardening", Subtitle = "10 enterprise compliance benchmarks: UAC, SMBv1, LLMNR, Firewall", Category = "SECURITY", Icon = "⚡", TargetTag = "SecurityHardening" },
            new() { Title = "USB Endpoint DLP & Device Guardian", Subtitle = "Hardware mass storage lock, Read-Only enforcement & pen drive audit", Category = "SECURITY", Icon = "🔒", TargetTag = "UsbDlpGuardian" },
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
            new() { Title = "App Uninstaller & Nuclear Force Purge", Subtitle = "Bypass uninstall passwords, take ownership and wipe stubborn apps", Category = "DEPLOYMENT", Icon = "🗑️", TargetTag = "AppUninstaller" },
            new() { Title = "Local Users & Windows Vault Manager", Subtitle = "Audit local user accounts, reset passwords and query credential vault", Category = "SECURITY", Icon = "👤", TargetTag = "Users" },
#endif
            // Password-Protected CCTV & Admin Consoles (Available in both Admin & User Editions behind Admin Lock)
            new() { Title = "Fleet Device Management & Admin Console", Subtitle = "Password protected — live fleet monitor and 1-click AegisMesh remote control", Category = "ADMIN", Icon = "👑", TargetTag = "AdminCommandCenter" },
            new() { Title = "CCTV & NVR Camera Surveillance Monitor", Subtitle = "Password protected — live multi-view camera feeds across 46 NVRs/DVRs", Category = "ADMIN", Icon = "📹", TargetTag = "CctvNvrMonitor" },
            new() { Title = "Deep OS & System Repair Studio", Subtitle = "Password protected — DISM scan/restore, SFC scannow, Windows Update cache purge", Category = "ADMIN", Icon = "🩺", TargetTag = "AdminSystemRepairs" },
            new() { Title = "Roomy Storage & Drive Cleanup", Subtitle = "Password protected — disk space analyzer, cache purge, temp clean & space map", Category = "ADMIN", Icon = "🧹", TargetTag = "AdvanceDriveCleanup" },
            new() { Title = "Stirling-PDF Document Studio", Subtitle = "Password protected — merge, split, convert, encrypt, OCR and compress PDFs locally", Category = "ADMIN", Icon = "📄", TargetTag = "StirlingPdfStudio" },
            new() { Title = "Prism Turbo Download Manager", Subtitle = "Password protected — multi-threaded segmented download accelerator", Category = "ADMIN", Icon = "⚡", TargetTag = "PrismDownloader" },
            new() { Title = "The Book of Secret Knowledge & CLI Vault", Subtitle = "Password protected — 100+ curated sysadmin, security, network & forensic cheat sheets", Category = "ADMIN", Icon = "📖", TargetTag = "SecretKnowledgeVault" },
            new() { Title = "Filee Deep Search & Disk Organizer", Subtitle = "Password protected — duplicate file detector, large file hunter & type sorter", Category = "ADMIN", Icon = "🔍", TargetTag = "FileeOrganizer" },
            new() { Title = "GitHub Repo Vault & Tool Store", Subtitle = "Password protected — catalog, clone and manage enterprise GitHub repositories", Category = "ADMIN", Icon = "📦", TargetTag = "AdminRepoVault" },

            // Fast Instant Actions
            new() {
                Title = "Quick Action: Flush DNS Resolver Cache",
                Subtitle = "Executes Clear-DnsClientCache to clear stale DNS lookups",
                Category = "QUICK ACTION",
                Icon = "⚡",
                CustomAction = () =>
                {
                    ExecutePowerShellScript("Clear-DnsClientCache");
                    Log("[COMMAND PALETTE] DNS resolver cache flushed successfully.");
                    MessageBox.Show("✔ DNS Resolver Cache successfully flushed.", "DNS Flushed", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            },
            new() {
                Title = "Quick Action: Purge Temp Directory & Recycle Bin",
                Subtitle = "Instantly clears user temp directory and empties Windows Recycle Bin",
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
            new() {
                Title = "Quick Action: Check for Application Updates",
                Subtitle = $"Check for latest workstation updates (Installed: v{CurrentVersion})",
                Category = "QUICK ACTION",
                Icon = "\U0001F504",
                CustomAction = async () => await CheckForAppUpdatesAsync(showPromptIfLatest: true)
            }
        };
    }
}
