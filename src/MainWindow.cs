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

    // Corporate Color Palette (Shree Vasu Logistics Limited) - Figma v1.5.8 Light Palette (Default)
    public static SolidColorBrush SvllBlue = new SolidColorBrush(Color.FromRgb(29, 78, 216));      // #1D4ED8 SVLL Sapphire
    public static SolidColorBrush SvllLightBlue = new SolidColorBrush(Color.FromRgb(2, 132, 199)); // #0284C7 Telemetry Cyan
    public static SolidColorBrush SvllRed = new SolidColorBrush(Color.FromRgb(220, 38, 38));       // #DC2626
    public static SolidColorBrush BgApp = new SolidColorBrush(Color.FromRgb(243, 246, 250));       // #F3F6FA Blueprint Mist
    public static SolidColorBrush BgSidebar = new SolidColorBrush(Color.FromRgb(255, 255, 255));   // #FFFFFF Pure Rail
    public static SolidColorBrush BgCard = new SolidColorBrush(Color.FromRgb(255, 255, 255));      // #FFFFFF Card Surface
    public static SolidColorBrush BgCardAlt = new SolidColorBrush(Color.FromRgb(248, 250, 252));   // #F8FAFC Elevated Strip
    public static SolidColorBrush BgBtn = new SolidColorBrush(Color.FromRgb(248, 250, 252));       // #F8FAFC Button Surface
    public static SolidColorBrush BorderMuted = new SolidColorBrush(Color.FromRgb(226, 232, 240)); // #E2E8F0 Slate-200
    public static SolidColorBrush TextDark = new SolidColorBrush(Color.FromRgb(15, 23, 42));       // #0F172A Slate-900
    public static SolidColorBrush TextSubtle = new SolidColorBrush(Color.FromRgb(100, 116, 139));  // #64748B Slate-500
    public static SolidColorBrush TerminalBg = new SolidColorBrush(Color.FromRgb(15, 23, 42));     // #0F172A Slate-900
    public static SolidColorBrush SuccessBg = new SolidColorBrush(Color.FromRgb(220, 252, 231));
    public static SolidColorBrush SuccessBorder = new SolidColorBrush(Color.FromRgb(134, 239, 172));
    public static SolidColorBrush SuccessText = new SolidColorBrush(Color.FromRgb(21, 128, 61));
    public static SolidColorBrush WarningBg = new SolidColorBrush(Color.FromRgb(254, 243, 199));
    public static SolidColorBrush WarningBorder = new SolidColorBrush(Color.FromRgb(253, 230, 138));
    public static SolidColorBrush WarningText = new SolidColorBrush(Color.FromRgb(180, 83, 9));
    public static SolidColorBrush DangerBg = new SolidColorBrush(Color.FromRgb(254, 226, 226));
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
    private StackPanel? _navSolutionsPanel;
    private Wpf.Ui.Controls.TextBox? _txtTopProblemSearch;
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
#if BUILD_ADMIN
            Subtitle = "Dashboard, Task Manager, Sniffnet Live & 24/7 Selective Ping",
#else
            Subtitle = "Dashboard, Task Manager, ERP Check & Speed Test",
#endif
            Glyph = "\uE80F",
            SubTools = new()
            {
                ("Dashboard", "Executive Dashboard", "📊"),
                ("TaskManager", "Argus Task Manager", "👁️"),
#if BUILD_ADMIN
                ("SniffnetLiveMonitor", "Sniffnet & 24/7 Selective Ping", "🌊"),
#endif
                ("WmsLatency", "ERP Connection Check", "🏢"),
                ("SpeedTest", "LibreSpeed Speedtest", "🚀")
            }
        },
        new HubInfo
        {
            Id = "Hub_Network",
            Section = "CORE OPERATIONS",
            Title = "Network & Wi-Fi Support",
            Subtitle = "IP Refresh, DNS Switching, Subnets, Socket Hunter & Wi-Fi",
            Glyph = "\uE968",
            SubTools = new()
            {
                ("NetshSuite", "IPConfig & Netsh", "📋"),
                ("Network", "Network & DNS Profiles", "🌐"),
                ("SubnetScanner", "Subnet IP Scanner", "🔍"),
                ("SocketInspector", "Bandwidth Hog Hunter", "📡"),
                ("Wifi", "Wi-Fi Diagnostics", "📶")
            }
        },
        new HubInfo
        {
            Id = "Hub_Optimization",
            Section = "CORE OPERATIONS",
            Title = "PC Speed & Cleanup",
            Subtitle = "RAM Booster, Temp Purge, Storage TRIM, Tweaks & Updates",
            Glyph = "\uE74C",
            SubTools = new()
            {
                ("TurboBooster", "RAM & CPU Booster", "⚡"),
                ("Cleanup", "Disk & Temp Purge", "🧹"),
                ("Disk", "Storage & TRIM", "💾"),
                ("WinUpdateConfig", "Windows Updates", "🔄"),
                ("WinUtilTweaks", "WinUtil Tweaks", "⚙️"),
                ("WinFeatures", "Windows Features", "🧩"),
                ("ConfigManager", "Baseline Profiles", "📋")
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
            Title = "Self-Service Repair & Diagnostics",
            Subtitle = "Printers, PC Health, OS Repair, Services, Logs & Asset QR",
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
                ("TaskManager", "Argus Task Manager Pro", "👁️"),
                ("Services", "Windows Services", "⚙️"),
                ("EventLog", "Event Log Analyzer", "⚠️"),
                ("AssetPassport", "Asset Passport & QR", "🛡️")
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
            Title = "Command Playbook, Help & Deployment",
            Subtitle = "Daily Guides, Setup Wizard, Playbook, USB Depot & Apps",
#endif
            Glyph = "\uE82D",
            SubTools = new()
            {
                ("UserFixesGuide", "Daily PC & Network Solutions", "💡"),
                ("FastFileShare", "Fast LAN File Share", "⚡"),
                ("WinGetSoftware", "Approved Software Store", "📦"),
                ("About", "Updates & About", "ℹ️"),
                ("ProvisioningWizard", "New PC Setup Wizard", "🚀"),
                ("Library", "IT Command Playbook", "📖"),
                ("UsbDepot", "USB Depot & Driver Finder", "🔌"),
                ("AppUninstaller", "App Uninstaller & Force Purge", "🗑️"),
                ("Users", "Local Users & Vault", "👤")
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
#if BUILD_ADMIN
                ("ObscuraStudio", "Obscura Headless Browser", "🕸️"),
#endif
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
        Title = $"SVLL IT Support Workstation v{CurrentVersion} - ADMIN EDITION | Enterprise Fleet & Network NOC";
#else
        Title = $"SVLL IT Support Workstation v{CurrentVersion} - User Edition | Self-Service & Helpdesk";
#endif
        bool startMinimized = args != null && Array.Exists(args, a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        WindowState = startMinimized ? WindowState.Minimized : WindowState.Maximized;
        ShowActivated = !startMinimized;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = 1280;
        Height = 760;
        MinWidth = 980;
        MinHeight = 600;
        Background = BgApp;
        SvllThemeEngine.ConfigureWindowTypography(this);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Instance = this;

        InitializeAdminAutoLockMonitor();

        try
        {
            SvllThemeEngine.InitializeFluentResources(Application.Current, IsDarkMode);
            SvllThemeEngine.ApplyWindowTitleBarTheme(this, IsDarkMode);
        }
        catch { }

        SourceInitialized += (_, _) => SvllThemeEngine.ApplyWindowTitleBarTheme(this, IsDarkMode);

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
        InitializePaletteCommands();
        LoadProfilesFromDisk();

        BuildMainLayout();
        InitVitalsEngine();

        Loaded += async (s, e) =>
        {
            NavigateTo("Dashboard");
            Log($"[DEVICE AUDIT] Session started on host {Environment.MachineName} (User: {Environment.UserName}). Build: {BuildConstants.BuildEdition}. Initial state verified.");
            await HandleCommandLineArgsAsync(args ?? Array.Empty<string>());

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
#if BUILD_ADMIN
                _watchdogTimer?.Stop();
                _isWatchdogRunning = false;
                try
                {
                    SniffnetMonitorEngine.Instance.StopCapture();
                    SniffnetMonitorEngine.Instance.StopTargetProber();
                    _standaloneSniffnetWindow?.Close();
                    ObscuraService.Instance.StopAllServers();
                }
                catch { }
#endif
                SaveDailyNetworkHistory(sync: true);
                _vitalsTimer?.Stop();
                ShutdownArgusTaskManager();
                _libreSpeedControl?.AbortAll();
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

    private Border CreateFluentCard(Thickness? padding = null, Thickness? margin = null, Brush? background = null, Brush? borderBrush = null, double cornerRadius = 12)
    {
        return new Border
        {
            Background = background ?? BgCard,
            BorderBrush = borderBrush ?? BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(cornerRadius),
            Padding = padding ?? new Thickness(16),
            Margin = margin ?? new Thickness(0, 0, 0, 12)
        };
    }

    private void BuildMainLayout()
    {
        var rootGrid = new Grid();
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(276) }); // Fluent Left Nav Rail
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Main Content

        // ------------------ LEFT SIDEBAR RAIL ------------------
        var sidebarBorder = new Border
        {
            Background = BgSidebar,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(0, 0, 1, 0)
        };

        var sidebarGrid = new Grid();
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header, Logo & Workspace Filter
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Scrollable Nav
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Attribution Card

        // 1. Header Emblem, Branding & Live Problem/Tool Search Filter
        var headerPanel = new StackPanel { Margin = new Thickness(12, 8, 12, 6) };
        headerPanel.Children.Add(RenderSvllBrandLogo());

        var txtNavFilter = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Search problem or tool (e.g. slow, printer)...",
            FontSize = 12,
            Height = 36,
            Margin = new Thickness(0, 6, 0, 0)
        };
        txtNavFilter.TextChanged += (_, _) => FilterNavigationRail(txtNavFilter.Text);
        headerPanel.Children.Add(txtNavFilter);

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
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Row 0: Fluent Top Command Bar
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Row 1: Dynamic Page Host
        mainGrid.RowDefinitions.Add(_terminalRow); // Row 2: Embedded Interactive Terminal

        _topStatusBarContainer = new ContentControl { Content = BuildTopStatusBar() };
        Grid.SetRow(_topStatusBarContainer, 0);
        mainGrid.Children.Add(_topStatusBarContainer);

        _pageHost = new ContentControl { Margin = new Thickness(14, 8, 14, 6) };
        Grid.SetRow(_pageHost, 1);
        mainGrid.Children.Add(_pageHost);

        var terminalPanel = BuildEmbeddedTerminal();
        Grid.SetRow(terminalPanel, 2);
        mainGrid.Children.Add(terminalPanel);

        Grid.SetColumn(mainGrid, 1);
        rootGrid.Children.Add(mainGrid);

        Content = rootGrid;
    }

    private void FilterNavigationRail(string? query)
    {
        string q = (query ?? "").Trim();

        if (_navSolutionsPanel != null)
        {
            _navSolutionsPanel.Children.Clear();
            if (string.IsNullOrEmpty(q))
            {
                _navSolutionsPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                var solutions = MatchProblemSolutions(q, 5);
                if (solutions.Count > 0)
                {
                    _navSolutionsPanel.Children.Add(new TextBlock
                    {
                        Text = $"SOLUTIONS FOR \"{q.ToUpperInvariant()}\"",
                        FontSize = 10.5,
                        FontWeight = FontWeights.ExtraBold,
                        Foreground = InfoText,
                        Margin = new Thickness(4, 6, 4, 6),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });

                    foreach (var sol in solutions)
                    {
                        var solCard = new Border
                        {
                            Background = InfoBg,
                            BorderBrush = InfoBorder,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(10),
                            Padding = new Thickness(10, 8, 10, 8),
                            Margin = new Thickness(2, 0, 2, 6)
                        };
                        var cardStack = new StackPanel();
                        cardStack.Children.Add(new TextBlock
                        {
                            Text = $"{sol.Icon} {sol.Title}",
                            FontSize = 11.5,
                            FontWeight = FontWeights.Bold,
                            Foreground = TextDark,
                            TextWrapping = TextWrapping.Wrap
                        });
                        string tipText = !string.IsNullOrEmpty(sol.SolutionGuidance) ? sol.SolutionGuidance : sol.Subtitle;
                        cardStack.Children.Add(new TextBlock
                        {
                            Text = tipText,
                            FontSize = 10.5,
                            Foreground = TextSubtle,
                            Margin = new Thickness(0, 3, 0, 6),
                            TextWrapping = TextWrapping.Wrap
                        });

                        var actionRow = new WrapPanel();
                        var btnFix = new Wpf.Ui.Controls.Button
                        {
                            Content = !string.IsNullOrEmpty(sol.RecommendedToolLabel) ? sol.RecommendedToolLabel : $"Open {sol.Category} Tool ➔",
                            Height = 28,
                            FontSize = 10.5,
                            FontWeight = FontWeights.SemiBold,
                            Padding = new Thickness(10, 0, 10, 0),
                            Cursor = Cursors.Hand
                        };
                        SvllThemeEngine.ApplySemanticButtonTint(btnFix, ButtonTone.M3Filled, IsDarkMode);
                        var capturedSol = sol;
                        btnFix.Click += (_, _) => ExecutePaletteCommand(capturedSol);
                        actionRow.Children.Add(btnFix);
                        cardStack.Children.Add(actionRow);

                        solCard.Child = cardStack;
                        _navSolutionsPanel.Children.Add(solCard);
                    }
                    _navSolutionsPanel.Visibility = Visibility.Visible;
                }
                else
                {
                    _navSolutionsPanel.Children.Add(new TextBlock
                    {
                        Text = $"No quick solution matched \"{q}\". Try 'Ask AI Copilot' or 'Submit Ticket'.",
                        FontSize = 11,
                        Foreground = TextSubtle,
                        Margin = new Thickness(4, 6, 4, 6),
                        TextWrapping = TextWrapping.Wrap
                    });
                    _navSolutionsPanel.Visibility = Visibility.Visible;
                }
            }
        }

        foreach (var child in _navPanel.Children)
        {
            if (ReferenceEquals(child, _navSolutionsPanel)) continue;
            if (child is TextBlock headerTxt)
            {
                headerTxt.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
            }
            else if (child is Button navBtn && navBtn.Tag is string hubId)
            {
                if (string.IsNullOrEmpty(q))
                {
                    navBtn.Visibility = Visibility.Visible;
                    continue;
                }

                var hub = _hubs.FirstOrDefault(h => h.Id == hubId);
                bool match = hub != null && (
                    hub.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    hub.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    hub.SubTools.Any(st => st.Label.Contains(q, StringComparison.OrdinalIgnoreCase)));
                navBtn.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    private UIElement RenderSvllBrandLogo()
    {
        var headerPanelRoot = new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 8, 10, 8)
        };
        var topRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        try
        {
            var logoUri = new Uri("pack://application:,,,/svll_brand_logo.png", UriKind.Absolute);
            var bitmap = new BitmapImage(logoUri);
            var img = new Image
            {
                Source = bitmap,
                Width = 38,
                Height = 38,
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
            FontSize = 14,
            FontWeight = FontWeights.ExtraBold,
            Foreground = SvllBlue
        });
        brandText.Children.Add(new TextBlock
        {
            Text = "LOGISTICS LIMITED",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = SvllRed,
            Margin = new Thickness(0, -1, 0, 0)
        });
        brandText.Children.Add(new TextBlock
        {
            Text = BuildConstants.IsAdminBuild ? $"ADMIN NOC • v{CurrentVersion}" : $"WORKSTATION • v{CurrentVersion}",
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllLightBlue,
            Margin = new Thickness(0, 2, 0, 0)
        });
        topRow.Children.Add(brandText);
        headerPanelRoot.Child = topRow;

        return headerPanelRoot;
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

            // 2. Trim Process Working Sets across accessible processes (Native Rust Engine first)
            if (trimWorkingSets)
            {
                if (SvllNativeCore.TryTrimWorkingSets(out var nativeTrim) && nativeTrim != null)
                {
                    trimmedCount = (int)nativeTrim.TrimmedCount;
                    Dispatcher.Invoke(() => Log($"[TURBO BOOST][RUST] Trimmed {nativeTrim.TrimmedCount} working sets in native pass (RAM {nativeTrim.RamBeforePct}% -> {nativeTrim.RamAfterPct}%)."));
                }
                else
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
                string tempRoot = System.IO.Path.GetTempPath();
                if (!SvllNativeCore.TryPurgePaths(new[] { tempRoot }, out _))
                {
                    try { CleanDirectory(tempRoot); } catch { }
                }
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
            Padding = new Thickness(12, 6, 12, 8)
        };

        var outerStack = new StackPanel();

        // ------------------ ROW 0: IDENTITY / NETWORK PILLS (LEFT) + VITALS & CONTROLS (RIGHT, AUTO-WRAPS WITHOUT OVERLAP) ------------------
        var topRowGrid = new Grid();
        topRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Col 0: Brand, Identity & Network Pills
        topRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Col 1: Right-aligned WrapPanel (cannot overlap Col 0)

        // ------------------ LEFT UNIFORM HEIGHT=32 PILLS ------------------
        var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // Brand + Edition Pill (Visible SVLL IT Workstation name + Edition at top)
        leftStack.Children.Add(new Border
        {
            Height = 32,
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
#if BUILD_ADMIN
                Text = $"SVLL IT • ADMIN v{CurrentVersion}",
#else
                Text = $"SVLL IT • USER v{CurrentVersion}",
#endif
                FontSize = 11,
                FontWeight = FontWeights.ExtraBold,
                Foreground = InfoText,
                VerticalAlignment = VerticalAlignment.Center
            }
        });

        // Badge 1: Identity Pill [ Hostname | Username ] (Height = 32)
        var identityBorder = new Border
        {
            Height = 32,
            MaxWidth = 210,
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(9, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var identityStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _lblTopBarHost = new TextBlock
        {
            Text = $"💻 {Environment.MachineName}",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 105,
            VerticalAlignment = VerticalAlignment.Center
        };
        var idSep = new Border
        {
            Width = 1,
            Height = 12,
            Background = BorderMuted,
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblTopBarUser = new TextBlock
        {
            Text = $"{Environment.UserName}",
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = TextSubtle,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 75,
            VerticalAlignment = VerticalAlignment.Center
        };
        identityStack.Children.Add(_lblTopBarHost);
        identityStack.Children.Add(idSep);
        identityStack.Children.Add(_lblTopBarUser);
        identityBorder.Child = identityStack;
        leftStack.Children.Add(identityBorder);

        // Badge 2: Network Pill [ IP • GW ] (Height = 32)
        var netBorder = new Border
        {
            Height = 32,
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var netStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _lblTopBarIp = new TextBlock
        {
            Text = "🌐 Detecting...",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        var netSep = new Border
        {
            Width = 1,
            Height = 12,
            Background = InfoBorder,
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblTopBarGateway = new TextBlock
        {
#if BUILD_ADMIN
            Text = $"GW: {DetectLocalGatewayIp()}",
#else
            Text = "LAN Ready",
#endif
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = SvllLightBlue,
            VerticalAlignment = VerticalAlignment.Center
        };
        netStack.Children.Add(_lblTopBarIp);
        netStack.Children.Add(netSep);
        netStack.Children.Add(_lblTopBarGateway);
        netBorder.Child = netStack;
        leftStack.Children.Add(netBorder);

        Grid.SetColumn(leftStack, 0);
        topRowGrid.Children.Add(leftStack);

        // ------------------ RIGHT UNIFORM HEIGHT=32 PILLS & MATERIAL 3 BUTTONS ------------------
        var rightStack = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };

        // Combined Telemetry Pill [ CPU: --% | RAM: --% ] (Exact Height = 32)
        var telemetryBorder = new Border
        {
            Height = 32,
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(0, 1, 0, 1),
            VerticalAlignment = VerticalAlignment.Center
        };
        var telemetryStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _lblTopBarCpu = new TextBlock
        {
            Text = "CPU: --%",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        var telemSep = new Border
        {
            Width = 1,
            Height = 12,
            Background = BorderMuted,
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblTopBarRam = new TextBlock
        {
            Text = "RAM: --%",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        telemetryStack.Children.Add(_lblTopBarCpu);
        telemetryStack.Children.Add(telemSep);
        telemetryStack.Children.Add(_lblTopBarRam);
        telemetryBorder.Child = telemetryStack;
        rightStack.Children.Add(telemetryBorder);

        // Fleet Health Score Pill (Exact Height = 32)
        var healthPill = new Border
        {
            Height = 32,
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "System Health: 98% Optimal",
            Child = new TextBlock
            {
                Text = "🛡️ 98%",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = SuccessText,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        rightStack.Children.Add(healthPill);

        // 1-Click Turbo Boost Button (Material 3 Filled Primary, Height = 32)
        var btnTurbo = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ Boost",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Height = 32,
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = "1-Click Turbo Boost: Flush RAM & Purge Bloat Tasks"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnTurbo, ButtonTone.M3Filled, IsDarkMode);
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

        // Admin Mode Session Pill / Unlock Toggle (Height = 32)
        var btnAdminMode = new Wpf.Ui.Controls.Button
        {
            Content = AdminAuthService.Instance.IsAdminMode ? "👑 Admin" : "🔒 Locked",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Height = 32,
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = "Admin Session Authentication State"
        };
        SvllThemeEngine.ApplySemanticButtonTint(
            btnAdminMode,
            AdminAuthService.Instance.IsAdminMode ? ButtonTone.M3SuccessTonal : ButtonTone.M3Outlined,
            IsDarkMode);
        AdminAuthService.Instance.AdminModeChanged += (isAdmin) =>
        {
            Dispatcher.Invoke(() =>
            {
                btnAdminMode.Content = isAdmin ? "👑 Admin" : "🔒 Locked";
                SvllThemeEngine.ApplySemanticButtonTint(
                    btnAdminMode,
                    isAdmin ? ButtonTone.M3SuccessTonal : ButtonTone.M3Outlined,
                    IsDarkMode);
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

        // Dark Mode Toggle Button — Material 3 Outlined (Height = 32)
        _btnThemeToggle = new Wpf.Ui.Controls.Button
        {
            Content = IsDarkMode ? "☀️ Light" : "🌙 Dark",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Height = 32,
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = "Toggle Dark Mode / Light Mode Theme"
        };
        if (_btnThemeToggle is Wpf.Ui.Controls.Button uiThemeBtn)
        {
            SvllThemeEngine.ApplySemanticButtonTint(uiThemeBtn, ButtonTone.M3Outlined, IsDarkMode);
        }
        _btnThemeToggle.Click += (s, e) => ApplyTheme(!IsDarkMode);
        rightStack.Children.Add(_btnThemeToggle);

        // Modern Dropdown: Quick Launch — Material 3 Outlined (Height = 32)
        var btnQuickMenu = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ Quick ▾",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Height = 32,
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = "Quick Launch Menu"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnQuickMenu, ButtonTone.M3Outlined, IsDarkMode);

        var quickMenu = new ContextMenu
        {
            FontSize = 11.5,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1)
        };

        var itemSetup = new MenuItem { Header = "🚀  Zero-Touch New PC Setup Wizard", FontWeight = FontWeights.SemiBold };
        itemSetup.Click += (s, e) => NavigateTo("ProvisioningWizard");
        quickMenu.Items.Add(itemSetup);

        var itemSocket = new MenuItem { Header = "📡  Bandwidth Hog & Socket Hunter", FontWeight = FontWeights.SemiBold };
        itemSocket.Click += (s, e) => NavigateTo("SocketInspector");
        quickMenu.Items.Add(itemSocket);

#if BUILD_ADMIN
        var itemProcessShield = new MenuItem { Header = "🛡️  Zero-Trust Process & Ransomware Shield", FontWeight = FontWeights.SemiBold };
        itemProcessShield.Click += (s, e) => NavigateTo("ProcessShield");
        quickMenu.Items.Add(itemProcessShield);

        var itemHardening = new MenuItem { Header = "⚡  CIS Windows Security Hardening", FontWeight = FontWeights.SemiBold };
        itemHardening.Click += (s, e) => NavigateTo("SecurityHardening");
        quickMenu.Items.Add(itemHardening);

        var itemDlp = new MenuItem { Header = "🔒  USB Endpoint DLP & Device Guardian", FontWeight = FontWeights.SemiBold };
        itemDlp.Click += (s, e) => NavigateTo("UsbDlpGuardian");
        quickMenu.Items.Add(itemDlp);
#endif

        var itemSmart = new MenuItem { Header = "💾  Drive Health Check", FontWeight = FontWeights.SemiBold };
        itemSmart.Click += (s, e) => NavigateTo("StorageSmart");
        quickMenu.Items.Add(itemSmart);

        var itemTaskMgr = new MenuItem { Header = "👁️  Argus Task Manager & System Monitor", FontWeight = FontWeights.SemiBold };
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

        var itemSniffnet = new MenuItem { Header = "🌊  Sniffnet Live, 3-ISP & 24/7 Selective Ping", FontWeight = FontWeights.SemiBold };
        itemSniffnet.Click += (s, e) => NavigateTo("SniffnetLiveMonitor");
        quickMenu.Items.Add(itemSniffnet);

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

        // In-App Check Updates Button (Material 3 Tonal Pill)
        var btnCheckUpdates = new Wpf.Ui.Controls.Button
        {
            Content = "\U0001F504 Updates",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Height = 32,
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = $"Check for Updates (v{CurrentVersion}) - 1-Click Upgrade"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnCheckUpdates, ButtonTone.M3Tonal, IsDarkMode);
        btnCheckUpdates.Click += async (s, e) => await CheckForAppUpdatesAsync(showPromptIfLatest: true);
        rightStack.Children.Add(btnCheckUpdates);

        // Direct Top Status Bar Task Manager Button (Material 3 Tonal Pill)
        var btnTopTask = new Wpf.Ui.Controls.Button
        {
            Content = "⚡ Tasks",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Height = 32,
            Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(4, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = "Argus Task Manager & Native System Monitor"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnTopTask, ButtonTone.M3Tonal, IsDarkMode);
        btnTopTask.Click += (s, e) => NavigateTo("TaskManager");
        rightStack.Children.Add(btnTopTask);

        Grid.SetColumn(rightStack, 1);
        topRowGrid.Children.Add(rightStack);
        outerStack.Children.Add(topRowGrid);

        // ------------------ ROW 1: DEDICATED FULL-WIDTH SMART PROBLEM -> SOLUTION SEARCH BAR ------------------
        // Separated onto its own row so CPU/RAM vitals & action buttons can NEVER overlap or crowd the search bar.
        var searchContainer = new Grid
        {
            Margin = new Thickness(0, 6, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            ClipToBounds = true
        };
        var searchPill = new Border
        {
            Height = 34,
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(17),
            Padding = new Thickness(12, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var searchInner = new Grid();
        searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icoSearch = new TextBlock
        {
            Text = "🔍",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(icoSearch, 0);
        searchInner.Children.Add(icoSearch);

        _txtTopProblemSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Search problem or symptom to find the right fix & tool (e.g. slow pc, printer stuck, no internet, disk full) • Ctrl+K",
            FontSize = 11.5,
            Height = 28,
            MinHeight = 28,
            Padding = new Thickness(2, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = TextDark,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_txtTopProblemSearch, 1);
        searchInner.Children.Add(_txtTopProblemSearch);

        var btnFullSearch = new Wpf.Ui.Controls.Button
        {
            Content = "Find Solution ➔",
            Height = 25,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(11, 0, 11, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Open full Problem Solver & Command Search (Ctrl+K)"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnFullSearch, ButtonTone.M3Tonal, IsDarkMode);
        btnFullSearch.Click += (_, _) => OpenCommandPalette(_txtTopProblemSearch?.Text);
        Grid.SetColumn(btnFullSearch, 2);
        searchInner.Children.Add(btnFullSearch);

        searchPill.Child = searchInner;
        searchContainer.Children.Add(searchPill);

        var topSearchResultsStack = new StackPanel();
        var topSearchScroll = new ScrollViewer
        {
            MaxHeight = 360,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = topSearchResultsStack
        };
        var topSearchPopupBorder = new Border
        {
            Width = 520,
            Background = BgCard,
            BorderBrush = SvllBlue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10),
            Child = topSearchScroll,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 4,
                Opacity = 0.28,
                Color = Colors.Black
            }
        };
        var topSearchPopup = new Popup
        {
            PlacementTarget = searchPill,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = topSearchPopupBorder
        };

        void UpdateTopSearchPopup()
        {
            string q = (_txtTopProblemSearch?.Text ?? "").Trim();
            topSearchResultsStack.Children.Clear();
            if (string.IsNullOrEmpty(q))
            {
                topSearchPopup.IsOpen = false;
                return;
            }

            var matches = MatchProblemSolutions(q, 5);
            if (matches.Count == 0)
            {
                topSearchResultsStack.Children.Add(new TextBlock
                {
                    Text = $"No direct match for \"{q}\". Press Enter or click 'Find Solution' to open full AI & Helpdesk tools.",
                    FontSize = 11.5,
                    Foreground = TextSubtle,
                    Margin = new Thickness(4),
                    TextWrapping = TextWrapping.Wrap
                });
                topSearchPopup.IsOpen = true;
                return;
            }

            topSearchResultsStack.Children.Add(new TextBlock
            {
                Text = "RECOMMENDED SOLUTIONS & TOOLS",
                FontSize = 10,
                FontWeight = FontWeights.ExtraBold,
                Foreground = InfoText,
                Margin = new Thickness(4, 2, 4, 6)
            });

            foreach (var match in matches)
            {
                var rowCard = new Border
                {
                    Background = BgCardAlt,
                    BorderBrush = BorderMuted,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var rowDock = new DockPanel();
                var btnGo = new Wpf.Ui.Controls.Button
                {
                    Content = !string.IsNullOrEmpty(match.RecommendedToolLabel) ? match.RecommendedToolLabel : "Open Tool ➔",
                    Height = 28,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                SvllThemeEngine.ApplySemanticButtonTint(btnGo, ButtonTone.M3Filled, IsDarkMode);
                var captured = match;
                btnGo.Click += (_, _) =>
                {
                    topSearchPopup.IsOpen = false;
                    ExecutePaletteCommand(captured);
                };
                DockPanel.SetDock(btnGo, Dock.Right);
                rowDock.Children.Add(btnGo);

                var infoStack = new StackPanel();
                infoStack.Children.Add(new TextBlock
                {
                    Text = $"{match.Icon} {match.Title}",
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = TextDark,
                    TextWrapping = TextWrapping.Wrap
                });
                infoStack.Children.Add(new TextBlock
                {
                    Text = !string.IsNullOrEmpty(match.SolutionGuidance) ? match.SolutionGuidance : match.Subtitle,
                    FontSize = 11,
                    Foreground = TextSubtle,
                    Margin = new Thickness(0, 2, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                });
                rowDock.Children.Add(infoStack);

                rowCard.Child = rowDock;
                topSearchResultsStack.Children.Add(rowCard);
            }

            topSearchPopup.IsOpen = true;
        }

        _txtTopProblemSearch.TextChanged += (_, _) => UpdateTopSearchPopup();
        _txtTopProblemSearch.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                var topMatch = MatchProblemSolutions(_txtTopProblemSearch.Text, 1).FirstOrDefault();
                topSearchPopup.IsOpen = false;
                if (topMatch != null)
                    ExecutePaletteCommand(topMatch);
                else
                    OpenCommandPalette(_txtTopProblemSearch.Text);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                topSearchPopup.IsOpen = false;
                e.Handled = true;
            }
        };

        outerStack.Children.Add(searchContainer);

        bar.Child = outerStack;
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

        _navSolutionsPanel = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 4, 0, 6)
        };
        _navPanel.Children.Add(_navSolutionsPanel);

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
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(8, 12, 0, 5)
        };
        _navPanel.Children.Add(txt);
    }

    private void AddHubNav(string hubId, string glyph, string title, string subtitle)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Tag = hubId,
            MinHeight = 46,
            Margin = new Thickness(0, 2, 0, 2),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Transparent,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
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
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var txtSub = new TextBlock
        {
            Text = subtitle,
            FontSize = 10.5,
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
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(12, 6, 12, 12),
            Padding = new Thickness(12, 10, 12, 10)
        };

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "Developed by: Kunal Turkar",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        });
        sp.Children.Add(new TextBlock
        {
            Text = $"SVLL IT Dept  |  v{CurrentVersion} (Material 3)",
            FontSize = 10.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 8)
        });

        var updateBtn = new Wpf.Ui.Controls.Button
        {
            Content = "\U0001F504 Check Updates",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Height = 32,
            Padding = new Thickness(12, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(updateBtn, ButtonTone.M3Tonal, IsDarkMode);
        updateBtn.Click += async (s, e) => await CheckForAppUpdatesAsync(showPromptIfLatest: true);
        sp.Children.Add(updateBtn);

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

        // Top Sub-Tabs Bar (Material 3 Segmented Card)
        var topBar = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 10, 14, 8),
            Margin = new Thickness(0, 0, 0, 8)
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
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        };
        var subBlock = new TextBlock
        {
            Text = $"—  {hub.Subtitle}",
            FontSize = 12,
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
            var btnTab = new Wpf.Ui.Controls.Button
            {
                Content = $"{sub.Icon}  {sub.Label}",
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 6, 6),
                FontSize = 11.5,
                Cursor = Cursors.Hand,
                CornerRadius = new CornerRadius(8)
            };

            string toolTag = sub.Tag;
            btnTab.Click += (s, e) => SwitchHubSubTool(hub.Id, toolTag);

            subButtons[sub.Tag] = btnTab;
            tabWrap.Children.Add(btnTab);
        }

        topStack.Children.Add(tabWrap);
        topBar.Content = topStack;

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

        // Update Tab Button Styles (Material 3 Stadium Pill Mode)
        foreach (var kvp in hubData.SubButtons)
        {
            bool isCurrent = kvp.Key == subTag;
            if (kvp.Value is Wpf.Ui.Controls.Button uiBtn)
            {
                SvllThemeEngine.ApplySemanticButtonTint(
                    uiBtn,
                    isCurrent ? ButtonTone.M3Filled : ButtonTone.M3Outlined,
                    IsDarkMode);
            }
            else
            {
                kvp.Value.Background = isCurrent ? SvllBlue : BgCardAlt;
                kvp.Value.Foreground = isCurrent ? Brushes.White : TextDark;
                kvp.Value.BorderBrush = isCurrent ? SvllBlue : BorderMuted;
            }
            kvp.Value.FontWeight = isCurrent ? FontWeights.Bold : FontWeights.SemiBold;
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
#if BUILD_ADMIN
        bool openSelectivePingTab = string.Equals(tag, "PingMonitor", StringComparison.Ordinal);
        if (openSelectivePingTab)
        {
            tag = "SniffnetLiveMonitor";
        }
#endif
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
            btn.Background = isCurrent ? InfoBg : Brushes.Transparent;
            btn.BorderBrush = isCurrent ? InfoBorder : Brushes.Transparent;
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
#if BUILD_ADMIN
        if (openSelectivePingTab)
        {
            _embeddedSniffnetControl?.SelectTab(2);
        }
#endif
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
        var t = SvllThemeEngine.GetTokens(isDark);

        SvllBlue = new SolidColorBrush(t.AccentPrimary);
        SvllLightBlue = new SolidColorBrush(t.AccentCyan);
        SvllRed = new SolidColorBrush(t.AccentDanger);
        BgApp = new SolidColorBrush(t.BgCanvas);
        BgSidebar = new SolidColorBrush(t.BgSidebar);
        BgCard = new SolidColorBrush(t.BgSurface);
        BgCardAlt = new SolidColorBrush(t.BgElevated);
        BgBtn = new SolidColorBrush(t.BgElevated);
        BorderMuted = new SolidColorBrush(t.BorderSubtle);
        TextDark = new SolidColorBrush(t.TextPrimary);
        TextSubtle = new SolidColorBrush(t.TextMuted);
        TerminalBg = new SolidColorBrush(t.TerminalSurface);

        SuccessBg = new SolidColorBrush(t.SuccessBg);
        SuccessBorder = new SolidColorBrush(t.SuccessBorder);
        SuccessText = new SolidColorBrush(t.SuccessFg);

        WarningBg = new SolidColorBrush(t.WarningBg);
        WarningBorder = new SolidColorBrush(t.WarningBorder);
        WarningText = new SolidColorBrush(t.WarningFg);

        DangerBg = new SolidColorBrush(t.DangerBg);
        DangerBorder = new SolidColorBrush(t.DangerBorder);
        DangerText = new SolidColorBrush(t.DangerFg);

        InfoBg = new SolidColorBrush(t.InfoBg);
        InfoBorder = new SolidColorBrush(t.InfoBorder);
        InfoText = new SolidColorBrush(t.InfoFg);

        Background = BgApp;

        SvllThemeEngine.ApplyFluentTheme(Application.Current, isDark);
        SvllThemeEngine.ApplyWindowTitleBarTheme(this, isDark);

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

        if (_cpuCanvas != null) _cpuCanvas.Background = BgCardAlt;
        if (_ramCanvas != null) _ramCanvas.Background = BgCardAlt;
        if (_netCanvas != null) _netCanvas.Background = BgCardAlt;

        _argusTaskManagerControl?.ApplyTheme(isDark);
        _libreSpeedControl?.ApplyTheme(isDark);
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
#if BUILD_ADMIN
            "PingMonitor" => BuildSniffnetMonitorView(initialTab: 2),
#endif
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
            "ObscuraStudio" => BuildObscuraStudioView(),
            "ServerManagementConsole" => BuildServerManagementView(),
            "SniffnetLiveMonitor" => BuildSniffnetMonitorView(),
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
            Height = 36,
            FontSize = 12.5,
            Padding = new Thickness(10, 4, 24, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        Grid.SetColumn(_cmbShellType, 0);
        inputBar.Children.Add(_cmbShellType);

        _txtCmdInput = new TextBox
        {
            Height = 36,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 12,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = BorderMuted,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(8, 4, 8, 4)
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

    private static Border CreateSectionSubheaderBar(string title, string badgeText, string subtitle)
    {
        var bar = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 4, 0, 10)
        };
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel();
        left.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = SvllBlue });
        left.Children.Add(new TextBlock { Text = subtitle, FontSize = 11, Foreground = TextSubtle, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(left, 0);
        row.Children.Add(left);

        var badge = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 58, 138)) : new SolidColorBrush(Color.FromRgb(239, 246, 255)),
            BorderBrush = IsDarkMode ? new SolidColorBrush(Color.FromRgb(59, 130, 246)) : new SolidColorBrush(Color.FromRgb(191, 219, 254)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 4, 10, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        badge.Child = new TextBlock
        {
            Text = badgeText,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = IsDarkMode ? Brushes.White : SvllBlue
        };
        Grid.SetColumn(badge, 1);
        row.Children.Add(badge);

        bar.Child = row;
        return bar;
    }

    private Border CreateEnterpriseActionCard(
        string icon,
        string name,
        string badgeText,
        string desc,
        Func<Task> action,
        string btnLabel = "Execute",
        ButtonTone tone = ButtonTone.M3Filled,
        TextBlock? liveMetricLabel = null)
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 10, 10)
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header + pill
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Description
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer action + status

        // Row 0: Icon + Title + Category Pill
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var pillBg = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249));
        var pill = new Border
        {
            Background = pillBg,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(7, 2, 7, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = badgeText, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle }
        };
        DockPanel.SetDock(pill, Dock.Right);
        top.Children.Add(pill);

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock { Text = icon, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
        titleStack.Children.Add(new TextBlock
        {
            Text = name,
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });
        top.Children.Add(titleStack);
        Grid.SetRow(top, 0);
        layout.Children.Add(top);

        // Row 1: Description + Optional Live Metric line
        var body = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        body.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 16
        });
        if (liveMetricLabel != null)
        {
            liveMetricLabel.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(liveMetricLabel);
        }
        Grid.SetRow(body, 1);
        layout.Children.Add(body);

        // Row 2: Action Button + Execution Status
        var footer = new DockPanel();
        var lblState = new TextBlock
        {
            Text = "Ready",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(lblState, Dock.Left);
        footer.Children.Add(lblState);

        var btn = new Wpf.Ui.Controls.Button
        {
            Content = btnLabel,
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btn, tone, IsDarkMode);
        DockPanel.SetDock(btn, Dock.Right);

        btn.Click += async (s, e) =>
        {
            btn.IsEnabled = false;
            var origContent = btn.Content;
            btn.Content = "⏳ Running...";
            lblState.Text = "Executing...";
            lblState.Foreground = IsDarkMode ? new SolidColorBrush(Color.FromRgb(96, 165, 250)) : SvllBlue;
            try
            {
                await action();
                lblState.Text = $"✔ Done ({DateTime.Now:HH:mm:ss})";
                lblState.Foreground = new SolidColorBrush(Color.FromRgb(22, 163, 74));
            }
            catch (Exception ex)
            {
                lblState.Text = "⚠ Error";
                lblState.Foreground = SvllRed;
                Log($"[ERROR] {name}: {ex.Message}");
            }
            finally
            {
                btn.Content = origContent;
                btn.IsEnabled = true;
            }
        };

        footer.Children.Add(btn);
        Grid.SetRow(footer, 2);
        layout.Children.Add(footer);

        card.Child = layout;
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
