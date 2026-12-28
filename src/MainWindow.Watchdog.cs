using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

using System.Collections.ObjectModel;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // LibreSpeed Integration State (Shared User & Admin)
    private LibreSpeedControl? _libreSpeedControl;

#if BUILD_ADMIN
    // 24/7 Office Network Monitor State (Admin Edition Only)
    private DispatcherTimer? _watchdogTimer;
    private bool _isWatchdogRunning = false;
    private int _isWatchdogSweepInFlight = 0;
    private int _watchdogPollIntervalSeconds = 2;
    private int _watchdogTimeoutMs = 1000;
    private int _watchdogHighLatencyMs = 150;
    private bool _watchdogAutoStartOnBoot = true;
    private bool _watchdogAudioChimeEnabled = true;
    private bool _hasActiveAudioAlert = false;
    private string _watchdogCategoryFilter = "All";
    private string _watchdogHistoryCategoryFilter = "All";
    private string _watchdogSearchQuery = "";
    private bool _watchdogAlertsOnlyFilter = false;
    private ContinuousPingTarget? _selectedWatchdogHost;
    private NetworkReportPeriod _selectedReportPeriod = NetworkReportPeriod.Yesterday;
    private DateTime _lastHistoryFlushUtc = DateTime.MinValue;
    private int _isHistorySaveInFlight = 0;

    private static readonly string[] WatchdogMachineTypes =
    [
        "Gateway",
        "Server / ERP",
        "ISP / WAN",
        "Switch / AP",
        "NVR / CCTV",
        "Printer / Device",
        "Workstation / PC",
        "Custom"
    ];

    private DataGrid? _gridWatchdog;
    private DataGrid? _gridWatchdogIncidents;
    private DataGrid? _gridWatchdogHistory;
    private TextBlock? _lblWatchdogStatus;
    private Wpf.Ui.Controls.Button? _btnWatchdogStartStop;
    private TextBlock? _lblWatchdogTotalHosts;
    private TextBlock? _lblWatchdogOnlineHosts;
    private TextBlock? _lblWatchdogOfflineHosts;
    private TextBlock? _lblWatchdogDowntimeTotal;
    private TextBlock? _lblWatchdogSlaPercent;
    private TextBlock? _lblWatchdogChimeState;
    private TextBlock? _lblSelectedHostHeader;
    private TextBlock? _lblSelectedHostMeta;
    private Canvas? _canvasHostPulse;

    // Machine-Type Review & Visual Graphs (Admin NOC)
    private WrapPanel? _panelWatchdogTypeCards;
    private Canvas? _canvasFleetDonut;
    private TextBlock? _lblDonutCenterPct;
    private TextBlock? _lblDonutLegend;
    private StackPanel? _panelTypeHealthBars;
    private StackPanel? _panelMachineOfflineBars;
    private ComboBox? _cmbFilterCat;

    // Historical / Previous Day Report UI controls
    private TextBlock? _lblReportWindowBanner;
    private TextBlock? _lblHistSlaVal;
    private TextBlock? _lblHistUptimeDownVal;
    private TextBlock? _lblHistDropsVal;
    private TextBlock? _lblHistWorstNodeVal;
    private TextBlock? _lblHistEmptyHint;
    private ComboBox? _cmbReportPeriod;
    private ComboBox? _cmbHistoryCategoryFilter;
    private Canvas? _canvasHistoryTrendChart;
    private TextBlock? _lblHistoryTrendHint;
    private StackPanel? _panelHistoryMachineBars;

    private readonly ObservableCollection<ContinuousPingTarget> _visibleWatchdogTargets = new();
    private readonly ObservableCollection<NetworkMonitorIncident> _watchdogIncidents = new();
    private readonly ObservableCollection<NetworkHostPeriodRow> _historyReportRows = new();
    private DailyNetworkHistoryStore _dailyNetworkHistory = new();

    private static readonly SolidColorBrush PulseOkBrush = SvllThemeEngine.CreateFrozenBrush(Color.FromRgb(34, 197, 94));
    private static readonly SolidColorBrush PulseHighBrush = SvllThemeEngine.CreateFrozenBrush(Color.FromRgb(245, 158, 11));
    private static readonly SolidColorBrush PulseDropBrush = SvllThemeEngine.CreateFrozenBrush(Color.FromRgb(239, 68, 68));
    private static readonly byte[] WatchdogPingPayload = new byte[32];
    private static readonly PingOptions WatchdogPingOptions = new(64, true);

    private static readonly string WatchdogTargetsFilePath = System.IO.Path.Combine(MainWindow.AuditLogDirectory, "watchdog_targets.json");
    private static readonly string WatchdogIncidentsFilePath = System.IO.Path.Combine(MainWindow.AuditLogDirectory, "office_network_incidents.json");
    private static readonly string WatchdogPrefsFilePath = System.IO.Path.Combine(MainWindow.AuditLogDirectory, "office_network_monitor.json");
    private static readonly string WatchdogHistoryFilePath = System.IO.Path.Combine(MainWindow.AuditLogDirectory, "network_history_daily.json");

    #region 1. 24/7 Office Network Monitoring Engine & NOC View (Admin Edition Only)

    private sealed class WatchdogPrefsConfig
    {
        public int PollIntervalSeconds { get; set; } = 2;
        public int TimeoutMs { get; set; } = 1000;
        public int HighLatencyMs { get; set; } = 150;
        public bool AutoStartOnLaunch { get; set; } = true;
        public bool AudioChimeEnabled { get; set; } = true;
    }

    private void PlayAcousticChime(bool isAlert = true)
    {
        Task.Run(() =>
        {
            try
            {
                if (isAlert)
                {
                    Console.Beep(1318, 180);
                    Thread.Sleep(50);
                    Console.Beep(880, 280);
                }
                else
                {
                    Console.Beep(880, 140);
                    Thread.Sleep(40);
                    Console.Beep(1318, 200);
                }
            }
            catch
            {
                try { SystemSounds.Exclamation.Play(); } catch { }
            }
        });
    }

    private void LoadWatchdogPreferencesAndIncidents()
    {
        try
        {
            if (File.Exists(WatchdogPrefsFilePath))
            {
                var cfg = JsonSerializer.Deserialize<WatchdogPrefsConfig>(File.ReadAllText(WatchdogPrefsFilePath));
                if (cfg != null)
                {
                    _watchdogPollIntervalSeconds = Math.Clamp(cfg.PollIntervalSeconds, 1, 30);
                    _watchdogTimeoutMs = Math.Clamp(cfg.TimeoutMs, 300, 5000);
                    _watchdogHighLatencyMs = Math.Clamp(cfg.HighLatencyMs, 50, 2000);
                    _watchdogAutoStartOnBoot = cfg.AutoStartOnLaunch;
                    _watchdogAudioChimeEnabled = cfg.AudioChimeEnabled;
                }
            }
        }
        catch { }

        try
        {
            if (_watchdogIncidents.Count == 0 && File.Exists(WatchdogIncidentsFilePath))
            {
                var savedIncidents = JsonSerializer.Deserialize<List<NetworkMonitorIncident>>(File.ReadAllText(WatchdogIncidentsFilePath));
                if (savedIncidents != null)
                {
                    foreach (var inc in savedIncidents.Take(250))
                    {
                        _watchdogIncidents.Add(inc);
                    }
                }
            }
        }
        catch { }

        try
        {
            if (_dailyNetworkHistory.Records.Count == 0 && File.Exists(WatchdogHistoryFilePath))
            {
                var loadedHistory = JsonSerializer.Deserialize<DailyNetworkHistoryStore>(File.ReadAllText(WatchdogHistoryFilePath));
                if (loadedHistory != null)
                {
                    loadedHistory.TrimRetention(DateTime.Now, 90);
                    _dailyNetworkHistory = loadedHistory;
                }
            }
        }
        catch { }
    }

    private void SaveWatchdogPreferences()
    {
        try
        {
            if (!Directory.Exists(MainWindow.AuditLogDirectory))
                Directory.CreateDirectory(MainWindow.AuditLogDirectory);
            var cfg = new WatchdogPrefsConfig
            {
                PollIntervalSeconds = _watchdogPollIntervalSeconds,
                TimeoutMs = _watchdogTimeoutMs,
                HighLatencyMs = _watchdogHighLatencyMs,
                AutoStartOnLaunch = _watchdogAutoStartOnBoot,
                AudioChimeEnabled = _watchdogAudioChimeEnabled
            };
            File.WriteAllText(WatchdogPrefsFilePath, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void SaveWatchdogIncidents()
    {
        try
        {
            var snapshot = _watchdogIncidents.Take(250).ToList();
            _ = Task.Run(() =>
            {
                try
                {
                    if (!Directory.Exists(MainWindow.AuditLogDirectory))
                        Directory.CreateDirectory(MainWindow.AuditLogDirectory);
                    File.WriteAllText(WatchdogIncidentsFilePath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
                }
                catch { }
            });
        }
        catch { }
    }

    private void SaveDailyNetworkHistory(bool sync = false)
    {
        try
        {
            var recordsSnapshot = _dailyNetworkHistory.SnapshotRecords();
            if (recordsSnapshot.Count == 0) return;

            if (sync)
            {
                if (!Directory.Exists(MainWindow.AuditLogDirectory))
                    Directory.CreateDirectory(MainWindow.AuditLogDirectory);
                var dto = new DailyNetworkHistoryStore { Records = recordsSnapshot };
                File.WriteAllText(WatchdogHistoryFilePath, JsonSerializer.Serialize(dto));
                _lastHistoryFlushUtc = DateTime.UtcNow;
                return;
            }

            if (Interlocked.CompareExchange(ref _isHistorySaveInFlight, 1, 0) != 0)
                return;

            _ = Task.Run(() =>
            {
                try
                {
                    if (!Directory.Exists(MainWindow.AuditLogDirectory))
                        Directory.CreateDirectory(MainWindow.AuditLogDirectory);
                    var dto = new DailyNetworkHistoryStore { Records = recordsSnapshot };
                    File.WriteAllText(WatchdogHistoryFilePath, JsonSerializer.Serialize(dto));
                    _lastHistoryFlushUtc = DateTime.UtcNow;
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref _isHistorySaveInFlight, 0);
                }
            });
        }
        catch { }
    }

    private void InitializeDefaultWatchdogTargets()
    {
        LoadWatchdogPreferencesAndIncidents();

        try
        {
            if (File.Exists(WatchdogTargetsFilePath))
            {
                string json = File.ReadAllText(WatchdogTargetsFilePath);
                var saved = JsonSerializer.Deserialize<List<ContinuousPingTarget>>(json);
                if (saved != null && saved.Count > 0)
                {
                    _watchdogTargets = saved;
                    ApplyWatchdogFilter();
                    return;
                }
            }
        }
        catch { }

        _watchdogTargets = BuildPresetOfficeTargets();
        ApplyWatchdogFilter();
    }

    private List<ContinuousPingTarget> BuildPresetOfficeTargets()
    {
        var list = new List<ContinuousPingTarget>();
        string localGw = DetectLocalGatewayIp();
        if (!string.IsNullOrEmpty(localGw))
            list.Add(new ContinuousPingTarget { Host = localGw, Category = "Gateway", Description = "Office Default Gateway / Router (LAN)" });
        else
            list.Add(new ContinuousPingTarget { Host = "192.168.1.1", Category = "Gateway", Description = "Default Branch Gateway" });

        list.Add(new ContinuousPingTarget { Host = "192.168.10.222", Category = "Server / ERP", Description = "SVLL Central Relay & MeshCentral Server" });
        list.Add(new ContinuousPingTarget { Host = "8.8.8.8", Category = "ISP / WAN", Description = "Google Primary DNS (ISP WAN Uplink)" });
        list.Add(new ContinuousPingTarget { Host = "1.1.1.1", Category = "ISP / WAN", Description = "Cloudflare Global DNS (Backup WAN)" });
        list.Add(new ContinuousPingTarget { Host = "208.67.222.222", Category = "ISP / WAN", Description = "OpenDNS Enterprise Resolver" });
        return list;
    }

    private void SaveWatchdogTargetsList(bool showPrompt = true)
    {
        try
        {
            if (!Directory.Exists(MainWindow.AuditLogDirectory))
                Directory.CreateDirectory(MainWindow.AuditLogDirectory);

            string json = JsonSerializer.Serialize(_watchdogTargets, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(WatchdogTargetsFilePath, json);
            Log($"[NOC MONITOR] Saved {_watchdogTargets.Count} office targets to {WatchdogTargetsFilePath}");
            if (showPrompt)
            {
                MessageBox.Show($"Saved {_watchdogTargets.Count} monitored office targets.\n\nPersisted to:\n{WatchdogTargetsFilePath}", "24/7 Monitor Targets Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            Log($"[NOC MONITOR ERROR] Failed to save targets: {ex.Message}");
            if (showPrompt)
            {
                MessageBox.Show($"Failed to save targets: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ApplyWatchdogFilter()
    {
        _visibleWatchdogTargets.Clear();
        string q = _watchdogSearchQuery.Trim();

        foreach (var t in _watchdogTargets)
        {
            if (_watchdogCategoryFilter != "All" &&
                !string.Equals(t.Category, _watchdogCategoryFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (_watchdogAlertsOnlyFilter &&
                t.ConsecutiveDrops == 0 &&
                t.TotalLost == 0 &&
                !t.Status.Contains("HIGH LATENCY", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(q) &&
                !t.Host.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !t.Description.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !t.Category.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _visibleWatchdogTargets.Add(t);
        }

        if (_selectedWatchdogHost == null || !_visibleWatchdogTargets.Contains(_selectedWatchdogHost))
        {
            _selectedWatchdogHost = _visibleWatchdogTargets.FirstOrDefault() ?? _watchdogTargets.FirstOrDefault();
        }

        RenderMachineTypeReviewCards();
    }

    public UIElement BuildPingMonitorView()
    {
        LoadWatchdogPreferencesAndIncidents();
        ApplyWatchdogFilter();

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is bool visible && visible)
            {
                RenderMachineTypeReviewCards();
                UpdateWatchdogSummaryScorecards();
                RefreshWatchdogCharts();
                RefreshSelectedHostTelemetry();
                RefreshHistoricalReportPanel();
            }
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 14) };

        // 1. Main NOC Shell Card
        var mainCard = CreateFluentCard(padding: new Thickness(18), margin: new Thickness(0, 0, 0, 12));
        var sp = new StackPanel();

        // Header Banner
        var headerDock = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        var titleStack = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(9, 4, 9, 4),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = "ADMIN NOC ONLY",
                FontSize = 11,
                FontWeight = FontWeights.ExtraBold,
                Foreground = InfoText
            }
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = "24/7 Selective Ping & Availability Monitor",
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleStack.Children.Add(titleRow);
        titleStack.Children.Add(new TextBlock
        {
            Text = "Selective 24/7 machine availability monitor inside Sniffnet: check only the machines you want pinged, review health by machine type, and track when & how long any machine goes offline.",
            FontSize = 12.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        DockPanel.SetDock(titleStack, Dock.Left);
        headerDock.Children.Add(titleStack);

        var statusBorder = new Border
        {
            Background = _isWatchdogRunning ? SuccessBg : BgCardAlt,
            BorderBrush = _isWatchdogRunning ? SuccessBorder : BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 6, 14, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        _lblWatchdogStatus = new TextBlock
        {
            Text = _isWatchdogRunning ? $"● LIVE 24/7 MONITOR ({_watchdogPollIntervalSeconds}s)" : "○ STANDBY (READY)",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = _isWatchdogRunning ? SuccessText : TextSubtle
        };
        statusBorder.Child = _lblWatchdogStatus;
        headerDock.Children.Add(statusBorder);
        sp.Children.Add(headerDock);

        // 2. 5 Simple & Clear Scorecards
        var summaryGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        for (int i = 0; i < 5; i++)
            summaryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var cTotal = CreateWatchdogMetricCard("TOTAL MACHINES", SvllBlue, out _lblWatchdogTotalHosts, $"{_watchdogTargets.Count} Added", "All monitored machines");
        Grid.SetColumn(cTotal, 0);
        summaryGrid.Children.Add(cTotal);

        var cOnline = CreateWatchdogMetricCard("ONLINE NOW", SuccessText, out _lblWatchdogOnlineHosts, "-- / --", "Healthy & reachable");
        Grid.SetColumn(cOnline, 1);
        summaryGrid.Children.Add(cOnline);

        var cOffline = CreateWatchdogMetricCard("OFFLINE NOW", DangerText, out _lblWatchdogOfflineHosts, "0 Offline", "Currently unreachable");
        Grid.SetColumn(cOffline, 2);
        summaryGrid.Children.Add(cOffline);

        var cDown = CreateWatchdogMetricCard("TOTAL OFFLINE TIME", WarningText, out _lblWatchdogDowntimeTotal, "00s", "Combined downtime + drops");
        Grid.SetColumn(cDown, 3);
        summaryGrid.Children.Add(cDown);

        var cSla = CreateWatchdogMetricCard("OVERALL AVAILABILITY", SvllLightBlue, out _lblWatchdogSlaPercent, "--%", "Combined uptime score");
        Grid.SetColumn(cSla, 4);
        summaryGrid.Children.Add(cSla);

        sp.Children.Add(summaryGrid);

        // 2.5 Interactive Machine-Type Review Bar ("Review Each Type of Machine")
        var typeHeaderRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        typeHeaderRow.Children.Add(new TextBlock
        {
            Text = "REVIEW BY MACHINE TYPE (Click any type to filter live view & graphs)",
            FontSize = 11,
            FontWeight = FontWeights.ExtraBold,
            Foreground = SvllBlue
        });
        sp.Children.Add(typeHeaderRow);

        _panelWatchdogTypeCards = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        sp.Children.Add(_panelWatchdogTypeCards);

        // 3. Host Addition & Quick Office Presets Strip
        var addBox = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var addGrid = new Grid();
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var txtNewHost = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "IP or Hostname (e.g. 192.168.10.1)",
            Text = "192.168.10.1",
            Height = 36,
            FontSize = 12.5,
            Margin = new Thickness(0, 0, 8, 0)
        };

        var cmbNewCat = new ComboBox
        {
            Height = 36,
            FontSize = 12.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 28, 4),
            Margin = new Thickness(0, 0, 8, 0),
            SelectedIndex = 0
        };
        foreach (var cat in WatchdogMachineTypes)
            cmbNewCat.Items.Add(cat);

        var txtNewDesc = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Office role / floor / machine name...",
            Text = "Branch Core Switch / Gateway",
            Height = 36,
            FontSize = 12.5,
            Margin = new Thickness(0, 0, 8, 0)
        };

        var btnAddTarget = new Wpf.Ui.Controls.Button
        {
            Content = "+ Add Machine",
            Height = 36,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnAddTarget, ButtonTone.M3Filled, IsDarkMode);
        btnAddTarget.Click += (s, e) =>
        {
            string host = txtNewHost.Text.Trim();
            string desc = txtNewDesc.Text.Trim();
            string category = cmbNewCat.SelectedItem?.ToString() ?? "Custom";
            if (string.IsNullOrEmpty(host))
            {
                MessageBox.Show("Please enter a valid IP address or domain hostname.", "Invalid Host", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var item = new ContinuousPingTarget
            {
                Host = host,
                Category = category,
                Description = string.IsNullOrEmpty(desc) ? "Office Network Device" : desc
            };
            _watchdogTargets.Add(item);
            _selectedWatchdogHost = item;
            ApplyWatchdogFilter();
            UpdateWatchdogSummaryScorecards();
            RefreshWatchdogCharts();
            SaveWatchdogTargetsList(showPrompt: false);
            Log($"[NOC MONITOR] Added target: {host} [{category}] ({desc})");
        };

        var btnLoadPresets = new Wpf.Ui.Controls.Button
        {
            Content = "Auto-Discover Office Presets",
            Height = 36,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Add detected local Gateway, SVLL Relay/MeshCentral server, and WAN DNS resolvers"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnLoadPresets, ButtonTone.M3Outlined, IsDarkMode);
        btnLoadPresets.Click += (s, e) =>
        {
            int added = 0;
            foreach (var p in BuildPresetOfficeTargets())
            {
                if (!_watchdogTargets.Any(x => string.Equals(x.Host, p.Host, StringComparison.OrdinalIgnoreCase)))
                {
                    _watchdogTargets.Add(p);
                    added++;
                }
            }
            ApplyWatchdogFilter();
            UpdateWatchdogSummaryScorecards();
            RefreshWatchdogCharts();
            SaveWatchdogTargetsList(showPrompt: false);
            Log($"[NOC MONITOR] Added {added} office infrastructure presets.");
        };

        Grid.SetColumn(txtNewHost, 0);
        Grid.SetColumn(cmbNewCat, 1);
        Grid.SetColumn(txtNewDesc, 2);
        Grid.SetColumn(btnAddTarget, 3);
        Grid.SetColumn(btnLoadPresets, 4);
        addGrid.Children.Add(txtNewHost);
        addGrid.Children.Add(cmbNewCat);
        addGrid.Children.Add(txtNewDesc);
        addGrid.Children.Add(btnAddTarget);
        addGrid.Children.Add(btnLoadPresets);
        addBox.Child = addGrid;
        sp.Children.Add(addBox);

        // 4. Primary Action Controls & Polling Settings Bar
        var controlsWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };

        _btnWatchdogStartStop = new Wpf.Ui.Controls.Button
        {
            Content = _isWatchdogRunning ? "⏹ Stop 24/7 Monitor" : "▶ Start 24/7 Monitor",
            Height = 36,
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(16, 0, 16, 0),
            Margin = new Thickness(0, 0, 8, 6),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(
            _btnWatchdogStartStop,
            _isWatchdogRunning ? ButtonTone.M3DangerFilled : ButtonTone.M3Filled,
            IsDarkMode);
        _btnWatchdogStartStop.Click += (s, e) =>
        {
            if (_isWatchdogRunning)
                StopWatchdogMonitor();
            else
                StartWatchdogMonitor();
        };
        controlsWrap.Children.Add(_btnWatchdogStartStop);

        // Poll Interval Selector
        controlsWrap.Children.Add(new TextBlock
        {
            Text = "Interval:",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 6, 6)
        });
        var cmbInterval = new ComboBox
        {
            Height = 36,
            Width = 84,
            FontSize = 12.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 24, 4),
            Margin = new Thickness(0, 0, 8, 6)
        };
        int[] intervals = [1, 2, 3, 5, 10];
        foreach (int sec in intervals) cmbInterval.Items.Add($"{sec}s");
        cmbInterval.SelectedIndex = Math.Max(0, Array.IndexOf(intervals, _watchdogPollIntervalSeconds));
        cmbInterval.SelectionChanged += (s, e) =>
        {
            if (cmbInterval.SelectedIndex >= 0)
            {
                _watchdogPollIntervalSeconds = intervals[cmbInterval.SelectedIndex];
                if (_watchdogTimer != null)
                    _watchdogTimer.Interval = TimeSpan.FromSeconds(_watchdogPollIntervalSeconds);
                if (_isWatchdogRunning && _lblWatchdogStatus != null)
                    _lblWatchdogStatus.Text = $"● LIVE 24/7 MONITOR ({_watchdogPollIntervalSeconds}s)";
                SaveWatchdogPreferences();
            }
        };
        controlsWrap.Children.Add(cmbInterval);

        // Search & Category Filter
        var txtSearch = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = "Filter host / role...",
            Width = 165,
            Height = 36,
            FontSize = 12.5,
            Text = _watchdogSearchQuery,
            Margin = new Thickness(0, 0, 6, 6)
        };
        txtSearch.TextChanged += (s, e) =>
        {
            _watchdogSearchQuery = txtSearch.Text ?? "";
            ApplyWatchdogFilter();
        };
        controlsWrap.Children.Add(txtSearch);

        _cmbFilterCat = new ComboBox
        {
            Height = 36,
            Width = 158,
            FontSize = 12.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 26, 4),
            Margin = new Thickness(0, 0, 8, 6)
        };
        _cmbFilterCat.Items.Add("All");
        foreach (var c in WatchdogMachineTypes) _cmbFilterCat.Items.Add(c);
        _cmbFilterCat.SelectedItem = _watchdogCategoryFilter;
        _cmbFilterCat.SelectionChanged += (s, e) =>
        {
            _watchdogCategoryFilter = _cmbFilterCat.SelectedItem?.ToString() ?? "All";
            ApplyWatchdogFilter();
            RefreshWatchdogCharts();
        };
        controlsWrap.Children.Add(_cmbFilterCat);

        var chkLossOnly = new CheckBox
        {
            Content = "Offline / Issues Only",
            IsChecked = _watchdogAlertsOnlyFilter,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 10, 6)
        };
        chkLossOnly.Checked += (s, e) => { _watchdogAlertsOnlyFilter = true; ApplyWatchdogFilter(); RefreshWatchdogCharts(); };
        chkLossOnly.Unchecked += (s, e) => { _watchdogAlertsOnlyFilter = false; ApplyWatchdogFilter(); RefreshWatchdogCharts(); };
        controlsWrap.Children.Add(chkLossOnly);

        var chkAuto247 = new CheckBox
        {
            Content = "Auto-Run 24/7",
            IsChecked = _watchdogAutoStartOnBoot,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 6),
            ToolTip = "Automatically run background 24/7 Office Network Monitor whenever Admin Console opens"
        };
        chkAuto247.Checked += (s, e) => { _watchdogAutoStartOnBoot = true; SaveWatchdogPreferences(); };
        chkAuto247.Unchecked += (s, e) => { _watchdogAutoStartOnBoot = false; SaveWatchdogPreferences(); };
        controlsWrap.Children.Add(chkAuto247);

        var btnToggleChime = new Wpf.Ui.Controls.Button
        {
            Content = _watchdogAudioChimeEnabled ? "🔔 Chime On" : "🔕 Muted",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 6, 6),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(
            btnToggleChime,
            _watchdogAudioChimeEnabled ? ButtonTone.M3SuccessTonal : ButtonTone.M3Outlined,
            IsDarkMode);
        btnToggleChime.Click += (s, e) =>
        {
            _watchdogAudioChimeEnabled = !_watchdogAudioChimeEnabled;
            btnToggleChime.Content = _watchdogAudioChimeEnabled ? "🔔 Chime On" : "🔕 Muted";
            SvllThemeEngine.ApplySemanticButtonTint(
                btnToggleChime,
                _watchdogAudioChimeEnabled ? ButtonTone.M3SuccessTonal : ButtonTone.M3Outlined,
                IsDarkMode);
            if (_lblWatchdogChimeState != null)
                _lblWatchdogChimeState.Text = _watchdogAudioChimeEnabled ? "Chime On 🔔" : "Chime Muted 🔕";
            SaveWatchdogPreferences();
            if (_watchdogAudioChimeEnabled) PlayAcousticChime(isAlert: false);
        };
        controlsWrap.Children.Add(btnToggleChime);

        var btnUpload = new Wpf.Ui.Controls.Button { Content = "📂 Import", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnUpload, ButtonTone.M3Outlined, IsDarkMode);
        btnUpload.Click += (s, e) => UploadWatchdogTargetsList();
        controlsWrap.Children.Add(btnUpload);

        var btnExport = new Wpf.Ui.Controls.Button { Content = "📊 Export Live SLA", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnExport, ButtonTone.M3Tonal, IsDarkMode);
        btnExport.Click += (s, e) => ExportWatchdogTargetsList();
        controlsWrap.Children.Add(btnExport);

        var btnRemove = new Wpf.Ui.Controls.Button { Content = "🗑 Remove Host", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnRemove, ButtonTone.M3DangerTonal, IsDarkMode);
        btnRemove.Click += (s, e) =>
        {
            if (_gridWatchdog?.SelectedItem is ContinuousPingTarget target)
            {
                _watchdogTargets.Remove(target);
                ApplyWatchdogFilter();
                UpdateWatchdogSummaryScorecards();
                RefreshWatchdogCharts();
                SaveWatchdogTargetsList(showPrompt: false);
                Log($"[NOC MONITOR] Removed target: {target.Host}");
            }
        };
        controlsWrap.Children.Add(btnRemove);

        var btnSelectAll = new Wpf.Ui.Controls.Button { Content = "☑ Ping All", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = "Select all visible machines for 24/7 selective ping" };
        SvllThemeEngine.ApplySemanticButtonTint(btnSelectAll, ButtonTone.M3Outlined, IsDarkMode);
        btnSelectAll.Click += (s, e) =>
        {
            foreach (var t in _visibleWatchdogTargets) t.IsSelectedForPing = true;
            _gridWatchdog?.Items.Refresh();
            SaveWatchdogTargetsList(showPrompt: false);
        };
        controlsWrap.Children.Add(btnSelectAll);

        var btnUnselectAll = new Wpf.Ui.Controls.Button { Content = "☐ Pause Selected", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = "Pause ping checks on all currently visible machines" };
        SvllThemeEngine.ApplySemanticButtonTint(btnUnselectAll, ButtonTone.M3Outlined, IsDarkMode);
        btnUnselectAll.Click += (s, e) =>
        {
            foreach (var t in _visibleWatchdogTargets) t.IsSelectedForPing = false;
            _gridWatchdog?.Items.Refresh();
            SaveWatchdogTargetsList(showPrompt: false);
        };
        controlsWrap.Children.Add(btnUnselectAll);

        var btnResetStats = new Wpf.Ui.Controls.Button { Content = "↺ Reset Session", Height = 36, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand };
        SvllThemeEngine.ApplySemanticButtonTint(btnResetStats, ButtonTone.M3DangerTonal, IsDarkMode);
        btnResetStats.Click += (s, e) =>
        {
            foreach (var t in _watchdogTargets) t.ResetMetrics();
            _watchdogIncidents.Clear();
            SaveWatchdogIncidents();
            RenderMachineTypeReviewCards();
            UpdateWatchdogSummaryScorecards();
            RefreshWatchdogCharts();
            RefreshSelectedHostTelemetry();
            RefreshHistoricalReportPanel();
            Log("[NOC MONITOR] Reset live session SLA counters and cleared active incident log (multi-day history preserved).");
        };
        controlsWrap.Children.Add(btnResetStats);

        sp.Children.Add(controlsWrap);

        // 5. Simple & Readable Live Machine Status & 24/7 Selective Ping DataGrid
        _gridWatchdog = new DataGrid
        {
            ItemsSource = _visibleWatchdogTargets,
            AutoGenerateColumns = false,
            IsReadOnly = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            SelectionMode = DataGridSelectionMode.Single,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            EnableRowVirtualization = true,
            EnableColumnVirtualization = true,
            Height = 270,
            FontSize = 12,
            RowHeight = 34,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1)
        };
        VirtualizingPanel.SetIsVirtualizing(_gridWatchdog, true);
        VirtualizingPanel.SetVirtualizationMode(_gridWatchdog, VirtualizationMode.Recycling);

        _gridWatchdog.Columns.Add(new DataGridCheckBoxColumn
        {
            Header = "Ping ✓",
            Binding = new Binding("IsSelectedForPing") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
            Width = 62,
            IsReadOnly = false
        });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Machine / IP", Binding = new Binding("Host"), Width = 130, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Machine Type", Binding = new Binding("Category"), Width = 112, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Machine Name / Role", Binding = new Binding("Description"), Width = 185, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Current State", Binding = new Binding("StateBadgeText"), Width = 135, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "When It Went Offline", Binding = new Binding("LastWentOfflineDisplay"), Width = 165, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "How Long Offline", Binding = new Binding("OfflineDurationSummaryDisplay"), Width = 175, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Times Offline", Binding = new Binding("OutageCount"), Width = 90, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Uptime %", Binding = new Binding("UptimeSlaDisplay"), Width = 80, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Time Online", Binding = new Binding("TotalUptimeDisplay"), Width = 98, IsReadOnly = true });
        _gridWatchdog.Columns.Add(new DataGridTextColumn { Header = "Response & Loss", Binding = new Binding("LatencyAndLossSimpleDisplay"), Width = 155, IsReadOnly = true });

        _gridWatchdog.CurrentCellChanged += (_, _) =>
        {
            SaveWatchdogTargetsList(showPrompt: false);
        };

        _gridWatchdog.SelectionChanged += (s, e) =>
        {
            if (_gridWatchdog.SelectedItem is ContinuousPingTarget sel)
            {
                _selectedWatchdogHost = sel;
                RefreshSelectedHostTelemetry();
            }
        };
        sp.Children.Add(_gridWatchdog);

        mainCard.Child = sp;
        root.Children.Add(mainCard);

        // 5.5 Visual Analytics Graphs & Charts (Machine-Type Health Donut + Per-Machine Offline Time Chart)
        var chartsDeckGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        chartsDeckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        chartsDeckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        chartsDeckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

        // Left Graph Card: Availability Donut + Machine-Type Uptime Comparison Chart
        var leftChartCard = CreateFluentCard(padding: new Thickness(16), margin: new Thickness(0));
        var leftChartStack = new StackPanel();
        leftChartStack.Children.Add(new TextBlock
        {
            Text = "📊 Machine Availability & Health by Type",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        leftChartStack.Children.Add(new TextBlock
        {
            Text = "At-a-glance status donut plus uptime % and offline time grouped by each machine type.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 12)
        });

        var donutAndBars = new Grid();
        donutAndBars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
        donutAndBars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        donutAndBars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var donutWrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var donutGrid = new Grid { Width = 126, Height = 126, HorizontalAlignment = HorizontalAlignment.Center };
        _canvasFleetDonut = new Canvas { Width = 126, Height = 126 };
        _lblDonutCenterPct = new TextBlock
        {
            Text = "--%",
            FontSize = 19,
            FontWeight = FontWeights.ExtraBold,
            Foreground = TextDark,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        donutGrid.Children.Add(_canvasFleetDonut);
        donutGrid.Children.Add(_lblDonutCenterPct);
        donutWrap.Children.Add(donutGrid);
        _lblDonutLegend = new TextBlock
        {
            Text = "Waiting for scan...",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        };
        donutWrap.Children.Add(_lblDonutLegend);
        Grid.SetColumn(donutWrap, 0);
        donutAndBars.Children.Add(donutWrap);

        _panelTypeHealthBars = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(_panelTypeHealthBars, 2);
        donutAndBars.Children.Add(_panelTypeHealthBars);

        leftChartStack.Children.Add(donutAndBars);
        leftChartCard.Child = leftChartStack;
        Grid.SetColumn(leftChartCard, 0);
        chartsDeckGrid.Children.Add(leftChartCard);

        // Right Graph Card: Offline Duration & Uptime Chart per Machine
        var rightChartCard = CreateFluentCard(padding: new Thickness(16), margin: new Thickness(0));
        var rightChartStack = new StackPanel();
        rightChartStack.Children.Add(new TextBlock
        {
            Text = "⏱️ Machine Offline Time & Reliability Chart",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        rightChartStack.Children.Add(new TextBlock
        {
            Text = "Machines sorted by offline time & packet loss. Click any machine bar to inspect its timeline below.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 10)
        });
        var machineBarsScroll = new ScrollViewer
        {
            MaxHeight = 205,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        _panelMachineOfflineBars = new StackPanel();
        machineBarsScroll.Content = _panelMachineOfflineBars;
        rightChartStack.Children.Add(machineBarsScroll);
        rightChartCard.Child = rightChartStack;
        Grid.SetColumn(rightChartCard, 2);
        chartsDeckGrid.Children.Add(rightChartCard);

        root.Children.Add(chartsDeckGrid);

        // 6. Bottom Split Inspector: Left = Selected Machine Response & Offline Chart | Right = Offline & Recovery Event Log
        var bottomGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });

        var leftInspector = CreateFluentCard(padding: new Thickness(16), margin: new Thickness(0));
        var leftStack = new StackPanel();
        _lblSelectedHostHeader = new TextBlock
        {
            Text = "Selected Machine Timeline Graph",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        };
        leftStack.Children.Add(_lblSelectedHostHeader);
        _lblSelectedHostMeta = new TextBlock
        {
            Text = "Click any machine above to see when it went offline and its response speed over the last 60 checks.",
            FontSize = 12,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 3, 0, 10),
            TextWrapping = TextWrapping.Wrap
        };
        leftStack.Children.Add(_lblSelectedHostMeta);

        _canvasHostPulse = new Canvas
        {
            Height = 165,
            Background = BgCardAlt,
            ClipToBounds = true
        };
        _canvasHostPulse.SizeChanged += (_, _) => RefreshSelectedHostTelemetry();
        var chartBorder = new Border
        {
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Child = _canvasHostPulse
        };
        leftStack.Children.Add(chartBorder);
        leftInspector.Child = leftStack;
        Grid.SetColumn(leftInspector, 0);
        bottomGrid.Children.Add(leftInspector);

        var rightInspector = CreateFluentCard(padding: new Thickness(16), margin: new Thickness(0));
        var rightStack = new StackPanel();
        var incHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        incHdr.Children.Add(new TextBlock
        {
            Text = "Offline & Recovery Event Log (Exact Times & Duration)",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = DangerText
        });
        _lblWatchdogChimeState = new TextBlock
        {
            Text = _watchdogAudioChimeEnabled ? "Chime On 🔔" : "Chime Muted 🔕",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        incHdr.Children.Add(_lblWatchdogChimeState);
        rightStack.Children.Add(incHdr);

        _gridWatchdogIncidents = new DataGrid
        {
            ItemsSource = _watchdogIncidents,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            EnableRowVirtualization = true,
            Height = 165,
            FontSize = 12,
            RowHeight = 30,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1)
        };
        VirtualizingPanel.SetIsVirtualizing(_gridWatchdogIncidents, true);
        VirtualizingPanel.SetVirtualizationMode(_gridWatchdogIncidents, VirtualizationMode.Recycling);

        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Went Offline At", Binding = new Binding("Timestamp"), Width = 138 });
        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Back Online At", Binding = new Binding("RecoveryTimestamp"), Width = 138 });
        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Time Offline", Binding = new Binding("DurationDisplay"), Width = 90 });
        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Machine", Binding = new Binding("Host"), Width = 115 });
        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Type", Binding = new Binding("Category"), Width = 98 });
        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Status", Binding = new Binding("EventDisplay"), Width = 120 });
        _gridWatchdogIncidents.Columns.Add(new DataGridTextColumn { Header = "Cause", Binding = new Binding("Reason"), Width = 135 });
        rightStack.Children.Add(_gridWatchdogIncidents);

        rightInspector.Child = rightStack;
        Grid.SetColumn(rightInspector, 2);
        bottomGrid.Children.Add(rightInspector);

        root.Children.Add(bottomGrid);

        // 7. Previous Day (Yesterday) & Historical Day / Week / Month SLA Reporting Panel
        var historyCard = CreateFluentCard(padding: new Thickness(18), margin: new Thickness(0, 0, 0, 8));
        var histStack = new StackPanel();

        var histHeaderDock = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var histTitleStack = new StackPanel();
        histTitleStack.Children.Add(new TextBlock
        {
            Text = "Previous Day Network Report & Historical SLA Archive (Day / Week / Month)",
            FontSize = 15.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        _lblReportWindowBanner = new TextBlock
        {
            Text = $"Showing Previous Day ({DateTime.Now.Date.AddDays(-1):yyyy-MM-dd}) network availability, drops, and latency report.",
            FontSize = 12.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 3, 0, 0)
        };
        histTitleStack.Children.Add(_lblReportWindowBanner);
        DockPanel.SetDock(histTitleStack, Dock.Left);
        histHeaderDock.Children.Add(histTitleStack);

        var histActionWrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

        _cmbReportPeriod = new ComboBox
        {
            Height = 36,
            Width = 220,
            FontSize = 12.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 28, 4),
            Margin = new Thickness(0, 0, 8, 4)
        };
        _cmbReportPeriod.Items.Add($"Yesterday ({DateTime.Now.Date.AddDays(-1):yyyy-MM-dd})");
        _cmbReportPeriod.Items.Add($"Today ({DateTime.Now.Date:yyyy-MM-dd})");
        _cmbReportPeriod.Items.Add("Last 7 Days (Weekly Report)");
        _cmbReportPeriod.Items.Add("Last 30 Days (Monthly Report)");
        _cmbReportPeriod.SelectedIndex = (int)_selectedReportPeriod;
        _cmbReportPeriod.SelectionChanged += (_, _) =>
        {
            if (_cmbReportPeriod.SelectedIndex >= 0 && _cmbReportPeriod.SelectedIndex <= 3)
            {
                _selectedReportPeriod = (NetworkReportPeriod)_cmbReportPeriod.SelectedIndex;
                RefreshHistoricalReportPanel();
            }
        };
        histActionWrap.Children.Add(_cmbReportPeriod);

        _cmbHistoryCategoryFilter = new ComboBox
        {
            Height = 36,
            Width = 165,
            FontSize = 12.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 26, 4),
            Margin = new Thickness(0, 0, 8, 4)
        };
        _cmbHistoryCategoryFilter.Items.Add("All Machine Types");
        foreach (var c in WatchdogMachineTypes) _cmbHistoryCategoryFilter.Items.Add(c);
        _cmbHistoryCategoryFilter.SelectedIndex = 0;
        _cmbHistoryCategoryFilter.SelectionChanged += (_, _) =>
        {
            _watchdogHistoryCategoryFilter = _cmbHistoryCategoryFilter.SelectedIndex <= 0
                ? "All"
                : (_cmbHistoryCategoryFilter.SelectedItem?.ToString() ?? "All");
            RefreshHistoricalReportPanel();
        };
        histActionWrap.Children.Add(_cmbHistoryCategoryFilter);

        var btnRefreshHist = new Wpf.Ui.Controls.Button
        {
            Content = "🔄 Refresh Report",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 4),
            Cursor = Cursors.Hand
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnRefreshHist, ButtonTone.M3Outlined, IsDarkMode);
        btnRefreshHist.Click += (_, _) => RefreshHistoricalReportPanel();
        histActionWrap.Children.Add(btnRefreshHist);

        var btnExportDay = new Wpf.Ui.Controls.Button
        {
            Content = "📅 Export Day",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 6, 4),
            Cursor = Cursors.Hand,
            ToolTip = "Export Previous Day (Yesterday) or Today's 24h Network Report as HTML, CSV, or JSON"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnExportDay, ButtonTone.M3Tonal, IsDarkMode);
        btnExportDay.Click += (_, _) => ExportPeriodNetworkReport(
            _selectedReportPeriod == NetworkReportPeriod.Today ? NetworkReportPeriod.Today : NetworkReportPeriod.Yesterday);
        histActionWrap.Children.Add(btnExportDay);

        var btnExportWeek = new Wpf.Ui.Controls.Button
        {
            Content = "📆 Export Week",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 6, 4),
            Cursor = Cursors.Hand,
            ToolTip = "Export Last 7 Days Office Network SLA Report (HTML / CSV / JSON)"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnExportWeek, ButtonTone.M3Tonal, IsDarkMode);
        btnExportWeek.Click += (_, _) => ExportPeriodNetworkReport(NetworkReportPeriod.Week);
        histActionWrap.Children.Add(btnExportWeek);

        var btnExportMonth = new Wpf.Ui.Controls.Button
        {
            Content = "🗓️ Export Month",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 0, 4),
            Cursor = Cursors.Hand,
            ToolTip = "Export Last 30 Days Executive Network SLA Report (HTML / CSV / JSON)"
        };
        SvllThemeEngine.ApplySemanticButtonTint(btnExportMonth, ButtonTone.M3Tonal, IsDarkMode);
        btnExportMonth.Click += (_, _) => ExportPeriodNetworkReport(NetworkReportPeriod.Month);
        histActionWrap.Children.Add(btnExportMonth);

        histHeaderDock.Children.Add(histActionWrap);
        histStack.Children.Add(histHeaderDock);

        // 4 Period KPI Cards
        var histSummaryGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < 4; i++)
            histSummaryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var h1 = CreateWatchdogMetricCard("PERIOD NETWORK SLA", SvllBlue, out _lblHistSlaVal, "--%", "Availability across selected window");
        Grid.SetColumn(h1, 0);
        histSummaryGrid.Children.Add(h1);

        var h2 = CreateWatchdogMetricCard("UPTIME vs DOWNTIME", SuccessText, out _lblHistUptimeDownVal, "00s / 00s", "Accumulated monitored hours");
        Grid.SetColumn(h2, 1);
        histSummaryGrid.Children.Add(h2);

        var h3 = CreateWatchdogMetricCard("PACKET LOSS / OUTAGES", DangerText, out _lblHistDropsVal, "0 drops (0)", "Lost probes & logged outages");
        Grid.SetColumn(h3, 2);
        histSummaryGrid.Children.Add(h3);

        var h4 = CreateWatchdogMetricCard("WORST NODE / PEAK RTT", TextDark, out _lblHistWorstNodeVal, "Checking...", "Highest loss / peak latency node");
        Grid.SetColumn(h4, 3);
        histSummaryGrid.Children.Add(h4);

        histStack.Children.Add(histSummaryGrid);

        _lblHistEmptyHint = new TextBlock
        {
            Text = "",
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Foreground = WarningText,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };
        histStack.Children.Add(_lblHistEmptyHint);

        // Historical Trend & Machine Offline Graphs (Period Review Charts)
        var histChartsGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        histChartsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        histChartsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        histChartsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });

        var trendCard = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12)
        };
        var trendStack = new StackPanel();
        trendStack.Children.Add(new TextBlock
        {
            Text = "📈 Daily Availability & Offline Trend",
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        _lblHistoryTrendHint = new TextBlock
        {
            Text = "Uptime % per day across selected time range & machine type.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 8)
        };
        trendStack.Children.Add(_lblHistoryTrendHint);
        _canvasHistoryTrendChart = new Canvas
        {
            Height = 140,
            ClipToBounds = true
        };
        _canvasHistoryTrendChart.SizeChanged += (_, _) => RefreshHistoricalReportPanel();
        trendStack.Children.Add(_canvasHistoryTrendChart);
        trendCard.Child = trendStack;
        Grid.SetColumn(trendCard, 0);
        histChartsGrid.Children.Add(trendCard);

        var periodBarsCard = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12)
        };
        var periodBarsStack = new StackPanel();
        periodBarsCard.Child = periodBarsStack;
        periodBarsStack.Children.Add(new TextBlock
        {
            Text = "🕒 Offline Time by Machine (Selected Period)",
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        periodBarsStack.Children.Add(new TextBlock
        {
            Text = "Shows which machines went offline and total downtime during the selected review window.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 8)
        });
        var periodScroll = new ScrollViewer { MaxHeight = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _panelHistoryMachineBars = new StackPanel();
        periodScroll.Content = _panelHistoryMachineBars;
        periodBarsStack.Children.Add(periodScroll);
        Grid.SetColumn(periodBarsCard, 2);
        histChartsGrid.Children.Add(periodBarsCard);

        histStack.Children.Add(histChartsGrid);

        _gridWatchdogHistory = new DataGrid
        {
            ItemsSource = _historyReportRows,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            EnableRowVirtualization = true,
            EnableColumnVirtualization = true,
            Height = 205,
            FontSize = 12,
            RowHeight = 32,
            Background = BgCard,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1)
        };
        VirtualizingPanel.SetIsVirtualizing(_gridWatchdogHistory, true);
        VirtualizingPanel.SetVirtualizationMode(_gridWatchdogHistory, VirtualizationMode.Recycling);

        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Machine / IP", Binding = new Binding("Host"), Width = 130 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Machine Type", Binding = new Binding("Category"), Width = 110 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Machine Name / Role", Binding = new Binding("Description"), Width = 185 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Result", Binding = new Binding("SimpleStatusDisplay"), Width = 120 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Uptime %", Binding = new Binding("UptimeSlaDisplay"), Width = 84 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Time Online", Binding = new Binding("TotalUptimeDisplay"), Width = 102 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Time Offline", Binding = new Binding("TotalDowntimeDisplay"), Width = 102 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Times Offline", Binding = new Binding("OutageCount"), Width = 92 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Last Went Offline", Binding = new Binding("LastLossTimestamp"), Width = 155 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Days", Binding = new Binding("DaysRecorded"), Width = 54 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Avg Speed", Binding = new Binding("AvgRttDisplay"), Width = 132 });
        _gridWatchdogHistory.Columns.Add(new DataGridTextColumn { Header = "Packet Loss", Binding = new Binding("PacketLossDisplay"), Width = 118 });

        histStack.Children.Add(_gridWatchdogHistory);
        historyCard.Child = histStack;
        root.Children.Add(historyCard);

        RenderMachineTypeReviewCards();
        UpdateWatchdogSummaryScorecards();
        RefreshWatchdogCharts();
        RefreshSelectedHostTelemetry();
        RefreshHistoricalReportPanel();

        if (_watchdogAutoStartOnBoot && !_isWatchdogRunning)
        {
            StartWatchdogMonitor();
        }

        scroll.Content = root;
        return scroll;
    }

    private Border CreateWatchdogMetricCard(string title, Brush accentBrush, out TextBlock valBlock, string defVal, string caption)
    {
        var border = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 11, 14, 11),
            Margin = new Thickness(3, 0, 3, 0)
        };

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        valBlock = new TextBlock { Text = defVal, FontSize = 18.5, FontWeight = FontWeights.Bold, Foreground = accentBrush, TextTrimming = TextTrimming.CharacterEllipsis };
        sp.Children.Add(valBlock);
        sp.Children.Add(new TextBlock { Text = caption, FontSize = 11, Foreground = TextSubtle, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        border.Child = sp;
        return border;
    }

    private void StartWatchdogMonitor()
    {
        _isWatchdogRunning = true;
        if (_lblWatchdogStatus != null)
        {
            _lblWatchdogStatus.Text = $"● LIVE 24/7 MONITOR ({_watchdogPollIntervalSeconds}s)";
            _lblWatchdogStatus.Foreground = SuccessText;
        }
        if (_btnWatchdogStartStop != null)
        {
            _btnWatchdogStartStop.Content = "⏹ Stop 24/7 Monitor";
            SvllThemeEngine.ApplySemanticButtonTint(_btnWatchdogStartStop, ButtonTone.M3DangerFilled, IsDarkMode);
        }

        if (_watchdogTimer != null)
        {
            _watchdogTimer.Stop();
        }
        else
        {
            _watchdogTimer = new DispatcherTimer();
            _watchdogTimer.Tick += async (s, e) => await AuditWatchdogTargetsAsync();
        }

        _watchdogTimer.Interval = TimeSpan.FromSeconds(_watchdogPollIntervalSeconds);
        _watchdogTimer.Start();
        _ = AuditWatchdogTargetsAsync();
        Log($"[NOC MONITOR] 24/7 Office Network Monitor started (Interval: {_watchdogPollIntervalSeconds}s, Timeout: {_watchdogTimeoutMs}ms).");
    }

    private void StopWatchdogMonitor()
    {
        _isWatchdogRunning = false;
        _watchdogTimer?.Stop();
        if (_lblWatchdogStatus != null)
        {
            _lblWatchdogStatus.Text = "○ STOPPED";
            _lblWatchdogStatus.Foreground = TextSubtle;
        }
        if (_btnWatchdogStartStop != null)
        {
            _btnWatchdogStartStop.Content = "▶ Start 24/7 Monitor";
            SvllThemeEngine.ApplySemanticButtonTint(_btnWatchdogStartStop, ButtonTone.M3Filled, IsDarkMode);
        }
        SaveDailyNetworkHistory(sync: true);
        Log("[NOC MONITOR] 24/7 Office Network Monitor paused.");
    }

    private async Task AuditWatchdogTargetsAsync()
    {
        if (Interlocked.CompareExchange(ref _isWatchdogSweepInFlight, 1, 0) != 0)
            return;

        try
        {
            var targetsSnapshot = ContinuousPingTarget.FilterSelectedTargets(_watchdogTargets);
            if (targetsSnapshot.Count == 0) return;

            int timeoutMs = _watchdogTimeoutMs;
            int highLatencyMs = _watchdogHighLatencyMs;
            double intervalSec = _watchdogPollIntervalSeconds;
            DateTime sweepTimeLocal = DateTime.Now;

            List<(ContinuousPingTarget target, bool ok, long rtt, string reason)> results;
            if (SvllNativeCore.TryProbeHostsIcmp(targetsSnapshot.Select(t => t.Host), (uint)timeoutMs, out var nativeProbes)
                && nativeProbes.Count == targetsSnapshot.Count)
            {
                results = new List<(ContinuousPingTarget, bool, long, string)>(targetsSnapshot.Count);
                for (int idx = 0; idx < targetsSnapshot.Count; idx++)
                {
                    var probe = nativeProbes[idx];
                    results.Add((targetsSnapshot[idx], probe.Reachable, probe.LatencyMs, probe.Reachable ? "Success" : "TimedOut"));
                }
            }
            else
            {
                var probeTasks = targetsSnapshot.Select(target => Task.Run(async () =>
                {
                    try
                    {
                        using var p = new Ping();
                        var reply = await p.SendPingAsync(target.Host, timeoutMs, WatchdogPingPayload, WatchdogPingOptions);
                        if (reply.Status == IPStatus.Success)
                            return (target, ok: true, rtt: reply.RoundtripTime, reason: "Success");
                        return (target, ok: false, rtt: -1L, reason: reply.Status.ToString());
                    }
                    catch (Exception ex)
                    {
                        return (target, ok: false, rtt: -1L, reason: ex.InnerException?.Message ?? ex.Message);
                    }
                })).ToList();

                results = (await Task.WhenAll(probeTasks)).ToList();
            }

            bool hasConfirmedOutage = false;
            bool incidentsChanged = false;

            foreach (var (target, ok, rtt, reason) in results)
            {
                bool wasHealthyBefore = target.ConsecutiveDrops == 0;
                var inc = target.RecordProbeSample(ok, rtt, reason, intervalSec, sweepTimeLocal, highLatencyMs);
                bool isNewOutage = !ok && wasHealthyBefore;

                _dailyNetworkHistory.RecordSample(
                    target.Host,
                    target.Category,
                    target.Description,
                    sweepTimeLocal,
                    ok,
                    rtt,
                    target.JitterMs,
                    intervalSec,
                    isNewOutage,
                    reason);

                if (inc != null)
                {
                    if (!_watchdogIncidents.Contains(inc))
                    {
                        _watchdogIncidents.Insert(0, inc);
                        while (_watchdogIncidents.Count > 250)
                            _watchdogIncidents.RemoveAt(_watchdogIncidents.Count - 1);
                    }
                    incidentsChanged = true;
                    Log($"[NOC {(ok ? "RECOVERED" : "PACKET LOSS")}] {target.Host} ({target.Description}) -> {inc.Reason}");
                }

                if (target.ConsecutiveDrops >= 2)
                {
                    hasConfirmedOutage = true;
                }
            }

            if (_watchdogAlertsOnlyFilter)
            {
                ApplyWatchdogFilter();
            }

            if (incidentsChanged)
            {
                _gridWatchdogIncidents?.Items.Refresh();
                SaveWatchdogIncidents();
            }

            if (incidentsChanged || (DateTime.UtcNow - _lastHistoryFlushUtc).TotalSeconds >= 20.0)
            {
                SaveDailyNetworkHistory(sync: false);
            }

            // Skip expensive UI/Canvas updates when minimized or when user is on another Hub
            bool isMonitorScreenActive = WindowState != WindowState.Minimized &&
                (string.Equals(_currentRoute, "SniffnetLiveMonitor", StringComparison.Ordinal) ||
                 string.Equals(_currentRoute, "PingMonitor", StringComparison.Ordinal) ||
                 (_standaloneSniffnetWindow != null && _standaloneSniffnetWindow.IsVisible));

            if (isMonitorScreenActive)
            {
                if (_watchdogIncidents.Any(i => i.RecoveryTimestamp == "Still Offline"))
                {
                    _gridWatchdogIncidents?.Items.Refresh();
                }
                RenderMachineTypeReviewCards();
                UpdateWatchdogSummaryScorecards();
                RefreshWatchdogCharts();
                RefreshSelectedHostTelemetry();
                if (_selectedReportPeriod == NetworkReportPeriod.Today || !_historyReportRows.Any())
                {
                    RefreshHistoricalReportPanel();
                }
            }

            if (_watchdogAudioChimeEnabled && hasConfirmedOutage && !_hasActiveAudioAlert)
            {
                PlayAcousticChime(isAlert: true);
                _hasActiveAudioAlert = true;
                Log("[NOC MONITOR] Acoustic outage alert chime triggered.");
            }
            else if (!hasConfirmedOutage)
            {
                _hasActiveAudioAlert = false;
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isWatchdogSweepInFlight, 0);
        }
    }

    private void UpdateWatchdogSummaryScorecards()
    {
        var scope = (_watchdogCategoryFilter != "All"
            ? _watchdogTargets.Where(t => string.Equals(t.Category, _watchdogCategoryFilter, StringComparison.OrdinalIgnoreCase))
            : _watchdogTargets).ToList();

        int total = scope.Count;
        int offlineNow = scope.Count(t => t.ConsecutiveDrops >= 2);
        int online = scope.Count(t => t.ConsecutiveDrops == 0 && t.TotalSent > 0);
        double totalOfflineSec = scope.Sum(t => t.TotalDowntimeSeconds);
        int totalOutages = scope.Sum(t => t.OutageCount);
        double sla = total > 0 && scope.Any(t => t.TotalSent > 0)
            ? Math.Round(scope.Where(t => t.TotalSent > 0).Average(t => t.UptimePercent), 2)
            : 100.0;

        if (_lblWatchdogTotalHosts != null)
            _lblWatchdogTotalHosts.Text = _watchdogCategoryFilter == "All" ? $"{total} Machines" : $"{total} {_watchdogCategoryFilter}";
        if (_lblWatchdogOnlineHosts != null)
            _lblWatchdogOnlineHosts.Text = $"{online} / {total}";
        if (_lblWatchdogOfflineHosts != null)
        {
            _lblWatchdogOfflineHosts.Text = offlineNow > 0 ? $"🔴 {offlineNow} Offline" : "0 Offline";
            _lblWatchdogOfflineHosts.Foreground = offlineNow > 0 ? DangerText : SuccessText;
        }
        if (_lblWatchdogDowntimeTotal != null)
            _lblWatchdogDowntimeTotal.Text = totalOutages > 0
                ? $"{ContinuousPingTarget.FormatDuration(totalOfflineSec)} ({totalOutages}x)"
                : ContinuousPingTarget.FormatDuration(totalOfflineSec);
        if (_lblWatchdogSlaPercent != null)
            _lblWatchdogSlaPercent.Text = $"{sla:0.00}%";
    }

    private void RenderMachineTypeReviewCards()
    {
        if (_panelWatchdogTypeCards == null)
            return;

        _panelWatchdogTypeCards.Children.Clear();

        var summaries = MachineTypeHealthSummary.BuildFromLiveTargets(_watchdogTargets);
        int allCount = _watchdogTargets.Count;
        int allOffline = _watchdogTargets.Count(t => t.ConsecutiveDrops >= 2);
        double allUp = _watchdogTargets.Sum(t => t.TotalUptimeSeconds);
        double allDown = _watchdogTargets.Sum(t => t.TotalDowntimeSeconds);
        double allSla = (allUp + allDown) > 0.1 ? Math.Round((allUp * 100.0) / (allUp + allDown), 1) : 100.0;

        void SelectType(string typeName)
        {
            _watchdogCategoryFilter = typeName;
            if (_cmbFilterCat != null)
                _cmbFilterCat.SelectedItem = typeName;
            ApplyWatchdogFilter();
            UpdateWatchdogSummaryScorecards();
            RefreshWatchdogCharts();
        }

        // "All Machine Types" card
        _panelWatchdogTypeCards.Children.Add(BuildMachineTypeCard(
            "All",
            "🏢",
            $"All Types ({allCount})",
            allOffline > 0 ? $"{allCount - allOffline} Online • {allOffline} Offline" : $"{allCount} All Online",
            $"{allSla:0.0}% Up • {ContinuousPingTarget.FormatDuration(allDown)} off",
            allOffline > 0,
            string.Equals(_watchdogCategoryFilter, "All", StringComparison.OrdinalIgnoreCase),
            () => SelectType("All")));

        foreach (var item in summaries)
        {
            string cat = item.Category;
            _panelWatchdogTypeCards.Children.Add(BuildMachineTypeCard(
                cat,
                item.Icon,
                $"{cat} ({item.MachineCount})",
                item.CountBreakdownDisplay,
                $"{item.UptimeDisplay} Up • {item.TotalOfflineDisplay} off",
                item.OfflineCount > 0,
                string.Equals(_watchdogCategoryFilter, cat, StringComparison.OrdinalIgnoreCase),
                () => SelectType(cat)));
        }
    }

    private Border BuildMachineTypeCard(
        string category,
        string icon,
        string heading,
        string statusLine,
        string detailLine,
        bool hasOffline,
        bool isSelected,
        Action onClick)
    {
        var border = new Border
        {
            Background = isSelected ? InfoBg : (hasOffline ? DangerBg : BgCardAlt),
            BorderBrush = isSelected ? SvllBlue : (hasOffline ? DangerBorder : BorderMuted),
            BorderThickness = new Thickness(isSelected ? 1.8 : 1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 8, 6),
            Cursor = Cursors.Hand,
            MinWidth = 152,
            ToolTip = $"Click to review only {category} machines"
        };
        border.MouseLeftButtonUp += (_, _) => onClick();

        var st = new StackPanel();
        st.Children.Add(new TextBlock
        {
            Text = $"{icon} {heading}",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = isSelected ? InfoText : TextDark
        });
        st.Children.Add(new TextBlock
        {
            Text = statusLine,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = hasOffline ? DangerText : SuccessText,
            Margin = new Thickness(0, 2, 0, 0)
        });
        st.Children.Add(new TextBlock
        {
            Text = detailLine,
            FontSize = 10.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 1, 0, 0)
        });
        border.Child = st;
        return border;
    }

    private void RefreshWatchdogCharts()
    {
        RefreshFleetDonutAndTypeChart();
        RefreshMachineOfflineBarsChart();
    }

    private void RefreshFleetDonutAndTypeChart()
    {
        if (_canvasFleetDonut == null || _lblDonutCenterPct == null || _lblDonutLegend == null || _panelTypeHealthBars == null)
            return;

        _canvasFleetDonut.Children.Clear();
        _panelTypeHealthBars.Children.Clear();

        var scope = (_watchdogCategoryFilter != "All"
            ? _watchdogTargets.Where(t => string.Equals(t.Category, _watchdogCategoryFilter, StringComparison.OrdinalIgnoreCase))
            : _watchdogTargets).ToList();

        int total = scope.Count;
        int offline = scope.Count(t => t.ConsecutiveDrops >= 2);
        int warning = scope.Count(t => t.ConsecutiveDrops == 1 || t.Status.StartsWith("HIGH LATENCY", StringComparison.OrdinalIgnoreCase));
        int online = Math.Max(0, total - offline - warning);

        double upSec = scope.Sum(t => t.TotalUptimeSeconds);
        double downSec = scope.Sum(t => t.TotalDowntimeSeconds);
        double sla = (upSec + downSec) > 0.1
            ? (upSec * 100.0) / (upSec + downSec)
            : (total > 0 && scope.Any(t => t.TotalSent > 0) ? scope.Where(t => t.TotalSent > 0).Average(t => t.UptimePercent) : 100.0);

        _lblDonutCenterPct.Text = scope.Any(t => t.TotalSent > 0) ? $"{sla:0.0}%" : "--%";
        _lblDonutLegend.Text = total == 0
            ? "No machines added"
            : $"🟢 {online} Online   🟡 {warning} Slow\n🔴 {offline} Offline";

        // Draw Donut Ring
        const double cx = 63, cy = 63, radius = 48, thick = 14;
        var trackEllipse = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Stroke = BorderMuted,
            StrokeThickness = thick
        };
        Canvas.SetLeft(trackEllipse, cx - radius);
        Canvas.SetTop(trackEllipse, cy - radius);
        _canvasFleetDonut.Children.Add(trackEllipse);

        if (total > 0)
        {
            double angle = 0;
            void AddSlice(int count, Color color)
            {
                if (count <= 0) return;
                double sweep = (count / (double)total) * 360.0;
                DrawDonutSegment(_canvasFleetDonut, cx, cy, radius, thick, angle, sweep, new SolidColorBrush(color));
                angle += sweep;
            }
            AddSlice(online, Color.FromRgb(22, 163, 74));   // Green
            AddSlice(warning, Color.FromRgb(245, 158, 11)); // Amber
            AddSlice(offline, Color.FromRgb(220, 38, 38));  // Red
        }

        // Draw Horizontal Health Bars per Machine Type
        var typeRows = MachineTypeHealthSummary.BuildFromLiveTargets(_watchdogTargets);
        if (typeRows.Count == 0)
        {
            _panelTypeHealthBars.Children.Add(new TextBlock
            {
                Text = "Add machines above to view machine-type availability bars.",
                FontSize = 11.5,
                Foreground = TextSubtle
            });
            return;
        }

        foreach (var tr in typeRows.Take(8))
        {
            bool isSelected = string.Equals(_watchdogCategoryFilter, tr.Category, StringComparison.OrdinalIgnoreCase);
            Color barColor = tr.OfflineCount > 0 || tr.UptimePercent < 95.0
                ? Color.FromRgb(220, 38, 38)
                : (tr.UptimePercent < 99.5 || tr.WarningCount > 0 ? Color.FromRgb(245, 158, 11) : Color.FromRgb(22, 163, 74));

            var rowPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
            var labelRow = new DockPanel();
            labelRow.Children.Add(new TextBlock
            {
                Text = $"{tr.Icon} {tr.Category} ({tr.MachineCount})",
                FontSize = 11.5,
                FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = isSelected ? SvllBlue : TextDark
            });
            labelRow.Children.Add(new TextBlock
            {
                Text = $"{tr.UptimePercent:0.0}% up  •  {tr.TotalOfflineDisplay} off",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = tr.OfflineCount > 0 ? DangerText : TextSubtle,
                HorizontalAlignment = HorizontalAlignment.Right
            });
            rowPanel.Children.Add(labelRow);

            var barGrid = new Grid { Height = 8, Margin = new Thickness(0, 3, 0, 0) };
            barGrid.Children.Add(new Border
            {
                Background = BgCardAlt,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            });
            var fillGrid = new Grid();
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, tr.UptimePercent / 100.0), GridUnitType.Star) });
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1.0 - (tr.UptimePercent / 100.0)), GridUnitType.Star) });
            var fillBar = new Border
            {
                Background = new SolidColorBrush(barColor),
                CornerRadius = new CornerRadius(4)
            };
            Grid.SetColumn(fillBar, 0);
            fillGrid.Children.Add(fillBar);
            barGrid.Children.Add(fillGrid);
            rowPanel.Children.Add(barGrid);

            _panelTypeHealthBars.Children.Add(rowPanel);
        }
    }

    private void RefreshMachineOfflineBarsChart()
    {
        if (_panelMachineOfflineBars == null)
            return;

        _panelMachineOfflineBars.Children.Clear();

        var machines = _visibleWatchdogTargets
            .OrderByDescending(t => t.ConsecutiveDrops)
            .ThenByDescending(t => t.TotalDowntimeSeconds)
            .ThenByDescending(t => t.TotalLost)
            .ThenBy(t => t.Host)
            .ToList();

        if (machines.Count == 0)
        {
            _panelMachineOfflineBars.Children.Add(new TextBlock
            {
                Text = "No machines match the current Machine Type / Filter.",
                FontSize = 11.5,
                Foreground = TextSubtle,
                Margin = new Thickness(0, 8, 0, 0)
            });
            return;
        }

        double maxDown = Math.Max(2.0, machines.Max(m => m.TotalDowntimeSeconds));

        foreach (var m in machines.Take(16))
        {
            bool isOfflineNow = m.ConsecutiveDrops >= 2;
            bool isSelected = ReferenceEquals(_selectedWatchdogHost, m);

            var rowCard = new Border
            {
                Background = isSelected ? InfoBg : BgCardAlt,
                BorderBrush = isSelected ? SvllBlue : BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 5),
                Cursor = Cursors.Hand,
                ToolTip = $"{m.Host} ({m.Description})\nState: {m.StateBadgeText}\nWhen Went Offline: {m.LastWentOfflineDisplay}\nOffline Time: {m.OfflineDurationSummaryDisplay}\nClick to inspect chart"
            };
            var captured = m;
            rowCard.MouseLeftButtonUp += (_, _) =>
            {
                _selectedWatchdogHost = captured;
                if (_gridWatchdog != null) _gridWatchdog.SelectedItem = captured;
                RefreshSelectedHostTelemetry();
                RefreshMachineOfflineBarsChart();
            };

            var rowStack = new StackPanel();
            var topLine = new DockPanel();
            topLine.Children.Add(new TextBlock
            {
                Text = $"{MachineTypeHealthSummary.GetCategoryIcon(m.Category)} {m.Host} — {m.Description}",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextDark,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            string rightSummary = m.TotalDowntimeSeconds > 0
                ? $"Offline {m.TotalDowntimeDisplay} ({m.OutageCount}x) • Went off {m.LastWentOfflineDisplay}"
                : $"100% Online • 0s offline";
            topLine.Children.Add(new TextBlock
            {
                Text = rightSummary,
                FontSize = 11,
                FontWeight = isOfflineNow || m.TotalDowntimeSeconds > 0 ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isOfflineNow ? DangerText : (m.TotalDowntimeSeconds > 0 ? WarningText : SuccessText),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(8, 0, 0, 0)
            });
            rowStack.Children.Add(topLine);

            // Split Availability Bar (Green Uptime % | Red Offline %) or Offline Share Bar
            var splitBar = new Grid { Height = 7, Margin = new Thickness(0, 4, 0, 0) };
            splitBar.Children.Add(new Border
            {
                Background = BgCard,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3.5)
            });
            if (m.TotalDowntimeSeconds > 0)
            {
                double offlineRatio = Math.Clamp(m.TotalDowntimeSeconds / maxDown, 0.08, 1.0);
                var offGrid = new Grid();
                offGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(offlineRatio, GridUnitType.Star) });
                offGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1.0 - offlineRatio), GridUnitType.Star) });
                var offFill = new Border
                {
                    Background = new SolidColorBrush(isOfflineNow ? Color.FromRgb(220, 38, 38) : Color.FromRgb(245, 158, 11)),
                    CornerRadius = new CornerRadius(3.5)
                };
                Grid.SetColumn(offFill, 0);
                offGrid.Children.Add(offFill);
                splitBar.Children.Add(offGrid);
            }
            else
            {
                splitBar.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(22, 163, 74)),
                    CornerRadius = new CornerRadius(3.5)
                });
            }

            rowStack.Children.Add(splitBar);
            rowCard.Child = rowStack;
            _panelMachineOfflineBars.Children.Add(rowCard);
        }
    }

    private static void DrawDonutSegment(Canvas canvas, double cx, double cy, double radius, double thickness, double startAngleDeg, double sweepAngleDeg, Brush stroke)
    {
        if (sweepAngleDeg <= 0.2) return;
        if (sweepAngleDeg >= 359.5)
        {
            var full = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            Canvas.SetLeft(full, cx - radius);
            Canvas.SetTop(full, cy - radius);
            canvas.Children.Add(full);
            return;
        }

        double startRad = (startAngleDeg - 90.0) * Math.PI / 180.0;
        double endRad = (startAngleDeg + sweepAngleDeg - 90.0) * Math.PI / 180.0;
        var p1 = new Point(cx + radius * Math.Cos(startRad), cy + radius * Math.Sin(startRad));
        var p2 = new Point(cx + radius * Math.Cos(endRad), cy + radius * Math.Sin(endRad));

        var fig = new PathFigure { StartPoint = p1, IsClosed = false };
        fig.Segments.Add(new ArcSegment(
            p2,
            new Size(radius, radius),
            0,
            sweepAngleDeg > 180.0,
            SweepDirection.Clockwise,
            true));

        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = geo,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Flat,
            StrokeEndLineCap = PenLineCap.Flat
        });
    }

    private void RefreshSelectedHostTelemetry()
    {
        if (_canvasHostPulse == null || _lblSelectedHostHeader == null || _lblSelectedHostMeta == null)
            return;

        var host = _selectedWatchdogHost ?? _watchdogTargets.FirstOrDefault();
        if (host == null)
        {
            _canvasHostPulse.Children.Clear();
            _lblSelectedHostHeader.Text = "Selected Machine Timeline Graph";
            _lblSelectedHostMeta.Text = "No machines configured yet.";
            return;
        }

        _lblSelectedHostHeader.Text = $"{MachineTypeHealthSummary.GetCategoryIcon(host.Category)} {host.Host} — {host.Description} [{host.Category}]";
        _lblSelectedHostMeta.Text =
            $"State: {host.StateBadgeText}  |  Went Offline: {host.LastWentOfflineDisplay}  |  How Long Offline: {host.OfflineDurationSummaryDisplay}  |  Uptime: {host.UptimeSlaDisplay} ({host.TotalUptimeDisplay})";

        double w = _canvasHostPulse.ActualWidth > 40 ? _canvasHostPulse.ActualWidth : 440;
        double h = _canvasHostPulse.ActualHeight > 30 ? _canvasHostPulse.ActualHeight : 165;

        _canvasHostPulse.Children.Clear();
        var samples = host.LatencyHistory;
        if (samples.Count == 0)
        {
            var emptyTxt = new TextBlock
            {
                Text = "Waiting for first network check...",
                FontSize = 11.5,
                Foreground = TextSubtle
            };
            Canvas.SetLeft(emptyTxt, 12);
            Canvas.SetTop(emptyTxt, h / 2 - 10);
            _canvasHostPulse.Children.Add(emptyTxt);
            return;
        }

        long maxScale = Math.Max(40, samples.Where(v => v >= 0).DefaultIfEmpty(40).Max());

        // Guide lines for simple readability (Peak ms & Slow threshold ms)
        void AddGuide(double yPos, string label, Brush stroke)
        {
            var line = new Line
            {
                X1 = 0,
                X2 = w,
                Y1 = yPos,
                Y2 = yPos,
                Stroke = stroke,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 4, 4 },
                Opacity = 0.45
            };
            _canvasHostPulse.Children.Add(line);

            var lbl = new TextBlock
            {
                Text = label,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSubtle
            };
            Canvas.SetLeft(lbl, 4);
            Canvas.SetTop(lbl, Math.Max(2, yPos - 13));
            _canvasHostPulse.Children.Add(lbl);
        }

        AddGuide(16, $"Peak {maxScale} ms", BorderMuted);
        if (_watchdogHighLatencyMs < maxScale)
        {
            double threshY = h - 18 - ((double)_watchdogHighLatencyMs / maxScale) * (h - 30);
            AddGuide(threshY, $"Slow > {_watchdogHighLatencyMs} ms", PulseHighBrush);
        }

        double chartLeft = 42;
        double usableW = Math.Max(60, w - chartLeft - 6);
        double slotWidth = Math.Max(4, usableW / 60.0);

        for (int i = 0; i < samples.Count; i++)
        {
            long val = samples[i];
            bool isDrop = val < 0;
            bool isHigh = val > _watchdogHighLatencyMs;
            double barH = isDrop ? (h - 24) : Math.Max(6, ((double)val / maxScale) * (h - 30));
            Brush barBrush = isDrop ? PulseDropBrush : (isHigh ? PulseHighBrush : PulseOkBrush);
            string timeText = i < host.ProbeSampleTimes.Count ? host.ProbeSampleTimes[i].ToString("HH:mm:ss") : $"Probe #{i + 1}";

            var rect = new Rectangle
            {
                Width = Math.Max(3, slotWidth - 2),
                Height = barH,
                RadiusX = 2,
                RadiusY = 2,
                Fill = barBrush,
                Opacity = isDrop ? 0.85 : 1.0,
                ToolTip = isDrop ? $"{timeText} — OFFLINE / NO REPLY" : $"{timeText} — Online ({val} ms)"
            };
            Canvas.SetLeft(rect, chartLeft + i * slotWidth);
            Canvas.SetTop(rect, h - barH - 6);
            _canvasHostPulse.Children.Add(rect);
        }
    }

    private void RefreshHistoricalReportPanel()
    {
        if (_lblHistSlaVal == null || _lblHistUptimeDownVal == null || _lblHistDropsVal == null || _lblHistWorstNodeVal == null)
            return;

        var report = _dailyNetworkHistory.BuildReport(_selectedReportPeriod, DateTime.Now, _watchdogIncidents, _watchdogHistoryCategoryFilter);

        if (_lblReportWindowBanner != null)
        {
            _lblReportWindowBanner.Text = $"{report.PeriodTitle}  |  Window: {report.DateRangeDisplay}  |  {report.TotalSamples:N0} total checks recorded";
        }

        _lblHistSlaVal.Text = report.HasData ? $"{report.OverallSlaPercent:0.00}%" : "--%";
        _lblHistUptimeDownVal.Text = report.HasData ? $"{report.TotalUptimeDisplay} / {report.TotalDowntimeDisplay}" : "00s / 00s";
        _lblHistDropsVal.Text = $"{report.TotalOutages}x offline ({report.TotalLostPackets} drops)";
        _lblHistWorstNodeVal.Text = report.HasData
            ? $"{report.WorstHostSummary}"
            : "Waiting for daily archive";

        if (_lblHistEmptyHint != null)
        {
            if (!report.HasData && _selectedReportPeriod == NetworkReportPeriod.Yesterday)
            {
                var todayCheck = _dailyNetworkHistory.BuildReport(NetworkReportPeriod.Today, DateTime.Now, _watchdogIncidents, _watchdogHistoryCategoryFilter);
                _lblHistEmptyHint.Text =
                    $"ℹ️ No data was saved yesterday ({DateTime.Now.Date.AddDays(-1):yyyy-MM-dd}) for this filter yet. Today already has {todayCheck.TotalSamples:N0} checks across {todayCheck.HostCount} machines (switch dropdown to 'Today' to inspect live daily charts).";
                _lblHistEmptyHint.Visibility = Visibility.Visible;
            }
            else
            {
                _lblHistEmptyHint.Visibility = Visibility.Collapsed;
            }
        }

        _historyReportRows.Clear();
        foreach (var row in report.HostRows)
        {
            _historyReportRows.Add(row);
        }

        RefreshHistoryPeriodCharts(report);
    }

    private void RefreshHistoryPeriodCharts(NetworkPeriodReportSummary report)
    {
        if (_canvasHistoryTrendChart != null)
        {
            _canvasHistoryTrendChart.Children.Clear();
            double w = _canvasHistoryTrendChart.ActualWidth > 80 ? _canvasHistoryTrendChart.ActualWidth : 440;
            double h = _canvasHistoryTrendChart.Height > 40 ? _canvasHistoryTrendChart.Height : 140;

            if (report.DailyTrends.Count == 0)
            {
                var noData = new TextBlock
                {
                    Text = "No recorded history in this window yet. Switch to 'Today' or keep monitor active.",
                    FontSize = 11.5,
                    Foreground = TextSubtle,
                    TextWrapping = TextWrapping.Wrap,
                    Width = Math.Max(180, w - 24)
                };
                Canvas.SetLeft(noData, 10);
                Canvas.SetTop(noData, h / 2 - 14);
                _canvasHistoryTrendChart.Children.Add(noData);
            }
            else
            {
                int count = report.DailyTrends.Count;
                double chartBottom = h - 22;
                double maxBarH = chartBottom - 20;
                double colW = Math.Max(22, Math.Min(64, (w - 16) / Math.Max(1, count)));
                double totalW = colW * count;
                double startX = Math.Max(8, (w - totalW) / 2.0);

                for (int i = 0; i < count; i++)
                {
                    var pt = report.DailyTrends[i];
                    double x = startX + i * colW;
                    double barW = Math.Max(12, colW - 10);
                    double fillH = Math.Max(6, (pt.SlaPercent / 100.0) * maxBarH);
                    Color col = pt.SlaPercent >= 99.5
                        ? Color.FromRgb(22, 163, 74)
                        : (pt.SlaPercent >= 95.0 ? Color.FromRgb(245, 158, 11) : Color.FromRgb(220, 38, 38));

                    var track = new Rectangle
                    {
                        Width = barW,
                        Height = maxBarH,
                        RadiusX = 4,
                        RadiusY = 4,
                        Fill = BgCard,
                        Stroke = BorderMuted,
                        StrokeThickness = 1
                    };
                    Canvas.SetLeft(track, x + (colW - barW) / 2);
                    Canvas.SetTop(track, 18);
                    _canvasHistoryTrendChart.Children.Add(track);

                    var fill = new Rectangle
                    {
                        Width = barW,
                        Height = fillH,
                        RadiusX = 4,
                        RadiusY = 4,
                        Fill = new SolidColorBrush(col),
                        ToolTip = $"{pt.Date}\nUptime: {pt.SlaPercent:0.00}%\nTotal Offline: {pt.OfflineDisplay}\nOutages: {pt.TotalOutages} ({pt.TotalDrops} drops)\nMachines: {pt.HostCount}"
                    };
                    Canvas.SetLeft(fill, x + (colW - barW) / 2);
                    Canvas.SetTop(fill, chartBottom - fillH);
                    _canvasHistoryTrendChart.Children.Add(fill);

                    var pctLbl = new TextBlock
                    {
                        Text = pt.OfflineSeconds > 0 ? $"{pt.SlaPercent:0.#}%" : "100%",
                        FontSize = 9.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = pt.OfflineSeconds > 0 ? DangerText : SuccessText
                    };
                    Canvas.SetLeft(pctLbl, x + (colW - barW) / 2);
                    Canvas.SetTop(pctLbl, 2);
                    _canvasHistoryTrendChart.Children.Add(pctLbl);

                    var dateLbl = new TextBlock
                    {
                        Text = pt.ShortLabel,
                        FontSize = 9.5,
                        Foreground = TextSubtle
                    };
                    Canvas.SetLeft(dateLbl, x + (colW - barW) / 2);
                    Canvas.SetTop(dateLbl, chartBottom + 4);
                    _canvasHistoryTrendChart.Children.Add(dateLbl);
                }
            }
        }

        if (_panelHistoryMachineBars != null)
        {
            _panelHistoryMachineBars.Children.Clear();
            if (report.HostRows.Count == 0)
            {
                _panelHistoryMachineBars.Children.Add(new TextBlock
                {
                    Text = "No machine records for this date range & machine type.",
                    FontSize = 11.5,
                    Foreground = TextSubtle,
                    Margin = new Thickness(0, 12, 0, 0)
                });
                return;
            }

            double maxDown = Math.Max(2.0, report.HostRows.Max(r => r.DowntimeSeconds));
            foreach (var r in report.HostRows.Take(12))
            {
                var st = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
                var top = new DockPanel();
                top.Children.Add(new TextBlock
                {
                    Text = $"{MachineTypeHealthSummary.GetCategoryIcon(r.Category)} {r.Host} ({r.Description})",
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TextDark,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                top.Children.Add(new TextBlock
                {
                    Text = r.DowntimeSeconds > 0
                        ? $"Offline {r.TotalDowntimeDisplay} ({r.OutageCount}x) • Last: {r.LastLossTimestamp}"
                        : $"100% Online • {r.TotalUptimeDisplay}",
                    FontSize = 11,
                    FontWeight = r.DowntimeSeconds > 0 ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = r.DowntimeSeconds > 0 ? DangerText : SuccessText,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(8, 0, 0, 0)
                });
                st.Children.Add(top);

                var track = new Grid { Height = 7, Margin = new Thickness(0, 3, 0, 0) };
                track.Children.Add(new Border
                {
                    Background = BgCard,
                    BorderBrush = BorderMuted,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(3.5)
                });
                if (r.DowntimeSeconds > 0)
                {
                    double ratio = Math.Clamp(r.DowntimeSeconds / maxDown, 0.08, 1.0);
                    var g = new Grid();
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1.0 - ratio), GridUnitType.Star) });
                    var bar = new Border
                    {
                        Background = new SolidColorBrush(r.UptimePercent < 95.0 ? Color.FromRgb(220, 38, 38) : Color.FromRgb(245, 158, 11)),
                        CornerRadius = new CornerRadius(3.5)
                    };
                    Grid.SetColumn(bar, 0);
                    g.Children.Add(bar);
                    track.Children.Add(g);
                }
                else
                {
                    track.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(22, 163, 74)),
                        CornerRadius = new CornerRadius(3.5)
                    });
                }
                st.Children.Add(track);
                _panelHistoryMachineBars.Children.Add(st);
            }
        }
    }

    private void ExportPeriodNetworkReport(NetworkReportPeriod period)
    {
        var report = _dailyNetworkHistory.BuildReport(period, DateTime.Now, _watchdogIncidents, _watchdogHistoryCategoryFilter);
        string periodSlug = period switch
        {
            NetworkReportPeriod.Yesterday => $"Yesterday_{DateTime.Now.AddDays(-1):yyyyMMdd}",
            NetworkReportPeriod.Today => $"Day_{DateTime.Now:yyyyMMdd}",
            NetworkReportPeriod.Week => $"Weekly_7d_{DateTime.Now:yyyyMMdd}",
            NetworkReportPeriod.Month => $"Monthly_30d_{DateTime.Now:yyyyMMdd}",
            _ => DateTime.Now.ToString("yyyyMMdd")
        };

        var sfd = new SaveFileDialog
        {
            Filter = "Executive HTML Report (*.html)|*.html|CSV Spreadsheet (*.csv)|*.csv|JSON Archive (*.json)|*.json",
            FileName = $"SVLL_Office_Network_{periodSlug}.html"
        };
        if (sfd.ShowDialog() != true) return;

        try
        {
            if (sfd.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllText(sfd.FileName, DailyNetworkHistoryStore.FormatReportHtml(report));
                try
                {
                    var openRes = MessageBox.Show(
                        $"{report.PeriodTitle} saved to:\n{sfd.FileName}\n\nOpen the Executive Network Report in your browser now?",
                        "Network Report Exported",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);
                    if (openRes == MessageBoxResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                    }
                }
                catch { }
            }
            else if (sfd.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllText(sfd.FileName, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
                MessageBox.Show($"{report.PeriodTitle} JSON saved to:\n{sfd.FileName}", "Report Exported", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                File.WriteAllText(sfd.FileName, DailyNetworkHistoryStore.FormatReportCsv(report));
                MessageBox.Show($"{report.PeriodTitle} CSV saved to:\n{sfd.FileName}", "Report Exported", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            Log($"[NOC MONITOR] Exported {report.PeriodTitle} ({report.DateRangeDisplay}) to {sfd.FileName}");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to export report: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UploadWatchdogTargetsList()
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Supported Lists (*.csv;*.txt;*.json)|*.csv;*.txt;*.json|All Files (*.*)|*.*"
        };
        if (ofd.ShowDialog() == true)
        {
            try
            {
                string ext = System.IO.Path.GetExtension(ofd.FileName).ToLowerInvariant();
                if (ext == ".json")
                {
                    var items = JsonSerializer.Deserialize<List<ContinuousPingTarget>>(File.ReadAllText(ofd.FileName));
                    if (items != null)
                    {
                        _watchdogTargets.Clear();
                        _watchdogTargets.AddRange(items);
                    }
                }
                else
                {
                    var lines = File.ReadAllLines(ofd.FileName);
                    _watchdogTargets.Clear();
                    foreach (var line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line) || line.StartsWith("Host,", StringComparison.OrdinalIgnoreCase)) continue;
                        string[] parts = line.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                        string host = parts[0].Trim();
                        string desc = parts.Length > 1 ? parts[1].Trim() : "Imported Target";
                        string cat = parts.Length > 2 ? parts[2].Trim() : "Custom";
                        _watchdogTargets.Add(new ContinuousPingTarget { Host = host, Description = desc, Category = cat });
                    }
                }

                ApplyWatchdogFilter();
                UpdateWatchdogSummaryScorecards();
                SaveWatchdogTargetsList(showPrompt: false);
                Log($"[NOC MONITOR] Imported {_watchdogTargets.Count} targets from {ofd.FileName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to parse target list: {ex.Message}", "Upload Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ExportWatchdogTargetsList()
    {
        var sfd = new SaveFileDialog
        {
            Filter = "CSV SLA Report (*.csv)|*.csv|JSON Report (*.json)|*.json|Text Files (*.txt)|*.txt",
            FileName = $"SVLL_Office_Network_LiveSLA_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };
        if (sfd.ShowDialog() == true)
        {
            if (sfd.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                var report = new
                {
                    generatedAt = DateTime.Now,
                    hosts = _watchdogTargets,
                    incidents = _watchdogIncidents
                };
                File.WriteAllText(sfd.FileName, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                var sb = new StringBuilder();
                sb.AppendLine("Host,Category,Description,Status,CurrentMs,AvgMs,MaxMs,JitterMs,Sent,Lost,PacketLossPct,UptimePct,TotalUptime,TotalDowntime,OutageCount,LastPacketLossEvent,LastLossReason");
                foreach (var t in _watchdogTargets)
                {
                    sb.AppendLine($"\"{t.Host}\",\"{t.Category}\",\"{t.Description}\",\"{t.Status}\",{t.CurrentLatency},{t.AvgLatencyMs:0.##},{t.MaxLatencyMs:0},{t.JitterMs:0.##},{t.TotalSent},{t.TotalLost},{t.PacketLossPercent:0.##},{t.UptimePercent:0.##},\"{t.TotalUptimeDisplay}\",\"{t.TotalDowntimeDisplay}\",{t.OutageCount},\"{t.LastPacketLossTime}\",\"{t.LastLossReason}\"");
                }
                File.WriteAllText(sfd.FileName, sb.ToString());
            }
            Log($"[NOC MONITOR] Exported 24/7 SLA report to {sfd.FileName}");
            MessageBox.Show($"24/7 Office Network SLA & Packet Loss report saved to:\n{sfd.FileName}", "Report Exported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    #endregion
#else
    private void InitializeDefaultWatchdogTargets() => _watchdogTargets = new List<ContinuousPingTarget>();
    private void SaveDailyNetworkHistory(bool sync = false) { }
#endif

    private string DetectLocalGatewayIp()
    {
        try
        {
            var active = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Count > 0)
                .FirstOrDefault();

            if (active != null)
            {
                var gw = active.GetIPProperties().GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                                         && !g.Address.ToString().StartsWith("0.")
                                         && !g.Address.ToString().StartsWith("127."));
                if (gw != null) return gw.Address.ToString();
            }
        }
        catch { }
        return "";
    }

    #region 2. LibreSpeed Multi-Stream Internet & Intranet Speed Test

    private UIElement BuildSpeedTestView()
    {
        _libreSpeedControl = new LibreSpeedControl(
            IsDarkMode,
            AdminAuthService.Instance.GetRelayServerUrl(),
            msg => Log(msg));
        return _libreSpeedControl;
    }

    #endregion
}
