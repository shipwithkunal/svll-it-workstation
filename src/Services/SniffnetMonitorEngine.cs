#if BUILD_ADMIN
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace SVLL_IT_Workstation;

public sealed class SniffnetAdapterInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string IpAddress { get; init; } = "";
    public string GatewayIp { get; init; } = "";
    public string InterfaceTypeName { get; init; } = "";
    public long LinkSpeedMbps { get; init; }
    public bool IsUp { get; init; }
    public string DisplayLabel => string.IsNullOrEmpty(IpAddress)
        ? $"{Name} ({InterfaceTypeName})"
        : $"{Name} — {IpAddress} ({(LinkSpeedMbps > 0 ? $"{LinkSpeedMbps} Mbps" : InterfaceTypeName)})";
}

public sealed class SniffnetCapturedPacket
{
    public long Sequence { get; init; }
    public DateTime TimestampLocal { get; init; }
    public string TimeDisplay => TimestampLocal.ToString("HH:mm:ss.fff");
    public string Direction { get; init; } = "IN";
    public string Protocol { get; init; } = "TCP";
    public string Service { get; init; } = "Other";
    public string SourceIp { get; init; } = "";
    public int SourcePort { get; init; }
    public string DestinationIp { get; init; } = "";
    public int DestinationPort { get; init; }
    public string SourceEndpoint => SourcePort > 0 ? $"{SourceIp}:{SourcePort}" : SourceIp;
    public string DestinationEndpoint => DestinationPort > 0 ? $"{DestinationIp}:{DestinationPort}" : DestinationIp;
    public int LengthBytes { get; init; }
    public string ProcessName { get; init; } = "-";
    public bool IsFlagged { get; init; }
    [JsonIgnore] public byte[] RawIpFrame { get; init; } = Array.Empty<byte>();
}

public sealed class SniffnetServiceStat
{
    public string Service { get; init; } = "";
    public string Protocol { get; init; } = "TCP";
    public long Bytes { get; set; }
    public long Packets { get; set; }
    public double SharePercent { get; set; }
    public string BytesDisplay => SniffnetMonitorEngine.FormatBytes(Bytes);
}

public sealed class SniffnetRemoteHostStat
{
    public string RemoteIp { get; set; } = "";
    public string HostLabel { get; set; } = "";
    public string ScopeTag { get; set; } = "WAN";
    public string TopService { get; set; } = "";
    public string TopProcess { get; set; } = "-";
    public long IncomingBytes { get; set; }
    public long OutgoingBytes { get; set; }
    public long TotalBytes => IncomingBytes + OutgoingBytes;
    public long Packets { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsWatchlisted { get; set; }
    public DateTime LastSeenLocal { get; set; }
    public string TotalBytesDisplay => SniffnetMonitorEngine.FormatBytes(TotalBytes);
    public string InOutDisplay => $"⬇ {SniffnetMonitorEngine.FormatBytes(IncomingBytes)}  ⬆ {SniffnetMonitorEngine.FormatBytes(OutgoingBytes)}";
    public string LastSeenDisplay => LastSeenLocal.ToString("HH:mm:ss");
}

public sealed class SniffnetSocketFlowItem
{
    public string Protocol { get; init; } = "TCP";
    public string State { get; init; } = "";
    public string ProcessName { get; init; } = "-";
    public int ProcessId { get; init; }
    public string LocalEndpoint { get; init; } = "";
    public string RemoteEndpoint { get; init; } = "";
    public string RemoteIp { get; init; } = "";
    public int RemotePort { get; init; }
    public string Service { get; init; } = "";
    public bool IsSuspect { get; init; }
    public string ProcessDisplay => ProcessId > 0 ? $"{ProcessName} ({ProcessId})" : ProcessName;
}

public sealed class SniffnetTrafficPoint
{
    public DateTime TimestampLocal { get; init; }
    public double RxBitsPerSec { get; init; }
    public double TxBitsPerSec { get; init; }
    public long PacketsPerSec { get; init; }
}

public sealed class SniffnetWatchTarget
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public int TcpPort { get; set; } // 0 = ICMP Ping, >0 = TCP port connect check
    public string Category { get; set; } = "Custom Machine";
    public string SourceAdapterIp { get; set; } = "";
    public bool IsIspSlot { get; set; }
    public int IspSlotNumber { get; set; } // 1, 2, 3 for ISPs; 0 for custom machines
    public bool Enabled { get; set; } = true;
    public int HighLatencyMs { get; set; } = 150;

    [JsonIgnore] public string Status { get; set; } = "STANDBY";
    [JsonIgnore] public long CurrentLatencyMs { get; set; } = -1;
    [JsonIgnore] public double AvgLatencyMs { get; set; }
    [JsonIgnore] public long TotalSent { get; set; }
    [JsonIgnore] public long TotalReceived { get; set; }
    [JsonIgnore] public long TotalLost { get; set; }
    [JsonIgnore] public int ConsecutiveDrops { get; set; }
    [JsonIgnore] public int OutageCount { get; set; }
    [JsonIgnore] public double TotalUptimeSeconds { get; set; }
    [JsonIgnore] public double TotalDowntimeSeconds { get; set; }
    [JsonIgnore] public DateTime? LastWentDownAt { get; set; }
    [JsonIgnore] public DateTime? LastRecoveredAt { get; set; }
    [JsonIgnore] public DateTime? ActiveOutageStartedAt { get; set; }
    [JsonIgnore] public string LastReason { get; set; } = "Ready";
    [JsonIgnore] public List<long> LatencyHistory { get; } = new(48);
    [JsonIgnore] public List<DateTime> SampleTimestamps { get; } = new(48);
    [JsonIgnore] public SniffnetDownEvent? OpenDownEvent { get; set; }
    [JsonIgnore] private double _rttSumMs;

    [JsonIgnore]
    public double PacketLossPercent => TotalSent > 0 ? Math.Round((TotalLost * 100.0) / TotalSent, 1) : 0.0;

    [JsonIgnore]
    public double UptimePercent
    {
        get
        {
            double tot = TotalUptimeSeconds + TotalDowntimeSeconds;
            if (tot > 0.1) return Math.Round((TotalUptimeSeconds * 100.0) / tot, 2);
            return TotalSent > 0 ? Math.Round((TotalReceived * 100.0) / TotalSent, 2) : 100.0;
        }
    }

    [JsonIgnore]
    public string ModeDisplay => TcpPort > 0 ? $"TCP :{TcpPort}" : "ICMP Ping";

    [JsonIgnore]
    public string StatusBadge => Status switch
    {
        "DOWN" => "🔴 DOWN",
        "LOSS" => "🟠 DROPPING",
        "SLOW" => $"🟡 SLOW ({CurrentLatencyMs} ms)",
        "UP" => $"🟢 ONLINE ({CurrentLatencyMs} ms)",
        _ => "⚪ STANDBY"
    };

    [JsonIgnore]
    public string WhenDownDisplay => ActiveOutageStartedAt.HasValue
        ? $"{ActiveOutageStartedAt.Value:yyyy-MM-dd HH:mm:ss} (Now)"
        : (LastWentDownAt.HasValue ? LastWentDownAt.Value.ToString("yyyy-MM-dd HH:mm:ss") : "Never");

    [JsonIgnore]
    public string DowntimeDisplay
    {
        get
        {
            if (ActiveOutageStartedAt.HasValue)
            {
                double activeSec = Math.Max(1.0, (DateTime.Now - ActiveOutageStartedAt.Value).TotalSeconds);
                return $"NOW {ContinuousPingTarget.FormatDuration(activeSec)} (Total {ContinuousPingTarget.FormatDuration(TotalDowntimeSeconds)})";
            }
            return TotalDowntimeSeconds > 0 ? ContinuousPingTarget.FormatDuration(TotalDowntimeSeconds) : "00s (100% Up)";
        }
    }

    [JsonIgnore]
    public string UptimeSlaDisplay => TotalSent > 0 ? $"{UptimePercent:0.00}%" : "--";

    [JsonIgnore]
    public string LatencySummary => TotalReceived > 0
        ? $"{(CurrentLatencyMs >= 0 ? $"{CurrentLatencyMs} ms" : "DOWN")} (avg {AvgLatencyMs:0.#} ms • loss {PacketLossPercent:0.#}%)"
        : (TotalSent > 0 ? "Unreachable (100% loss)" : "Waiting...");

    public SniffnetDownEvent? RecordSample(bool success, long rttMs, string reason, double intervalSeconds, DateTime localNow)
    {
        double slice = Math.Max(0.5, intervalSeconds);
        bool wasHealthy = ConsecutiveDrops == 0;
        TotalSent++;

        if (success)
        {
            long safeRtt = Math.Max(0, rttMs);
            TotalReceived++;
            CurrentLatencyMs = safeRtt;
            TotalUptimeSeconds += slice;
            _rttSumMs += safeRtt;
            AvgLatencyMs = _rttSumMs / TotalReceived;
            LastReason = "Online";

            LatencyHistory.Add(safeRtt);
            SampleTimestamps.Add(localNow);
            if (LatencyHistory.Count > 45) LatencyHistory.RemoveAt(0);
            if (SampleTimestamps.Count > 45) SampleTimestamps.RemoveAt(0);

            if (!wasHealthy && ActiveOutageStartedAt.HasValue)
            {
                double downDur = Math.Max(slice, (localNow - ActiveOutageStartedAt.Value).TotalSeconds);
                LastRecoveredAt = localNow;
                if (OpenDownEvent != null)
                {
                    OpenDownEvent.BackOnlineAt = localNow.ToString("yyyy-MM-dd HH:mm:ss");
                    OpenDownEvent.DurationSeconds = downDur;
                    OpenDownEvent.DurationDisplay = ContinuousPingTarget.FormatDuration(downDur);
                    OpenDownEvent.Status = "RECOVERED";
                }
                ActiveOutageStartedAt = null;
                OpenDownEvent = null;
            }

            ConsecutiveDrops = 0;
            Status = safeRtt > HighLatencyMs ? "SLOW" : "UP";
            return null;
        }
        else
        {
            TotalLost++;
            ConsecutiveDrops++;
            CurrentLatencyMs = -1;
            TotalDowntimeSeconds += slice;
            LastReason = string.IsNullOrWhiteSpace(reason) ? "No reply / Timeout" : reason;

            LatencyHistory.Add(-1);
            SampleTimestamps.Add(localNow);
            if (LatencyHistory.Count > 45) LatencyHistory.RemoveAt(0);
            if (SampleTimestamps.Count > 45) SampleTimestamps.RemoveAt(0);

            SniffnetDownEvent? newEvt = null;
            if (wasHealthy)
            {
                OutageCount++;
                LastWentDownAt = localNow;
                ActiveOutageStartedAt = localNow;

                OpenDownEvent = new SniffnetDownEvent
                {
                    Timestamp = localNow.ToString("yyyy-MM-dd HH:mm:ss"),
                    BackOnlineAt = "Still Down",
                    DurationSeconds = slice,
                    DurationDisplay = ContinuousPingTarget.FormatDuration(slice),
                    TargetName = Name,
                    Host = Host,
                    Category = IsIspSlot ? $"ISP {IspSlotNumber}" : Category,
                    Status = "PACKET_DROP",
                    Reason = LastReason
                };
                newEvt = OpenDownEvent;
            }
            else if (ActiveOutageStartedAt.HasValue && OpenDownEvent != null)
            {
                double downDur = Math.Max(slice, (localNow - ActiveOutageStartedAt.Value).TotalSeconds);
                OpenDownEvent.DurationSeconds = downDur;
                OpenDownEvent.DurationDisplay = ContinuousPingTarget.FormatDuration(downDur);
                if (ConsecutiveDrops >= 2)
                {
                    OpenDownEvent.Status = "NETWORK_DOWN";
                }
            }

            Status = ConsecutiveDrops >= 2 ? "DOWN" : "LOSS";
            return newEvt;
        }
    }

    public void ResetStats()
    {
        Status = "STANDBY";
        CurrentLatencyMs = -1;
        AvgLatencyMs = 0;
        TotalSent = 0;
        TotalReceived = 0;
        TotalLost = 0;
        ConsecutiveDrops = 0;
        OutageCount = 0;
        TotalUptimeSeconds = 0;
        TotalDowntimeSeconds = 0;
        LastWentDownAt = null;
        LastRecoveredAt = null;
        ActiveOutageStartedAt = null;
        LastReason = "Ready";
        OpenDownEvent = null;
        _rttSumMs = 0;
        LatencyHistory.Clear();
        SampleTimestamps.Clear();
    }
}

public sealed class SniffnetDownEvent
{
    public string Timestamp { get; set; } = "";
    public string BackOnlineAt { get; set; } = "Still Down";
    public double DurationSeconds { get; set; }
    public string DurationDisplay { get; set; } = "00s";
    public string TargetName { get; set; } = "";
    public string Host { get; set; } = "";
    public string Category { get; set; } = "";
    public string Status { get; set; } = "NETWORK_DOWN";
    public string Reason { get; set; } = "";

    [JsonIgnore]
    public string StatusDisplay => Status switch
    {
        "NETWORK_DOWN" => "🔴 DOWN",
        "PACKET_DROP" => "🟠 DROP",
        "RECOVERED" => "🟢 RECOVERED",
        _ => Status
    };
}

public sealed class SniffnetAlertEntry
{
    public string Timestamp { get; set; } = "";
    public string Severity { get; set; } = "INFO"; // CRITICAL, WARNING, INFO
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
}

public sealed class SniffnetSnapshot
{
    public bool IsCapturing { get; init; }
    public string CaptureModeLabel { get; init; } = "";
    public string SelectedAdapterName { get; init; } = "";
    public string SelectedAdapterIp { get; init; } = "";
    public long TotalCapturedPackets { get; init; }
    public long TotalCapturedBytes { get; init; }
    public double CurrentRxBitsPerSec { get; init; }
    public double CurrentTxBitsPerSec { get; init; }
    public long CurrentPacketsPerSec { get; init; }
    public List<SniffnetTrafficPoint> TrafficHistory { get; init; } = [];
    public List<SniffnetServiceStat> ServiceBreakdown { get; init; } = [];
    public List<SniffnetRemoteHostStat> RemoteHosts { get; init; } = [];
    public List<SniffnetCapturedPacket> RecentPackets { get; init; } = [];
    public List<SniffnetSocketFlowItem> ActiveSocketFlows { get; init; } = [];
    public List<SniffnetWatchTarget> IspTargets { get; init; } = [];
    public List<SniffnetWatchTarget> CustomMachines { get; init; } = [];
    public List<SniffnetDownEvent> DownEvents { get; init; } = [];
    public List<SniffnetAlertEntry> Alerts { get; init; } = [];
}

public sealed class SniffnetMonitorEngine
{
    public static SniffnetMonitorEngine Instance { get; } = new();

    private readonly object _lock = new();
    private CancellationTokenSource? _captureCts;
    private Task? _rawSocketTask;
    private Task? _statsTask;
    private Task? _probeTask;

    private string _selectedAdapterId = "";
    private string _selectedAdapterIp = "";
    private string _selectedAdapterName = "Auto-Detect Active Adapter";
    private string _captureModeLabel = "Ready (Click Start Capture)";

    private bool _isCapturing;
    private long _packetSeq;
    private long _totalCapturedBytes;
    private long _totalCapturedPackets;

    // Interface-level byte counters (works even if Windows blocks SIO_RCVALL)
    private long _prevIfRxBytes = -1;
    private long _prevIfTxBytes = -1;
    private long _prevIfPackets = -1;
    private DateTime _prevSampleUtc = DateTime.MinValue;
    private long _rawSecRxBytes;
    private long _rawSecTxBytes;
    private long _rawSecPackets;

    private double _currentRxBps;
    private double _currentTxBps;
    private long _currentPps;

    private readonly List<SniffnetTrafficPoint> _trafficHistory = new(64);
    private readonly List<SniffnetCapturedPacket> _recentPackets = new(520);
    private readonly List<SniffnetCapturedPacket> _pcapBuffer = new(2048);
    private readonly Dictionary<string, SniffnetServiceStat> _serviceStats = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SniffnetRemoteHostStat> _remoteHosts = new(StringComparer.OrdinalIgnoreCase);
    private List<SniffnetSocketFlowItem> _activeFlows = new();

    private readonly HashSet<string> _favoriteHosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _watchlistIps = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(int Port, string LocalAddr), string> _processPortCache = new();
    private DateTime _lastProcessMapRefreshUtc = DateTime.MinValue;

    // 3-ISP & Custom Machine Reachability Monitor
    private readonly List<SniffnetWatchTarget> _targets = new();
    private readonly List<SniffnetDownEvent> _downEvents = new();
    private readonly List<SniffnetAlertEntry> _alerts = new();

    public bool IsProbingTargets { get; private set; }
    public int ProbeIntervalSeconds { get; set; } = 2;
    public int ProbeTimeoutMs { get; set; } = 1200;
    public double HighBandwidthAlertMbps { get; set; } = 50.0;
    public bool SoundAlertsEnabled { get; set; } = true;
    private DateTime _lastBandwidthAlertUtc = DateTime.MinValue;

    private static readonly byte[] ProbePayload = new byte[32];
    private static readonly PingOptions ProbePingOptions = new(64, true);

    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation");
    private static readonly string TargetsFile = Path.Combine(ConfigDir, "sniffnet_multi_isp_targets.json");
    private static readonly string DownEventsFile = Path.Combine(ConfigDir, "sniffnet_down_events.json");
    private static readonly string PrefsFile = Path.Combine(ConfigDir, "sniffnet_prefs.json");

    private sealed class SniffnetPrefsDto
    {
        public int ProbeIntervalSeconds { get; set; } = 2;
        public int ProbeTimeoutMs { get; set; } = 1200;
        public double HighBandwidthAlertMbps { get; set; } = 50.0;
        public bool SoundAlertsEnabled { get; set; } = true;
        public List<string> FavoriteHosts { get; set; } = [];
        public List<string> WatchlistIps { get; set; } = [];
    }

    private SniffnetMonitorEngine()
    {
        LoadPersistedState();
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.00} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
    }

    public static string FormatBitsPerSec(double bitsPerSec)
    {
        if (bitsPerSec < 1000) return $"{bitsPerSec:0} bps";
        if (bitsPerSec < 1_000_000) return $"{bitsPerSec / 1000.0:0.0} Kbps";
        if (bitsPerSec < 1_000_000_000) return $"{bitsPerSec / 1_000_000.0:0.00} Mbps";
        return $"{bitsPerSec / 1_000_000_000.0:0.00} Gbps";
    }

    public static string ResolveServiceName(int port, string protocol)
    {
        if (string.Equals(protocol, "ICMP", StringComparison.OrdinalIgnoreCase))
            return "ICMP";

        return port switch
        {
            20 or 21 => "FTP",
            22 => "SSH",
            23 => "Telnet",
            25 or 587 => "SMTP",
            53 => "DNS",
            67 or 68 => "DHCP",
            80 or 8080 => "HTTP",
            123 => "NTP",
            135 => "RPC",
            137 or 138 or 139 => "NetBIOS",
            161 or 162 => "SNMP",
            389 or 636 => "LDAP",
            443 or 8443 => protocol == "UDP" ? "QUIC / HTTP3" : "HTTPS",
            445 => "SMB / FileShare",
            554 => "RTSP (CCTV)",
            1433 => "SQL Server",
            3306 => "MySQL",
            3389 => "RDP Remote",
            5000 => "SVLL Relay",
            5056 => "SVLL TurboShare",
            5353 => "mDNS",
            5355 => "LLMNR",
            7070 or 6568 => "AnyDesk",
            8086 => "MeshCentral",
            _ => protocol
        };
    }

    public static string ClassifyIpScope(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return "Local";
        if (ip == "127.0.0.1" || ip == "::1") return "Loopback";
        if (ip.StartsWith("10.") || ip.StartsWith("192.168.") || ip.StartsWith("169.254."))
            return "LAN";
        if (ip.StartsWith("172."))
        {
            string[] parts = ip.Split('.');
            if (parts.Length >= 2 && int.TryParse(parts[1], out int second) && second >= 16 && second <= 31)
                return "LAN";
        }
        if (ip.StartsWith("224.") || ip.StartsWith("239.") || ip == "255.255.255.255")
            return "Multicast";
        return "Internet / WAN";
    }

    public List<SniffnetAdapterInfo> GetAvailableAdapters()
    {
        var list = new List<SniffnetAdapterInfo>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                var props = nic.GetIPProperties();
                var ipv4 = props.UnicastAddresses
                    .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)
                    ?.Address.ToString() ?? "";
                var gw = props.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.ToString().StartsWith("0."))
                    ?.Address.ToString() ?? "";

                list.Add(new SniffnetAdapterInfo
                {
                    Id = nic.Id,
                    Name = nic.Name,
                    Description = nic.Description,
                    IpAddress = ipv4,
                    GatewayIp = gw,
                    InterfaceTypeName = nic.NetworkInterfaceType.ToString(),
                    LinkSpeedMbps = nic.Speed > 0 ? nic.Speed / 1_000_000 : 0,
                    IsUp = nic.OperationalStatus == OperationalStatus.Up
                });
            }
        }
        catch { }

        return list
            .OrderByDescending(a => !string.IsNullOrEmpty(a.GatewayIp))
            .ThenByDescending(a => a.InterfaceTypeName != "Loopback")
            .ThenByDescending(a => a.LinkSpeedMbps)
            .ToList();
    }

    public void SelectAdapter(string adapterId)
    {
        var adapters = GetAvailableAdapters();
        var chosen = adapters.FirstOrDefault(a => a.Id == adapterId)
                     ?? adapters.FirstOrDefault();

        lock (_lock)
        {
            _selectedAdapterId = chosen?.Id ?? "";
            _selectedAdapterIp = chosen?.IpAddress ?? "";
            _selectedAdapterName = chosen?.DisplayLabel ?? "Default Adapter";
            _prevIfRxBytes = -1;
            _prevIfTxBytes = -1;
            _prevIfPackets = -1;
        }

        if (_isCapturing)
        {
            StopCapture();
            StartCapture(chosen?.Id);
        }
    }

    public void StartCapture(string? adapterId = null)
    {
        if (!string.IsNullOrWhiteSpace(adapterId))
        {
            var adapters = GetAvailableAdapters();
            var chosen = adapters.FirstOrDefault(a => a.Id == adapterId);
            if (chosen != null)
            {
                lock (_lock)
                {
                    _selectedAdapterId = chosen.Id;
                    _selectedAdapterIp = chosen.IpAddress;
                    _selectedAdapterName = chosen.DisplayLabel;
                }
            }
        }
        else if (string.IsNullOrEmpty(_selectedAdapterId))
        {
            var first = GetAvailableAdapters().FirstOrDefault();
            if (first != null)
            {
                lock (_lock)
                {
                    _selectedAdapterId = first.Id;
                    _selectedAdapterIp = first.IpAddress;
                    _selectedAdapterName = first.DisplayLabel;
                }
            }
        }

        lock (_lock)
        {
            if (_isCapturing) return;
            _isCapturing = true;
            _captureCts = new CancellationTokenSource();
            _prevIfRxBytes = -1;
            _prevIfTxBytes = -1;
            _prevIfPackets = -1;
            _prevSampleUtc = DateTime.UtcNow;
        }

        var token = _captureCts.Token;
        _rawSocketTask = Task.Run(() => RawPacketCaptureLoop(token), token);
        _statsTask = Task.Run(() => InterfaceAndFlowSamplerLoopAsync(token), token);
        StartTargetProber();

        AddAlert("INFO", "Sniffnet Capture Started", $"Monitoring adapter: {_selectedAdapterName}");
    }

    public void StopCapture()
    {
        CancellationTokenSource? cts;
        lock (_lock)
        {
            if (!_isCapturing) return;
            _isCapturing = false;
            cts = _captureCts;
            _captureCts = null;
            _captureModeLabel = "Paused";
        }

        try { cts?.Cancel(); } catch { }
        try { cts?.Dispose(); } catch { }
        AddAlert("INFO", "Sniffnet Capture Paused", "Live packet stream paused (3-ISP monitor can run independently).");
    }

    public void ResetCaptureSession()
    {
        lock (_lock)
        {
            _packetSeq = 0;
            _totalCapturedBytes = 0;
            _totalCapturedPackets = 0;
            _rawSecRxBytes = 0;
            _rawSecTxBytes = 0;
            _rawSecPackets = 0;
            _currentRxBps = 0;
            _currentTxBps = 0;
            _currentPps = 0;
            _trafficHistory.Clear();
            _recentPackets.Clear();
            _pcapBuffer.Clear();
            _serviceStats.Clear();
            _remoteHosts.Clear();
        }
    }

    public void StartTargetProber()
    {
        if (IsProbingTargets) return;
        IsProbingTargets = true;
        _probeTask = Task.Run(TargetProbeLoopAsync);
    }

    public void StopTargetProber()
    {
        IsProbingTargets = false;
        SavePersistedState();
    }

    public void UpdateIspSlot(int slotNumber, string name, string host, int tcpPort, string sourceAdapterIp, bool enabled)
    {
        lock (_lock)
        {
            var existing = _targets.FirstOrDefault(t => t.IsIspSlot && t.IspSlotNumber == slotNumber);
            if (existing == null)
            {
                existing = new SniffnetWatchTarget
                {
                    IsIspSlot = true,
                    IspSlotNumber = slotNumber,
                    Category = "ISP WAN"
                };
                _targets.Add(existing);
            }

            existing.Name = string.IsNullOrWhiteSpace(name) ? $"ISP {slotNumber} Internet" : name.Trim();
            existing.Host = host.Trim();
            existing.TcpPort = Math.Clamp(tcpPort, 0, 65535);
            existing.SourceAdapterIp = sourceAdapterIp?.Trim() ?? "";
            existing.Enabled = enabled;
            existing.ResetStats();
        }
        SavePersistedState();
        AddAlert("INFO", $"ISP {slotNumber} Updated", $"{name} → {host}{(tcpPort > 0 ? $":{tcpPort}" : "")}");
    }

    public SniffnetWatchTarget AddCustomMachine(string name, string host, int tcpPort, string category, string sourceAdapterIp = "")
    {
        var item = new SniffnetWatchTarget
        {
            Name = string.IsNullOrWhiteSpace(name) ? host.Trim() : name.Trim(),
            Host = host.Trim(),
            TcpPort = Math.Clamp(tcpPort, 0, 65535),
            Category = string.IsNullOrWhiteSpace(category) ? "Custom Machine" : category.Trim(),
            SourceAdapterIp = sourceAdapterIp?.Trim() ?? "",
            IsIspSlot = false,
            IspSlotNumber = 0,
            Enabled = true
        };

        lock (_lock)
        {
            _targets.Add(item);
        }
        SavePersistedState();
        AddAlert("INFO", "Custom Machine Added", $"{item.Name} ({item.Host} • {item.ModeDisplay})");
        return item;
    }

    public bool RemoveCustomMachine(string targetId)
    {
        bool removed;
        lock (_lock)
        {
            removed = _targets.RemoveAll(t => !t.IsIspSlot && t.Id == targetId) > 0;
        }
        if (removed) SavePersistedState();
        return removed;
    }

    public void ToggleFavoriteHost(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return;
        lock (_lock)
        {
            if (!_favoriteHosts.Add(ip))
                _favoriteHosts.Remove(ip);
            if (_remoteHosts.TryGetValue(ip, out var host))
                host.IsFavorite = _favoriteHosts.Contains(ip);
        }
        SavePersistedState();
    }

    public void SetWatchlistIps(IEnumerable<string> ips)
    {
        lock (_lock)
        {
            _watchlistIps.Clear();
            foreach (var raw in ips)
            {
                string clean = raw.Trim();
                if (!string.IsNullOrWhiteSpace(clean))
                    _watchlistIps.Add(clean);
            }
            foreach (var host in _remoteHosts.Values)
            {
                host.IsWatchlisted = _watchlistIps.Contains(host.RemoteIp);
            }
        }
        SavePersistedState();
    }

    public IReadOnlyList<string> GetWatchlistIps()
    {
        lock (_lock) return _watchlistIps.OrderBy(x => x).ToList();
    }

    public void ClearAlerts()
    {
        lock (_lock) _alerts.Clear();
    }

    public void ClearDownEvents()
    {
        lock (_lock) _downEvents.Clear();
        SavePersistedState();
    }

    public SniffnetSnapshot GetSnapshot()
    {
        lock (_lock)
        {
            long totalSvcBytes = Math.Max(1, _serviceStats.Values.Sum(s => s.Bytes));
            var svcList = _serviceStats.Values
                .OrderByDescending(s => s.Bytes)
                .Take(12)
                .Select(s => new SniffnetServiceStat
                {
                    Service = s.Service,
                    Protocol = s.Protocol,
                    Bytes = s.Bytes,
                    Packets = s.Packets,
                    SharePercent = Math.Round((s.Bytes * 100.0) / totalSvcBytes, 1)
                })
                .ToList();

            var hostList = _remoteHosts.Values
                .OrderByDescending(h => h.IsFavorite)
                .ThenByDescending(h => h.TotalBytes)
                .Take(60)
                .Select(h => new SniffnetRemoteHostStat
                {
                    RemoteIp = h.RemoteIp,
                    HostLabel = h.HostLabel,
                    ScopeTag = h.ScopeTag,
                    TopService = h.TopService,
                    TopProcess = h.TopProcess,
                    IncomingBytes = h.IncomingBytes,
                    OutgoingBytes = h.OutgoingBytes,
                    Packets = h.Packets,
                    IsFavorite = h.IsFavorite,
                    IsWatchlisted = h.IsWatchlisted,
                    LastSeenLocal = h.LastSeenLocal
                })
                .ToList();

            return new SniffnetSnapshot
            {
                IsCapturing = _isCapturing,
                CaptureModeLabel = _captureModeLabel,
                SelectedAdapterName = _selectedAdapterName,
                SelectedAdapterIp = _selectedAdapterIp,
                TotalCapturedPackets = _totalCapturedPackets,
                TotalCapturedBytes = _totalCapturedBytes,
                CurrentRxBitsPerSec = _currentRxBps,
                CurrentTxBitsPerSec = _currentTxBps,
                CurrentPacketsPerSec = _currentPps,
                TrafficHistory = _trafficHistory.ToList(),
                ServiceBreakdown = svcList,
                RemoteHosts = hostList,
                RecentPackets = _recentPackets.Take(200).ToList(),
                ActiveSocketFlows = _activeFlows.Take(160).ToList(),
                IspTargets = _targets.Where(t => t.IsIspSlot).OrderBy(t => t.IspSlotNumber).ToList(),
                CustomMachines = _targets.Where(t => !t.IsIspSlot).ToList(),
                DownEvents = _downEvents.Take(200).ToList(),
                Alerts = _alerts.Take(150).ToList()
            };
        }
    }

    public byte[] BuildPcapFileBytes()
    {
        List<SniffnetCapturedPacket> frames;
        lock (_lock)
        {
            frames = _pcapBuffer.Where(p => p.RawIpFrame.Length >= 20).Reverse().ToList();
        }

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);

        // Standard libpcap Global Header (little-endian, LINKTYPE_RAW = 101)
        bw.Write(0xA1B2C3D4u); // magic_number
        bw.Write((ushort)2);   // version_major
        bw.Write((ushort)4);   // version_minor
        bw.Write(0);           // thiszone
        bw.Write(0u);          // sigfigs
        bw.Write(65535u);      // snaplen
        bw.Write(101u);        // network = LINKTYPE_RAW (Raw IP packets)

        foreach (var pkt in frames)
        {
            var dto = new DateTimeOffset(pkt.TimestampLocal.ToUniversalTime());
            uint tsSec = (uint)Math.Max(0, dto.ToUnixTimeSeconds());
            uint tsUsec = (uint)((dto.Millisecond * 1000) % 1_000_000);
            uint len = (uint)pkt.RawIpFrame.Length;

            bw.Write(tsSec);
            bw.Write(tsUsec);
            bw.Write(len);
            bw.Write(len);
            bw.Write(pkt.RawIpFrame);
        }

        bw.Flush();
        return ms.ToArray();
    }

    public string BuildPacketsCsvReport()
    {
        var snap = GetSnapshot();
        var sb = new StringBuilder();
        sb.AppendLine("Sequence,Timestamp,Direction,Protocol,Service,Source,Destination,Bytes,Process,Flagged");
        foreach (var p in snap.RecentPackets)
        {
            sb.AppendLine($"{p.Sequence},\"{p.TimestampLocal:yyyy-MM-dd HH:mm:ss.fff}\",{p.Direction},{p.Protocol},\"{p.Service}\",\"{p.SourceEndpoint}\",\"{p.DestinationEndpoint}\",{p.LengthBytes},\"{p.ProcessName}\",{p.IsFlagged}");
        }
        return sb.ToString();
    }

    public string BuildIspAndMachinesCsvReport()
    {
        var snap = GetSnapshot();
        var sb = new StringBuilder();
        sb.AppendLine("Group,Name,Host,CheckMode,Status,Latency,PacketLossPct,UptimePct,WhenWentDown,TotalDowntime,OutageCount,LastReason");
        foreach (var t in snap.IspTargets.Concat(snap.CustomMachines))
        {
            sb.AppendLine($"\"{(t.IsIspSlot ? $"ISP {t.IspSlotNumber}" : t.Category)}\",\"{t.Name}\",\"{t.Host}\",\"{t.ModeDisplay}\",\"{t.Status}\",{t.CurrentLatencyMs},{t.PacketLossPercent:0.#},{t.UptimePercent:0.##},\"{t.WhenDownDisplay}\",\"{t.DowntimeDisplay}\",{t.OutageCount},\"{t.LastReason}\"");
        }
        if (snap.DownEvents.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("WentDownAt,BackOnlineAt,Duration,Target,Host,Group,Status,Reason");
            foreach (var ev in snap.DownEvents)
            {
                sb.AppendLine($"\"{ev.Timestamp}\",\"{ev.BackOnlineAt}\",\"{ev.DurationDisplay}\",\"{ev.TargetName}\",\"{ev.Host}\",\"{ev.Category}\",\"{ev.Status}\",\"{ev.Reason}\"");
            }
        }
        return sb.ToString();
    }

    private void RawPacketCaptureLoop(CancellationToken ct)
    {
        string bindIp;
        lock (_lock) bindIp = _selectedAdapterIp;

        if (!IPAddress.TryParse(bindIp, out var localIp) || localIp.AddressFamily != AddressFamily.InterNetwork)
        {
            lock (_lock) _captureModeLabel = "Socket & Adapter Telemetry Mode (No IPv4 Raw Bind)";
            return;
        }

        try
        {
            using var rawSocket = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.IP);
            rawSocket.Bind(new IPEndPoint(localIp, 0));
            rawSocket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.HeaderIncluded, true);

            byte[] inValue = [1, 0, 0, 0];
            byte[] outValue = new byte[4];
            rawSocket.IOControl(IOControlCode.ReceiveAll, inValue, outValue);
            rawSocket.ReceiveTimeout = 500;

            lock (_lock) _captureModeLabel = $"🟢 Live Raw Packet Capture ({bindIp})";

            byte[] buffer = new byte[65535];
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (!rawSocket.Poll(250_000, SelectMode.SelectRead))
                        continue;

                    int received = rawSocket.Receive(buffer);
                    if (received >= 20)
                    {
                        byte[] frameCopy = new byte[received];
                        Buffer.BlockCopy(buffer, 0, frameCopy, 0, received);
                        IngestRawIpv4Frame(frameCopy, bindIp);
                    }
                }
                catch (SocketException se) when (se.SocketErrorCode == SocketError.TimedOut || se.SocketErrorCode == SocketError.Interrupted)
                {
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            lock (_lock)
            {
                _captureModeLabel = $"⚡ Flow & Interface Mode (Raw socket unavailable: {ex.Message})";
            }
        }
    }

    internal void IngestRawIpv4Frame(byte[] frame, string localIp)
    {
        if (frame.Length < 20) return;

        int ihl = (frame[0] & 0x0F) * 4;
        if (ihl < 20 || frame.Length < ihl) return;

        int totalLen = (frame[2] << 8) | frame[3];
        if (totalLen < ihl) totalLen = frame.Length;
        totalLen = Math.Min(totalLen, frame.Length);

        byte protoNum = frame[9];
        string proto = protoNum switch
        {
            1 => "ICMP",
            2 => "IGMP",
            6 => "TCP",
            17 => "UDP",
            _ => $"IP({protoNum})"
        };

        string srcIp = $"{frame[12]}.{frame[13]}.{frame[14]}.{frame[15]}";
        string dstIp = $"{frame[16]}.{frame[17]}.{frame[18]}.{frame[19]}";

        int srcPort = 0;
        int dstPort = 0;
        if ((protoNum == 6 || protoNum == 17) && frame.Length >= ihl + 4)
        {
            srcPort = (frame[ihl] << 8) | frame[ihl + 1];
            dstPort = (frame[ihl + 2] << 8) | frame[ihl + 3];
        }

        bool isOutgoing = string.Equals(srcIp, localIp, StringComparison.Ordinal);
        string direction = isOutgoing ? "OUT" : "IN";
        string remoteIp = isOutgoing ? dstIp : srcIp;
        int servicePort = isOutgoing ? dstPort : (srcPort <= 1024 ? srcPort : dstPort);
        if (servicePort == 0) servicePort = Math.Min(srcPort, dstPort);
        string service = ResolveServiceName(servicePort > 0 ? servicePort : dstPort, proto);

        DateTime now = DateTime.Now;
        bool isWatchlisted;
        string procName;
        SniffnetCapturedPacket pkt;

        lock (_lock)
        {
            _packetSeq++;
            _totalCapturedPackets++;
            _totalCapturedBytes += totalLen;
            _rawSecPackets++;
            if (isOutgoing) _rawSecTxBytes += totalLen;
            else _rawSecRxBytes += totalLen;

            isWatchlisted = _watchlistIps.Contains(remoteIp);
            int localPort = isOutgoing ? srcPort : dstPort;
            procName = LookupProcessNameUnlocked(localPort, remoteIp, isOutgoing ? dstPort : srcPort);

            pkt = new SniffnetCapturedPacket
            {
                Sequence = _packetSeq,
                TimestampLocal = now,
                Direction = direction,
                Protocol = proto,
                Service = service,
                SourceIp = srcIp,
                SourcePort = srcPort,
                DestinationIp = dstIp,
                DestinationPort = dstPort,
                LengthBytes = totalLen,
                ProcessName = procName,
                IsFlagged = isWatchlisted,
                RawIpFrame = frame.Length <= 2048 ? frame : frame[..2048]
            };

            _recentPackets.Insert(0, pkt);
            if (_recentPackets.Count > 500)
                _recentPackets.RemoveAt(_recentPackets.Count - 1);

            _pcapBuffer.Insert(0, pkt);
            if (_pcapBuffer.Count > 2000)
                _pcapBuffer.RemoveAt(_pcapBuffer.Count - 1);

            if (!_serviceStats.TryGetValue(service, out var svcStat))
            {
                svcStat = new SniffnetServiceStat { Service = service, Protocol = proto };
                _serviceStats[service] = svcStat;
            }
            svcStat.Bytes += totalLen;
            svcStat.Packets++;

            if (!_remoteHosts.TryGetValue(remoteIp, out var hostStat))
            {
                hostStat = new SniffnetRemoteHostStat
                {
                    RemoteIp = remoteIp,
                    HostLabel = remoteIp,
                    ScopeTag = ClassifyIpScope(remoteIp),
                    IsFavorite = _favoriteHosts.Contains(remoteIp),
                    IsWatchlisted = isWatchlisted
                };
                _remoteHosts[remoteIp] = hostStat;
            }
            if (isOutgoing) hostStat.OutgoingBytes += totalLen;
            else hostStat.IncomingBytes += totalLen;
            hostStat.Packets++;
            hostStat.TopService = service;
            if (!string.IsNullOrEmpty(procName) && procName != "-") hostStat.TopProcess = procName;
            hostStat.LastSeenLocal = now;
        }

        if (isWatchlisted)
        {
            AddAlert("CRITICAL", $"Watchlist Endpoint Detected ({remoteIp})", $"{direction} {service} traffic to/from {remoteIp}:{servicePort} ({procName})");
        }
    }

    private async Task InterfaceAndFlowSamplerLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1000, ct).ConfigureAwait(false);
                SampleInterfaceAndFlows();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch { }
        }
    }

    private void SampleInterfaceAndFlows()
    {
        var adapters = NetworkInterface.GetAllNetworkInterfaces();
        NetworkInterface? targetNic;
        string adapterId;
        lock (_lock) adapterId = _selectedAdapterId;

        targetNic = adapters.FirstOrDefault(n => n.Id == adapterId && n.OperationalStatus == OperationalStatus.Up)
                    ?? adapters.FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback);

        long ifRxTotal = 0;
        long ifTxTotal = 0;
        long ifPktsTotal = 0;
        if (targetNic != null)
        {
            var stats = targetNic.GetIPStatistics();
            ifRxTotal = stats.BytesReceived;
            ifTxTotal = stats.BytesSent;
            ifPktsTotal = stats.UnicastPacketsReceived + stats.UnicastPacketsSent;
        }

        // Refresh Win32 socket -> PID table at most every 2s
        if ((DateTime.UtcNow - _lastProcessMapRefreshUtc).TotalSeconds >= 2.0)
        {
            RefreshActiveTcpFlowsAndProcessMap();
        }

        DateTime utcNow = DateTime.UtcNow;
        DateTime localNow = DateTime.Now;
        double rxBps = 0;
        double txBps = 0;
        long pps = 0;

        lock (_lock)
        {
            double dt = _prevSampleUtc == DateTime.MinValue ? 1.0 : Math.Max(0.25, (utcNow - _prevSampleUtc).TotalSeconds);
            _prevSampleUtc = utcNow;

            long rawRxDelta = Interlocked.Exchange(ref _rawSecRxBytes, 0);
            long rawTxDelta = Interlocked.Exchange(ref _rawSecTxBytes, 0);
            long rawPktDelta = Interlocked.Exchange(ref _rawSecPackets, 0);

            long nicRxDelta = (_prevIfRxBytes >= 0 && ifRxTotal >= _prevIfRxBytes) ? (ifRxTotal - _prevIfRxBytes) : 0;
            long nicTxDelta = (_prevIfTxBytes >= 0 && ifTxTotal >= _prevIfTxBytes) ? (ifTxTotal - _prevIfTxBytes) : 0;
            long nicPktDelta = (_prevIfPackets >= 0 && ifPktsTotal >= _prevIfPackets) ? (ifPktsTotal - _prevIfPackets) : 0;
            _prevIfRxBytes = ifRxTotal;
            _prevIfTxBytes = ifTxTotal;
            _prevIfPackets = ifPktsTotal;

            // Use exact NIC counters when raw frames weren't seen (e.g. non-raw mode or loopback), or max of both
            long effectiveRxBytes = Math.Max(rawRxDelta, nicRxDelta);
            long effectiveTxBytes = Math.Max(rawTxDelta, nicTxDelta);
            pps = (long)Math.Round(Math.Max(rawPktDelta, nicPktDelta) / dt);

            rxBps = (effectiveRxBytes * 8.0) / dt;
            txBps = (effectiveTxBytes * 8.0) / dt;
            _currentRxBps = rxBps;
            _currentTxBps = txBps;
            _currentPps = pps;

            if (rawRxDelta == 0 && rawTxDelta == 0 && (effectiveRxBytes > 0 || effectiveTxBytes > 0))
            {
                _totalCapturedBytes += effectiveRxBytes + effectiveTxBytes;
                _totalCapturedPackets += Math.Max(rawPktDelta, nicPktDelta);
            }

            _trafficHistory.Add(new SniffnetTrafficPoint
            {
                TimestampLocal = localNow,
                RxBitsPerSec = rxBps,
                TxBitsPerSec = txBps,
                PacketsPerSec = pps
            });
            if (_trafficHistory.Count > 60)
                _trafficHistory.RemoveAt(0);
        }

        double totalMbps = (rxBps + txBps) / 1_000_000.0;
        if (HighBandwidthAlertMbps > 0 && totalMbps >= HighBandwidthAlertMbps && (utcNow - _lastBandwidthAlertUtc).TotalSeconds >= 30)
        {
            _lastBandwidthAlertUtc = utcNow;
            AddAlert("WARNING", $"High Bandwidth Threshold Exceeded ({totalMbps:0.1} Mbps)",
                $"Adapter traffic {totalMbps:0.1} Mbps >= configured limit {HighBandwidthAlertMbps:0.#} Mbps.");
        }
    }

    private async Task TargetProbeLoopAsync()
    {
        while (IsProbingTargets)
        {
            try
            {
                await SweepTargetsOnceAsync().ConfigureAwait(false);
                int waitSec = Math.Clamp(ProbeIntervalSeconds, 1, 30);
                await Task.Delay(TimeSpan.FromSeconds(waitSec)).ConfigureAwait(false);
            }
            catch
            {
                await Task.Delay(2000).ConfigureAwait(false);
            }
        }
    }

    public async Task SweepTargetsOnceAsync()
    {
        List<SniffnetWatchTarget> enabledTargets;
        lock (_lock)
        {
            enabledTargets = _targets.Where(t => t.Enabled && !string.IsNullOrWhiteSpace(t.Host)).ToList();
        }
        if (enabledTargets.Count == 0) return;

        int timeoutMs = Math.Clamp(ProbeTimeoutMs, 300, 5000);
        double intervalSec = Math.Clamp(ProbeIntervalSeconds, 1, 30);
        DateTime sweepLocal = DateTime.Now;

        var tasks = enabledTargets.Select(async target =>
        {
            try
            {
                if (target.TcpPort > 0)
                {
                    var sw = Stopwatch.StartNew();
                    using var tcp = string.IsNullOrWhiteSpace(target.SourceAdapterIp) || !IPAddress.TryParse(target.SourceAdapterIp, out var bindAddr)
                        ? new TcpClient()
                        : new TcpClient(new IPEndPoint(bindAddr, 0));

                    using var cts = new CancellationTokenSource(timeoutMs);
                    await tcp.ConnectAsync(target.Host, target.TcpPort, cts.Token).ConfigureAwait(false);
                    sw.Stop();
                    return (target, ok: true, rtt: sw.ElapsedMilliseconds, reason: $"TCP :{target.TcpPort} Open");
                }
                else
                {
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(target.Host, timeoutMs, ProbePayload, ProbePingOptions).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success)
                        return (target, ok: true, rtt: reply.RoundtripTime, reason: "Success");
                    return (target, ok: false, rtt: -1L, reason: reply.Status.ToString());
                }
            }
            catch (Exception ex)
            {
                return (target, ok: false, rtt: -1L, reason: ex.InnerException?.Message ?? ex.Message);
            }
        }).ToList();

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);

        bool playAlertBeep = false;
        bool saveEvents = false;
        lock (_lock)
        {
            foreach (var (target, ok, rtt, reason) in results)
            {
                bool wasDown = target.ConsecutiveDrops >= 2;
                var newEvt = target.RecordSample(ok, rtt, reason, intervalSec, sweepLocal);
                if (newEvt != null)
                {
                    _downEvents.Insert(0, newEvt);
                    if (_downEvents.Count > 250) _downEvents.RemoveAt(_downEvents.Count - 1);
                    saveEvents = true;
                }

                if (!wasDown && target.ConsecutiveDrops >= 2)
                {
                    playAlertBeep = true;
                    saveEvents = true;
                    string tag = target.IsIspSlot ? $"ISP {target.IspSlotNumber} DOWN" : "MACHINE DOWN";
                    AddAlertUnlocked("CRITICAL", $"{tag}: {target.Name}", $"{target.Host} went down at {sweepLocal:HH:mm:ss} ({reason})");
                }
                else if (wasDown && ok)
                {
                    saveEvents = true;
                    string tag = target.IsIspSlot ? $"ISP {target.IspSlotNumber} RESTORED" : "MACHINE RESTORED";
                    AddAlertUnlocked("INFO", $"{tag}: {target.Name}", $"{target.Host} came back online ({rtt} ms)");
                }
            }
        }

        if (saveEvents) SaveDownEventsOnly();
        if (playAlertBeep && SoundAlertsEnabled)
        {
            _ = Task.Run(() => { try { Console.Beep(1200, 180); } catch { try { SystemSounds.Exclamation.Play(); } catch { } } });
        }
    }

    private string LookupProcessNameUnlocked(int localPort, string remoteIp, int remotePort)
    {
        if (localPort > 0 && _processPortCache.TryGetValue((localPort, "*"), out var byPort))
            return byPort;
        if (_processPortCache.TryGetValue((remotePort, remoteIp), out var byRemote))
            return byRemote;
        return "-";
    }

    private void RefreshActiveTcpFlowsAndProcessMap()
    {
        try
        {
            var procNameByPid = new Dictionary<int, string>();
            foreach (var p in Process.GetProcesses())
            {
                try { procNameByPid[p.Id] = p.ProcessName; } catch { }
            }

            var flows = new List<SniffnetSocketFlowItem>();
            var newMap = new Dictionary<(int Port, string LocalAddr), string>();

            foreach (var row in ReadTcpTableWithPids())
            {
                string procName = procNameByPid.TryGetValue(row.OwningPid, out var n) ? n : $"PID {row.OwningPid}";
                string service = ResolveServiceName(row.RemotePort, "TCP");
                bool isSuspect;
                lock (_lock)
                {
                    isSuspect = _watchlistIps.Contains(row.RemoteIp);
                    newMap[(row.LocalPort, "*")] = procName;
                    newMap[(row.RemotePort, row.RemoteIp)] = procName;
                }

                flows.Add(new SniffnetSocketFlowItem
                {
                    Protocol = "TCP",
                    State = row.State.ToString(),
                    ProcessName = procName,
                    ProcessId = row.OwningPid,
                    LocalEndpoint = $"{row.LocalIp}:{row.LocalPort}",
                    RemoteEndpoint = $"{row.RemoteIp}:{row.RemotePort}",
                    RemoteIp = row.RemoteIp,
                    RemotePort = row.RemotePort,
                    Service = service,
                    IsSuspect = isSuspect
                });
            }

            lock (_lock)
            {
                _processPortCache.Clear();
                foreach (var kv in newMap) _processPortCache[kv.Key] = kv.Value;
                _activeFlows = flows
                    .OrderByDescending(f => f.IsSuspect)
                    .ThenBy(f => f.State == "Established" ? 0 : 1)
                    .ThenBy(f => f.ProcessName)
                    .ToList();
                _lastProcessMapRefreshUtc = DateTime.UtcNow;
            }
        }
        catch { }
    }

    private void AddAlert(string severity, string title, string detail)
    {
        lock (_lock) AddAlertUnlocked(severity, title, detail);
    }

    private void AddAlertUnlocked(string severity, string title, string detail)
    {
        _alerts.Insert(0, new SniffnetAlertEntry
        {
            Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Severity = severity,
            Title = title,
            Detail = detail
        });
        if (_alerts.Count > 150) _alerts.RemoveAt(_alerts.Count - 1);
    }

    private void LoadPersistedState()
    {
        try
        {
            if (File.Exists(PrefsFile))
            {
                var prefs = JsonSerializer.Deserialize<SniffnetPrefsDto>(File.ReadAllText(PrefsFile));
                if (prefs != null)
                {
                    ProbeIntervalSeconds = Math.Clamp(prefs.ProbeIntervalSeconds, 1, 30);
                    ProbeTimeoutMs = Math.Clamp(prefs.ProbeTimeoutMs, 300, 5000);
                    HighBandwidthAlertMbps = Math.Max(0, prefs.HighBandwidthAlertMbps);
                    SoundAlertsEnabled = prefs.SoundAlertsEnabled;
                    foreach (var f in prefs.FavoriteHosts) _favoriteHosts.Add(f);
                    foreach (var w in prefs.WatchlistIps) _watchlistIps.Add(w);
                }
            }
        }
        catch { }

        try
        {
            if (File.Exists(TargetsFile))
            {
                var saved = JsonSerializer.Deserialize<List<SniffnetWatchTarget>>(File.ReadAllText(TargetsFile));
                if (saved != null && saved.Count > 0)
                {
                    _targets.AddRange(saved);
                }
            }
        }
        catch { }

        EnsureDefault3Isps();

        try
        {
            if (File.Exists(DownEventsFile))
            {
                var evs = JsonSerializer.Deserialize<List<SniffnetDownEvent>>(File.ReadAllText(DownEventsFile));
                if (evs != null) _downEvents.AddRange(evs.Take(200));
            }
        }
        catch { }
    }

    private void EnsureDefault3Isps()
    {
        var defaults = new (int slot, string name, string host, string cat)[]
        {
            (1, "ISP 1 — Primary Fiber WAN", "8.8.8.8", "ISP WAN"),
            (2, "ISP 2 — Secondary Broadband WAN", "1.1.1.1", "ISP WAN"),
            (3, "ISP 3 — Backup / Failover WAN", "208.67.222.222", "ISP WAN")
        };

        foreach (var (slot, name, host, cat) in defaults)
        {
            if (!_targets.Any(t => t.IsIspSlot && t.IspSlotNumber == slot))
            {
                _targets.Add(new SniffnetWatchTarget
                {
                    Name = name,
                    Host = host,
                    Category = cat,
                    IsIspSlot = true,
                    IspSlotNumber = slot,
                    Enabled = true
                });
            }
        }
    }

    private void SavePersistedState()
    {
        try
        {
            if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir);
            List<SniffnetWatchTarget> tSnap;
            List<string> favSnap;
            List<string> watchSnap;
            lock (_lock)
            {
                tSnap = _targets.ToList();
                favSnap = _favoriteHosts.ToList();
                watchSnap = _watchlistIps.ToList();
            }

            File.WriteAllText(TargetsFile, JsonSerializer.Serialize(tSnap, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(PrefsFile, JsonSerializer.Serialize(new SniffnetPrefsDto
            {
                ProbeIntervalSeconds = ProbeIntervalSeconds,
                ProbeTimeoutMs = ProbeTimeoutMs,
                HighBandwidthAlertMbps = HighBandwidthAlertMbps,
                SoundAlertsEnabled = SoundAlertsEnabled,
                FavoriteHosts = favSnap,
                WatchlistIps = watchSnap
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
        SaveDownEventsOnly();
    }

    private void SaveDownEventsOnly()
    {
        try
        {
            if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir);
            List<SniffnetDownEvent> evSnap;
            lock (_lock) evSnap = _downEvents.Take(200).ToList();
            File.WriteAllText(DownEventsFile, JsonSerializer.Serialize(evSnap, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    // ---------------- Win32 GetExtendedTcpTable (PID mapping) ----------------
    private enum TcpTableClass { TcpTableOwnerPidAll = 5 }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public uint localPort;
        public uint remoteAddr;
        public uint remotePort;
        public int owningPid;
    }

    private sealed class TcpFlowRaw
    {
        public TcpState State { get; init; }
        public string LocalIp { get; init; } = "";
        public int LocalPort { get; init; }
        public string RemoteIp { get; init; } = "";
        public int RemotePort { get; init; }
        public int OwningPid { get; init; }
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable,
        ref int pdwSize,
        bool bOrder,
        int ulAf,
        TcpTableClass tableClass,
        uint reserved);

    private static List<TcpFlowRaw> ReadTcpTableWithPids()
    {
        var list = new List<TcpFlowRaw>();
        int bufferSize = 0;
        const int afInet = 2;
        GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, afInet, TcpTableClass.TcpTableOwnerPidAll, 0);
        if (bufferSize <= 0) return list;

        IntPtr tcpTablePtr = Marshal.AllocHGlobal(bufferSize);
        try
        {
            uint ret = GetExtendedTcpTable(tcpTablePtr, ref bufferSize, true, afInet, TcpTableClass.TcpTableOwnerPidAll, 0);
            if (ret != 0) return list;

            int numEntries = Marshal.ReadInt32(tcpTablePtr);
            IntPtr rowPtr = IntPtr.Add(tcpTablePtr, 4);
            int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

            for (int i = 0; i < numEntries; i++)
            {
                var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                var localIp = new IPAddress(BitConverter.GetBytes(row.localAddr)).ToString();
                var remoteIp = new IPAddress(BitConverter.GetBytes(row.remoteAddr)).ToString();
                int localPort = ((int)(row.localPort & 0xFF) << 8) | ((int)(row.localPort >> 8) & 0xFF);
                int remotePort = ((int)(row.remotePort & 0xFF) << 8) | ((int)(row.remotePort >> 8) & 0xFF);

                if (remoteIp != "0.0.0.0")
                {
                    list.Add(new TcpFlowRaw
                    {
                        State = (TcpState)row.state,
                        LocalIp = localIp,
                        LocalPort = localPort,
                        RemoteIp = remoteIp,
                        RemotePort = remotePort,
                        OwningPid = row.owningPid
                    });
                }

                rowPtr = IntPtr.Add(rowPtr, rowSize);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(tcpTablePtr);
        }
        return list;
    }
}
#endif
