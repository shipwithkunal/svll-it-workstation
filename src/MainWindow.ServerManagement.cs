#if BUILD_ADMIN
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private const string MeshConfigPath = @"C:\meshcentral\meshcentral-data\config.json";
    private const string MeshDbPath = @"C:\meshcentral\meshcentral-data\meshcentral.db";
    private const string RelayInstallDir = @"C:\svll-relay";

    private DispatcherTimer? _hub10RefreshTimer;
    private bool _hub10IsRefreshing = false;
    private bool _hub10IsVisible = false;
    private Action<bool>? _hub10AdminModeHandler;

    // Status UI references for Hub 10
    private TextBlock _h10RelayBadge = null!;
    private TextBlock _h10RelayDetails = null!;
    private TextBlock _h10MeshBadge = null!;
    private TextBlock _h10MeshDetails = null!;
    private TextBlock _h10AegisBadge = null!;
    private TextBlock _h10AegisDetails = null!;
    private TextBox _h10LogBox = null!;

    // Configuration inputs
    private PasswordBox _h10NewPassBox = null!;
    private PasswordBox _h10ConfirmPassBox = null!;
    private CheckBox _h10ChkDesktopPass = null!;
    private CheckBox _h10ChkRelayPass = null!;
    private CheckBox _h10ChkMeshPass = null!;

    private TextBox _h10IdleMinutesBox = null!;
    private TextBox _h10MaxAttemptsBox = null!;
    private TextBox _h10LockoutSecBox = null!;
    private CheckBox _h10ChkBlockNewMeshAccounts = null!;

    public UIElement BuildServerManagementView()
    {
        var rootGrid = new Grid();
        bool isUnlockedShown = false;

        void ShowContent()
        {
            if (isUnlockedShown && rootGrid.Children.Count > 0 && rootGrid.Children[0] is ScrollViewer)
            {
                return;
            }
            isUnlockedShown = true;
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildHub10MainContent());
            if (_hub10IsVisible)
            {
                StartHub10Monitor();
            }
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Hub 10: All-Server Management Console", ShowContent));
        }
        else
        {
            ShowContent();
        }

        if (_hub10AdminModeHandler != null)
        {
            AdminAuthService.Instance.AdminModeChanged -= _hub10AdminModeHandler;
        }
        _hub10AdminModeHandler = (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                isUnlockedShown = false;
                StopHub10Monitor();
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("Hub 10: All-Server Management Console", ShowContent));
            }
            else if (!isUnlockedShown)
            {
                ShowContent();
            }
        });
        AdminAuthService.Instance.AdminModeChanged += _hub10AdminModeHandler;

        rootGrid.IsVisibleChanged += (_, e) =>
        {
            _hub10IsVisible = e.NewValue is bool b && b;
            if (_hub10IsVisible && AdminAuthService.Instance.IsAdminMode && isUnlockedShown)
            {
                StartHub10Monitor();
            }
            else
            {
                StopHub10Monitor();
            }
        };

        return rootGrid;
    }

    private void StartHub10Monitor()
    {
        if (_hub10RefreshTimer != null)
        {
            _hub10RefreshTimer.Stop();
        }

        _hub10RefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _hub10RefreshTimer.Tick += async (_, _) =>
        {
            if (_hub10IsVisible && WindowState != WindowState.Minimized)
            {
                await RefreshHub10StatusAsync();
            }
        };
        _hub10RefreshTimer.Start();
        _ = RefreshHub10StatusAsync();
    }

    private void StopHub10Monitor()
    {
        try { _hub10RefreshTimer?.Stop(); } catch { }
    }

    private UIElement BuildHub10MainContent()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = BgApp
        };

        var root = new StackPanel { Margin = new Thickness(12) };

        root.Children.Add(BuildHub10Header());
        root.Children.Add(BuildHub10ServerCardsRow());
        root.Children.Add(BuildHub10SecurityAndTimerRow());
        root.Children.Add(BuildHub10OperationsLogCard());

        scroll.Content = root;
        return scroll;
    }

    private UIElement BuildHub10Header()
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 12)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        titleRow.Children.Add(new TextBlock
        {
            Text = "🖥️ Hub 10: All-Server Management Console",
            FontSize = 18,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleRow.Children.Add(Hub7Badge("ADMIN EXCLUSIVE", Color.FromRgb(22, 101, 52), Color.FromRgb(220, 252, 231)));
        titleRow.Children.Add(Hub7Badge("RELAY :5000 + MESH :8086", Color.FromRgb(30, 64, 175), Color.FromRgb(219, 234, 254)));
        left.Children.Add(titleRow);

        left.Children.Add(new TextBlock
        {
            Text = "Monitor live status, restart servers, synchronize Admin passwords, and configure unified inactivity auto-lock timers.",
            FontSize = 11.5,
            Foreground = TextSubtle
        });
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(Hub7HeaderButton("🔄 Refresh Status", Brushes.White, TextDark, async () =>
        {
            await RefreshHub10StatusAsync();
            AppendHub10Log("Refreshed all server statuses and live policy readings.");
        }, "Query Windows services, TCP ports, Relay health API, and MeshCentral config"));

        right.Children.Add(Hub7HeaderButton("⚡ Restart ALL Servers", new SolidColorBrush(Color.FromRgb(254, 243, 199)), new SolidColorBrush(Color.FromRgb(146, 64, 14)), async () =>
        {
            if (MessageBox.Show("Restart SvllRelay (:5000), MeshCentral (:8086), and NEON Agent Listener (:5055)?",
                "Restart All Servers", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            await RestartAllServersAsync();
        }, "Gracefully restart SvllRelay, MeshCentral, and NEON Agent Listener"));

        right.Children.Add(Hub7HeaderButton("🔒 Lock Hub", new SolidColorBrush(Color.FromRgb(254, 242, 242)), SvllRed, () =>
        {
            AdminAuthService.Instance.LockAdmin();
        }, "Lock Admin consoles immediately"));

        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        card.Content = grid;
        return card;
    }

    private UIElement BuildHub10ServerCardsRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Card 1: SVLL Relay Server (:5000)
        _h10RelayBadge = new TextBlock { Text = "CHECKING...", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle };
        _h10RelayDetails = new TextBlock { Text = "Probing SvllRelay service & :5000 API...", FontSize = 11, Foreground = TextSubtle, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10) };
        var relayActions = new WrapPanel();
        relayActions.Children.Add(BuildHub10ActionBtn("▶ Start", true, async () => await ControlWindowsServiceAsync("SvllRelay", "start")));
        relayActions.Children.Add(BuildHub10ActionBtn("⏹ Stop", false, async () => await ControlWindowsServiceAsync("SvllRelay", "stop")));
        relayActions.Children.Add(BuildHub10ActionBtn("🔄 Restart", true, async () => await ControlWindowsServiceAsync("SvllRelay", "restart")));
        relayActions.Children.Add(BuildHub10ActionBtn("📦 Deploy Latest", false, async () => await DeployLatestRelayBinariesAsync()));
        relayActions.Children.Add(BuildHub10ActionBtn("🌐 Open :5000", false, () => { OpenExternalUrl(AdminAuthService.Instance.GetRelayServerUrl()); return Task.CompletedTask; }));
        var relayCard = BuildHub10ServerCard("🛰️ SVLL Fleet Relay Server (:5000)", _h10RelayBadge, _h10RelayDetails, relayActions);
        Grid.SetColumn(relayCard, 0);
        grid.Children.Add(relayCard);

        // Card 2: MeshCentral Web Console (:8086)
        _h10MeshBadge = new TextBlock { Text = "CHECKING...", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle };
        _h10MeshDetails = new TextBlock { Text = "Probing meshcentral.exe & :8086...", FontSize = 11, Foreground = TextSubtle, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10) };
        var meshActions = new WrapPanel();
        meshActions.Children.Add(BuildHub10ActionBtn("▶ Start", true, async () => await ControlMeshCentralAsync("start")));
        meshActions.Children.Add(BuildHub10ActionBtn("⏹ Stop", false, async () => await ControlMeshCentralAsync("stop")));
        meshActions.Children.Add(BuildHub10ActionBtn("🔄 Restart", true, async () => await ControlMeshCentralAsync("restart")));
        meshActions.Children.Add(BuildHub10ActionBtn("🛠️ Register Boot Service", false, async () => await RegisterMeshCentralBootServiceAsync()));
        meshActions.Children.Add(BuildHub10ActionBtn("🌐 Open :8086", false, () => { OpenExternalUrl(AdminAuthService.Instance.GetMeshCentralUrl()); return Task.CompletedTask; }));
        var meshCard = BuildHub10ServerCard("🕸️ MeshCentral Web Server (:8086)", _h10MeshBadge, _h10MeshDetails, meshActions);
        Grid.SetColumn(meshCard, 2);
        grid.Children.Add(meshCard);

        // Card 3: AegisMesh Listener (:5055) + Turbo Share (:5056)
        _h10AegisBadge = new TextBlock { Text = "CHECKING...", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle };
        _h10AegisDetails = new TextBlock { Text = "Checking listener ports :5055 / :5056...", FontSize = 11, Foreground = TextSubtle, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10) };
        var aegisActions = new WrapPanel();
        aegisActions.Children.Add(BuildHub10ActionBtn("🔄 Restart :5055", true, async () =>
        {
            try
            {
                SvllMeshListener.Instance.Stop();
                await Task.Delay(300);
                SvllMeshListener.Instance.Start(SvllMeshListener.DefaultPort);
                AppendHub10Log("Restarted NEON Agent Listener on TCP port 5055.");
            }
            catch (Exception ex) { AppendHub10Log($"Failed to restart NEON Agent Listener: {ex.Message}"); }
            await RefreshHub10StatusAsync();
        }));
        aegisActions.Children.Add(BuildHub10ActionBtn("🛡️ Repair Firewall Ports", false, async () => await RepairAllServerFirewallPortsAsync()));
        aegisActions.Children.Add(BuildHub10ActionBtn("⚙️ Boot Auto-Start Script", false, async () => await RunServerAutoStartScriptAsync()));
        var aegisCard = BuildHub10ServerCard("⚡ NEON Agent & File Server (:5055 / :5056)", _h10AegisBadge, _h10AegisDetails, aegisActions);
        Grid.SetColumn(aegisCard, 4);
        grid.Children.Add(aegisCard);

        return grid;
    }

    private UIElement BuildHub10SecurityAndTimerRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left Card: Unified Password Change
        var passCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            VerticalAlignment = VerticalAlignment.Stretch
        };

        var pStack = new StackPanel();
        pStack.Children.Add(new TextBlock { Text = "🔐 Change Admin Password Across All Servers", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextDark });
        pStack.Children.Add(new TextBlock
        {
            Text = "Synchronize a new master administrator password across Desktop Admin/CCTV panels, Fleet Relay (:5000), and MeshCentral (:8086).",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 10)
        });

        pStack.Children.Add(new TextBlock { Text = "New Master Password (min 4 chars):", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        _h10NewPassBox = new PasswordBox { Height = 36, Padding = new Thickness(10, 4, 10, 4), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 8), BorderBrush = BorderMuted };
        pStack.Children.Add(_h10NewPassBox);

        pStack.Children.Add(new TextBlock { Text = "Confirm New Password:", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        _h10ConfirmPassBox = new PasswordBox { Height = 36, Padding = new Thickness(10, 4, 10, 4), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 10), BorderBrush = BorderMuted };
        pStack.Children.Add(_h10ConfirmPassBox);

        _h10ChkDesktopPass = new CheckBox { Content = "Desktop App (Admin Panels, CCTV Panels & Terminal)", IsChecked = true, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) };
        _h10ChkRelayPass = new CheckBox { Content = "SVLL Fleet Relay Web Dashboard (:5000)", IsChecked = true, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) };
        _h10ChkMeshPass = new CheckBox { Content = "MeshCentral Web Admin Account (:8086 — restarts MeshCentral)", IsChecked = true, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 12) };
        pStack.Children.Add(_h10ChkDesktopPass);
        pStack.Children.Add(_h10ChkRelayPass);
        pStack.Children.Add(_h10ChkMeshPass);

        pStack.Children.Add(BuildHub10ActionBtn("🔐 Apply New Password to Selected Servers", true, async () => await ApplyUnifiedPasswordChangeAsync()));
        passCard.Content = pStack;
        Grid.SetColumn(passCard, 0);
        grid.Children.Add(passCard);

        // Right Card: Active Lock Timer & Brute-Force Policy
        var policyCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            VerticalAlignment = VerticalAlignment.Stretch
        };

        var tStack = new StackPanel();
        tStack.Children.Add(new TextBlock { Text = "⏱️ Active Auto-Lock Timer & Security Policy", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextDark });
        tStack.Children.Add(new TextBlock
        {
            Text = "Configure inactivity auto-lock duration and invalid-login brute-force protection for Desktop Admin/CCTV, Remote Sessions, Relay (:5000), and MeshCentral (:8086).",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 10)
        });

        tStack.Children.Add(new TextBlock { Text = "Inactivity Auto-Lock Timeout (minutes, 1–240):", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        _h10IdleMinutesBox = new TextBox
        {
            Text = ((int)Math.Max(1, Math.Round(AdminAuthService.Instance.InactivityAutoLockTimeout.TotalMinutes))).ToString(),
            Height = 36,
            Padding = new Thickness(10, 4, 10, 4),
            FontSize = 12.5,
            Margin = new Thickness(0, 0, 0, 6),
            BorderBrush = BorderMuted
        };
        tStack.Children.Add(_h10IdleMinutesBox);

        var presetRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        foreach (int mins in new[] { 3, 5, 10, 15, 30, 60 })
        {
            int mVal = mins;
            presetRow.Children.Add(BuildHub10ActionBtn($"{mVal}m", false, () =>
            {
                _h10IdleMinutesBox.Text = mVal.ToString();
                return Task.CompletedTask;
            }));
        }
        tStack.Children.Add(presetRow);

        var bfGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        bfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        bfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftBf = new StackPanel();
        leftBf.Children.Add(new TextBlock { Text = "Max Failed Logins (3–20):", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        _h10MaxAttemptsBox = new TextBox { Text = "5", Height = 36, FontSize = 12.5, Padding = new Thickness(10, 4, 10, 4), BorderBrush = BorderMuted };
        leftBf.Children.Add(_h10MaxAttemptsBox);
        Grid.SetColumn(leftBf, 0);
        bfGrid.Children.Add(leftBf);

        var rightBf = new StackPanel();
        rightBf.Children.Add(new TextBlock { Text = "Lockout Cooldown (sec, 15–3600):", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 4) });
        _h10LockoutSecBox = new TextBox { Text = "60", Height = 36, FontSize = 12.5, Padding = new Thickness(10, 4, 10, 4), BorderBrush = BorderMuted };
        rightBf.Children.Add(_h10LockoutSecBox);
        Grid.SetColumn(rightBf, 2);
        bfGrid.Children.Add(rightBf);
        tStack.Children.Add(bfGrid);

        _h10ChkBlockNewMeshAccounts = new CheckBox
        {
            Content = "Disable public self-registration in MeshCentral (newAccounts = false)",
            IsChecked = true,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 12)
        };
        tStack.Children.Add(_h10ChkBlockNewMeshAccounts);

        tStack.Children.Add(BuildHub10ActionBtn("💾 Save & Apply Lock Time & Policy to All Servers", true, async () => await ApplyUnifiedLockTimeAndPolicyAsync()));
        policyCard.Content = tStack;
        Grid.SetColumn(policyCard, 2);
        grid.Children.Add(policyCard);

        return grid;
    }

    private UIElement BuildHub10OperationsLogCard()
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14)
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "📋 Server Management Activity Log", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = TextDark, Margin = new Thickness(0, 0, 0, 8) });

        _h10LogBox = new TextBox
        {
            Height = 140,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            Padding = new Thickness(8)
        };
        stack.Children.Add(_h10LogBox);

        card.Content = stack;
        return card;
    }

    private Border BuildHub10ServerCard(string title, TextBlock statusBadge, TextBlock detailsBlock, Panel actionPanel)
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14)
        };

        var stack = new StackPanel();
        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var lblTitle = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = TextDark, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(lblTitle, 0);
        topRow.Children.Add(lblTitle);

        var badgePill = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Child = statusBadge
        };
        Grid.SetColumn(badgePill, 1);
        topRow.Children.Add(badgePill);

        stack.Children.Add(topRow);
        stack.Children.Add(detailsBlock);
        stack.Children.Add(actionPanel);
        card.Child = stack;
        return card;
    }

    private Button BuildHub10ActionBtn(string label, bool primary, Func<Task> onClick)
    {
        var btn = new Button
        {
            Content = label,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 0, 6, 6),
            Background = primary ? SvllBlue : BgCardAlt,
            Foreground = primary ? Brushes.White : TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(primary ? 0 : 1),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        btn.Click += async (_, _) =>
        {
            btn.IsEnabled = false;
            try { await onClick(); }
            finally { btn.IsEnabled = true; }
        };
        return btn;
    }

    private async Task RefreshHub10StatusAsync()
    {
        if (_hub10IsRefreshing || _h10RelayBadge == null) return;
        _hub10IsRefreshing = true;
        try
        {
            string relayBase = AdminAuthService.Instance.GetRelayServerUrl();
            if (string.IsNullOrWhiteSpace(relayBase) || relayBase.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase))
                relayBase = "http://192.168.10.222:5000";
            relayBase = relayBase.TrimEnd('/');

            var snap = await Task.Run(async () =>
            {
                var (relaySvcState, relaySvcStart) = ProbeWindowsService("SvllRelay");
                bool port5000Open = ProbeTcpPort("127.0.0.1", 5000, 600);
                string relaySummary = $"Service: {relaySvcState} ({relaySvcStart}) | Port 5000: {(port5000Open ? "Listening" : "Closed")}";
                bool relayOnline = port5000Open;
                int relayIdle = 15, relayMaxFail = 5, relayLockSec = 60;

                try
                {
                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                    http.DefaultRequestHeaders.Add("X-SVLL-Key", BuildConstants.RelayApiKey);
                    string statusJson = await http.GetStringAsync($"{relayBase}/panel/api/server/status");
                    using var doc = JsonDocument.Parse(statusJson);
                    var r = doc.RootElement;
                    string ver = r.TryGetProperty("relayVersion", out var vEl) ? (vEl.GetString() ?? "1.5") : "1.5";
                    long upSec = r.TryGetProperty("uptimeSeconds", out var uEl) ? uEl.GetInt64() : 0;
                    int devCnt = r.TryGetProperty("deviceCount", out var dEl) ? dEl.GetInt32() : 0;
                    int onCnt = r.TryGetProperty("onlineCount", out var oEl) ? oEl.GetInt32() : 0;
                    int tktCnt = r.TryGetProperty("ticketCount", out var tEl) ? tEl.GetInt32() : 0;
                    relayIdle = r.TryGetProperty("idleTimeoutMinutes", out var iEl) ? iEl.GetInt32() : 15;
                    relayMaxFail = r.TryGetProperty("maxFailedAttempts", out var mEl) ? mEl.GetInt32() : 5;
                    relayLockSec = r.TryGetProperty("lockoutSeconds", out var lEl) ? lEl.GetInt32() : 60;
                    relayOnline = true;
                    relaySummary = $"Service: {relaySvcState} ({relaySvcStart}) | Version served: v{ver}\nOnline Fleet: {onCnt}/{devCnt} PCs | Tickets: {tktCnt} | Uptime: {TimeSpan.FromSeconds(upSec):hh\\:mm\\:ss}\nWeb Lock: {relayIdle}m idle | Lockout: {relayMaxFail} attempts / {relayLockSec}s";
                }
                catch
                {
                    if (port5000Open)
                    {
                        relaySummary += "\nLive API reachable; restart SvllRelay via 'Deploy Latest' to expose server stats.";
                    }
                }

                var (meshSvcState, meshSvcStart) = ProbeWindowsService("meshcentral.exe");
                bool port8086Open = ProbeTcpPort("127.0.0.1", 8086, 600);
                int meshNodeCount = CountMeshCentralNodes();
                var (meshIdle, meshSession, meshInvalidCount, meshNewAcc) = ReadMeshCentralPolicy();
                string meshSummary = $"Service: {meshSvcState} ({meshSvcStart}) | Port 8086 SSL: {(port8086Open ? "Listening" : "Closed")}\nRegistered Nodes: {meshNodeCount} | Self-Register: {(meshNewAcc ? "Enabled" : "Disabled")}\nIdle Auto-Lock: {meshIdle}m (Session: {meshSession}m) | Max Bad Logins: {meshInvalidCount}";

                bool port5055Open = SvllMeshListener.Instance.IsRunning || ProbeTcpPort("127.0.0.1", 5055, 400);
                bool port5056Open = ProbeTcpPort("127.0.0.1", 5056, 400);
                int deskIdle = (int)Math.Max(1, Math.Round(AdminAuthService.Instance.InactivityAutoLockTimeout.TotalMinutes));
                string aegisSummary = $"Inbuilt Mesh (:5055): {(port5055Open ? "Active" : "Stopped")} ({SvllMeshListener.Instance.ConnectedCount} connected)\nTurbo File Server (:5056): {(port5056Open ? "Listening" : "Stopped")}\nDesktop Lock: {deskIdle}m | Lockout: {AdminAuthService.MaxFailedAttempts} fails / {AdminAuthService.BruteForceLockoutDuration.TotalSeconds:F0}s";

                return (relayOnline, relaySummary, port8086Open, meshSummary, port5055Open, aegisSummary, relayIdle, relayMaxFail, relayLockSec, meshNewAcc);
            });

            _h10RelayBadge.Text = snap.relayOnline ? "● ONLINE" : "● OFFLINE";
            _h10RelayBadge.Foreground = snap.relayOnline ? SuccessText : SvllRed;
            _h10RelayDetails.Text = snap.relaySummary;

            _h10MeshBadge.Text = snap.port8086Open ? "● ONLINE" : "● OFFLINE";
            _h10MeshBadge.Foreground = snap.port8086Open ? SuccessText : SvllRed;
            _h10MeshDetails.Text = snap.meshSummary;

            _h10AegisBadge.Text = snap.port5055Open ? "● ACTIVE" : "● IDLE";
            _h10AegisBadge.Foreground = snap.port5055Open ? SuccessText : WarningText;
            _h10AegisDetails.Text = snap.aegisSummary;
        }
        catch { }
        finally
        {
            _hub10IsRefreshing = false;
        }
    }

    private async Task ControlWindowsServiceAsync(string serviceName, string action)
    {
        string cmd = action.ToLowerInvariant() switch
        {
            "start" => $"sc.exe config \"{serviceName}\" start= auto | Out-Null; net.exe start \"{serviceName}\"",
            "stop" => $"net.exe stop \"{serviceName}\"",
            _ => $"net.exe stop \"{serviceName}\"; Start-Sleep -Seconds 2; sc.exe config \"{serviceName}\" start= auto | Out-Null; net.exe start \"{serviceName}\""
        };

        AppendHub10Log($"Executing service '{action}' on '{serviceName}'...");
        bool ok = await RunElevatedPowerShellAsync(cmd);
        AppendHub10Log(ok ? $"Service '{serviceName}' action '{action}' completed." : $"Service '{serviceName}' action '{action}' failed or was cancelled.");
        await RefreshHub10StatusAsync();
    }

    private async Task ControlMeshCentralAsync(string action)
    {
        if (SvllWindowsService.ServiceExists("meshcentral.exe"))
        {
            await ControlWindowsServiceAsync("meshcentral.exe", action);
            return;
        }

        string cmd = action.ToLowerInvariant() switch
        {
            "stop" => "Get-NetTCPConnection -LocalPort 8086 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }",
            _ => "Get-NetTCPConnection -LocalPort 8086 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }; Start-Sleep -Seconds 1; Start-Process cmd.exe -ArgumentList '/c C:\\meshcentral\\start_meshcentral.bat' -WindowStyle Minimized"
        };

        AppendHub10Log($"Executing MeshCentral standalone '{action}'...");
        await RunElevatedPowerShellAsync(cmd);
        await Task.Delay(2500);
        await RefreshHub10StatusAsync();
    }

    private async Task RegisterMeshCentralBootServiceAsync()
    {
        string ps =
            "Get-NetTCPConnection -LocalPort 8086 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }; " +
            "if (Test-Path 'C:\\meshcentral\\WinService\\daemon\\meshcentral.exe') { & 'C:\\meshcentral\\WinService\\daemon\\meshcentral.exe' install } " +
            "else { Set-Location 'C:\\meshcentral'; node 'C:\\meshcentral\\WinService\\winservice.js' --install }; " +
            "sc.exe config 'meshcentral.exe' start= auto | Out-Null; " +
            "sc.exe failure 'meshcentral.exe' reset= 0 actions= restart/5000/restart/5000/restart/5000 | Out-Null; " +
            "netsh advfirewall firewall add rule name='MeshCentral Web Console (8086)' dir=in action=allow protocol=TCP localport=8086 enable=yes profile=any | Out-Null; " +
            "net.exe start 'meshcentral.exe'";

        AppendHub10Log("Registering MeshCentral (:8086) as an Automatic Windows Service...");
        bool ok = await RunElevatedPowerShellAsync(ps);
        AppendHub10Log(ok ? "MeshCentral service registered and started for automatic boot." : "MeshCentral service registration failed or was cancelled.");
        await Task.Delay(2000);
        await RefreshHub10StatusAsync();
    }

    private async Task DeployLatestRelayBinariesAsync()
    {
        string srcPublish = @"D:\SVLL-WORKSTATION\svll-it-workstation\backend\SvllRelayServer\bin\publish";
        if (!Directory.Exists(srcPublish))
        {
            AppendHub10Log($"Publish directory not found: {srcPublish}");
            return;
        }

        string ps =
            "net.exe stop SvllRelay; Start-Sleep -Seconds 2; " +
            $"Copy-Item '{srcPublish}\\*' '{RelayInstallDir}\\' -Recurse -Force; " +
            "sc.exe config SvllRelay start= auto | Out-Null; " +
            "sc.exe failure SvllRelay reset= 0 actions= restart/5000/restart/5000/restart/5000 | Out-Null; " +
            "net.exe start SvllRelay";

        AppendHub10Log("Deploying latest Relay Server binaries to C:\\svll-relay\\ and restarting SvllRelay...");
        bool ok = await RunElevatedPowerShellAsync(ps);
        AppendHub10Log(ok ? "Latest Relay binaries deployed and SvllRelay restarted." : "Relay deployment failed or was cancelled.");
        await RefreshHub10StatusAsync();
    }

    private async Task RepairAllServerFirewallPortsAsync()
    {
        string ps =
            "netsh advfirewall firewall add rule name='SVLL Relay Server (5000)' dir=in action=allow protocol=TCP localport=5000 enable=yes profile=any | Out-Null; " +
            "netsh advfirewall firewall add rule name='MeshCentral Web Console (8086)' dir=in action=allow protocol=TCP localport=8086 enable=yes profile=any | Out-Null; " +
            "netsh advfirewall firewall add rule name='SVLL_Mesh_5055_In' dir=in action=allow protocol=TCP localport=5055 enable=yes profile=any | Out-Null; " +
            "netsh advfirewall firewall add rule name='SVLL_TurboShare_5056_In' dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any | Out-Null";

        AppendHub10Log("Applying Windows Firewall allow rules for ports 5000, 8086, 5055, and 5056...");
        bool ok = await RunElevatedPowerShellAsync(ps);
        AppendHub10Log(ok ? "Firewall rules updated for all server ports." : "Firewall repair failed or was cancelled.");
    }

    private async Task RunServerAutoStartScriptAsync()
    {
        string batPath = @"D:\SVLL-WORKSTATION\svll-it-workstation\backend\SvllRelayServer\setup_server_autostart.bat";
        if (!File.Exists(batPath))
        {
            AppendHub10Log($"Script not found: {batPath}");
            return;
        }
        AppendHub10Log($"Launching elevated server boot setup script: {batPath}");
        await RunElevatedPowerShellAsync($"Start-Process cmd.exe -ArgumentList '/c \"{batPath}\"' -Wait");
        await RefreshHub10StatusAsync();
    }

    private async Task RestartAllServersAsync()
    {
        AppendHub10Log("Restarting SvllRelay, MeshCentral, and AegisMesh Listener...");
        try
        {
            SvllMeshListener.Instance.Stop();
            await Task.Delay(250);
            SvllMeshListener.Instance.Start(SvllMeshListener.DefaultPort);
        }
        catch { }

        string ps =
            "net.exe stop SvllRelay; Start-Sleep -Seconds 1; net.exe start SvllRelay; " +
            "if (Get-Service 'meshcentral.exe' -ErrorAction SilentlyContinue) { net.exe stop 'meshcentral.exe'; Start-Sleep -Seconds 2; net.exe start 'meshcentral.exe' } " +
            "else { Get-NetTCPConnection -LocalPort 8086 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }; Start-Sleep -Seconds 1; if (Test-Path 'C:\\meshcentral\\start_meshcentral.bat') { Start-Process cmd.exe -ArgumentList '/c C:\\meshcentral\\start_meshcentral.bat' -WindowStyle Minimized } }";

        bool ok = await RunElevatedPowerShellAsync(ps);
        AppendHub10Log(ok ? "All servers restarted." : "Server restart failed or cancelled.");
        await Task.Delay(2500);
        await RefreshHub10StatusAsync();
    }

    private async Task ApplyUnifiedPasswordChangeAsync()
    {
        string newPass = _h10NewPassBox.Password;
        string confirm = _h10ConfirmPassBox.Password;

        if (string.IsNullOrWhiteSpace(newPass) || newPass.Length < 4)
        {
            MessageBox.Show("Password must be at least 4 characters long.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!string.Equals(newPass, confirm, StringComparison.Ordinal))
        {
            MessageBox.Show("New Password and Confirm Password do not match.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var summary = new List<string>();

        if (_h10ChkDesktopPass.IsChecked == true)
        {
            bool ok = AdminAuthService.Instance.SetPasswordAuthenticated(newPass);
            summary.Add(ok ? "Desktop Admin & CCTV password updated." : "Desktop password update failed.");
        }

        if (_h10ChkRelayPass.IsChecked == true)
        {
            bool relayApiOk = await PushRelaySettingsAsync(null, null, null, newPass);
            if (!relayApiOk && Directory.Exists(RelayInstallDir))
            {
                string b64Pass = Convert.ToBase64String(Encoding.UTF8.GetBytes(newPass));
                string ps =
                    $"$p = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{b64Pass}')); " +
                    "$salt = [Convert]::ToBase64String((1..16 | ForEach-Object { Get-Random -Minimum 0 -Maximum 256 }) -as [byte[]]); " +
                    "$sha = [Security.Cryptography.SHA256]::Create(); " +
                    "$hash = [Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($p + $salt + 'SVLL_SECURE_ADMIN_SALT_v7'))); " +
                    $"$cfgPath = '{RelayInstallDir}\\relay_security.json'; " +
                    "$cfg = if (Test-Path $cfgPath) { Get-Content $cfgPath -Raw | ConvertFrom-Json } else { [pscustomobject]@{ IdleTimeoutMinutes=15; MaxFailedAttempts=5; LockoutSeconds=60 } }; " +
                    "$cfg | Add-Member -NotePropertyName PasswordSalt -NotePropertyValue $salt -Force; " +
                    "$cfg | Add-Member -NotePropertyName PasswordHash -NotePropertyValue $hash -Force; " +
                    "$cfg | ConvertTo-Json | Set-Content $cfgPath -Encoding UTF8";
                relayApiOk = await RunElevatedPowerShellAsync(ps);
            }
            summary.Add(relayApiOk ? "Relay Web Panel (:5000) password updated." : "Relay Web Panel password update failed.");
        }

        if (_h10ChkMeshPass.IsChecked == true)
        {
            if (File.Exists(MeshDbPath) && File.Exists(@"C:\meshcentral\node_modules\meshcentral\pass.js"))
            {
                string b64Pass = Convert.ToBase64String(Encoding.UTF8.GetBytes(newPass));
                string nodeJs =
                    "const fs=require('fs'), pc=require('C:/meshcentral/node_modules/meshcentral/pass.js'); " +
                    $"const pw=Buffer.from('{b64Pass}','base64').toString('utf8'); " +
                    $"const p='{MeshDbPath.Replace("\\", "/")}'; " +
                    "const lines=fs.readFileSync(p,'utf8').split(/\\r?\\n/).filter(Boolean); " +
                    "pc.hash(pw,(err,salt,hash)=>{ if(err) process.exit(2); let updated=false; const out=lines.map(l=>{ try{ const o=JSON.parse(l); if(o&&o._id==='user//admin'){ o.salt=salt; o.hash=hash; o.passchange=Math.floor(Date.now()/1000); updated=true; return JSON.stringify(o);} }catch{} return l; }); if(!updated) process.exit(3); fs.writeFileSync(p,out.join('\\n')+'\\n'); console.log('MESH_PASS_UPDATED'); });";
                string tmpJs = Path.Combine(Path.GetTempPath(), $"svll_mesh_pw_{Guid.NewGuid():N}.js");
                await File.WriteAllTextAsync(tmpJs, nodeJs);
                string ps =
                    "if (Get-Service 'meshcentral.exe' -ErrorAction SilentlyContinue) { net.exe stop 'meshcentral.exe'; Start-Sleep -Seconds 2 }; " +
                    $"node '{tmpJs}'; Remove-Item '{tmpJs}' -Force -ErrorAction SilentlyContinue; " +
                    "if (Get-Service 'meshcentral.exe' -ErrorAction SilentlyContinue) { net.exe start 'meshcentral.exe' }";
                bool meshOk = await RunElevatedPowerShellAsync(ps);
                summary.Add(meshOk ? "MeshCentral (:8086) admin password updated & service restarted." : "MeshCentral password update failed.");
            }
            else
            {
                summary.Add("MeshCentral local database not found on this host (skipped :8086).");
            }
        }

        _h10NewPassBox.Clear();
        _h10ConfirmPassBox.Clear();
        string resultText = string.Join("\n", summary);
        AppendHub10Log(resultText.Replace("\n", " | "));
        MessageBox.Show(resultText, "Unified Password Update", MessageBoxButton.OK, MessageBoxImage.Information);
        await RefreshHub10StatusAsync();
    }

    private async Task ApplyUnifiedLockTimeAndPolicyAsync()
    {
        if (!int.TryParse(_h10IdleMinutesBox.Text.Trim(), out int idleMinutes)) idleMinutes = 15;
        if (!int.TryParse(_h10MaxAttemptsBox.Text.Trim(), out int maxAttempts)) maxAttempts = 5;
        if (!int.TryParse(_h10LockoutSecBox.Text.Trim(), out int lockoutSeconds)) lockoutSeconds = 60;

        idleMinutes = Math.Clamp(idleMinutes, 1, 240);
        maxAttempts = Math.Clamp(maxAttempts, 3, 20);
        lockoutSeconds = Math.Clamp(lockoutSeconds, 15, 3600);
        bool blockNewAccounts = _h10ChkBlockNewMeshAccounts.IsChecked == true;

        var summary = new List<string>();

        // 1. Desktop App (Admin, CCTV, Terminal, AegisMesh Remote Window)
        AdminAuthService.Instance.SetAutoLockTimeoutMinutes(idleMinutes);
        summary.Add($"Desktop & Remote Viewer idle lock set to {idleMinutes}m.");

        // 2. Relay Web Dashboard (:5000)
        bool relayOk = await PushRelaySettingsAsync(idleMinutes, maxAttempts, lockoutSeconds, null);
        if (!relayOk && Directory.Exists(RelayInstallDir))
        {
            string ps =
                $"$cfgPath = '{RelayInstallDir}\\relay_security.json'; " +
                "$cfg = if (Test-Path $cfgPath) { Get-Content $cfgPath -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }; " +
                $"$cfg | Add-Member -NotePropertyName IdleTimeoutMinutes -NotePropertyValue {idleMinutes} -Force; " +
                $"$cfg | Add-Member -NotePropertyName MaxFailedAttempts -NotePropertyValue {maxAttempts} -Force; " +
                $"$cfg | Add-Member -NotePropertyName LockoutSeconds -NotePropertyValue {lockoutSeconds} -Force; " +
                "$cfg | ConvertTo-Json | Set-Content $cfgPath -Encoding UTF8";
            relayOk = await RunElevatedPowerShellAsync(ps);
        }
        summary.Add(relayOk ? $"Relay (:5000) idle lock set to {idleMinutes}m, lockout {maxAttempts}/{lockoutSeconds}s." : "Relay policy sync skipped/failed.");

        // 3. MeshCentral (:8086)
        if (File.Exists(MeshConfigPath))
        {
            try
            {
                string raw = await File.ReadAllTextAsync(MeshConfigPath);
                var root = JsonNode.Parse(raw)?.AsObject();
                if (root != null)
                {
                    var dom = root["domains"]?[""]?.AsObject();
                    if (dom != null)
                    {
                        dom["userSessionIdleTimeout"] = idleMinutes;
                        dom["logoutOnIdleSessionTimeout"] = true;
                        dom["newAccounts"] = !blockNewAccounts;
                    }
                    var settings = root["settings"]?.AsObject();
                    if (settings != null)
                    {
                        settings["sessionTime"] = Math.Max(idleMinutes, 15);
                        int cooloffMins = Math.Max(1, (int)Math.Ceiling(lockoutSeconds / 60.0));
                        settings["maxInvalidLogin"] = new JsonObject
                        {
                            ["time"] = 10,
                            ["count"] = maxAttempts,
                            ["coolofftime"] = cooloffMins
                        };
                    }

                    string updatedJson = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                    string tmpCfg = Path.Combine(Path.GetTempPath(), $"meshcfg_{Guid.NewGuid():N}.json");
                    await File.WriteAllTextAsync(tmpCfg, updatedJson);
                    string ps =
                        $"Copy-Item '{tmpCfg}' '{MeshConfigPath}' -Force; Remove-Item '{tmpCfg}' -Force -ErrorAction SilentlyContinue; " +
                        "if (Get-Service 'meshcentral.exe' -ErrorAction SilentlyContinue) { net.exe stop 'meshcentral.exe'; Start-Sleep -Seconds 2; net.exe start 'meshcentral.exe' }";
                    bool meshOk = await RunElevatedPowerShellAsync(ps);
                    summary.Add(meshOk ? $"MeshCentral (:8086) config updated ({idleMinutes}m lock) & restarted." : "MeshCentral config update failed.");
                }
            }
            catch (Exception ex)
            {
                summary.Add($"MeshCentral config error: {ex.Message}");
            }
        }

        string msg = string.Join("\n", summary);
        AppendHub10Log(msg.Replace("\n", " | "));
        MessageBox.Show(msg, "Unified Policy Applied", MessageBoxButton.OK, MessageBoxImage.Information);
        await RefreshHub10StatusAsync();
    }

    private static async Task<bool> PushRelaySettingsAsync(int? idleMinutes, int? maxAttempts, int? lockoutSeconds, string? newPassword)
    {
        try
        {
            string relayBase = AdminAuthService.Instance.GetRelayServerUrl();
            if (string.IsNullOrWhiteSpace(relayBase) || relayBase.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase))
                relayBase = "http://192.168.10.222:5000";

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            http.DefaultRequestHeaders.Add("X-SVLL-Key", BuildConstants.RelayApiKey);
            var payload = new
            {
                idleTimeoutMinutes = idleMinutes,
                maxFailedAttempts = maxAttempts,
                lockoutSeconds = lockoutSeconds,
                newPassword = newPassword
            };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var resp = await http.PostAsync($"{relayBase.TrimEnd('/')}/panel/api/server/settings", content);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static (string State, string StartType) ProbeWindowsService(string serviceName)
    {
        try
        {
            using var svc = new ServiceController(serviceName);
            return (svc.Status.ToString(), svc.StartType.ToString());
        }
        catch
        {
            return ("Not Installed", "N/A");
        }
    }

    private static bool ProbeTcpPort(string host, int port, int timeoutMs)
    {
        try
        {
            using var client = new TcpClient();
            var task = client.ConnectAsync(host, port);
            return task.Wait(timeoutMs) && client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static int CountMeshCentralNodes()
    {
        try
        {
            if (!File.Exists(MeshDbPath)) return 0;
            var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadLines(MeshDbPath))
            {
                if (string.IsNullOrWhiteSpace(line) || !line.Contains("\"type\":\"node\"", StringComparison.Ordinal)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    if (doc.RootElement.TryGetProperty("type", out var t) && t.GetString() == "node" &&
                        doc.RootElement.TryGetProperty("_id", out var id))
                    {
                        nodeIds.Add(id.GetString() ?? "");
                    }
                }
                catch { }
            }
            return nodeIds.Count;
        }
        catch
        {
            return 0;
        }
    }

    private static (int IdleTimeout, int SessionTime, int MaxInvalidCount, bool NewAccounts) ReadMeshCentralPolicy()
    {
        try
        {
            if (!File.Exists(MeshConfigPath)) return (15, 15, 5, false);
            using var doc = JsonDocument.Parse(File.ReadAllText(MeshConfigPath));
            var root = doc.RootElement;
            int idle = 15, session = 15, maxBad = 5;
            bool newAcc = false;

            if (root.TryGetProperty("domains", out var doms) && doms.TryGetProperty("", out var defDom))
            {
                if (defDom.TryGetProperty("userSessionIdleTimeout", out var iEl)) idle = iEl.GetInt32();
                if (defDom.TryGetProperty("newAccounts", out var nEl)) newAcc = nEl.GetBoolean();
            }
            if (root.TryGetProperty("settings", out var settings))
            {
                if (settings.TryGetProperty("sessionTime", out var sEl)) session = sEl.GetInt32();
                if (settings.TryGetProperty("maxInvalidLogin", out var mEl) && mEl.TryGetProperty("count", out var cEl)) maxBad = cEl.GetInt32();
            }
            return (idle, session, maxBad, newAcc);
        }
        catch
        {
            return (15, 15, 5, false);
        }
    }

    private static async Task<bool> RunElevatedPowerShellAsync(string psCommands)
    {
        return await Task.Run(() =>
        {
            string tmpPs1 = Path.Combine(Path.GetTempPath(), $"svll_srv_{Guid.NewGuid():N}.ps1");
            try
            {
                File.WriteAllText(tmpPs1, psCommands, Encoding.UTF8);
                bool isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{tmpPs1}\"",
                    UseShellExecute = !isAdmin,
                    Verb = isAdmin ? "" : "runas",
                    CreateNoWindow = isAdmin,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using var proc = Process.Start(psi);
                if (proc == null) return false;
                proc.WaitForExit(90000);
                return proc.ExitCode == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { if (File.Exists(tmpPs1)) File.Delete(tmpPs1); } catch { }
            }
        });
    }

    private static void OpenExternalUrl(string url)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(url))
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
        }
        catch { }
    }

    private void AppendHub10Log(string line)
    {
        if (_h10LogBox == null) return;
        Dispatcher.Invoke(() =>
        {
            _h10LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}\r\n");
            _h10LogBox.ScrollToEnd();
        });
    }
}
#endif
