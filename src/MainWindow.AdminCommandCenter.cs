// =============================================================================
// SVLL IT Workstation v8.3 — Admin Command Center (Hub 7 Rebuilt)
// Centralized Executive NOC Deck: 1-Click "Take Remote" + Live Connected Fleet
// Inbuilt SVLL Mesh Agent Listener, Direct LAN Port 21118, and Real-time Vitals.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // ─── State for Hub 7 ─────────────────────────────────────────────────────
    private static DispatcherTimer? _hub7RefreshTimer;
    private Action<bool>? _hub7AdminModeHandler;
    private StackPanel _hub7DeviceListPanel = null!;
    private TextBox _hub7SearchBox = null!;
    private ComboBox _hub7BranchFilter = null!;
    private string _hub7StatusFilter = "ALL"; // ALL, ONLINE, ALERTS, MESH
    private TextBlock _hub7TotalCounter = null!;
    private TextBlock _hub7OnlineCounter = null!;
    private TextBlock _hub7MeshCounter = null!;
    private TextBlock _hub7AlertCounter = null!;
    private Border _hub7RelayBanner = null!;
    private Border _hub7TelemetryDeck = null!;

    // Take Remote Card Controls
    private TextBox _trTargetBox = null!;
    private PasswordBox _trPasswordBox = null!;
    private TextBox _trPasswordRevealBox = null!;
    private CheckBox _trShowPasswordChk = null!;
    private ComboBox _trModeCombo = null!;
    private RemoteDeviceItem? _selectedFleetDevice = null;

    // ─── Entry Point ─────────────────────────────────────────────────────────
    public UIElement BuildAdminCommandCenterView()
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
            rootGrid.Children.Add(BuildHub7MainContent());
            StartHub7ServicesAndTimer();
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Admin Command Center", ShowContent));
        }
        else
        {
            ShowContent();
        }

        if (_hub7AdminModeHandler != null)
        {
            AdminAuthService.Instance.AdminModeChanged -= _hub7AdminModeHandler;
        }
        _hub7AdminModeHandler = (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                isUnlockedShown = false;
                StopHub7ServicesAndTimer();
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("Admin Command Center", ShowContent));
            }
            else if (!isUnlockedShown)
            {
                ShowContent();
            }
        });
        AdminAuthService.Instance.AdminModeChanged += _hub7AdminModeHandler;

        rootGrid.IsVisibleChanged += (_, e) =>
        {
            bool visible = e.NewValue is bool b && b;
            if (!visible)
            {
                _hub7RefreshTimer?.Stop();
            }
            else if (AdminAuthService.Instance.IsAdminMode && isUnlockedShown)
            {
                _hub7RefreshTimer?.Start();
                RefreshHub7FleetUiSafe();
            }
        };

        return rootGrid;
    }

    private bool _hub7MeshEventsHooked = false;

    private void StartHub7ServicesAndTimer()
    {
        // 1. Ensure Inbuilt NEON Listener is running on Port 5055 cleanly without port conflict
        try
        {
            NeonAgentService.Instance.StopInboundListenerOnly();
            if (!SvllMeshListener.Instance.IsRunning)
            {
                SvllMeshListener.Instance.Start(SvllMeshListener.DefaultPort);
            }
        }
        catch { }

        if (!_hub7MeshEventsHooked)
        {
            _hub7MeshEventsHooked = true;
            SvllMeshListener.Instance.ClientConnected += OnHub7MeshClientChanged;
            SvllMeshListener.Instance.ClientDisconnected += OnHub7MeshClientDisconnected;
        }

        // 2. Fetch latest fleet immediately on console open / unlock so users appear without waiting
        _ = Task.Run(async () =>
        {
            try
            {
                await CloudSyncService.Instance.PollFleetAsync();
                Dispatcher.Invoke(() =>
                {
                    if (_hub7DeviceListPanel != null)
                    {
                        Hub7RenderDeviceCards();
                        Hub7UpdateCounters();
                        Hub7RefreshRelayBanner();
                        Hub7RefreshTelemetryDeck();
                    }
                });
            }
            catch { }
        });

        // 3. Start UI auto-refresh timer (every 15 seconds)
        _hub7RefreshTimer?.Stop();
        _hub7RefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _hub7RefreshTimer.Tick += async (s, e) =>
        {
            if (WindowState == WindowState.Minimized || _hub7DeviceListPanel?.IsVisible != true) return;
            await CloudSyncService.Instance.PollFleetAsync();
            Hub7RenderDeviceCards();
            Hub7UpdateCounters();
            Hub7RefreshRelayBanner();
            Hub7RefreshTelemetryDeck();
        };
        _hub7RefreshTimer.Start();
    }

    private void OnHub7MeshClientChanged(ConnectedMeshClient _) => RefreshHub7FleetUiSafe();
    private void OnHub7MeshClientDisconnected(string _) => RefreshHub7FleetUiSafe();

    private void RefreshHub7FleetUiSafe()
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_hub7DeviceListPanel == null) return;
            Hub7RenderDeviceCards();
            Hub7UpdateCounters();
            Hub7RefreshRelayBanner();
            Hub7RefreshTelemetryDeck();
        });
    }

    private void StopHub7ServicesAndTimer()
    {
        _hub7RefreshTimer?.Stop();
        _hub7RefreshTimer = null;
        if (_hub7MeshEventsHooked)
        {
            SvllMeshListener.Instance.ClientConnected -= OnHub7MeshClientChanged;
            SvllMeshListener.Instance.ClientDisconnected -= OnHub7MeshClientDisconnected;
            _hub7MeshEventsHooked = false;
        }
    }

    // ─── Main Content Layout ─────────────────────────────────────────────────
    private UIElement BuildHub7MainContent()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var root = new StackPanel { Margin = new Thickness(10) };

        // 1. Executive NOC Header
        root.Children.Add(BuildHub7Header());

        // 2. Status & Inbuilt Mesh Listener Banner
        root.Children.Add(BuildHub7RelayAndMeshBanner());

        // 3. Four Fleet Quick Metrics Cards
        root.Children.Add(BuildHub7MetricsRow());

        // 4. CARD 1: "⚡ TAKE REMOTE CONTROL" (Primary Centerpiece)
        root.Children.Add(BuildHub7TakeRemoteCard());

        // 5. CARD 2: "🖥️ CONNECTED FLEET WORKSTATIONS" (Full Fleet Grid)
        root.Children.Add(BuildHub7ConnectedDevicesCard());

        scroll.Content = root;
        return scroll;
    }

    // ─── 1. Header ───────────────────────────────────────────────────────────
    private UIElement BuildHub7Header()
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        titleRow.Children.Add(new TextBlock
        {
            Text = "👑 Admin Command Center",
            FontSize = 18,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleRow.Children.Add(Hub7Badge("HUB 7", Color.FromRgb(30, 64, 175), Color.FromRgb(219, 234, 254)));
        titleRow.Children.Add(Hub7Badge("NEON AGENT ACTIVE", Color.FromRgb(5, 150, 105), Color.FromRgb(209, 250, 229)));
        titleRow.Children.Add(Hub7Badge("NEON 60FPS", Color.FromRgb(124, 58, 237), Color.FromRgb(237, 233, 254)));
        titleRow.Children.Add(Hub7Badge("CLOUDFLARE WAN", Color.FromRgb(234, 88, 12), Color.FromRgb(255, 237, 213)));
        left.Children.Add(titleRow);

        left.Children.Add(new TextBlock
        {
            Text = "Enterprise Zero-Touch Remote Desktop • Inbuilt NEON Agent Listener • Live Fleet Telemetry",
            FontSize = 11,
            Foreground = TextSubtle
        });
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // NEON Agent Listener Dialog Button
        var btnMeshInfo = Hub7HeaderButton("🛰️ NEON Listener: :5055", new SolidColorBrush(Color.FromRgb(245, 243, 255)), new SolidColorBrush(Color.FromRgb(124, 58, 237)), () =>
        {
            ShowInbuiltMeshListenerDialog();
        }, "View Inbuilt NEON Agent Listener details & live connected sockets");
        right.Children.Add(btnMeshInfo);

        // Sync Fleet Button
        var btnSync = Hub7HeaderButton("🔄 Sync Fleet", Brushes.White, TextDark, async () =>
        {
            btnMeshInfo.IsEnabled = false;
            await CloudSyncService.Instance.PollFleetAsync();
            Hub7RenderDeviceCards();
            Hub7UpdateCounters();
            Hub7RefreshRelayBanner();
            Hub7RefreshTelemetryDeck();
            btnMeshInfo.IsEnabled = true;
        }, "Poll latest heartbeat data from relay and LAN agents");
        right.Children.Add(btnSync);

        // Push Update All Button
        System.Windows.Controls.Button? btnPushUpdateAll = null;
        btnPushUpdateAll = Hub7HeaderButton($"⬆ Push v{BuildConstants.AppVersion}", new SolidColorBrush(Color.FromRgb(236, 253, 245)), new SolidColorBrush(Color.FromRgb(4, 120, 87)), async () =>
        {
            var targets = CloudSyncService.Instance.CachedFleet
                .Where(d => !d.IsLocalHost &&
                            !string.Equals(d.Hostname, Environment.MachineName, StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(d.RemoteEngine, "AdminProtected", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (targets.Count == 0)
            {
                MessageBox.Show("No remote fleet devices found yet. Click Sync Fleet first.", "Push Update", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show(
                    $"Push silent SVLL v{BuildConstants.AppVersion} upgrade command to {targets.Count} fleet workstation(s) connected on port 5055?\n\nNote: PCs not currently connected on 5055 will still auto-prompt via Relay /api/version or can be upgraded via MeshCentral (:8086).",
                    "Bulk Fleet Upgrade", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            if (btnPushUpdateAll != null) btnPushUpdateAll.IsEnabled = false;
            int sentCount = 0;
            try
            {
                string relayBase = AdminAuthService.Instance.GetRelayServerUrl();
                if (string.IsNullOrWhiteSpace(relayBase) || relayBase.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase))
                    relayBase = "http://192.168.10.222:5000";
                relayBase = relayBase.TrimEnd('/');

                string updatePs =
                    $"Start-Process powershell -WindowStyle Hidden -ArgumentList '-NoProfile -ExecutionPolicy Bypass -Command \"irm {relayBase}/u | iex\"'";

                foreach (var dev in targets)
                {
                    string cmdId = Guid.NewGuid().ToString("N")[..8];
                    bool sent = await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(dev.Hostname, cmdId, updatePs, "powershell");
                    if (!sent && !string.IsNullOrWhiteSpace(dev.IpAddress))
                    {
                        sent = await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(dev.IpAddress, cmdId, updatePs, "powershell");
                    }
                    if (sent) sentCount++;
                }

                MessageBox.Show(
                    $"Silent v{BuildConstants.AppVersion} upgrade command delivered to {sentCount} of {targets.Count} workstation(s).\n\nFor remaining/offline PCs, use MeshCentral (:8086 -> Run Command) or let users accept the automatic Update Available popup.",
                    "Bulk Fleet Upgrade", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Bulk update failed: {ex.Message}", "Push Update Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (btnPushUpdateAll != null) btnPushUpdateAll.IsEnabled = true;
            }
        }, $"Push silent v{BuildConstants.AppVersion} update to all connected client PCs");
        right.Children.Add(btnPushUpdateAll);

        // Export CSV Button
        var btnExport = Hub7HeaderButton("📄 Export CSV", Brushes.White, TextDark, () =>
        {
            try
            {
                string csv = FleetRegistryService.Instance.ExportFleetCsv();
                string path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "SVLL_Fleet_Export.csv");
                System.IO.File.WriteAllText(path, csv);
                MessageBox.Show($"Fleet registry exported successfully to:\n{path}", "Export Successful", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }, "Export fleet device records to CSV on your Desktop");
        right.Children.Add(btnExport);

        // Server Settings Button
        var btnCfg = Hub7HeaderButton("⚙️ Settings", Brushes.White, TextDark, () =>
        {
            ShowServerSettingsDialog();
        }, "Configure Cloud Relay Server URL and network settings");
        right.Children.Add(btnCfg);

        // Lock Admin Mode
        var btnLock = Hub7HeaderButton("🔒 Lock", new SolidColorBrush(Color.FromRgb(254, 242, 242)), SvllRed, () =>
        {
            AdminAuthService.Instance.LockAdmin();
        }, "Lock Admin Mode");
        right.Children.Add(btnLock);

        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        card.Content = grid;
        return card;
    }

    // ─── 2. Relay & Inbuilt Mesh Listener Banner ──────────────────────────────
    private UIElement BuildHub7RelayAndMeshBanner()
    {
        _hub7RelayBanner = new Border
        {
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 0, 10)
        };
        Hub7RefreshRelayBanner();
        return _hub7RelayBanner;
    }

    private void Hub7RefreshRelayBanner()
    {
        if (_hub7RelayBanner == null) return;

        bool relayOk = CloudSyncService.Instance.IsRelayReachable;
        string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
        bool meshOk = SvllMeshListener.Instance.IsRunning;
        int meshCount = SvllMeshListener.Instance.ConnectedCount;

        _hub7RelayBanner.Background = relayOk
            ? new SolidColorBrush(Color.FromRgb(240, 253, 244))
            : new SolidColorBrush(Color.FromRgb(254, 242, 242));
        _hub7RelayBanner.BorderBrush = relayOk
            ? new SolidColorBrush(Color.FromRgb(187, 247, 208))
            : new SolidColorBrush(Color.FromRgb(254, 202, 202));
        _hub7RelayBanner.BorderThickness = new Thickness(1.5);
        _hub7RelayBanner.Padding = new Thickness(14, 8, 14, 8);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var info = new StackPanel();

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock
        {
            Text = relayOk ? "🟢  Corporate Relay Connected" : "🔴  Relay Server Unreachable",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = relayOk ? new SolidColorBrush(Color.FromRgb(22, 101, 52)) : SvllRed
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = $"  —  {relayUrl}",
            FontSize = 11,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center
        });
        info.Children.Add(titleRow);

        var subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        subRow.Children.Add(new TextBlock
        {
            Text = $"🛰️ Inbuilt NEON Agent Listener: {(meshOk ? $"ONLINE (Port {SvllMeshListener.Instance.ActivePort}) • {meshCount} Agent(s) Active" : "OFFLINE")}",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = meshOk ? new SolidColorBrush(Color.FromRgb(109, 40, 217)) : TextSubtle
        });
        subRow.Children.Add(new TextBlock
        {
            Text = "  •  Fleet auto-syncs every 15s  •  NEON Agent Cloudflare Gateway active",
            FontSize = 10,
            Foreground = TextSubtle
        });
        info.Children.Add(subRow);

        Grid.SetColumn(info, 0);
        grid.Children.Add(info);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var btnRetry = new Button
        {
            Content = "⟳ Reconnect",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 4, 10, 4),
            Cursor = Cursors.Hand
        };
        btnRetry.Click += async (s, e) =>
        {
            btnRetry.Content = "⏳";
            btnRetry.IsEnabled = false;
            await Task.Run(async () =>
            {
                AdminAuthService.Instance.ReloadConfig();
                CloudSyncService.Instance.Stop();
                CloudSyncService.Instance.Start(AdminAuthService.Instance.GetRelayServerUrl());
                await Task.Delay(2500);
            });
            btnRetry.Content = "⟳ Reconnect";
            btnRetry.IsEnabled = true;
            Hub7RefreshRelayBanner();
            Hub7RenderDeviceCards();
            Hub7UpdateCounters();
            Hub7RefreshTelemetryDeck();
        };
        right.Children.Add(btnRetry);

        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        _hub7RelayBanner.Child = grid;
    }

    // ─── 3. Four Fleet Quick Metrics Cards ────────────────────────────────────
    private UIElement BuildHub7MetricsRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        for (int i = 0; i < 4; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var devs = FleetRegistryService.Instance.GetAllDevices();
        int meshCount = SvllMeshListener.Instance.ConnectedCount;

        _hub7TotalCounter = MakeMetricValue(devs.Count.ToString(), SvllBlue);
        _hub7OnlineCounter = MakeMetricValue(devs.Count(d => d.Status == "Online").ToString(), new SolidColorBrush(Color.FromRgb(22, 101, 52)));
        _hub7MeshCounter = MakeMetricValue(meshCount.ToString(), new SolidColorBrush(Color.FromRgb(109, 40, 217)));
        _hub7AlertCounter = MakeMetricValue(devs.Count(d => d.Status == "SupportRequested").ToString(), SvllRed);

        (string icon, string label, TextBlock val, string sub, Color bg, Color border)[] cards =
        {
            ("🖥️", "TOTAL FLEET", _hub7TotalCounter, "Registered workstations", Color.FromRgb(239, 246, 255), Color.FromRgb(191, 219, 254)),
            ("🟢", "ONLINE NOW", _hub7OnlineCounter, "Ready for 1-click remote", Color.FromRgb(240, 253, 244), Color.FromRgb(187, 247, 208)),
            ("🛰️", "NEON AGENT LIVE", _hub7MeshCounter, "Live sockets on port 5055", Color.FromRgb(245, 243, 255), Color.FromRgb(221, 214, 254)),
            ("🚨", "NEED ASSISTANCE", _hub7AlertCounter, "Active user support beacons", Color.FromRgb(254, 242, 242), Color.FromRgb(254, 202, 202))
        };

        for (int i = 0; i < cards.Length; i++)
        {
            var (icon, label, val, sub, bg, border) = cards[i];
            var card = new Border
            {
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 3 ? 0 : 4, 0)
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = $"{icon}  {label}", FontSize = 9.5, FontWeight = FontWeights.ExtraBold, Foreground = TextSubtle });
            sp.Children.Add(val);
            sp.Children.Add(new TextBlock { Text = sub, FontSize = 9.5, Foreground = TextSubtle, Margin = new Thickness(0, 2, 0, 0) });
            card.Child = sp;
            Grid.SetColumn(card, i);
            grid.Children.Add(card);
        }

        return grid;
    }

    private TextBlock MakeMetricValue(string text, Brush brush) =>
        new TextBlock { Text = text, FontSize = 24, FontWeight = FontWeights.ExtraBold, Foreground = brush, Margin = new Thickness(0, 2, 0, 0) };

    private void Hub7UpdateCounters()
    {
        try
        {
            var devs = FleetRegistryService.Instance.GetAllDevices();
            int meshCount = SvllMeshListener.Instance.ConnectedCount;

            if (_hub7TotalCounter != null) _hub7TotalCounter.Text = devs.Count.ToString();
            if (_hub7OnlineCounter != null) _hub7OnlineCounter.Text = devs.Count(d => d.Status == "Online").ToString();
            if (_hub7MeshCounter != null) _hub7MeshCounter.Text = meshCount.ToString();
            if (_hub7AlertCounter != null) _hub7AlertCounter.Text = devs.Count(d => d.Status == "SupportRequested").ToString();
        }
        catch { }
    }

    // ─── 4. CARD 1: "⚡ TAKE REMOTE CONTROL" (Primary Centerpiece) ───────────
    private UIElement BuildHub7TakeRemoteCard()
    {
        var card = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate-900 NOC Theme
            BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Emerald-500 Glowing Accent
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 12),
            Effect = new DropShadowEffect
            {
                BlurRadius = 16,
                ShadowDepth = 2,
                Opacity = 0.28,
                Color = Color.FromRgb(16, 185, 129)
            }
        };

        var mainStack = new StackPanel();

        // Card Header Row
        var headGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var headLeft = new StackPanel { Orientation = Orientation.Horizontal };
        headLeft.Children.Add(new TextBlock
        {
            Text = "⚡ TAKE REMOTE CONTROL",
            FontSize = 15,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });
        headLeft.Children.Add(Hub7Badge("1-CLICK DIRECT", Color.FromRgb(16, 185, 129), Color.FromArgb(40, 16, 185, 129)));
        headLeft.Children.Add(Hub7Badge("60 FPS LAN", Color.FromRgb(56, 189, 248), Color.FromArgb(40, 56, 189, 248)));
        Grid.SetColumn(headLeft, 0);
        headGrid.Children.Add(headLeft);

        var clearBtn = new Button
        {
            Content = "✖ Reset Deck",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 3, 8, 3),
            Cursor = Cursors.Hand
        };
        clearBtn.Click += (s, e) =>
        {
            _selectedFleetDevice = null;
            if (_trTargetBox != null) _trTargetBox.Text = "";
            if (_trPasswordBox != null) _trPasswordBox.Password = BuildConstants.DefaultRemotePassword;
            if (_trPasswordRevealBox != null) _trPasswordRevealBox.Text = BuildConstants.DefaultRemotePassword;
            Hub7RefreshTelemetryDeck();
            Hub7RenderDeviceCards();
        };
        Grid.SetColumn(clearBtn, 1);
        headGrid.Children.Add(clearBtn);

        mainStack.Children.Add(headGrid);

        // Two Column Working Deck:
        // Left Column (60%): Target Input, Protocol, Password, Action Button & Quick Utilities
        // Right Column (40%): Live Target Telemetry Pre-Flight Card
        var deckGrid = new Grid();
        deckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        deckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

        // Left Column: Interactive Connect Controls
        var leftControls = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };

        // 1. Target Input Field
        leftControls.Children.Add(new TextBlock
        {
            Text = "TARGET WORKSTATION (IP, HOSTNAME OR PARTNER ID)",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            Margin = new Thickness(0, 0, 0, 4)
        });

        _trTargetBox = new TextBox
        {
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Height = 36,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(8, 6, 8, 6),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };
        _trTargetBox.TextChanged += (s, e) =>
        {
            string typed = _trTargetBox.Text.Trim();
            if (!string.IsNullOrEmpty(typed))
            {
                var match = FleetRegistryService.Instance.GetAllDevices().FirstOrDefault(d =>
                    d.Hostname.Equals(typed, StringComparison.OrdinalIgnoreCase) ||
                    d.IpAddress.Equals(typed, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(d.RemoteId) && d.RemoteId.Replace(" ", "").Equals(typed.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)));
                if (match != null)
                {
                    _selectedFleetDevice = match;
                }
            }
            Hub7RefreshTelemetryDeck();
        };
        leftControls.Children.Add(_trTargetBox);

        // 2. Protocol Selection & Password Row
        var row2 = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Protocol Selector
        var modeStack = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
        modeStack.Children.Add(new TextBlock
        {
            Text = "CONNECTION PROTOCOL",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            Margin = new Thickness(0, 0, 0, 4)
        });

        _trModeCombo = new ComboBox
        {
            Height = 36,
            FontSize = 12.5,
            Padding = new Thickness(10, 4, 28, 4),
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = TextDark,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _trModeCombo.Items.Add("🌐 MeshCentral HTML5 Remote Portal (Browser)");
        _trModeCombo.Items.Add("⚡ NEON Agent Remote Desktop (Direct 60 FPS)");
        _trModeCombo.Items.Add("🪟 Windows RDP (MSTSC Port 3389)");
        _trModeCombo.Items.Add("🔴 AnyDesk Fallback");
        _trModeCombo.SelectedIndex = 0; // Default to MeshCentral Portal
        modeStack.Children.Add(_trModeCombo);
        Grid.SetColumn(modeStack, 0);
        row2.Children.Add(modeStack);

        // Password Box
        var passStack = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        passStack.Children.Add(new TextBlock
        {
            Text = "UNATTENDED PASSWORD",
            FontSize = 9.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            Margin = new Thickness(0, 0, 0, 4)
        });

        var passGrid = new Grid();
        passGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        passGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _trPasswordBox = new PasswordBox
        {
            Password = BuildConstants.DefaultRemotePassword,
            Height = 32,
            FontSize = 12,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            Padding = new Thickness(6, 4, 6, 4),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _trPasswordRevealBox = new TextBox
        {
            Text = BuildConstants.DefaultRemotePassword,
            Height = 32,
            FontSize = 12,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            Padding = new Thickness(6, 4, 6, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        _trPasswordBox.PasswordChanged += (s, e) =>
        {
            if (_trPasswordRevealBox.Visibility == Visibility.Collapsed)
                _trPasswordRevealBox.Text = _trPasswordBox.Password;
        };
        _trPasswordRevealBox.TextChanged += (s, e) =>
        {
            if (_trPasswordRevealBox.Visibility == Visibility.Visible)
                _trPasswordBox.Password = _trPasswordRevealBox.Text;
        };

        Grid.SetColumn(_trPasswordBox, 0);
        Grid.SetColumn(_trPasswordRevealBox, 0);
        passGrid.Children.Add(_trPasswordBox);
        passGrid.Children.Add(_trPasswordRevealBox);

        _trShowPasswordChk = new CheckBox
        {
            Content = "👁️",
            ToolTip = "Show/Hide Password",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        _trShowPasswordChk.Click += (s, e) =>
        {
            bool show = _trShowPasswordChk.IsChecked == true;
            if (show)
            {
                _trPasswordRevealBox.Text = _trPasswordBox.Password;
                _trPasswordBox.Visibility = Visibility.Collapsed;
                _trPasswordRevealBox.Visibility = Visibility.Visible;
            }
            else
            {
                _trPasswordBox.Password = _trPasswordRevealBox.Text;
                _trPasswordRevealBox.Visibility = Visibility.Collapsed;
                _trPasswordBox.Visibility = Visibility.Visible;
            }
        };
        Grid.SetColumn(_trShowPasswordChk, 1);
        passGrid.Children.Add(_trShowPasswordChk);

        passStack.Children.Add(passGrid);
        Grid.SetColumn(passStack, 1);
        row2.Children.Add(passStack);

        leftControls.Children.Add(row2);

        // 3. Primary Action Buttons: MeshCentral HTML5, AegisMesh 60 FPS, & Windows Unattended RDP
        var actionBtnGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        actionBtnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        actionBtnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        actionBtnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });

        var btnMeshCentral = new Button
        {
            Content = "🌐 MESHCENTRAL HTML5",
            FontSize = 12.5,
            FontWeight = FontWeights.ExtraBold,
            Height = 42,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Emerald-500
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 6, 0)
        };
        btnMeshCentral.Click += (s, e) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = "https://192.168.10.222:8086", UseShellExecute = true }); } catch { }
        };
        Grid.SetColumn(btnMeshCentral, 0);
        actionBtnGrid.Children.Add(btnMeshCentral);

        var btnTakeRemote = new Button
        {
            Content = "⚡ 60 FPS INBUILT",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Height = 42,
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)), // Slate-800
            Foreground = Brushes.White,
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 6, 0)
        };
        btnTakeRemote.Click += (s, e) =>
        {
            string cleanTarget = (GetCurrentTargetIpOrHost() ?? "").Replace(" ", "");
            string host = _selectedFleetDevice?.Hostname ?? cleanTarget;
            string ip = _selectedFleetDevice?.IpAddress ?? cleanTarget;
            string user = _selectedFleetDevice?.LoggedInUser ?? "User";
            try { var rd = new MeshRemoteDesktopWindow(host, ip, user); rd.Owner = this; rd.Show(); } catch { }
        };
        Grid.SetColumn(btnTakeRemote, 1);
        actionBtnGrid.Children.Add(btnTakeRemote);

        var btnUnattendedRdp = new Button
        {
            Content = "🚀 RDP (3389)",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Height = 42,
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)), // Blue-600
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnUnattendedRdp.Click += (s, e) =>
        {
            string target = GetCurrentTargetIpOrHost();
            if (string.IsNullOrEmpty(target))
            {
                MessageBox.Show("Please select a target workstation or enter an IP address first.", "Target Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            FleetRegistryService.LaunchRdp(target);
        };
        Grid.SetColumn(btnUnattendedRdp, 2);
        actionBtnGrid.Children.Add(btnUnattendedRdp);

        leftControls.Children.Add(actionBtnGrid);

        // 4. Quick Utilities Toolbar
        var utilRow = new StackPanel { Orientation = Orientation.Horizontal };

        utilRow.Children.Add(Hub7DarkUtilBtn("⚡ Ping Host", async () =>
        {
            string target = GetCurrentTargetIpOrHost();
            if (string.IsNullOrEmpty(target)) { MessageBox.Show("Please enter a target IP or select a device first.", "Target Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            long ms = await FleetRegistryService.PingDeviceAsync(target);
            if (ms >= 0) MessageBox.Show($"Reply from {target}: {ms} ms latency 🟢", "Ping Success", MessageBoxButton.OK, MessageBoxImage.Information);
            else MessageBox.Show($"No ICMP reply from {target} 🔴\nHost may be offline or firewall blocking ping.", "Ping Timeout", MessageBoxButton.OK, MessageBoxImage.Warning);
        }));

        utilRow.Children.Add(Hub7DarkUtilBtn("💬 Message User", () =>
        {
            string target = GetCurrentTargetIpOrHost();
            if (string.IsNullOrEmpty(target)) { MessageBox.Show("Please enter a target IP or select a device first.", "Target Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            PromptAndSendMessageToUser(target);
        }));

        utilRow.Children.Add(Hub7DarkUtilBtn("💻 Remote Shell", () =>
        {
            string target = GetCurrentTargetIpOrHost();
            if (string.IsNullOrEmpty(target)) { MessageBox.Show("Please enter a target IP or select a device first.", "Target Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var dlg = new MeshRemoteTerminalDialog(target);
            dlg.Owner = this;
            dlg.Show();
        }));

        utilRow.Children.Add(Hub7DarkUtilBtn("📊 Task Manager", () =>
        {
            string target = GetCurrentTargetIpOrHost();
            if (string.IsNullOrEmpty(target)) { MessageBox.Show("Please enter a target IP or select a device first.", "Target Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var dlg = new MeshProcessManagerDialog(target);
            dlg.Owner = this;
            dlg.Show();
        }));

        leftControls.Children.Add(utilRow);

        Grid.SetColumn(leftControls, 0);
        deckGrid.Children.Add(leftControls);

        // Right Column: Target Telemetry Deck
        _hub7TelemetryDeck = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14)
        };
        Hub7RefreshTelemetryDeck();

        Grid.SetColumn(_hub7TelemetryDeck, 1);
        deckGrid.Children.Add(_hub7TelemetryDeck);

        mainStack.Children.Add(deckGrid);

        card.Child = mainStack;
        return card;
    }

    private string GetCurrentTargetIpOrHost()
    {
        if (_selectedFleetDevice != null && !string.IsNullOrEmpty(_selectedFleetDevice.IpAddress))
            return _selectedFleetDevice.IpAddress;

        string input = _trTargetBox?.Text.Trim() ?? "";
        return input;
    }

    private void LaunchTakeRemoteAction()
    {
        string target = _trTargetBox?.Text.Trim() ?? "";
        string password = _trPasswordBox?.Password ?? BuildConstants.DefaultRemotePassword;
        int modeIndex = _trModeCombo?.SelectedIndex ?? 0;

        if (string.IsNullOrEmpty(target))
        {
            MessageBox.Show("Please enter a target Hostname, IP address, or Partner ID -- or click any workstation in the fleet below.",
                "Target Required", MessageBoxButton.OK, MessageBoxImage.Warning);
            _trTargetBox?.Focus();
            return;
        }

        string cleanTarget = target.Replace(" ", "");

        switch (modeIndex)
        {
            case 0: // MeshCentral HTML5 Remote Portal (Browser)
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "https://192.168.10.222:8086", UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not open MeshCentral: {ex.Message}", "MeshCentral", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                break;

            case 1: // Inbuilt AegisMesh Remote Desktop (Direct 60 FPS)
                string host = _selectedFleetDevice?.Hostname ?? cleanTarget;
                string ip = _selectedFleetDevice?.IpAddress ?? cleanTarget;
                string user = _selectedFleetDevice?.LoggedInUser ?? "User";
                try
                {
                    var rdWin = new MeshRemoteDesktopWindow(host, ip, user);
                    rdWin.Owner = this;
                    rdWin.Show();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not open Remote Desktop: {ex.Message}", "Remote Viewer Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                break;

            case 2: // Windows RDP
                string rdpTarget = _selectedFleetDevice?.IpAddress ?? target;
                FleetRegistryService.LaunchRdp(rdpTarget);
                break;

            case 3: // AnyDesk Fallback
                string adId = _selectedFleetDevice?.AnyDeskId ?? target;
                FleetRegistryService.LaunchAnyDesk(adId, true);
                break;
        }
    }

    // ─── Target Telemetry Pre-Flight Deck ────────────────────────────────────
    private void Hub7RefreshTelemetryDeck()
    {
        if (_hub7TelemetryDeck == null) return;

        var dev = _selectedFleetDevice;
        var p = new StackPanel();

        if (dev == null)
        {
            // Standby View: Executive Fleet Remote Gateway Overview (No unwanted script walls)
            var headRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            headRow.Children.Add(new TextBlock
            {
                Text = "📡 NOC FLEET GATEWAY & TELEMETRY",
                FontSize = 11.5,
                FontWeight = FontWeights.ExtraBold,
                Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
                VerticalAlignment = VerticalAlignment.Center
            });
            headRow.Children.Add(Hub7Badge("GATEWAY ONLINE", Color.FromRgb(16, 185, 129), Color.FromArgb(40, 16, 185, 129)));
            p.Children.Add(headRow);

            var descBlock = new TextBlock
            {
                Text = "Live NOC telemetry deck. Select any workstation in the fleet below to inspect CPU/RAM vitals, remote shell, or launch 1-click remote control.",
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            p.Children.Add(descBlock);

            // Sleek summary status card
            var summaryCard = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(140, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var sStack = new StackPanel();

            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
            if (string.IsNullOrEmpty(relayUrl)) relayUrl = BuildConstants.DefaultRelayUrl;

            sStack.Children.Add(CreateTelemStatusLine("🛰️ Inbuilt NEON Listener:", $"Port {SvllMeshListener.Instance.ActivePort} (Direct LAN Sockets)", Color.FromRgb(56, 189, 248)));
            sStack.Children.Add(CreateTelemStatusLine("🌐 Cloudflare WAN Gateway:", relayUrl.Replace("https://", ""), Color.FromRgb(34, 197, 94)));
            sStack.Children.Add(CreateTelemStatusLine("⚡ Zero-Touch Protocol:", "NEON Agent 60 FPS Direct LAN & WAN", Color.FromRgb(168, 85, 247)));

            summaryCard.Child = sStack;
            p.Children.Add(summaryCard);

            // Clean action buttons row
            var actRow = new StackPanel { Orientation = Orientation.Horizontal };

            var btnOpenConsole = new Button
            {
                Content = "🌐 Open Console",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromRgb(234, 88, 12)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand
            };
            btnOpenConsole.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo { FileName = relayUrl, UseShellExecute = true }); } catch { }
            };
            actRow.Children.Add(btnOpenConsole);

            var btnCopyUser = new Button
            {
                Content = "📋 Copy User Installer",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand
            };
            btnCopyUser.Click += (s, e) =>
            {
                Clipboard.SetText("irm https://tinyurl.com/svll-user | iex");
                MessageBox.Show("User Workstation setup command copied:\n\nirm https://tinyurl.com/svll-user | iex", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            actRow.Children.Add(btnCopyUser);

            var btnCopyAdmin = new Button
            {
                Content = "📋 Copy Admin Installer",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromRgb(147, 51, 234)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 4, 10, 4),
                Cursor = Cursors.Hand
            };
            btnCopyAdmin.Click += (s, e) =>
            {
                Clipboard.SetText("irm https://tinyurl.com/svll-admin | iex");
                MessageBox.Show("Admin Command Center setup command copied:\n\nirm https://tinyurl.com/svll-admin | iex", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            actRow.Children.Add(btnCopyAdmin);

            p.Children.Add(actRow);

            _hub7TelemetryDeck.Child = p;
            return;
        }

        // Active Target Telemetry View (Device Selected)
        bool isAlert = dev.Status == "SupportRequested";
        bool isOnline = dev.Status == "Online" || isAlert;

        var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        topRow.Children.Add(new TextBlock
        {
            Text = isAlert ? "🚨 " : (isOnline ? "🟢 " : "⚪ "),
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center
        });
        topRow.Children.Add(new TextBlock
        {
            Text = dev.Hostname,
            FontSize = 14,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });
        topRow.Children.Add(Hub7Badge(isOnline ? "ONLINE" : "OFFLINE", isOnline ? Color.FromRgb(16, 185, 129) : Color.FromRgb(148, 163, 184), Color.FromArgb(40, 16, 185, 129)));
        p.Children.Add(topRow);

        p.Children.Add(new TextBlock
        {
            Text = $"👤 {dev.LoggedInUser}  •  🌐 {dev.IpAddress}  •  🏢 {dev.BranchLocation}",
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            Margin = new Thickness(0, 0, 0, 6)
        });

        // Vitals progress bars
        p.Children.Add(Hub7MiniBar("CPU Load", dev.CpuLoadPercent, Color.FromRgb(56, 189, 248)));
        p.Children.Add(Hub7MiniBar("RAM Usage", dev.RamUsagePercent, Color.FromRgb(168, 85, 247)));
        p.Children.Add(Hub7MiniBar("Disk C: Free", dev.DiskFreePercent > 0 ? dev.DiskFreePercent : 45.0, Color.FromRgb(16, 185, 129)));

        // Readiness pills
        var pillRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
        bool meshLive = SvllMeshListener.Instance.GetClient(dev.Hostname) != null;
        pillRow.Children.Add(Hub7Badge(meshLive ? "🛰️ NEON AGENT READY" : "🛰️ NEON AGENT IDLE", meshLive ? Color.FromRgb(16, 185, 129) : Color.FromRgb(148, 163, 184), Color.FromArgb(30, 148, 163, 184)));

        if (!string.IsNullOrEmpty(dev.RemoteId))
            pillRow.Children.Add(Hub7Badge($"⚡ ID: {dev.RemoteId}", Color.FromRgb(56, 189, 248), Color.FromArgb(30, 56, 189, 248)));

        p.Children.Add(pillRow);

        // Action Buttons Row inside Deck
        var telemActionRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        var btnTelemConnect = new Button
        {
            Content = "⚡ Connect NEON Agent",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnTelemConnect.Click += (s, e) => LaunchTakeRemoteAction();
        telemActionRow.Children.Add(btnTelemConnect);

        var btnTelemWeb = new Button
        {
            Content = "🌐 Web Console",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnTelemWeb.Click += (s, e) =>
        {
            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
            if (string.IsNullOrEmpty(relayUrl)) relayUrl = BuildConstants.DefaultRelayUrl;
            string url = $"{relayUrl.TrimEnd('/')}/?device={Uri.EscapeDataString(dev.RemoteId ?? dev.Hostname)}";
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
        };
        telemActionRow.Children.Add(btnTelemWeb);

        var btnTelemCopyIp = new Button
        {
            Content = "📋 Copy IP",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 3, 8, 3),
            Cursor = Cursors.Hand
        };
        btnTelemCopyIp.Click += (s, e) =>
        {
            Clipboard.SetText(dev.IpAddress);
            MessageBox.Show($"IP Address '{dev.IpAddress}' copied to clipboard!", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        telemActionRow.Children.Add(btnTelemCopyIp);
        p.Children.Add(telemActionRow);

        _hub7TelemetryDeck.Child = p;
    }

    private static UIElement CreateTelemStatusLine(string label, string value, Color valColor)
    {
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lbl = new TextBlock
        {
            Text = label,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184))
        };
        Grid.SetColumn(lbl, 0);
        grid.Children.Add(lbl);

        var val = new TextBlock
        {
            Text = value,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(valColor),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(val, 2);
        grid.Children.Add(val);

        return grid;
    }
    private UIElement Hub7MiniBar(string label, double percent, Color barColor)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var lbl = new TextBlock { Text = label, FontSize = 9.5, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)) };
        var val = new TextBlock { Text = $"{percent:0.#}%", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        Grid.SetColumn(lbl, 0);
        Grid.SetColumn(val, 1);
        top.Children.Add(lbl);
        top.Children.Add(val);
        sp.Children.Add(top);

        var bgBar = new Border
        {
            Height = 4,
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 2, 0, 0)
        };
        var fillGrid = new Grid();
        fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Clamp(percent, 0, 100), GridUnitType.Star) });
        fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 100 - percent), GridUnitType.Star) });

        var fillBar = new Border
        {
            Height = 4,
            Background = new SolidColorBrush(barColor),
            CornerRadius = new CornerRadius(2)
        };
        Grid.SetColumn(fillBar, 0);
        fillGrid.Children.Add(fillBar);
        bgBar.Child = fillGrid;
        sp.Children.Add(bgBar);

        return sp;
    }

    // ─── 5. CARD 2: "🖥️ CONNECTED FLEET WORKSTATIONS" (Fleet Grid) ───────────
    private UIElement BuildHub7ConnectedDevicesCard()
    {
        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var mainStack = new StackPanel();

        // 1. Toolbar Header Row
        var toolGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        toolGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        toolGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var toolLeft = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock
        {
            Text = "🖥️ Connected Fleet Workstations",
            FontSize = 15,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleRow.Children.Add(Hub7Badge("LIVE INVENTORY", Color.FromRgb(30, 64, 175), Color.FromRgb(219, 234, 254)));
        toolLeft.Children.Add(titleRow);
        toolLeft.Children.Add(new TextBlock
        {
            Text = "Real-time list of all office endpoints. Click 'Take Remote' on any workstation for 1-click connection.",
            FontSize = 10.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0)
        });
        Grid.SetColumn(toolLeft, 0);
        toolGrid.Children.Add(toolLeft);

        // Filter Controls on Top Right
        var toolRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // Search Box
        toolRight.Children.Add(new TextBlock { Text = "🔍", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        _hub7SearchBox = new TextBox
        {
            Width = 180,
            Height = 28,
            FontSize = 11,
            BorderBrush = BorderMuted,
            Padding = new Thickness(4, 2, 4, 2),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _hub7SearchBox.TextChanged += (s, e) => Hub7RenderDeviceCards();
        toolRight.Children.Add(_hub7SearchBox);

        // Branch Filter Dropdown
        _hub7BranchFilter = new ComboBox
        {
            Width = 148,
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        _hub7BranchFilter.Items.Add("All Branches");
        _hub7BranchFilter.Items.Add("Mumbai HQ");
        _hub7BranchFilter.Items.Add("Delhi Logistics");
        _hub7BranchFilter.Items.Add("Raipur Hub");
        _hub7BranchFilter.Items.Add("Ahmedabad");
        _hub7BranchFilter.Items.Add("Kolkata");
        _hub7BranchFilter.SelectedIndex = 0;
        _hub7BranchFilter.SelectionChanged += (s, e) => Hub7RenderDeviceCards();
        toolRight.Children.Add(_hub7BranchFilter);

        // Status Filter Buttons
        toolRight.Children.Add(Hub7FilterPill("ALL", "All", true));
        toolRight.Children.Add(Hub7FilterPill("ONLINE", "🟢 Online", false));
        toolRight.Children.Add(Hub7FilterPill("ALERTS", "🚨 Alerts", false));
        toolRight.Children.Add(Hub7FilterPill("MESH", "🛰️ NEON Agent", false));

        Grid.SetColumn(toolRight, 1);
        toolGrid.Children.Add(toolRight);

        mainStack.Children.Add(toolGrid);

        // 2. Container for Device Cards
        _hub7DeviceListPanel = new StackPanel();
        Hub7RenderDeviceCards();
        mainStack.Children.Add(_hub7DeviceListPanel);

        card.Child = mainStack;
        return card;
    }

    private Button Hub7FilterPill(string key, string label, bool isSelected)
    {
        var btn = new Button
        {
            Content = label,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Background = isSelected ? SvllBlue : Brushes.White,
            Foreground = isSelected ? Brushes.White : TextSubtle,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) =>
        {
            _hub7StatusFilter = key;
            // Update styles in parent stack
            if (btn.Parent is StackPanel sp)
            {
                foreach (var child in sp.Children.OfType<Button>())
                {
                    child.Background = BgBtn;
                    child.Foreground = TextSubtle;
                }
            }
            btn.Background = SvllBlue;
            btn.Foreground = Brushes.White;
            Hub7RenderDeviceCards();
        };
        return btn;
    }

    // ─── Render Device List ──────────────────────────────────────────────────
    private void Hub7RenderDeviceCards()
    {
        if (_hub7DeviceListPanel == null) return;
        _hub7DeviceListPanel.Children.Clear();

        string query = _hub7SearchBox?.Text.Trim().ToLowerInvariant() ?? "";
        string branch = _hub7BranchFilter?.SelectedItem?.ToString() ?? "All Branches";
        var devices = FleetRegistryService.Instance.GetAllDevices();

        var filtered = devices.Where(d =>
        {
            // Status filter
            if (_hub7StatusFilter == "ONLINE" && d.Status != "Online" && d.Status != "SupportRequested") return false;
            if (_hub7StatusFilter == "ALERTS" && d.Status != "SupportRequested") return false;
            if (_hub7StatusFilter == "MESH" && SvllMeshListener.Instance.GetClient(d.Hostname) == null) return false;

            // Branch filter
            if (branch != "All Branches" && !string.IsNullOrEmpty(d.BranchLocation) &&
                !d.BranchLocation.Contains(branch, StringComparison.OrdinalIgnoreCase)) return false;

            // Search query
            if (!string.IsNullOrEmpty(query))
            {
                bool match = d.Hostname.ToLower().Contains(query) ||
                             d.IpAddress.ToLower().Contains(query) ||
                             d.LoggedInUser.ToLower().Contains(query) ||
                             (!string.IsNullOrEmpty(d.RemoteId) && d.RemoteId.ToLower().Contains(query)) ||
                             (!string.IsNullOrEmpty(d.AnyDeskId) && d.AnyDeskId.ToLower().Contains(query)) ||
                             (!string.IsNullOrEmpty(d.BranchLocation) && d.BranchLocation.ToLower().Contains(query));
                if (!match) return false;
            }

            return true;
        })
        .OrderByDescending(d => d.Status == "SupportRequested")
        .ThenByDescending(d => d.Status == "Online")
        .ThenBy(d => d.Hostname)
        .ToList();

        if (filtered.Count == 0)
        {
            _hub7DeviceListPanel.Children.Add(new Border
            {
                Background = BgCardAlt,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(24),
                Margin = new Thickness(0, 6, 0, 6),
                Child = new TextBlock
                {
                    Text = devices.Count == 0
                        ? "⚠️  No fleet workstations currently registered.\n\n" +
                          "To install SVLL Workstation on any user PC, run this command in PowerShell as Admin:\n\n" +
                          "   irm http://192.168.10.222:5000/install.ps1 | iex\n\n" +
                          "The workstation will automatically auto-provision, configure the mesh agent, and appear here within seconds."
                        : "🔍  No fleet workstations matched your search filters.",
                    FontSize = 11.5,
                    Foreground = TextSubtle,
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                }
            });
            return;
        }

        foreach (var dev in filtered)
        {
            _hub7DeviceListPanel.Children.Add(BuildHub7DeviceRowCard(dev));
        }
    }

    private UIElement BuildHub7DeviceRowCard(RemoteDeviceItem dev)
    {
        bool isAlert = dev.Status == "SupportRequested";
        bool isOnline = dev.Status == "Online" || isAlert;
        bool isSelected = _selectedFleetDevice != null && _selectedFleetDevice.Hostname.Equals(dev.Hostname, StringComparison.OrdinalIgnoreCase);
        bool hasMesh = SvllMeshListener.Instance.GetClient(dev.Hostname) != null;

        var card = new Border
        {
            Background = isAlert
                ? DangerBg
                : (isSelected ? SuccessBg : BgCard),
            BorderBrush = isAlert
                ? DangerBorder
                : (isSelected ? SuccessBorder : BorderMuted),
            BorderThickness = new Thickness(isSelected ? 2 : 1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 6)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) }); // Info
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // Vitals
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) }); // IDs & Mesh
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Actions

        // Col 0: Identity Info
        var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(new TextBlock
        {
            Text = isAlert ? "🚨 " : (isOnline ? "🟢 " : "⚪ "),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        });
        nameRow.Children.Add(new TextBlock
        {
            Text = dev.Hostname,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (dev.IsLocalHost)
            nameRow.Children.Add(Hub7Badge("THIS ADMIN PC", Color.FromRgb(124, 58, 237), Color.FromRgb(237, 233, 254)));
        else
            nameRow.Children.Add(Hub7Badge("USER CLIENT", Color.FromRgb(30, 64, 175), Color.FromRgb(219, 234, 254)));

        if (!string.IsNullOrEmpty(dev.BranchLocation))
            nameRow.Children.Add(Hub7Badge($"🏢 {dev.BranchLocation}", Color.FromRgb(2, 132, 199), Color.FromRgb(224, 242, 254)));

        infoStack.Children.Add(nameRow);

        var subInfo = new TextBlock
        {
            Text = $"👤 {dev.LoggedInUser}  •  🌐 {dev.IpAddress}  •  🪟 {dev.OsVersion}",
            FontSize = 10,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0)
        };
        infoStack.Children.Add(subInfo);

        if (isAlert && !string.IsNullOrEmpty(dev.SupportRequestMessage))
        {
            infoStack.Children.Add(new TextBlock
            {
                Text = $"⚠️ User Note: {dev.SupportRequestMessage}",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = SvllRed,
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        Grid.SetColumn(infoStack, 0);
        grid.Children.Add(infoStack);

        // Col 1: Hardware Vitals
        var vitalsStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
        vitalsStack.Children.Add(new TextBlock
        {
            Text = $"CPU: {dev.CpuLoadPercent:0.#}%    RAM: {dev.RamUsagePercent:0.#}%    DISK C: {(dev.DiskFreePercent > 0 ? dev.DiskFreePercent : 45.0):0.#}%",
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark
        });
        vitalsStack.Children.Add(Hub7MiniBar("CPU", dev.CpuLoadPercent, Color.FromRgb(56, 189, 248)));
        vitalsStack.Children.Add(Hub7MiniBar("RAM", dev.RamUsagePercent, Color.FromRgb(168, 85, 247)));
        Grid.SetColumn(vitalsStack, 1);
        grid.Children.Add(vitalsStack);

        // Col 2: Remote IDs & Mesh Badge
        var idStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
        var idRow = new StackPanel { Orientation = Orientation.Horizontal };

        if (!string.IsNullOrEmpty(dev.RemoteId))
        {
            var btnCopyId = new Button
            {
                Content = $"⚡ ID: {dev.RemoteId}",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)),
                Foreground = SvllBlue,
                BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Click to copy Partner ID"
            };
            btnCopyId.Click += (s, e) =>
            {
                Clipboard.SetText(dev.RemoteId);
                MessageBox.Show($"Partner ID '{dev.RemoteId}' copied to clipboard!", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            idRow.Children.Add(btnCopyId);
        }

        idRow.Children.Add(Hub7Badge(hasMesh ? "🛰️ NEON AGENT ACTIVE" : "🛰️ NEON AGENT IDLE",
            hasMesh ? Color.FromRgb(16, 185, 129) : Color.FromRgb(148, 163, 184),
            hasMesh ? Color.FromRgb(209, 250, 229) : Color.FromRgb(241, 245, 249)));

        idStack.Children.Add(idRow);

        idStack.Children.Add(new TextBlock
        {
            Text = $"Last seen: {dev.LastSeen:HH:mm:ss}  •  NEON Agent Active",
            FontSize = 9.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0)
        });

        Grid.SetColumn(idStack, 2);
        grid.Children.Add(idStack);

        // Col 3: Direct Action Buttons
        var actionRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        bool isProtectedAdmin = string.Equals(dev.RemoteEngine, "AdminProtected", StringComparison.OrdinalIgnoreCase);
        if (isProtectedAdmin)
        {
            actionRow.Children.Add(Hub7Badge("🛡️ PROTECTED ADMIN HOST", Color.FromRgb(22, 101, 52), Color.FromRgb(220, 252, 231)));
        }
        else
        {
        // ⚡ Take Remote Button
        var btnTakeRemote = new Button
        {
            Content = "⚡ Take Remote",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnTakeRemote.Click += (s, e) =>
        {
            _selectedFleetDevice = dev;
            if (_trTargetBox != null) _trTargetBox.Text = !string.IsNullOrEmpty(dev.IpAddress) ? dev.IpAddress : dev.Hostname;
            if (_trPasswordBox != null) _trPasswordBox.Password = string.IsNullOrEmpty(dev.RemotePassword) ? BuildConstants.DefaultRemotePassword : dev.RemotePassword;
            if (_trPasswordRevealBox != null) _trPasswordRevealBox.Text = _trPasswordBox?.Password ?? "";
            Hub7RefreshTelemetryDeck();
            Hub7RenderDeviceCards();

            // Instant 1-Click Launch Inbuilt AegisMesh 60 FPS Remote Desktop
            try
            {
                string host = !string.IsNullOrEmpty(dev.Hostname) ? dev.Hostname : dev.IpAddress;
                string ip = !string.IsNullOrEmpty(dev.IpAddress) ? dev.IpAddress : dev.Hostname;
                string user = !string.IsNullOrEmpty(dev.LoggedInUser) ? dev.LoggedInUser : "User";
                var rdWin = new MeshRemoteDesktopWindow(host, ip, user);
                rdWin.Owner = this;
                rdWin.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not open Remote Desktop viewer: {ex.Message}", "Remote Viewer Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        actionRow.Children.Add(btnTakeRemote);

        // 🎯 Select Target Deck Button
        var btnSelect = new Button
        {
            Content = "🎯 Select",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnSelect.Click += (s, e) =>
        {
            _selectedFleetDevice = dev;
            if (_trTargetBox != null) _trTargetBox.Text = !string.IsNullOrEmpty(dev.IpAddress) ? dev.IpAddress : dev.Hostname;
            if (_trPasswordBox != null) _trPasswordBox.Password = string.IsNullOrEmpty(dev.RemotePassword) ? BuildConstants.DefaultRemotePassword : dev.RemotePassword;
            if (_trPasswordRevealBox != null) _trPasswordRevealBox.Text = _trPasswordBox?.Password ?? "";
            Hub7RefreshTelemetryDeck();
            Hub7RenderDeviceCards();
        };
        actionRow.Children.Add(btnSelect);

        // 🌐 MeshCentral HTML5 Console
        var btnMesh = new Button
        {
            Content = "🌐",
            ToolTip = "Launch MeshCentral HTML5 Desktop / Console",
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnMesh.Click += (s, e) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = "https://192.168.10.222:8086", UseShellExecute = true }); } catch { }
        };
        actionRow.Children.Add(btnMesh);

        if (!dev.MeshAgentRunning)
        {
            var btnPushMesh = new Button
            {
                Content = "🛰️ Sync Mesh",
                ToolTip = "Deploy/Start MeshCentral Agent on this PC so it appears on https://192.168.10.222:8086",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromRgb(254, 243, 199)),
                Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(253, 230, 138)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand
            };
            btnPushMesh.Click += async (s, e) =>
            {
                btnPushMesh.IsEnabled = false;
                btnPushMesh.Content = "⏳ Syncing...";
                try
                {
                    if (dev.IsLocalHost)
                    {
                        bool ok = await Task.Run(() => MeshAgentService.TryInstallLocalAgent());
                        MessageBox.Show(ok
                            ? "MeshCentral Agent installed and started locally. It will appear on https://192.168.10.222:8086 within seconds."
                            : "Could not install MeshCentral Agent locally.",
                            "Mesh Agent Sync", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
                    }
                    else
                    {
                        string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
                        if (string.IsNullOrWhiteSpace(relayUrl)) relayUrl = "http://192.168.10.222:5000";
                        string deployPs =
                            "$svc = Get-Service 'Mesh Agent' -ErrorAction SilentlyContinue; " +
                            "if (-not $svc) { " +
                            "$m = \"$env:ProgramFiles\\ShreeVasuLogistics\\ITWorkstation\\tools\\MeshService64.exe\"; " +
                            "if (-not (Test-Path $m)) { $m = \"$env:TEMP\\MeshService64.exe\"; (New-Object System.Net.WebClient).DownloadFile('" + relayUrl.TrimEnd('/') + "/download/meshagent', $m); }; " +
                            "Start-Process $m -ArgumentList '-fullinstall' -Wait -WindowStyle Hidden; " +
                            "}; " +
                            "netsh advfirewall firewall add rule name='MeshCentral Agent' dir=in action=allow program='C:\\Program Files\\Mesh Agent\\MeshAgent.exe' enable=yes | Out-Null; " +
                            "Start-Service 'Mesh Agent' -ErrorAction SilentlyContinue";

                        bool sent = await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(dev.Hostname, Guid.NewGuid().ToString("N")[..8], deployPs, "powershell");
                        if (!sent && !string.IsNullOrWhiteSpace(dev.IpAddress))
                        {
                            sent = await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(dev.IpAddress, Guid.NewGuid().ToString("N")[..8], deployPs, "powershell");
                        }

                        MessageBox.Show(sent
                            ? $"Remote MeshCentral Agent sync command sent to {dev.Hostname} ({dev.IpAddress}). Refresh MeshCentral (:8086) in 5–10 seconds!"
                            : $"{dev.Hostname} is not connected to live AegisMesh socket (port 5055) yet. Relay /api/heartbeat will also auto-order Mesh Agent provisioning on its next check-in.",
                            "Mesh Agent Sync", MessageBoxButton.OK, sent ? MessageBoxImage.Information : MessageBoxImage.Warning);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Mesh sync error: {ex.Message}", "Mesh Agent Sync", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    btnPushMesh.IsEnabled = true;
                    btnPushMesh.Content = "🛰️ Sync Mesh";
                }
            };
            actionRow.Children.Add(btnPushMesh);
        }

        // 📁 Fleet Files (Native AegisMesh Remote File Manager)
        var btnFiles = new Button
        {
            Content = "📁",
            ToolTip = "Inbuilt Remote File Manager (Browse folders, download & upload files)",
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(236, 254, 255)),
            Foreground = new SolidColorBrush(Color.FromRgb(14, 116, 144)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(165, 243, 252)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnFiles.Click += (s, e) =>
        {
            try
            {
                var dlg = new MeshFileManagerDialog(dev.Hostname, dev.IpAddress) { Owner = this };
                dlg.Show();
            }
            catch
            {
                FleetRegistryService.LaunchFileExplorer(dev.IpAddress);
            }
        };
        actionRow.Children.Add(btnFiles);

        // 💻 Remote Interactive Terminal
        var btnShell = new Button
        {
            Content = "💻",
            ToolTip = "Remote Interactive Shell / Terminal",
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(245, 243, 255)),
            Foreground = new SolidColorBrush(Color.FromRgb(109, 40, 217)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(221, 214, 254)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnShell.Click += (s, e) =>
        {
            try
            {
                string host = !string.IsNullOrEmpty(dev.Hostname) ? dev.Hostname : dev.IpAddress;
                var termWin = new MeshRemoteTerminalDialog(host);
                termWin.Owner = this;
                termWin.Show();
            }
            catch
            {
                try { Process.Start(new ProcessStartInfo { FileName = "https://192.168.10.222:8086", UseShellExecute = true }); } catch { }
            }
        };
        actionRow.Children.Add(btnShell);

        // 💬 Message User
        var btnMsg = new Button
        {
            Content = "💬",
            ToolTip = "Send toast message to this user",
            FontSize = 11,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnMsg.Click += (s, e) =>
        {
            PromptAndSendMessageToUser(dev.IpAddress);
        };
        actionRow.Children.Add(btnMsg);

        // ⚡ Ping
        var btnPing = new Button
        {
            Content = "📶",
            ToolTip = "Ping this workstation",
            FontSize = 11,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 4, 0),
            Cursor = Cursors.Hand
        };
        btnPing.Click += async (s, e) =>
        {
            btnPing.IsEnabled = false;
            long ms = await FleetRegistryService.PingDeviceAsync(dev.IpAddress);
            btnPing.IsEnabled = true;
            if (ms >= 0) MessageBox.Show($"Reply from {dev.Hostname} ({dev.IpAddress}): {ms} ms 🟢", "Ping Success", MessageBoxButton.OK, MessageBoxImage.Information);
            else MessageBox.Show($"No ICMP reply from {dev.Hostname} ({dev.IpAddress}) 🔴", "Ping Timeout", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        actionRow.Children.Add(btnPing);

        // 🗑️ Remove obsolete workstation
        if (!dev.IsLocalHost)
        {
            var btnDel = new Button
            {
                Content = "🗑️",
                ToolTip = "Remove from fleet list",
                FontSize = 11,
                Background = BgCard,
                Foreground = SvllRed,
                BorderBrush = BorderMuted,
                Padding = new Thickness(6, 4, 6, 4),
                Cursor = Cursors.Hand
            };
            btnDel.Click += (s, e) =>
            {
                var res = MessageBox.Show($"Remove '{dev.Hostname}' from the fleet list?", "Confirm Remove", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (res == MessageBoxResult.Yes)
                {
                    FleetRegistryService.Instance.RemoveDevice(dev.Hostname);
                    Task.Run(async () =>
                    {
                        try
                        {
                            using var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
                            if (string.IsNullOrEmpty(relayUrl)) relayUrl = "http://192.168.10.222:5000";
                            var content = new System.Net.Http.StringContent(
                                System.Text.Json.JsonSerializer.Serialize(new { hostname = dev.Hostname }),
                                System.Text.Encoding.UTF8, "application/json");
                            await client.PostAsync($"{relayUrl.TrimEnd('/')}/panel/api/device/delete", content);
                        }
                        catch { }
                    });
                    if (_selectedFleetDevice?.Hostname == dev.Hostname) _selectedFleetDevice = null;
                    Hub7RenderDeviceCards();
                    Hub7UpdateCounters();
                    Hub7RefreshTelemetryDeck();
                }
            };
            actionRow.Children.Add(btnDel);
        }
        }

        Grid.SetColumn(actionRow, 3);
        grid.Children.Add(actionRow);

        card.Child = grid;
        return card;
    }

    // ─── Helper Dialogs & Utilities ───────────────────────────────────────────
    private void PromptAndSendMessageToUser(string target)
    {
        var win = new Window
        {
            Title = $"Send Message to {target}",
            Width = 420,
            Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };
        var p = new StackPanel { Margin = new Thickness(14) };
        p.Children.Add(new TextBlock { Text = $"Send Live Notification Toast to: {target}", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });

        var txtMsg = new TextBox
        {
            Height = 60,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            Text = "SVLL IT Support is checking your system vitals.",
            Margin = new Thickness(0, 0, 0, 10)
        };
        p.Children.Add(txtMsg);

        var btnSend = new Button
        {
            Content = "📤 Send Notification Now",
            Height = 32,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            Cursor = Cursors.Hand
        };
        btnSend.Click += async (s, e) =>
        {
            string msg = txtMsg.Text.Trim();
            if (string.IsNullOrEmpty(msg)) return;
            win.Close();

            bool sent = await SvllMeshListener.Instance.SendMessageToUserAsync(target, "SVLL IT Workstation Alert", msg);
            if (sent) MessageBox.Show($"Message successfully sent to {target}!", "Sent", MessageBoxButton.OK, MessageBoxImage.Information);
            else MessageBox.Show($"Could not deliver directly via Inbuilt NEON Agent Socket.\nEnsure target is connected on Port 5055.", "Notice", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        p.Children.Add(btnSend);

        win.Content = p;
        win.ShowDialog();
    }

    private void ShowInbuiltMeshListenerDialog()
    {
        var win = new Window
        {
            Title = "SVLL Inbuilt NEON Agent Listener — Live Sockets Monitor",
            Width = 560,
            Height = 440,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        var p = new StackPanel { Margin = new Thickness(16) };
        p.Children.Add(new TextBlock
        {
            Text = "🛰️ Inbuilt SVLL NEON Agent Listener",
            FontSize = 16,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark
        });

        p.Children.Add(new TextBlock
        {
            Text = $"Status: {(SvllMeshListener.Instance.IsRunning ? "🟢 RUNNING" : "🔴 STOPPED")}  •  Port: {SvllMeshListener.Instance.ActivePort}  •  Active Sockets: {SvllMeshListener.Instance.ConnectedCount}",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 4, 0, 12)
        });

        var clientList = SvllMeshListener.Instance.GetAllClients();
        var scroll = new ScrollViewer { Height = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var listStack = new StackPanel();

        if (clientList.Length == 0)
        {
            listStack.Children.Add(new TextBlock
            {
                Text = "No user workstation agents are currently connected directly to this listener.\n\n" +
                       "When users launch SVLL Workstation (User Edition), they connect automatically to Port 5055.",
                FontSize = 11,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0)
            });
        }
        else
        {
            foreach (var c in clientList)
            {
                var row = new Border
                {
                    Background = BgCardAlt,
                    BorderBrush = BorderMuted,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = $"🟢 {c.Hostname} ({c.IpAddress})", FontWeight = FontWeights.Bold });
                sp.Children.Add(new TextBlock { Text = $"User: {c.LoggedInUser} | OS: {c.OsVersion} | CPU: {c.CpuLoad}% | RAM: {c.RamUsage}%", FontSize = 10, Foreground = TextSubtle });
                sp.Children.Add(new TextBlock { Text = $"Connected at: {c.ConnectedAt:HH:mm:ss} | Last Heartbeat: {c.LastHeartbeat:HH:mm:ss}", FontSize = 9.5, Foreground = TextSubtle });
                row.Child = sp;
                listStack.Children.Add(row);
            }
        }

        scroll.Content = listStack;
        p.Children.Add(scroll);

        var btnClose = new Button
        {
            Content = "Close",
            Width = 100,
            Height = 30,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Cursor = Cursors.Hand
        };
        btnClose.Click += (s, e) => win.Close();
        p.Children.Add(btnClose);

        win.Content = p;
        win.ShowDialog();
    }

    private Button Hub7HeaderButton(string text, Brush bg, Brush fg, Action onClick, string tooltip)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = text,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand,
            ToolTip = tooltip
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    private Button Hub7DarkUtilBtn(string label, Action onClick)
    {
        var btn = new Wpf.Ui.Controls.Button
        {
            Content = label,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    private static Border Hub7Badge(string text, Color fg, Color bg)
    {
        Color textFg = fg;
        if (IsDarkMode)
        {
            if (fg.B > 120 && fg.B > fg.R) textFg = Color.FromRgb(147, 197, 253); // Radiant Sky Blue
            else if (fg.G > 120 && fg.G > fg.R) textFg = Color.FromRgb(110, 231, 183); // Emerald
            else if (fg.R > 120 && fg.R > fg.B) textFg = Color.FromRgb(252, 165, 165); // Red / Amber
            else textFg = Color.FromRgb(241, 245, 249);
        }
        return new Border
        {
            Background = new SolidColorBrush(IsDarkMode ? Color.FromArgb(70, fg.R, fg.G, fg.B) : bg),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(textFg)
            }
        };
    }
}
