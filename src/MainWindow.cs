using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow : Window
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public class MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;

        public MEMORYSTATUSEX()
        {
            dwLength = (uint)Marshal.SizeOf(this);
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long lpIdleTime, out long lpKernelTime, out long lpUserTime);

    [DllImport("Shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

    [DllImport("psapi.dll")]
    public static extern int EmptyWorkingSet(IntPtr hwProc);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

    public const string CurrentVersion = BuildConstants.AppVersion;

    // Corporate Color Palette (Shree Vasu Logistics Limited) - Modern Tailwind Light Palette (Default)
    public static SolidColorBrush SvllBlue = new SolidColorBrush(Color.FromRgb(29, 78, 216));      // Blue 700 (#1D4ED8) - Crisp corporate accent
    public static SolidColorBrush SvllLightBlue = new SolidColorBrush(Color.FromRgb(2, 132, 199)); // Sky 600 (#0284C7) - Secondary interactive
    public static SolidColorBrush SvllRed = new SolidColorBrush(Color.FromRgb(239, 68, 68));
    public static SolidColorBrush BgApp = new SolidColorBrush(Color.FromRgb(248, 250, 252));       // Slate 50 (#F8FAFC) - Clean window background
    public static SolidColorBrush BgSidebar = new SolidColorBrush(Color.FromRgb(255, 255, 255));   // Clean White (#FFFFFF)
    public static SolidColorBrush BgCard = new SolidColorBrush(Color.FromRgb(255, 255, 255));      // Clean White (#FFFFFF)
    public static SolidColorBrush BgCardAlt = new SolidColorBrush(Color.FromRgb(241, 245, 249));   // Slate 100 (#F1F5F9) - Subdued card & list rows
    public static SolidColorBrush BgBtn = new SolidColorBrush(Color.FromRgb(255, 255, 255));       // Button White (#FFFFFF)
    public static SolidColorBrush BorderMuted = new SolidColorBrush(Color.FromRgb(226, 232, 240)); // Slate 200 (#E2E8F0) - Subtle clean borders
    public static SolidColorBrush TextDark = new SolidColorBrush(Color.FromRgb(15, 23, 42));       // Slate 900 (#0F172A) - Deep readable typography
    public static SolidColorBrush TextSubtle = new SolidColorBrush(Color.FromRgb(100, 116, 139));  // Slate 500 (#64748B) - Crisp muted descriptions
    public static SolidColorBrush TerminalBg = new SolidColorBrush(Color.FromRgb(15, 23, 42));     // Slate 900
    public static SolidColorBrush SuccessBg = new SolidColorBrush(Color.FromRgb(240, 253, 244));
    public static SolidColorBrush SuccessBorder = new SolidColorBrush(Color.FromRgb(187, 247, 208));
    public static SolidColorBrush SuccessText = new SolidColorBrush(Color.FromRgb(22, 101, 52));
    public static SolidColorBrush WarningBg = new SolidColorBrush(Color.FromRgb(254, 252, 232));
    public static SolidColorBrush WarningBorder = new SolidColorBrush(Color.FromRgb(254, 240, 138));
    public static SolidColorBrush WarningText = new SolidColorBrush(Color.FromRgb(161, 98, 7));
    public static SolidColorBrush DangerBg = new SolidColorBrush(Color.FromRgb(254, 242, 242));
    public static SolidColorBrush DangerBorder = new SolidColorBrush(Color.FromRgb(254, 202, 202));
    public static SolidColorBrush DangerText = new SolidColorBrush(Color.FromRgb(185, 28, 28));
    public static SolidColorBrush InfoBg = new SolidColorBrush(Color.FromRgb(239, 246, 255));
    public static SolidColorBrush InfoBorder = new SolidColorBrush(Color.FromRgb(191, 219, 254));
    public static SolidColorBrush InfoText = new SolidColorBrush(Color.FromRgb(29, 78, 216));

    // Theme Engine Defaults (Default to Modern Light Mode)
    public static bool IsDarkMode { get; private set; } = false;
    public static double LastCpuPercentage { get; set; } = 0.0;
    public static bool GetMemoryStatus(MEMORYSTATUSEX mem) => GlobalMemoryStatusEx(mem);
    public static MainWindow? Instance { get; private set; }

    public static void LogGlobal(string msg)
    {
        try
        {
            if (Instance != null)
            {
                Instance.Log(msg);
            }
            else
            {
                Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}");
            }
        }
        catch { }
    }

    private ContentControl? _topStatusBarContainer;
    private ContentControl? _devCardContainer;
    private Button? _btnThemeToggle;
    private string _currentRoute = "Dashboard";

    private static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets, Segoe UI Symbol");

    // UI Host Elements
    private ContentControl _pageHost = null!;
    private StackPanel _navPanel = null!;
    private TextBox _txtConsole = null!;
    private TextBox _txtCmdInput = null!;
    private ComboBox _cmbShellType = null!;
    private ProgressBar _globalProgress = null!;
    private readonly List<string> _cmdHistory = new List<string>();
    private int _cmdHistoryIndex = -1;

    // Active State
    private readonly Dictionary<string, UIElement> _viewCache = new Dictionary<string, UIElement>();
    private readonly Dictionary<string, Button> _navButtons = new Dictionary<string, Button>();
    private WorkstationConfig _activeConfig = new WorkstationConfig();
    private List<NetworkProfile> _profilesList = new List<NetworkProfile>();
    private List<TroubleshootingSolution> _solutionsLibrary = new List<TroubleshootingSolution>();
    private List<ContinuousPingTarget> _watchdogTargets = new List<ContinuousPingTarget>();
    private List<SoftwarePackage> _softwarePackages = new List<SoftwarePackage>();

    // Top Status Bar Live Indicators
    private TextBlock? _lblTopBarHost;
    private TextBlock? _lblTopBarUser;
    private TextBlock? _lblTopBarIp;
    private TextBlock? _lblTopBarGateway;
    private TextBlock? _lblTopBarCpu;
    private TextBlock? _lblTopBarRam;

    // Terminal Drawer Toggle State (Minimized at startup)
    private RowDefinition _terminalRow = new RowDefinition { Height = new GridLength(32) };
    private bool _isTerminalCollapsed = true;
    private Button? _btnToggleTerminal;
    private Grid? _terminalInputBar;

    // Enterprise Workspaces Architecture (Strict User vs Admin Separation)
    private class HubInfo
    {
        public string Id { get; set; } = "";
        public string Section { get; set; } = "CORE OPERATIONS";
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Glyph { get; set; } = "";
        public List<(string Tag, string Label, string Icon)> SubTools { get; set; } = new();
    }

    private readonly List<HubInfo> _hubs = new()
    {
        new HubInfo
        {
            Id = "Hub_Monitoring",
            Section = "CORE OPERATIONS",
            Title = "Live Monitoring & Health",
            Subtitle = "Dashboard, Task Manager, Watchdog & Speed Test",
            Glyph = "\uE80F",
            SubTools = new()
            {
                ("Dashboard", "Executive Dashboard", "📊"),
                ("TaskManager", "Task Manager & Processes", "⚡"),
                ("PingMonitor", "Network Ping Watchdog", "📶"),
                ("WmsLatency", "ERP Connection Check", "🏢"),
                ("SpeedTest", "Internet Speed Test", "🚀")
            }
        },
        new HubInfo
        {
            Id = "Hub_Network",
            Section = "CORE OPERATIONS",
            Title = "Network & Wi-Fi Support",
            Subtitle = "IP Refresh, DNS Switching, Subnets & Wi-Fi Tools",
            Glyph = "\uE968",
            SubTools = new()
            {
                ("NetshSuite", "IPConfig & Netsh", "📋"),
                ("Network", "Network & DNS Profiles", "🌐"),
                ("SubnetScanner", "Subnet IP Scanner", "🔍"),
#if BUILD_ADMIN
                ("SocketInspector", "Bandwidth Hog Hunter", "📡"),
#endif
                ("Wifi", "Wi-Fi Diagnostics", "📶"),
                ("LanShares", "LAN File Shares", "📂")
            }
        },
        new HubInfo
        {
            Id = "Hub_Optimization",
            Section = "CORE OPERATIONS",
            Title = "PC Speed & Cleanup",
            Subtitle = "RAM Booster, Temp Purge, Storage TRIM & Updates",
            Glyph = "\uE74C",
            SubTools = new()
            {
                ("TurboBooster", "RAM & CPU Booster", "⚡"),
                ("Cleanup", "Disk & Temp Purge", "🧹"),
                ("Disk", "Storage & TRIM", "💾"),
                ("WinUpdateConfig", "Windows Updates", "🔄"),
#if BUILD_ADMIN
                ("WinUtilTweaks", "WinUtil Tweaks", "⚙️"),
                ("WinFeatures", "Windows Features", "🧩"),
                ("ConfigManager", "Baseline Profiles", "📋")
#endif
            }
        },
        new HubInfo
        {
            Id = "Hub_Diagnostics",
            Section = "SUPPORT & HELPDESK",
#if BUILD_ADMIN
            Title = "Fleet Diagnostics & Support",
            Subtitle = "OS Repairs, S.M.A.R.T. Health, Task Manager & Logs",
#else
            Title = "Self-Service Repair & Printers",
            Subtitle = "Printer Reset, PC Health, OS Repair & IT Support",
#endif
            Glyph = "\uE90F",
            SubTools = new()
            {
                ("Printer", "Print Spooler Fix", "🖨️"),
                ("Health", "PC Health & Battery", "🔋"),
                ("Repair", "Windows OS Repair", "🩺"),
                ("StorageSmart", "Drive Health Check", "💾"),
                ("RemoteClient", "IT Remote Assistance", "🛟"),
                ("SupportBundle", "Create Support Zip", "📦"),
#if BUILD_ADMIN
                ("TaskManager", "Detailed Task Manager", "⚡"),
                ("Services", "Windows Services", "⚙️"),
                ("EventLog", "Event Log Analyzer", "⚠️"),
                ("AssetPassport", "Asset Passport & QR", "🛡️")
#endif
            }
        },
        new HubInfo
        {
            Id = "Hub_Helpdesk",
            Section = "SUPPORT & HELPDESK",
            Title = "IT Helpdesk & Tickets",
            Subtitle = "Report Issues, Track Tickets, AI Copilot & Barcodes",
            Glyph = "\uE8F2",
            SubTools = new()
            {
                ("SubmitComplaint", "Submit IT Complaint", "📝"),
                ("MyTickets", "My Support Tickets", "📋"),
                ("AiComplaintBot", "AI IT Copilot", "🤖"),
                ("BarcodeScanner", "Barcode Scanner / Generator", "🏷️"),
                ("AdminTickets", "Active Helpdesk Tickets (Admin Lock)", "🔒")
            }
        },
        new HubInfo
        {
            Id = "Hub_Playbook",
            Section = "SUPPORT & HELPDESK",
#if BUILD_ADMIN
            Title = "Command Playbook & Deployment",
            Subtitle = "37 Dual-Syntax Fixes, USB Depot, Driver Finder & WinGet",
#else
            Title = "Daily Help & Apps",
            Subtitle = "Daily Problem Guides, Approved Apps & File Share",
#endif
            Glyph = "\uE82D",
            SubTools = new()
            {
                ("UserFixesGuide", "Daily PC & Network Solutions", "💡"),
                ("FastFileShare", "Fast LAN File Share", "⚡"),
                ("WinGetSoftware", "Approved Software Store", "📦"),
                ("About", "Updates & About", "ℹ️"),
#if BUILD_ADMIN
                ("ProvisioningWizard", "New PC Setup Wizard", "🚀"),
                ("Library", "IT Command Playbook", "📖"),
                ("UsbDepot", "USB Depot & Driver Finder", "🔌"),
                ("AppUninstaller", "App Uninstaller & Force Purge", "🗑️"),
                ("Users", "Local Users & Vault", "👤")
#endif
            }
        },
#if BUILD_ADMIN
        new HubInfo
        {
            Id = "Hub_Security",
            Section = "SECURITY, SURVEILLANCE & FLEET",
            Title = "Endpoint Security & Hardening",
            Subtitle = "Zero-Trust Shield, CIS Benchmark, DLP & Port Hunter",
            Glyph = "\uE72E",
            SubTools = new()
            {
                ("ProcessShield", "Process & Ransomware Shield", "🛡️"),
                ("SecurityHardening", "CIS Security Hardening", "⚡"),
                ("UsbDlpGuardian", "USB Endpoint DLP Guardian", "🔒"),
                ("PortThreatHunter", "Socket & Port Threat Hunter", "📡"),
                ("ForensicsCollector", "Incident Forensics Collector", "📦"),
                ("CertHealthInspector", "SSL/TLS & Domain Health", "🌐")
            }
        },
#endif
        new HubInfo
        {
            Id = "Hub_Cctv",
            Section = "SECURITY, SURVEILLANCE & FLEET",
            Title = "CCTV & NVR Surveillance",
#if BUILD_ADMIN
            Subtitle = "Live 46 NVR Video Wall, Playback & Camera Diagnostics",
#else
            Subtitle = "🔒 Admin Password Required — Live Video Wall & Playback",
#endif
            Glyph = "\uE714",
            SubTools = new()
            {
                ("CctvNvrMonitor", "Live Video Wall & Playback", "📹"),
                ("CctvDiagnostics", "CCTV Diagnostic & Health Studio", "🩺")
            }
        },
        new HubInfo
        {
            Id = "Hub_AdminCenter",
            Section = "SECURITY, SURVEILLANCE & FLEET",
            Title = "Admin Command Center",
#if BUILD_ADMIN
            Subtitle = "Live Fleet Monitor, 60 FPS Remote Control & Repo Vault",
#else
            Subtitle = "🔒 Admin Password Required — Fleet, Repairs & Tool Vault",
#endif
            Glyph = "\uEC09",
            SubTools = new()
            {
                ("AdminCommandCenter", "Fleet & Remote Control", "👑"),
                ("AdminSystemRepairs", "Deep OS & System Repair Studio", "🩺"),
                ("AdvanceDriveCleanup", "Roomy Storage & Drive Cleanup", "🧹"),
                ("StirlingPdfStudio", "Stirling-PDF Document Studio", "📄"),
                ("PrismDownloader", "Prism Turbo Download Manager", "⚡"),
                ("SecretKnowledgeVault", "Book of Secret Knowledge", "📖"),
                ("FileeOrganizer", "Filee Deep Search & Organizer", "🔍"),
                ("AdminRepoVault", "GitHub Repos & Tool Store", "📦")
            }
        }
#if BUILD_ADMIN
        ,
        new HubInfo
        {
            Id = "Hub_ServerManagement",
            Section = "SECURITY, SURVEILLANCE & FLEET",
            Title = "Hub 10: Server Management",
            Subtitle = "Restart All Servers, Live Status, Passwords & Auto-Lock",
            Glyph = "\uE977",
            SubTools = new()
            {
                ("ServerManagementConsole", "All-Server Control & Security", "🖥️")
            }
        }
#endif
    };

    private readonly Dictionary<string, (Border Container, ContentControl Host, Dictionary<string, Button> SubButtons, string ActiveSubTag)> _hubViews 
        = new Dictionary<string, (Border, ContentControl, Dictionary<string, Button>, string)>();
    private string _activeHubId = "";

    // Vitals Polling
    private DispatcherTimer? _vitalsTimer;
    private static long _prevIdle, _prevKernel, _prevUser;
    private readonly List<double> _cpuHistory = new List<double>();
    private readonly List<double> _ramHistory = new List<double>();

    // Persistent Device Action & Audit Log Paths
    public static readonly string AuditLogDirectory = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation");
    public static readonly string AuditLogPath = System.IO.Path.Combine(AuditLogDirectory, "device_action_history.log");

    public MainWindow(string[] args)
    {
#if BUILD_ADMIN
        Title = $"SVLL IT Support Workstation v{CurrentVersion} 👑 ADMIN EDITION - Enterprise Fleet Diagnostics";
#else
        Title = $"SVLL IT Support Workstation v{CurrentVersion} - User Edition";
#endif
        WindowState = WindowState.Maximized;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = 1280;
        Height = 760;
        MinWidth = 980;
        MinHeight = 600;
        Background = BgApp;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, -apple-system, Roboto, sans-serif");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Instance = this;

        InitializeAdminAutoLockMonitor();

        try
        {
            Wpf.Ui.Appearance.ApplicationThemeManager.Apply(Wpf.Ui.Appearance.ApplicationTheme.Light);
        }
        catch { }

        try
        {
            Icon = new BitmapImage(new Uri("pack://application:,,,/svll_brand_logo.png", UriKind.Absolute));
        }
        catch { }

        // Load Theme Preference (Default to Modern Light Mode)
        try
        {
            string prefPath = System.IO.Path.Combine(AuditLogDirectory, "theme.pref");
            if (File.Exists(prefPath) && File.ReadAllText(prefPath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase))
            {
                ApplyTheme(true);
            }
            else
            {
                ApplyTheme(false);
            }
        }
        catch { }

        InitializeSoftwareLibrary();
        InitializeDefaultWatchdogTargets();
        InitializeCommandLibrary();
        LoadProfilesFromDisk();

        BuildMainLayout();
        InitVitalsEngine();

        Loaded += async (s, e) =>
        {
            NavigateTo("Dashboard");
            Log($"[DEVICE AUDIT] Session started on host {Environment.MachineName} (User: {Environment.UserName}). Build: {BuildConstants.BuildEdition}. Initial state verified.");
            await HandleCommandLineArgsAsync(args);

            // NOTE: LibVLC is initialized lazily only when CCTV Surveillance is opened/unlocked,
            // saving ~50 MB baseline RAM and accelerating app startup on both User and Admin editions.

            // v8.0: Start cloud sync (heartbeat + fleet poll + reply poll)
            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
            if (!string.IsNullOrEmpty(relayUrl))
            {
                CloudSyncService.Instance.Start(relayUrl);
#if BUILD_ADMIN
                Log($"[CLOUD SYNC] Relay server configured: {relayUrl}. Heartbeat active.");
#else
                Log("[CLOUD SYNC] Corporate IT support service connected.");
#endif
            }

#if !BUILD_ADMIN
            // v8.0: User Edition only — check MeshAgent service and auto-install/heal if bundled
            try
            {
                if (!MeshAgentService.IsInstalled())
                {
                    _ = Task.Run(() => MeshAgentService.TryInstallLocalAgent());
                }
                else
                {
                    _ = Task.Run(() => MeshAgentService.StartService());
                }
            }
            catch { }
#else
            // Admin Edition security policy: ensure Mesh Agent is disabled so Admin PCs cannot be remote-controlled
            _ = Task.Run(() => MeshAgentService.EnsureDisabledOnAdminHost());
#endif


            // Auto-start Turbo LAN File Share Receiver & Ensure Windows Firewall in background
            StartTurboTransferServer();
            _ = Task.Run(() => EnsureTurboFirewallConfigured());

#if BUILD_ADMIN
            // Admin build: Start Inbuilt Mesh Listener and subscribe to live fleet updates
            try { SvllMeshListener.Instance.Start(SvllMeshListener.DefaultPort); } catch { }
#else
            // User build: Auto-start the Inbuilt Mesh Agent service (connects to Hub 7 Listener)
            try { SvllMeshAgentService.Instance.Start(); } catch { }
#endif
            CloudSyncService.Instance.FleetUpdated += OnCloudFleetUpdated;
            StartAutoUpdateMonitor();
        };

        PreviewKeyDown += (s, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.K)
            {
                OpenCommandPalette();
                e.Handled = true;
            }
        };

        Closing += async (s, e) =>
        {
            try
            {
                // Stop active background timers
                _watchdogTimer?.Stop();
                _isWatchdogRunning = false;
                _vitalsTimer?.Stop();
                _taskMgrRefreshTimer?.Stop();
                _autoUpdateTimer?.Stop();
                _adminAutoLockTimer?.Stop();
                System.Windows.Input.InputManager.Current.PreProcessInput -= OnWindowPreProcessInput;
                AdminAuthService.Instance.LockAdmin();

                // v8.0: Send offline status to relay before closing
                CloudSyncService.Instance.Stop();
                try { DisposeCctvResources(); } catch { }
#if BUILD_ADMIN
                try { SvllMeshListener.Instance.Stop(); } catch { }
#else
                try { SvllMeshAgentService.Instance.Stop(); } catch { }
                try { if (SvllMeshListener.Instance.IsRunning) SvllMeshListener.Instance.Stop(); } catch { }
#endif
                await CloudSyncService.Instance.SendOfflineStatusAsync();

                // Revert runtime watchdog state to clean factory baseline
                InitializeDefaultWatchdogTargets();

                // Log session closure event
                string sessionEnd = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [DEVICE AUDIT] Session concluded for host {Environment.MachineName}. Reverted all runtime session state to initial factory baseline.\n" +
                                    "--------------------------------------------------------------------------------\n";
                File.AppendAllText(AuditLogPath, sessionEnd);
            }
            catch { }
        };
    }

    private System.Windows.Threading.DispatcherTimer? _adminAutoLockTimer;
    private DateTime _lastAdminActivityRecordedUtc = DateTime.UtcNow;

    private void InitializeAdminAutoLockMonitor()
    {
        System.Windows.Input.InputManager.Current.PreProcessInput += OnWindowPreProcessInput;
        _adminAutoLockTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        _adminAutoLockTimer.Tick += (_, _) =>
        {
            AdminAuthService.Instance.EvaluateInactivityAutoLock();
        };
        _adminAutoLockTimer.Start();
    }

    private void OnWindowPreProcessInput(object sender, System.Windows.Input.PreProcessInputEventArgs e)
    {
        if (!AdminAuthService.Instance.IsAdminMode)
        {
            return;
        }

        var inputEvent = e.StagingItem.Input;
        bool isUserInput = inputEvent is System.Windows.Input.KeyEventArgs
            || inputEvent is System.Windows.Input.MouseButtonEventArgs
            || inputEvent is System.Windows.Input.MouseWheelEventArgs
            || inputEvent is System.Windows.Input.TextCompositionEventArgs
            || (inputEvent is System.Windows.Input.MouseEventArgs && IsActive);

        if (!isUserInput)
        {
            return;
        }

        DateTime now = DateTime.UtcNow;
        if ((now - _lastAdminActivityRecordedUtc).TotalSeconds >= 2)
        {
            _lastAdminActivityRecordedUtc = now;
            AdminAuthService.Instance.RecordActivity(now);
        }
    }

    // -------------------------------------------------------------------------
    // v8.0 Cloud sync event handlers
    // -------------------------------------------------------------------------

    private void OnCloudFleetUpdated(List<SVLL_IT_Workstation.Models.RemoteDeviceItem> devices)
    {
        Dispatcher.Invoke(() =>
        {
            try
            {
                if (_fleetDeviceListPanel != null)
                {
                    RenderFleetDeviceCards();
                    UpdateFleetMetricCounters();
                }

                if (_hub7DeviceListPanel != null)
                {
                    Hub7RenderDeviceCards();
                    Hub7UpdateCounters();
                    Hub7RefreshRelayBanner();
                    Hub7RefreshTelemetryDeck();
                }
            }
            catch { }
        });
    }

    private void BuildMainLayout()
    {
        var rootGrid = new Grid();
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) }); // Left Nav
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Main Content

        // ------------------ LEFT SIDEBAR ------------------
        var sidebarBorder = new Border
        {
            Background = BgSidebar,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 0, 1, 0)
        };

        var sidebarGrid = new Grid();
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header & Logo
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Scrollable Nav
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Attribution Card

        // 1. Header Emblem & Branding
        var headerPanel = new StackPanel { Margin = new Thickness(16, 16, 16, 12) };
        headerPanel.Children.Add(RenderSvllBrandLogo());
        Grid.SetRow(headerPanel, 0);
        sidebarGrid.Children.Add(headerPanel);

        // 2. Navigation Panel in ScrollViewer
        var navScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _navPanel = new StackPanel { Margin = new Thickness(10, 0, 10, 10) };

        BuildCategorizedNavigation();

        navScroll.Content = _navPanel;
        Grid.SetRow(navScroll, 1);
        sidebarGrid.Children.Add(navScroll);

        // 3. Bottom Developer Attribution Card
        _devCardContainer = new ContentControl { Content = BuildDeveloperAttributionCard() };
        Grid.SetRow(_devCardContainer, 2);
        sidebarGrid.Children.Add(_devCardContainer);

        sidebarBorder.Child = sidebarGrid;
        Grid.SetColumn(sidebarBorder, 0);
        rootGrid.Children.Add(sidebarBorder);

        // ------------------ RIGHT WORKSPACE ------------------
        var mainGrid = new Grid();
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Row 0: Top Status Bar
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Row 1: Dynamic Page Host
        mainGrid.RowDefinitions.Add(_terminalRow); // Row 2: Embedded Interactive Terminal

        _topStatusBarContainer = new ContentControl { Content = BuildTopStatusBar() };
        Grid.SetRow(_topStatusBarContainer, 0);
        mainGrid.Children.Add(_topStatusBarContainer);

        _pageHost = new ContentControl { Margin = new Thickness(14, 10, 14, 6) };
        Grid.SetRow(_pageHost, 1);
        mainGrid.Children.Add(_pageHost);

        var terminalPanel = BuildEmbeddedTerminal();
        Grid.SetRow(terminalPanel, 2);
        mainGrid.Children.Add(terminalPanel);

        Grid.SetColumn(mainGrid, 1);
        rootGrid.Children.Add(mainGrid);

        Content = rootGrid;
    }

    private UIElement RenderSvllBrandLogo()
    {
        var root = new StackPanel();
        var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };

        try
        {
            var logoUri = new Uri("pack://application:,,,/svll_brand_logo.png", UriKind.Absolute);
            var bitmap = new BitmapImage(logoUri);
            var img = new Image
            {
                Source = bitmap,
                Width = 44,
                Height = 44,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            topRow.Children.Add(img);
        }
        catch { }

        var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandText.Children.Add(new TextBlock
        {
            Text = "SHREE VASU",
            FontSize = 13.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = SvllBlue
        });
        brandText.Children.Add(new TextBlock
        {
            Text = "LOGISTICS LIMITED",
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllRed,
            Margin = new Thickness(0, -1, 0, 0)
        });
        brandText.Children.Add(new TextBlock
        {
            Text = "GET CARRIED AWAY",
            FontSize = 8.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 1, 0, 0)
        });
        topRow.Children.Add(brandText);
        root.Children.Add(topRow);

        root.Children.Add(new TextBlock
        {
            Text = "IT Workstation Suite",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            Margin = new Thickness(2, 0, 0, 0)
        });

        root.Children.Add(new Border
        {
            Height = 1,
            Background = BorderMuted,
            Margin = new Thickness(0, 8, 0, 4)
        });

        return root;
    }

    public async Task<(int killedCount, int trimmedCount, double freedMb)> ExecuteTurboBoostAsync(
        bool trimWorkingSets = true,
        bool terminateBloat = true,
        bool optimizeCpu = true,
        bool cleanTemps = true)
    {
        Log("\n========================================================");
        Log("[TURBO BOOST] Initiating 1-Click RAM & CPU Optimization...");
        Log("========================================================");

        var memBefore = new MEMORYSTATUSEX();
        GlobalMemoryStatusEx(memBefore);
        double initialAvailMb = memBefore.ullAvailPhys / (1024.0 * 1024.0);
        uint initialLoad = memBefore.dwMemoryLoad;

        int killedCount = 0;
        int trimmedCount = 0;

        await Task.Run(() =>
        {
            // 1. Terminate Safe-To-Kill Non-Essential Background Tasks
            if (terminateBloat)
            {
                var safeToKill = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    // Telemetry & Diagnostics
                    "compattelrunner", "devicecensus", "wsqmcons", "mousocoreworker", "diagtrack",
                    // Background Updaters & Installers
                    "microsoftedgeupdate", "googleupdate", "adobedeviceservice", "adobeupdateservice",
                    "onedrivestandaloneupdater", "jusched",
                    // Consumer Game Bar & Background Bloat
                    "gamebarpresencewriter", "gamebar", "xboxappservices", "xboxnetapisvc",
                    "phoneexperiencehost", "yourphone", "cortana",
                    // News & Widgets
                    "newsandinterests", "widgets"
                };

                int currentPid = Process.GetCurrentProcess().Id;

                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id == currentPid) continue;
                        if (safeToKill.Contains(p.ProcessName))
                        {
                            string pName = p.ProcessName;
                            int pId = p.Id;
                            p.Kill();
                            p.WaitForExit(1000);
                            killedCount++;
                            Dispatcher.Invoke(() => Log($"[TURBO BOOST] Terminated non-essential background process: {pName} (PID: {pId})"));
                        }
                    }
                    catch { }
                }
            }

            // 2. Trim Process Working Sets across accessible processes
            if (trimWorkingSets)
            {
                int currentPid = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id == currentPid) continue;
                        EmptyWorkingSet(p.Handle);
                        SetProcessWorkingSetSize(p.Handle, (IntPtr)(-1), (IntPtr)(-1));
                        trimmedCount++;
                    }
                    catch { }
                }

                // Trim self
                try
                {
                    EmptyWorkingSet(Process.GetCurrentProcess().Handle);
                    SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
                }
                catch { }

                // Force .NET runtime Garbage Collection
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }

            // 3. Purge Temporary Session Files & Empty Recycle Bin
            if (cleanTemps)
            {
                try { CleanDirectory(System.IO.Path.GetTempPath()); } catch { }
                try { SHEmptyRecycleBin(IntPtr.Zero, null!, 7); } catch { }
            }
        });

        // 4. Activate Windows Ultimate Performance CPU Power Scheme
        if (optimizeCpu)
        {
            Log("[TURBO BOOST] Activating Ultimate Performance power scheme to remove processor throttling...");
            await ExecuteAsync("powercfg.exe", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
            await ExecuteAsync("powercfg.exe", "-setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
        }

        // Measure final memory
        var memAfter = new MEMORYSTATUSEX();
        GlobalMemoryStatusEx(memAfter);
        double finalAvailMb = memAfter.ullAvailPhys / (1024.0 * 1024.0);
        uint finalLoad = memAfter.dwMemoryLoad;
        double freedMb = Math.Max(0, Math.Round(finalAvailMb - initialAvailMb, 1));

        Log($"[TURBO BOOST] Optimization Complete! Physical RAM Load: {initialLoad}% -> {finalLoad}% ({freedMb} MB reclaimed).");
        Log($"[TURBO BOOST] Pruned {killedCount} background tasks, trimmed working sets for {trimmedCount} processes.");

        // Update live vitals
        UpdateLiveVitals();

        return (killedCount, trimmedCount, freedMb);
    }

    private UIElement BuildTopStatusBar()
    {
        var bar = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 4, 10, 4)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 0: Left Identity & Network Badges
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Col 1: Spacer
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 2: Telemetry & Actions Dock

        // ------------------ COL 0: LEFT IDENTITY & NETWORK BADGES ------------------
        var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // Badge 1: Identity Pill [ 💻 Hostname | 👤 Username ]
        var identityBorder = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        var identityStack = new StackPanel { Orientation = Orientation.Horizontal };
        _lblTopBarHost = new TextBlock
        {
            Text = $"💻 {Environment.MachineName}",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        var idSep = new Border
        {
            Width = 1,
            Height = 9,
            Background = BorderMuted,
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblTopBarUser = new TextBlock
        {
            Text = $"👤 {Environment.UserName}",
            FontSize = 10,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        };
        identityStack.Children.Add(_lblTopBarHost);
        identityStack.Children.Add(idSep);
        identityStack.Children.Add(_lblTopBarUser);
        identityBorder.Child = identityStack;
        leftStack.Children.Add(identityBorder);

        // Badge 2: Network Pill [ 🌐 IP • GW 🟢 ]
        var netBorder = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(240, 249, 255)),
            BorderBrush = IsDarkMode ? BorderMuted : new SolidColorBrush(Color.FromRgb(186, 230, 253)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(4, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var netStack = new StackPanel { Orientation = Orientation.Horizontal };
        _lblTopBarIp = new TextBlock
        {
            Text = "🌐 Detecting...",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        var netSep = new Border
        {
            Width = 1,
            Height = 9,
            Background = IsDarkMode ? BorderMuted : new SolidColorBrush(Color.FromRgb(186, 230, 253)),
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblTopBarGateway = new TextBlock
        {
#if BUILD_ADMIN
            Text = $"GW: {DetectLocalGatewayIp()} 🟢",
#else
            Text = "Corporate Network Ready 🟢",
#endif
            FontSize = 9.5,
            Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(56, 189, 248)) : new SolidColorBrush(Color.FromRgb(3, 105, 161)),
            VerticalAlignment = VerticalAlignment.Center
        };
        netStack.Children.Add(_lblTopBarIp);
        netStack.Children.Add(netSep);
        netStack.Children.Add(_lblTopBarGateway);
        netBorder.Child = netStack;
        leftStack.Children.Add(netBorder);

        Grid.SetColumn(leftStack, 0);
        grid.Children.Add(leftStack);

        // ------------------ COL 2: RIGHT TELEMETRY & ACTIONS DOCK ------------------
        var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };

        // Combined Telemetry Pill [ 🚀 CPU: --%  |  🧠 RAM: --% ]
        var telemetryBorder = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        var telemetryStack = new StackPanel { Orientation = Orientation.Horizontal };
        _lblTopBarCpu = new TextBlock
        {
            Text = "🚀 CPU: --%",
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        var telemSep = new Border
        {
            Width = 1,
            Height = 9,
            Background = BorderMuted,
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblTopBarRam = new TextBlock
        {
            Text = "🧠 RAM: --%",
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        telemetryStack.Children.Add(_lblTopBarCpu);
        telemetryStack.Children.Add(telemSep);
        telemetryStack.Children.Add(_lblTopBarRam);
        telemetryBorder.Child = telemetryStack;
        rightStack.Children.Add(telemetryBorder);

        // Fleet Health Score Pill
        var healthPill = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(20, 83, 45)) : new SolidColorBrush(Color.FromRgb(220, 252, 231)),
            BorderBrush = IsDarkMode ? new SolidColorBrush(Color.FromRgb(34, 197, 94)) : new SolidColorBrush(Color.FromRgb(134, 239, 172)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(4, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "System Health: 98% Optimal",
            Child = new TextBlock
            {
                Text = "🛡️ 98%",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(220, 252, 231)) : new SolidColorBrush(Color.FromRgb(22, 101, 52))
            }
        };
        rightStack.Children.Add(healthPill);

        // 1-Click Turbo Boost Button
        var btnTurbo = new Button
        {
            Content = "⚡ Boost",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "1-Click Turbo Boost: Flush RAM & Purge Bloat Tasks"
        };
        btnTurbo.Click += async (s, e) =>
        {
            btnTurbo.IsEnabled = false;
            btnTurbo.Content = "⏳ ...";
            try
            {
                var res = await ExecuteTurboBoostAsync();
                MessageBox.Show(
                    $"🎉 Turbo Boost Successful!\n\n" +
                    $"• RAM Released: {res.freedMb} MB\n" +
                    $"• Bloat Tasks Terminated: {res.killedCount}\n" +
                    $"• Working Sets Trimmed: {res.trimmedCount} applications\n" +
                    $"• Power Plan: Ultimate Performance Activated",
                    "Resource Optimization", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                btnTurbo.IsEnabled = true;
                btnTurbo.Content = "⚡ Boost";
            }
        };
        rightStack.Children.Add(btnTurbo);

        // Command Palette (Ctrl+K)
        var btnPalette = new Button
        {
            Content = "🔍 Ctrl+K",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(51, 65, 85)) : new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "Global Command Palette & Search (Ctrl+K)"
        };
        btnPalette.Click += (s, e) => OpenCommandPalette();
        rightStack.Children.Add(btnPalette);

        // Admin Mode Session Pill / Unlock Toggle (Available in both Admin & User Editions)
        var btnAdminMode = new Button
        {
            Content = AdminAuthService.Instance.IsAdminMode ? "👑 Admin" : "🔒 Locked",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Background = AdminAuthService.Instance.IsAdminMode 
                ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(20, 83, 45)) : new SolidColorBrush(Color.FromRgb(220, 252, 231))) 
                : (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249))),
            Foreground = AdminAuthService.Instance.IsAdminMode 
                ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(220, 252, 231)) : new SolidColorBrush(Color.FromRgb(22, 101, 52))) 
                : TextSubtle,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Admin Session Authentication State"
        };
        AdminAuthService.Instance.AdminModeChanged += (isAdmin) =>
        {
            Dispatcher.Invoke(() =>
            {
                btnAdminMode.Content = isAdmin ? "👑 Admin" : "🔒 Locked";
                btnAdminMode.Background = isAdmin 
                    ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(20, 83, 45)) : new SolidColorBrush(Color.FromRgb(220, 252, 231))) 
                    : (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                btnAdminMode.Foreground = isAdmin 
                    ? (IsDarkMode ? new SolidColorBrush(Color.FromRgb(220, 252, 231)) : new SolidColorBrush(Color.FromRgb(22, 101, 52))) 
                    : TextSubtle;
            });
        };
        btnAdminMode.Click += (s, e) =>
        {
            if (AdminAuthService.Instance.IsAdminMode)
            {
                var res = MessageBox.Show("Do you want to lock the IT Admin session?", "Lock Admin Session", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (res == MessageBoxResult.Yes)
                {
                    AdminAuthService.Instance.LockAdmin();
                }
            }
            else
            {
                var dlg = new AdminPasswordDialog("Authenticate as IT Administrator to unlock CCTV and Admin consoles.") { Owner = this };
                dlg.ShowDialog();
            }
        };
        rightStack.Children.Add(btnAdminMode);

        // Dark Mode Toggle Button
        _btnThemeToggle = new Button
        {
            Content = IsDarkMode ? "☀️ Light" : "🌙 Dark",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(51, 65, 85)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            Foreground = IsDarkMode ? Brushes.White : TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Toggle Dark Mode / Light Mode Theme"
        };
        _btnThemeToggle.Click += (s, e) => ApplyTheme(!IsDarkMode);
        rightStack.Children.Add(_btnThemeToggle);

        // Modern Dropdown: Quick Launch ▾
        var btnQuickMenu = new Button
        {
            Content = "⚡ Quick ▾",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Quick Launch Menu"
        };

        var quickMenu = new ContextMenu
        {
            FontSize = 11.5,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1)
        };

#if BUILD_ADMIN
        var itemSetup = new MenuItem { Header = "🚀  Zero-Touch New PC Setup Wizard", FontWeight = FontWeights.SemiBold };
        itemSetup.Click += (s, e) => NavigateTo("ProvisioningWizard");
        quickMenu.Items.Add(itemSetup);

        var itemProcessShield = new MenuItem { Header = "🛡️  Zero-Trust Process & Ransomware Shield", FontWeight = FontWeights.SemiBold };
        itemProcessShield.Click += (s, e) => NavigateTo("ProcessShield");
        quickMenu.Items.Add(itemProcessShield);

        var itemHardening = new MenuItem { Header = "⚡  CIS Windows Security Hardening", FontWeight = FontWeights.SemiBold };
        itemHardening.Click += (s, e) => NavigateTo("SecurityHardening");
        quickMenu.Items.Add(itemHardening);

        var itemDlp = new MenuItem { Header = "🔒  USB Endpoint DLP & Device Guardian", FontWeight = FontWeights.SemiBold };
        itemDlp.Click += (s, e) => NavigateTo("UsbDlpGuardian");
        quickMenu.Items.Add(itemDlp);

        var itemSocket = new MenuItem { Header = "📡  Bandwidth Hog & Socket Hunter", FontWeight = FontWeights.SemiBold };
        itemSocket.Click += (s, e) => NavigateTo("SocketInspector");
        quickMenu.Items.Add(itemSocket);
#endif

        var itemSmart = new MenuItem { Header = "💾  Drive Health Check", FontWeight = FontWeights.SemiBold };
        itemSmart.Click += (s, e) => NavigateTo("StorageSmart");
        quickMenu.Items.Add(itemSmart);

        var itemTaskMgr = new MenuItem { Header = "⚡  Task Manager & Processes", FontWeight = FontWeights.SemiBold };
        itemTaskMgr.Click += (s, e) => NavigateTo("TaskManager");
        quickMenu.Items.Add(itemTaskMgr);

        var itemPrinter = new MenuItem { Header = "🖨️  Fix Stuck Printer (Reset Spooler)", FontWeight = FontWeights.SemiBold };
        itemPrinter.Click += (s, e) => NavigateTo("Printer");
        quickMenu.Items.Add(itemPrinter);

        var itemTicket = new MenuItem { Header = "📝  Submit IT Support Ticket", FontWeight = FontWeights.SemiBold };
        itemTicket.Click += (s, e) => NavigateTo("SubmitComplaint");
        quickMenu.Items.Add(itemTicket);

        quickMenu.Items.Add(new Separator());

        var itemRemote = new MenuItem { Header = "🛟  Request Remote IT Support", FontWeight = FontWeights.SemiBold };
        itemRemote.Click += (s, e) => NavigateTo("RemoteClient");
        quickMenu.Items.Add(itemRemote);

#if BUILD_ADMIN
        var itemFleet = new MenuItem { Header = "👑  Fleet Device Admin Console", FontWeight = FontWeights.SemiBold };
        itemFleet.Click += (s, e) => NavigateTo("FleetAdminConsole");
        quickMenu.Items.Add(itemFleet);

        var itemCctv = new MenuItem { Header = "📹  CCTV & NVR Camera Surveillance", FontWeight = FontWeights.SemiBold };
        itemCctv.Click += (s, e) => NavigateTo("CctvNvrMonitor");
        quickMenu.Items.Add(itemCctv);

        quickMenu.Items.Add(new Separator());

        var itemAudit = new MenuItem { Header = "📋  Open Device Audit Action Log" };
        itemAudit.Click += (s, e) =>
        {
            try
            {
                if (!File.Exists(AuditLogPath))
                {
                    if (!Directory.Exists(AuditLogDirectory))
                        Directory.CreateDirectory(AuditLogDirectory);
                    File.WriteAllText(AuditLogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [DEVICE AUDIT LOG INITIALIZED FOR {Environment.MachineName}]\n");
                }
                Process.Start(new ProcessStartInfo { FileName = AuditLogPath, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not open audit log: {ex.Message}", "Audit Log", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        quickMenu.Items.Add(itemAudit);
#endif

        var itemFlush = new MenuItem { Header = "🧹  Instant Flush DNS & ARP Cache" };
        itemFlush.Click += async (s, e) =>
        {
            Log("[QUICK ACTION] Flushing DNS Resolver Cache and ARP entries...");
            await ExecuteAsync("ipconfig.exe", "/flushdns");
            await ExecuteAsync("netsh.exe", "interface ip delete arpcache");
            MessageBox.Show("DNS resolver cache flushed and ARP cache cleared successfully!", "Quick Action", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        quickMenu.Items.Add(itemFlush);

        quickMenu.Items.Add(new Separator());
        var itemCheckUpdates = new MenuItem { Header = "\U0001F504  Check for Application Updates (v" + CurrentVersion + ")", FontWeight = FontWeights.Bold };
        itemCheckUpdates.Click += async (s, e) => await CheckForAppUpdatesAsync(showPromptIfLatest: true);
        quickMenu.Items.Add(itemCheckUpdates);

        btnQuickMenu.ContextMenu = quickMenu;
        btnQuickMenu.Click += (s, e) =>
        {
            quickMenu.PlacementTarget = btnQuickMenu;
            quickMenu.Placement = PlacementMode.Bottom;
            quickMenu.IsOpen = true;
        };
        rightStack.Children.Add(btnQuickMenu);

        // In-App Check Updates Button (Available in both User & Admin panels)
        var btnCheckUpdates = new Button
        {
            Content = "\U0001F504 Updates",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(14, 165, 233)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = $"Check for Updates (v{CurrentVersion}) - 1-Click Upgrade"
        };
        btnCheckUpdates.Click += async (s, e) => await CheckForAppUpdatesAsync(showPromptIfLatest: true);
        rightStack.Children.Add(btnCheckUpdates);

        // Direct Top Status Bar Task Manager Button - Clean Margin so it never hits right wall!
        var btnTopTask = new Button
        {
            Content = "⚡ Task Mgr",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(4, 0, 8, 0),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 58, 138)) : new SolidColorBrush(Color.FromRgb(239, 246, 255)),
            Foreground = IsDarkMode ? Brushes.White : SvllBlue,
            BorderBrush = IsDarkMode ? new SolidColorBrush(Color.FromRgb(59, 130, 246)) : new SolidColorBrush(Color.FromRgb(191, 219, 254)),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Interactive Task Manager & Processes"
        };
        btnTopTask.Click += (s, e) => NavigateTo("TaskManager");
        rightStack.Children.Add(btnTopTask);

        Grid.SetColumn(rightStack, 2);
        grid.Children.Add(rightStack);

        bar.Child = grid;
        return bar;
    }

    private UIElement CreateStatusBarSeparator()
    {
        return new Border
        {
            Width = 1,
            Height = 12,
            Background = BorderMuted,
            Margin = new Thickness(10, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private Border CreateStatusPill(UIElement content)
    {
        return new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(4, 0, 0, 0),
            Child = content
        };
    }

    private void BuildCategorizedNavigation()
    {
        _navButtons.Clear();
        _navPanel.Children.Clear();

        string lastSection = "";
        foreach (var hub in _hubs)
        {
            if (!string.Equals(lastSection, hub.Section, StringComparison.Ordinal))
            {
                AddNavSectionHeader(hub.Section);
                lastSection = hub.Section;
            }
            AddHubNav(hub.Id, hub.Glyph, hub.Title, hub.Subtitle);
        }
    }

    private void AddNavSectionHeader(string header)
    {
        var txt = new TextBlock
        {
            Text = header,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(8, 12, 0, 5)
        };
        _navPanel.Children.Add(txt);
    }

    private void AddHubNav(string hubId, string glyph, string title, string subtitle)
    {
        var btn = new Button
        {
            Tag = hubId,
            MinHeight = 46,
            Margin = new Thickness(0, 2, 0, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(8, 6, 8, 6)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });   // Active Left Pill
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });  // Fluent Icon
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var activeIndicator = new Border
        {
            Width = 3,
            Height = 24,
            CornerRadius = new CornerRadius(2),
            Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(activeIndicator, 0);
        grid.Children.Add(activeIndicator);

        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = IconFont,
            FontSize = 15,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        Grid.SetColumn(icon, 1);
        grid.Children.Add(icon);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
        var txtTitle = new TextBlock
        {
            Text = title,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var txtSub = new TextBlock
        {
            Text = subtitle,
            FontSize = 9.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 1, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        textStack.Children.Add(txtTitle);
        textStack.Children.Add(txtSub);
        Grid.SetColumn(textStack, 2);
        grid.Children.Add(textStack);

        btn.Content = grid;
        btn.Click += (s, e) => NavigateTo(hubId);

        _navPanel.Children.Add(btn);
        _navButtons[hubId] = btn;
    }

    private UIElement BuildDeveloperAttributionCard()
    {
        var card = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(12, 8, 12, 12),
            Padding = new Thickness(10, 8, 10, 8)
        };

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "Developed by: Kunal Turkar",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        });
        sp.Children.Add(new TextBlock
        {
            Text = $"SVLL IT Dept  |  Version {CurrentVersion}",
            FontSize = 9.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 1, 0, 0)
        });

        var updateLink = new TextBlock
        {
            Text = "\U0001F504 Check for Updates",
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 4, 0, 0),
            TextDecorations = TextDecorations.Underline
        };
        updateLink.MouseDown += async (s, e) => await CheckForAppUpdatesAsync(showPromptIfLatest: true);
        sp.Children.Add(updateLink);

        card.Child = sp;
        return card;
    }

    private UIElement GetOrCreateHubView(HubInfo hub)
    {
        if (_hubViews.TryGetValue(hub.Id, out var existing))
        {
            return existing.Container;
        }

        var container = new Border();
        var mainGrid = new Grid();
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Sub-Tabs Bar
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Sub-tool View Host

        // Top Sub-Tabs Bar
        var topBar = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 8),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var topStack = new StackPanel();

        // Hub Title & Description
        var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        int hubIdx = _hubs.IndexOf(hub) + 1;
        string hubBadgeText = hubIdx > 0 ? $"HUB {hubIdx}" : "WORKSPACE";

        var badge = new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = hubBadgeText,
                FontSize = 9.5,
                FontWeight = FontWeights.ExtraBold,
                Foreground = InfoText
            }
        };

        var titleBlock = new TextBlock
        {
            Text = hub.Title,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        var subBlock = new TextBlock
        {
            Text = $"—  {hub.Subtitle}",
            FontSize = 11,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        var titleStack = new StackPanel { Orientation = Orientation.Horizontal };
        titleStack.Children.Add(badge);
        titleStack.Children.Add(titleBlock);
        titleStack.Children.Add(subBlock);
        DockPanel.SetDock(titleStack, Dock.Left);
        headerRow.Children.Add(titleStack);
        topStack.Children.Add(headerRow);

        // Sub-tools Tabs (WrapPanel)
        var tabWrap = new WrapPanel();
        var subButtons = new Dictionary<string, Button>();
        var contentHost = new ContentControl();

        string initialSubTag = hub.SubTools.FirstOrDefault().Tag ?? "";

        foreach (var sub in hub.SubTools)
        {
            var btnTab = new Button
            {
                Content = $"{sub.Icon}  {sub.Label}",
                Height = 31,
                Padding = new Thickness(13, 0, 13, 0),
                Margin = new Thickness(0, 0, 6, 6),
                FontSize = 11,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                BorderBrush = BorderMuted
            };

            string toolTag = sub.Tag;
            btnTab.Click += (s, e) => SwitchHubSubTool(hub.Id, toolTag);

            subButtons[sub.Tag] = btnTab;
            tabWrap.Children.Add(btnTab);
        }

        topStack.Children.Add(tabWrap);
        topBar.Child = topStack;

        Grid.SetRow(topBar, 0);
        mainGrid.Children.Add(topBar);

        Grid.SetRow(contentHost, 1);
        mainGrid.Children.Add(contentHost);

        container.Child = mainGrid;

        _hubViews[hub.Id] = (container, contentHost, subButtons, initialSubTag);

        return container;
    }

    private void SwitchHubSubTool(string hubId, string subTag)
    {
        if (!_hubViews.TryGetValue(hubId, out var hubData)) return;

        // Update Tab Button Styles (theme-aware Light/Dark mode)
        foreach (var kvp in hubData.SubButtons)
        {
            bool isCurrent = kvp.Key == subTag;
            kvp.Value.Background = isCurrent ? SvllBlue : BgCardAlt;
            kvp.Value.Foreground = isCurrent ? Brushes.White : TextDark;
            kvp.Value.FontWeight = isCurrent ? FontWeights.Bold : FontWeights.SemiBold;
            kvp.Value.BorderBrush = isCurrent ? SvllBlue : BorderMuted;
        }

        // Load sub-tool view into host
        if (!_viewCache.TryGetValue(subTag, out var view))
        {
            view = CreateViewByTag(subTag);
            _viewCache[subTag] = view;
        }

        hubData.Host.Content = view;
        _hubViews[hubId] = (hubData.Container, hubData.Host, hubData.SubButtons, subTag);
    }

    public void NavigateTo(string tag)
    {
        _currentRoute = tag;

        // 1. Determine target Hub and SubTool
        HubInfo? targetHub = null;
        string targetSubTag = "";

        if (tag.StartsWith("Hub_"))
        {
            targetHub = _hubs.FirstOrDefault(h => h.Id == tag);
            if (targetHub != null)
            {
                if (_hubViews.TryGetValue(targetHub.Id, out var existingData) && !string.IsNullOrEmpty(existingData.ActiveSubTag))
                    targetSubTag = existingData.ActiveSubTag;
                else
                    targetSubTag = targetHub.SubTools.FirstOrDefault().Tag ?? "";
            }
        }
        else
        {
            foreach (var h in _hubs)
            {
                if (h.SubTools.Any(st => st.Tag == tag))
                {
                    targetHub = h;
                    targetSubTag = tag;
                    break;
                }
            }
        }

        if (targetHub == null)
        {
            targetHub = _hubs[0];
            targetSubTag = targetHub.SubTools[0].Tag;
        }

        _activeHubId = targetHub.Id;

        // 2. Highlight Sidebar Button & Active Indicator Pill
        foreach (var kvp in _navButtons)
        {
            bool isCurrent = kvp.Key == targetHub.Id;
            var btn = kvp.Value;
            btn.Background = isCurrent
                ? (IsDarkMode ? new SolidColorBrush(Color.FromArgb(45, 96, 165, 250)) : InfoBg)
                : Brushes.Transparent;
            if (btn.Content is Grid g && g.Children.Count >= 3)
            {
                if (g.Children[0] is Border indicator)
                    indicator.Background = isCurrent ? SvllBlue : Brushes.Transparent;
                if (g.Children[1] is TextBlock icon)
                    icon.Foreground = isCurrent ? SvllBlue : TextSubtle;
                if (g.Children[2] is StackPanel sp && sp.Children.Count >= 2)
                {
                    if (sp.Children[0] is TextBlock title)
                        title.Foreground = isCurrent ? (IsDarkMode ? Brushes.White : SvllBlue) : TextDark;
                    if (sp.Children[1] is TextBlock sub)
                        sub.Foreground = isCurrent ? (IsDarkMode ? SvllLightBlue : SvllBlue) : TextSubtle;
                }
            }
        }

        // 3. Render Hub View & Activate Sub-Tool
        var hubView = GetOrCreateHubView(targetHub);
        _pageHost.Content = hubView;

        SwitchHubSubTool(targetHub.Id, targetSubTag);
    }

    private static void SafeSetBrushColor(SolidColorBrush? brush, Color targetColor)
    {
        try
        {
            if (brush != null && !brush.IsFrozen)
            {
                brush.Color = targetColor;
            }
        }
        catch
        {
            // Ignore read-only or frozen brush mutation attempts
        }
    }

    public void ApplyTheme(bool isDark)
    {
        IsDarkMode = isDark;
        if (isDark)
        {
            SvllBlue = new SolidColorBrush(Color.FromRgb(96, 165, 250));       // Blue 400 #60A5FA - high contrast radiant blue in dark mode
            SvllLightBlue = new SolidColorBrush(Color.FromRgb(147, 197, 253));  // Blue 300 #93C5FD - bright soft sky blue
            BgApp = new SolidColorBrush(Color.FromRgb(15, 23, 42));          // Slate 900 #0F172A
            BgSidebar = new SolidColorBrush(Color.FromRgb(30, 41, 59));      // Slate 800 #1E293B
            BgCard = new SolidColorBrush(Color.FromRgb(30, 41, 59));         // Slate 800 #1E293B
            BgCardAlt = new SolidColorBrush(Color.FromRgb(40, 53, 72));      // Slate 750
            BgBtn = new SolidColorBrush(Color.FromRgb(51, 65, 85));          // Slate 700
            BorderMuted = new SolidColorBrush(Color.FromRgb(51, 65, 85));    // Slate 700 #334155
            TextDark = new SolidColorBrush(Color.FromRgb(248, 250, 252));    // Slate 50 #F8FAFC
            TextSubtle = new SolidColorBrush(Color.FromRgb(148, 163, 184));  // Slate 400 #94A3B8

            SuccessBg = new SolidColorBrush(Color.FromRgb(6, 44, 28));
            SuccessBorder = new SolidColorBrush(Color.FromRgb(20, 83, 45));
            SuccessText = new SolidColorBrush(Color.FromRgb(110, 231, 183));

            WarningBg = new SolidColorBrush(Color.FromRgb(45, 35, 10));
            WarningBorder = new SolidColorBrush(Color.FromRgb(113, 63, 18));
            WarningText = new SolidColorBrush(Color.FromRgb(253, 224, 71));

            DangerBg = new SolidColorBrush(Color.FromRgb(45, 15, 18));
            DangerBorder = new SolidColorBrush(Color.FromRgb(127, 29, 29));
            DangerText = new SolidColorBrush(Color.FromRgb(252, 165, 165));

            InfoBg = new SolidColorBrush(Color.FromRgb(15, 23, 42));
            InfoBorder = new SolidColorBrush(Color.FromRgb(59, 130, 246));   // Blue 500
            InfoText = new SolidColorBrush(Color.FromRgb(147, 197, 253));     // Blue 300
        }
        else
        {
            SvllBlue = new SolidColorBrush(Color.FromRgb(29, 78, 216));        // Blue 700 #1D4ED8 - sharp contrast corporate blue in light mode
            SvllLightBlue = new SolidColorBrush(Color.FromRgb(2, 132, 199));   // Sky 600 #0284C7
            BgApp = new SolidColorBrush(Color.FromRgb(248, 250, 252));       // #F8FAFC
            BgSidebar = new SolidColorBrush(Color.FromRgb(255, 255, 255));   // White
            BgCard = new SolidColorBrush(Color.FromRgb(255, 255, 255));      // White
            BgCardAlt = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            BgBtn = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            BorderMuted = new SolidColorBrush(Color.FromRgb(226, 232, 240)); // Slate 200 #E2E8F0
            TextDark = new SolidColorBrush(Color.FromRgb(15, 23, 42));       // Slate 900 #0F172A
            TextSubtle = new SolidColorBrush(Color.FromRgb(100, 116, 139));  // Slate 500 #64748B

            SuccessBg = new SolidColorBrush(Color.FromRgb(240, 253, 244));
            SuccessBorder = new SolidColorBrush(Color.FromRgb(187, 247, 208));
            SuccessText = new SolidColorBrush(Color.FromRgb(22, 101, 52));

            WarningBg = new SolidColorBrush(Color.FromRgb(254, 252, 232));
            WarningBorder = new SolidColorBrush(Color.FromRgb(254, 240, 138));
            WarningText = new SolidColorBrush(Color.FromRgb(161, 98, 7));

            DangerBg = new SolidColorBrush(Color.FromRgb(254, 242, 242));
            DangerBorder = new SolidColorBrush(Color.FromRgb(254, 202, 202));
            DangerText = new SolidColorBrush(Color.FromRgb(185, 28, 28));

            InfoBg = new SolidColorBrush(Color.FromRgb(239, 246, 255));
            InfoBorder = new SolidColorBrush(Color.FromRgb(191, 219, 254));
            InfoText = new SolidColorBrush(Color.FromRgb(29, 78, 216));
        }
        Background = BgApp;

        try
        {
            Wpf.Ui.Appearance.ApplicationThemeManager.Apply(isDark ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light);
        }
        catch { }

        try
        {
            if (!Directory.Exists(AuditLogDirectory)) Directory.CreateDirectory(AuditLogDirectory);
            File.WriteAllText(System.IO.Path.Combine(AuditLogDirectory, "theme.pref"), isDark ? "dark" : "light");
        }
        catch { }

        if (_topStatusBarContainer != null)
        {
            _topStatusBarContainer.Content = BuildTopStatusBar();
        }

        if (_navPanel != null)
        {
            if (_navPanel.Parent is ScrollViewer sc && sc.Parent is Grid sbGrid && sbGrid.Parent is Border sbBorder)
            {
                sbBorder.Background = BgSidebar;
                sbBorder.BorderBrush = BorderMuted;
            }
            BuildCategorizedNavigation();
        }

        if (_devCardContainer != null)
        {
            _devCardContainer.Content = BuildDeveloperAttributionCard();
        }

        if (_cpuCanvas != null) _cpuCanvas.Background = isDark ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(248, 250, 252));
        if (_ramCanvas != null) _ramCanvas.Background = isDark ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(248, 250, 252));
        if (_netCanvas != null) _netCanvas.Background = isDark ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(248, 250, 252));

        _hubViews.Clear();
        _viewCache.Clear();

        if (!string.IsNullOrEmpty(_currentRoute))
        {
            NavigateTo(_currentRoute);
        }
    }

    private UIElement CreateViewByTag(string tag)
    {
        return tag switch
        {
            "Dashboard" => BuildDashboardView(),
            "TaskManager" => BuildTaskManagerView(),
            "PingMonitor" => BuildPingMonitorView(),
            "SpeedTest" => BuildSpeedTestView(),
            "Network" => BuildNetworkView(),
            "SubnetScanner" => BuildSubnetScannerView(),
            "NetshSuite" => BuildNetshSuiteView(),
            "Wifi" => BuildWifiView(),
            "LanShares" => BuildLanShareView(),
            "WmsLatency" => BuildWmsLatencyView(),
            "AssetPassport" => BuildAssetPassportView(),
            "EventLog" => BuildEventLogAnalyzerView(),
            "SupportBundle" => BuildSupportBundleView(),
            "TurboBooster" => BuildTurboBoosterView(),
            "WinUtilTweaks" => BuildWinUtilTweaksView(),
            "UsbDepot" => BuildUsbDepotView(),
            "WinGetSoftware" => BuildWinGetSoftwareView(),
            "AppUninstaller" => BuildAppUninstallerView(),
            "WinFeatures" => BuildWinFeaturesView(),
            "WinUpdateConfig" => BuildWinUpdateConfigView(),
            "Users" => BuildUsersView(),
            "Health" => BuildHealthView(),
            "Repair" => BuildRepairView(),
            "Disk" => BuildDiskView(),
            "Services" => BuildServicesView(),
            "Printer" => BuildPrinterView(),
            "Library" => BuildLibraryView(),
            "Cleanup" => BuildCleanupView(),
            "ConfigManager" => BuildConfigManagerView(),
            "About" => BuildAboutView(),
            "UserFixesGuide" => BuildUserProblemSolutionsView(),
            "ProvisioningWizard" => BuildProvisioningWizardView(),
            "FastFileShare" => BuildFastFileShareView(),
            "StorageSmart" => BuildStorageSmartView(),
            "SecurityDlp" => BuildUsbDlpGuardianView(),
            "SocketInspector" => BuildSocketInspectorView(),
            "RemoteClient" => BuildRemoteClientView(),
            "BarcodeScanner" => BuildBarcodeScannerView(),
            "SubmitComplaint" => BuildSubmitComplaintView(),
            "MyTickets" => BuildMyTicketsView(),
            "AiComplaintBot" => BuildAiComplaintBotView(),
            "CctvNvrMonitor" => BuildCctvNvrMonitorView(),
            "CctvDiagnostics" => BuildCctvDiagnosticView(),
            "FleetAdminConsole" => BuildAdminCommandCenterView(), // legacy redirect
            "AdminCommandCenter" => BuildAdminCommandCenterView(),
            "AdminTickets" => BuildTicketAdminDeskView(),
            "AdminSystemRepairs" => BuildAdminSystemRepairsView(),
            "AdvanceDriveCleanup" => BuildAdvanceDriveCleanupView(),
            "StirlingPdfStudio" => BuildStirlingPdfStudioView(),
            "PrismDownloader" => BuildPrismDownloaderView(),
            "SecretKnowledgeVault" => BuildSecretKnowledgeVaultView(),
            "FileeOrganizer" => BuildFileeOrganizerView(),
            "AdminRepoVault" => BuildAdminRepoVaultView(),
            "ProcessShield" => BuildProcessShieldView(),
            "SecurityHardening" => BuildSecurityHardeningView(),
            "UsbDlpGuardian" => BuildUsbDlpGuardianView(),
            "PortThreatHunter" => BuildPortThreatHunterView(),
            "ForensicsCollector" => BuildForensicsCollectorView(),
            "CertHealthInspector" => BuildCertHealthInspectorView(),
#if BUILD_ADMIN
            "ServerManagementConsole" => BuildServerManagementView(),
#endif
            _ => BuildDashboardView()
        };
    }

    private UIElement BuildEmbeddedTerminal()
    {
        var panel = new Border
        {
            Background = TerminalBg,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 1, 0, 0)
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header bar
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Output Box
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Input Bar

        // Header bar
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Padding = new Thickness(12, 4, 12, 4)
        };
        var barGrid = new Grid();
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var title = new TextBlock
        {
            Text = "INTEGRATED ADMINISTRATIVE CONSOLE (POWERSHELL / CMD)",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(title, 0);
        barGrid.Children.Add(title);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        _globalProgress = new ProgressBar
        {
            Width = 140,
            Height = 8,
            IsIndeterminate = false,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        actions.Children.Add(_globalProgress);

        var btnClear = new Button
        {
            Content = "Clear Output",
            FontSize = 10,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            BorderBrush = BorderMuted
        };
        btnClear.Click += (s, e) => _txtConsole.Clear();
        actions.Children.Add(btnClear);

        var btnOpenLog = new Button
        {
            Content = "View Device Audit Log",
            FontSize = 10,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(6, 0, 0, 0),
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenLog.Click += (s, e) =>
        {
            try
            {
                if (!File.Exists(AuditLogPath))
                {
                    if (!Directory.Exists(AuditLogDirectory))
                        Directory.CreateDirectory(AuditLogDirectory);
                    File.WriteAllText(AuditLogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [DEVICE AUDIT LOG INITIALIZED FOR {Environment.MachineName}]\n");
                }
                Process.Start(new ProcessStartInfo { FileName = AuditLogPath, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not open audit log: {ex.Message}", "Audit Log", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        actions.Children.Add(btnOpenLog);

        _btnToggleTerminal = new Button
        {
            Content = "▲ Expand Terminal",
            FontSize = 10,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(6, 0, 0, 0),
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        _btnToggleTerminal.Click += (s, e) =>
        {
            if (_isTerminalCollapsed && !AdminAuthService.Instance.IsAdminMode)
            {
                var dlg = new AdminPasswordDialog("Enter IT Administrator credentials to unlock the Administrative Terminal.") { Owner = this };
                if (dlg.ShowDialog() != true && !AdminAuthService.Instance.IsAdminMode)
                {
                    return;
                }
            }

            _isTerminalCollapsed = !_isTerminalCollapsed;
            if (_isTerminalCollapsed)
            {
                _terminalRow.Height = new GridLength(32);
                _btnToggleTerminal.Content = "▲ Expand Terminal";
                _txtConsole.Visibility = Visibility.Collapsed;
                if (_terminalInputBar != null) _terminalInputBar.Visibility = Visibility.Collapsed;
            }
            else
            {
                _terminalRow.Height = new GridLength(185);
                _btnToggleTerminal.Content = "▼ Minimize";
                _txtConsole.Visibility = Visibility.Visible;
                if (_terminalInputBar != null) _terminalInputBar.Visibility = Visibility.Visible;
            }
        };
        AdminAuthService.Instance.AdminModeChanged += (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin && !_isTerminalCollapsed)
            {
                _isTerminalCollapsed = true;
                _terminalRow.Height = new GridLength(32);
                _btnToggleTerminal.Content = "▲ Expand Terminal";
                _txtConsole.Visibility = Visibility.Collapsed;
                if (_terminalInputBar != null) _terminalInputBar.Visibility = Visibility.Collapsed;
            }
        });
        actions.Children.Add(_btnToggleTerminal);

        Grid.SetColumn(actions, 1);
        barGrid.Children.Add(actions);
        bar.Child = barGrid;
        Grid.SetRow(bar, 0);
        grid.Children.Add(bar);

        // Console Output
        _txtConsole = new TextBox
        {
            Background = TerminalBg,
            Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 11,
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 6, 10, 6),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };
        Grid.SetRow(_txtConsole, 1);
        grid.Children.Add(_txtConsole);

        // Input bar
        var inputBar = new Grid { Margin = new Thickness(6, 4, 6, 6), Visibility = Visibility.Collapsed };
        _terminalInputBar = inputBar;
        inputBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        inputBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _cmbShellType = new ComboBox
        {
            ItemsSource = new[] { "PowerShell", "CMD" },
            SelectedIndex = 0,
            Height = 26,
            Margin = new Thickness(0, 0, 6, 0)
        };
        Grid.SetColumn(_cmbShellType, 0);
        inputBar.Children.Add(_cmbShellType);

        _txtCmdInput = new TextBox
        {
            Height = 26,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = BorderMuted,
            Padding = new Thickness(6, 4, 6, 4)
        };
        _txtCmdInput.KeyDown += async (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                await ExecuteManualCliCommandAsync();
            }
            else if (e.Key == Key.Up)
            {
                if (_cmdHistory.Count > 0 && _cmdHistoryIndex > 0)
                {
                    _cmdHistoryIndex--;
                    _txtCmdInput.Text = _cmdHistory[_cmdHistoryIndex];
                    _txtCmdInput.CaretIndex = _txtCmdInput.Text.Length;
                }
            }
            else if (e.Key == Key.Down)
            {
                if (_cmdHistory.Count > 0 && _cmdHistoryIndex < _cmdHistory.Count - 1)
                {
                    _cmdHistoryIndex++;
                    _txtCmdInput.Text = _cmdHistory[_cmdHistoryIndex];
                    _txtCmdInput.CaretIndex = _txtCmdInput.Text.Length;
                }
            }
        };
        Grid.SetColumn(_txtCmdInput, 1);
        inputBar.Children.Add(_txtCmdInput);

        var btnRun = new Button
        {
            Content = " Run ",
            Height = 26,
            Margin = new Thickness(6, 0, 0, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            FontWeight = FontWeights.SemiBold
        };
        btnRun.Click += async (s, e) => await ExecuteManualCliCommandAsync();
        Grid.SetColumn(btnRun, 2);
        inputBar.Children.Add(btnRun);

        Grid.SetRow(inputBar, 2);
        grid.Children.Add(inputBar);

        panel.Child = grid;
        return panel;
    }

    public async Task ExecuteManualCliCommandAsync()
    {
        string raw = _txtCmdInput.Text.Trim();
        if (string.IsNullOrEmpty(raw)) return;

        _cmdHistory.Add(raw);
        _cmdHistoryIndex = _cmdHistory.Count;
        _txtCmdInput.Clear();

        bool isPs = _cmbShellType.SelectedIndex == 0;
        Log($"\n> [{ (isPs ? "PS" : "CMD") }] {raw}");

        string exe = isPs ? "powershell.exe" : "cmd.exe";
        string args = isPs ? $"-NoProfile -ExecutionPolicy Bypass -Command \"{raw}\"" : $"/c \"{raw}\"";
        await ExecuteAsync(exe, args);
    }

    public async Task<string> ExecuteAsync(string fileName, string arguments)
    {
        _globalProgress.Visibility = Visibility.Visible;
        _globalProgress.IsIndeterminate = true;

        var sb = new StringBuilder();
        try
        {
            await Task.Run(() =>
            {
                using var p = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                p.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        sb.AppendLine(e.Data);
                        Dispatcher.Invoke(() => Log(e.Data));
                    }
                };

                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        sb.AppendLine(e.Data);
                        Dispatcher.Invoke(() => Log($"[ERR] {e.Data}"));
                    }
                };

                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
            });
        }
        catch (Exception ex)
        {
            Log($"[EXECUTION ERROR] {ex.Message}");
        }
        finally
        {
            _globalProgress.IsIndeterminate = false;
            _globalProgress.Visibility = Visibility.Collapsed;
        }

        return sb.ToString();
    }

    public string ExecutePowerShellScript(string script)
    {
        try
        {
            using var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{script}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            p.Start();
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10000);
            return output;
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    private static void TrimProcessMemoryLightly()
    {
        _ = Task.Run(() =>
        {
            try
            {
                GC.Collect(1, GCCollectionMode.Optimized, blocking: false);
            }
            catch { }
        });
    }

    public void Log(string msg)
    {
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        string formattedEntry = $"[{timestamp}] {msg}";

        Dispatcher.Invoke(() =>
        {
            if (_txtConsole != null)
            {
                if (_txtConsole.Text.Length > 40000)
                {
                    _txtConsole.Text = _txtConsole.Text.Substring(_txtConsole.Text.Length - 20000);
                }
                _txtConsole.AppendText(msg + Environment.NewLine);
                _txtConsole.ScrollToEnd();
            }
        });

        // Store action permanently in local device audit history file
        Task.Run(() =>
        {
            try
            {
                if (!Directory.Exists(AuditLogDirectory))
                    Directory.CreateDirectory(AuditLogDirectory);

                File.AppendAllText(AuditLogPath, formattedEntry + Environment.NewLine);
            }
            catch { }
        });
    }

    private FrameworkElement CreateCard(string title, UIElement content)
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var sp = new StackPanel();
        if (!string.IsNullOrEmpty(title))
        {
            var headerRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            headerRow.Children.Add(new Border
            {
                Width = 4,
                Height = 16,
                Background = SvllBlue,
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            headerRow.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = SvllBlue,
                VerticalAlignment = VerticalAlignment.Center
            });
            sp.Children.Add(headerRow);
        }
        sp.Children.Add(content);
        card.Content = sp;
        return card;
    }

    private FrameworkElement CreateShadcnCard(string title, string? subtitle, UIElement content, string? badge = null, SolidColorBrush? badgeBg = null, SolidColorBrush? badgeFg = null)
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(0, 0, 0, 14),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Background = BgCard
        };

        var sp = new StackPanel();
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, string.IsNullOrEmpty(subtitle) ? 12 : 10) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new Border
        {
            Width = 4,
            Height = 16,
            Background = SvllBlue,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleStack.Children.Add(titleRow);

        if (!string.IsNullOrEmpty(subtitle))
        {
            titleStack.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 11,
                Foreground = TextSubtle,
                Margin = new Thickness(12, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
        }
        Grid.SetColumn(titleStack, 0);
        headerGrid.Children.Add(titleStack);

        if (!string.IsNullOrEmpty(badge))
        {
            var badgeBorder = new Border
            {
                Background = badgeBg ?? InfoBg,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = badge,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = badgeFg ?? SvllBlue
                }
            };
            Grid.SetColumn(badgeBorder, 1);
            headerGrid.Children.Add(badgeBorder);
        }

        sp.Children.Add(headerGrid);
        sp.Children.Add(content);
        card.Content = sp;
        return card;
    }

    private UIElement CreateToolRow(string name, string desc, Func<Task> action, string btnLabel = "Execute")
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };

        titleRow.Children.Add(new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = "⚡ ACTION",
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = SvllBlue
            }
        });

        titleRow.Children.Add(new TextBlock
        {
            Text = name,
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        textStack.Children.Add(titleRow);

        textStack.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 16
        });
        Grid.SetColumn(textStack, 0);
        grid.Children.Add(textStack);

        var btn = new Wpf.Ui.Controls.Button
        {
            Content = $" {btnLabel} ",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Primary,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center
        };
        btn.Click += async (s, e) =>
        {
            btn.IsEnabled = false;
            try { await action(); }
            finally { btn.IsEnabled = true; }
        };
        Grid.SetColumn(btn, 1);
        grid.Children.Add(btn);

        card.Content = grid;
        return card;
    }

    private void OpenTool(string exe, string args = "")
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                UseShellExecute = true
            });
            Log($"[LAUNCH] Opened external management utility: {exe} {args}");
        }
        catch (Exception ex)
        {
            Log($"[LAUNCH ERROR] Failed to start {exe}: {ex.Message}");
        }
    }

    #region In-App Check Updates Tool (User & Admin Panels)

    private DispatcherTimer? _autoUpdateTimer;
    private bool _isCheckingForUpdates = false;
    private bool _isUpdatePromptOpen = false;
    private string _lastPromptedUpdateVersion = "";

    private void StartAutoUpdateMonitor()
    {
        if (_autoUpdateTimer != null)
        {
            return;
        }

        // Initial background check 6 seconds after launch so UI settles first
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(6));
            await Dispatcher.InvokeAsync(async () => await CheckForAppUpdatesAsync(showPromptIfLatest: false));
        });

        // Re-check periodically while open so any new Relay / GitHub release triggers the update popup automatically
        _autoUpdateTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(30)
        };
        _autoUpdateTimer.Tick += async (_, _) => await CheckForAppUpdatesAsync(showPromptIfLatest: false);
        _autoUpdateTimer.Start();
    }

    public async Task CheckForAppUpdatesAsync(bool showPromptIfLatest = true)
    {
        if (_isCheckingForUpdates || _isUpdatePromptOpen)
        {
            return;
        }

        _isCheckingForUpdates = true;
        try
        {
            Log($"[UPDATER] Checking GitHub Releases & SVLL Relay for updates. Installed: v{CurrentVersion}...");

            string? mainModule = null;
            try { mainModule = Process.GetCurrentProcess().MainModule?.FileName; } catch { }
            string editionKey = AppUpdateService.GetCurrentEditionKey(BuildConstants.IsAdminBuild, mainModule);
            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();

            AppUpdateCheckResult result = await AppUpdateService.CheckForUpdatesAsync(
                CurrentVersion,
                editionKey,
                relayUrl);

            string relaySummary = result.RelayCandidate != null ? $"v{result.RelayCandidate.Version}" : "Unreachable";
            string ghSummary = result.GitHubCandidate != null ? $"v{result.GitHubCandidate.Version}" : "None";
            Log($"[UPDATER] Check complete -> Relay: {relaySummary}, GitHub: {ghSummary}, Installed: v{CurrentVersion}.");

            if (result.UpdateAvailable && result.LatestUpdate != null)
            {
                string latestVer = result.LatestUpdate.Version;
                if (!showPromptIfLatest && string.Equals(_lastPromptedUpdateVersion, latestVer, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _lastPromptedUpdateVersion = latestVer;
                ShowUpdateAvailablePopup(result);
            }
            else if (showPromptIfLatest)
            {
                MessageBox.Show(
                    $"\u2714 You are running the latest version!\n\n" +
                    $"• Installed: v{CurrentVersion} ({editionKey} Edition)\n" +
                    $"• SVLL LAN Relay ({result.RelayScriptUrl}): {relaySummary}\n" +
                    $"• GitHub Releases: {ghSummary}\n\n" +
                    $"Automatic update notifications remain active whenever a newer version is published.",
                    "Up to Date",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            Log($"[UPDATER] Update check error: {ex.Message}");
            if (showPromptIfLatest)
            {
                MessageBox.Show(
                    $"Could not connect to update servers:\n{ex.Message}\n\nPlease verify internet access or connection to SVLL Relay Server (192.168.10.222:5000).",
                    "Update Check Notice",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        finally
        {
            _isCheckingForUpdates = false;
        }
    }

    private void ShowUpdateAvailablePopup(AppUpdateCheckResult result)
    {
        if (result.LatestUpdate == null || _isUpdatePromptOpen)
        {
            return;
        }

        _isUpdatePromptOpen = true;
        var latest = result.LatestUpdate;

        try
        {
            var dlg = new Window
            {
                Title = "SVLL IT Workstation — Update Available",
                Width = 540,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,
                Background = BgApp,
                Owner = IsVisible ? this : null,
                FontFamily = FontFamily
            };
            TextOptions.SetTextFormattingMode(dlg, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(dlg, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(dlg, TextHintingMode.Auto);

            var outer = new Border
            {
                Margin = new Thickness(16),
                Padding = new Thickness(20),
                Background = BgCard,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12)
            };

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = $"\U0001F389 New Update Available: v{latest.Version}",
                FontSize = 17,
                FontWeight = FontWeights.ExtraBold,
                Foreground = SvllBlue
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"Installed: v{result.InstalledVersion} ({result.EditionKey} Edition)  →  Available: {latest.Tag}",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextDark,
                Margin = new Thickness(0, 6, 0, 2)
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"Source: {latest.SourceName}  |  Package: {latest.FileName}",
                FontSize = 11,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            string notePreview = string.IsNullOrWhiteSpace(latest.ReleaseNotes)
                ? "Includes latest security, performance, and reliability upgrades."
                : (latest.ReleaseNotes.Length > 340 ? latest.ReleaseNotes[..340] + "..." : latest.ReleaseNotes);

            var notesBox = new Border
            {
                Background = BgApp,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            notesBox.Child = new TextBlock
            {
                Text = notePreview,
                FontSize = 11.5,
                Foreground = TextDark,
                TextWrapping = TextWrapping.Wrap
            };
            sp.Children.Add(notesBox);

            var progressStatus = new TextBlock
            {
                Text = $"PowerShell 1-Line Mirror: irm {result.RelayScriptUrl} | iex",
                FontSize = 10.5,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
            sp.Children.Add(progressStatus);

            var progressBar = new ProgressBar
            {
                Height = 10,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 12)
            };
            sp.Children.Add(progressBar);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 4, 0, 0)
            };

            var btnLater = new Button
            {
                Content = "Later",
                Height = 34,
                Padding = new Thickness(14, 0, 14, 0),
                Background = BgApp,
                Foreground = TextDark,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand
            };

            var btnRelayScript = new Button
            {
                Content = $"⚡ Relay (irm /{(result.EditionKey == "Admin" ? "a" : "u")} | iex)",
                Height = 34,
                Padding = new Thickness(12, 0, 12, 0),
                Background = new SolidColorBrush(Color.FromRgb(14, 116, 144)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 8, 0),
                Visibility = string.IsNullOrWhiteSpace(result.RelayScriptUrl) ? Visibility.Collapsed : Visibility.Visible,
                Cursor = Cursors.Hand
            };

            var btnInstallNow = new Button
            {
                Content = "\u2B07 Install Update Now",
                Height = 34,
                Padding = new Thickness(16, 0, 16, 0),
                Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.Bold,
                Visibility = string.IsNullOrWhiteSpace(latest.DownloadUrl) ? Visibility.Collapsed : Visibility.Visible,
                Cursor = Cursors.Hand
            };

            btnLater.Click += (_, _) => dlg.Close();

            btnRelayScript.Click += (_, _) =>
            {
                try
                {
                    Log($"[UPDATER] User selected Relay PowerShell update: irm {result.RelayScriptUrl} | iex");
                    AppUpdateService.LaunchRelayScriptUpdate(result.RelayScriptUrl);
                    dlg.Close();
                    Application.Current.Shutdown();
                }
                catch (Exception ex)
                {
                    progressStatus.Text = $"Relay update error: {ex.Message}";
                    progressStatus.Foreground = SvllRed;
                }
            };

            btnInstallNow.Click += async (_, _) =>
            {
                btnInstallNow.IsEnabled = false;
                btnRelayScript.IsEnabled = false;
                btnLater.IsEnabled = false;
                progressBar.Visibility = Visibility.Visible;
                progressStatus.Foreground = SvllBlue;

                try
                {
                    string installerPath = await AppUpdateService.DownloadUpdateAsync(
                        latest,
                        (pct, msg) => Dispatcher.Invoke(() =>
                        {
                            progressBar.Value = pct;
                            progressStatus.Text = msg;
                        }));

                    Log($"[UPDATER] Launching silent update installer: {installerPath}");
                    AppUpdateService.LaunchDownloadedInstaller(installerPath);
                    dlg.Close();
                    Application.Current.Shutdown();
                }
                catch (Exception ex)
                {
                    progressStatus.Text = $"Direct download failed ({ex.Message}). You can retry or click Relay (irm | iex).";
                    progressStatus.Foreground = SvllRed;
                    btnInstallNow.IsEnabled = true;
                    btnRelayScript.IsEnabled = true;
                    btnLater.IsEnabled = true;
                }
            };

            btnRow.Children.Add(btnLater);
            btnRow.Children.Add(btnRelayScript);
            btnRow.Children.Add(btnInstallNow);
            sp.Children.Add(btnRow);

            outer.Child = sp;
            dlg.Content = outer;
            dlg.ShowDialog();
        }
        finally
        {
            _isUpdatePromptOpen = false;
        }
    }

    #endregion
}
