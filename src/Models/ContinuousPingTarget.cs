using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;

namespace SVLL_IT_Workstation;

public sealed class NetworkMonitorIncident
{
    public string Timestamp { get; set; } = "";
    public string RecoveryTimestamp { get; set; } = "-";
    public string Host { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Gateway";
    public string EventType { get; set; } = "PACKET_LOSS";
    public string DurationDisplay { get; set; } = "Active";
    public int DropsInEvent { get; set; }
    public string Reason { get; set; } = "";

    [JsonIgnore]
    public string EventDisplay => EventType switch
    {
        "OUTAGE_DOWN" => "🔴 Offline / Down",
        "PACKET_LOSS" => "🟠 Packet Drop",
        "RECOVERED" => "🟢 Back Online",
        _ => EventType
    };
}

public class ContinuousPingTarget : INotifyPropertyChanged
{
    private string _host = "";
    private string _description = "";
    private string _category = "Gateway";
    private long _currentLatency = -1L;
    private string _status = "STANDBY";
    private int _consecutiveDrops;
    private string _lastAuditTime = "-";
    private long _totalSent;
    private long _totalReceived;
    private long _totalLost;
    private double _minLatencyMs = -1;
    private double _maxLatencyMs = -1;
    private double _avgLatencyMs;
    private double _jitterMs;
    private double _totalUptimeSeconds;
    private double _totalDowntimeSeconds;
    private int _outageCount;
    private string _lastPacketLossTime = "None";
    private string _lastLossReason = "None";
    private bool _isSelectedForPing = true;

    [JsonIgnore] private long _previousSuccessRtt = -1;
    [JsonIgnore] private double _rttSumMs;
    [JsonIgnore] private DateTime? _stateChangedAtLocal;
    [JsonIgnore] private DateTime? _activeLossStartedLocal;
    [JsonIgnore] private DateTime? _lastWentOfflineAtLocal;
    [JsonIgnore] private DateTime? _lastRecoveredAtLocal;
    [JsonIgnore] private double _lastOutageDurationSeconds;
    [JsonIgnore] private NetworkMonitorIncident? _openIncident;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Host
    {
        get => _host;
        set { if (_host != value) { _host = value; OnPropertyChanged(); } }
    }

    public string Description
    {
        get => _description;
        set { if (_description != value) { _description = value; OnPropertyChanged(); } }
    }

    public string Category
    {
        get => _category;
        set { if (_category != value) { _category = value; OnPropertyChanged(); } }
    }

    public long CurrentLatency
    {
        get => _currentLatency;
        set
        {
            if (_currentLatency != value)
            {
                _currentLatency = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LatencyDisplay));
                OnPropertyChanged(nameof(LatencySummaryDisplay));
            }
        }
    }

    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); } }
    }

    public int ConsecutiveDrops
    {
        get => _consecutiveDrops;
        set { if (_consecutiveDrops != value) { _consecutiveDrops = value; OnPropertyChanged(); } }
    }

    public string LastAuditTime
    {
        get => _lastAuditTime;
        set { if (_lastAuditTime != value) { _lastAuditTime = value; OnPropertyChanged(); } }
    }

    public long TotalSent
    {
        get => _totalSent;
        set
        {
            if (_totalSent != value)
            {
                _totalSent = value;
                OnPropertyChanged();
                NotifyMetricProperties();
            }
        }
    }

    public long TotalReceived
    {
        get => _totalReceived;
        set
        {
            if (_totalReceived != value)
            {
                _totalReceived = value;
                OnPropertyChanged();
                NotifyMetricProperties();
            }
        }
    }

    public long TotalLost
    {
        get => _totalLost;
        set
        {
            if (_totalLost != value)
            {
                _totalLost = value;
                OnPropertyChanged();
                NotifyMetricProperties();
            }
        }
    }

    public double MinLatencyMs
    {
        get => _minLatencyMs;
        set { if (Math.Abs(_minLatencyMs - value) > 0.01) { _minLatencyMs = value; OnPropertyChanged(); OnPropertyChanged(nameof(LatencySummaryDisplay)); } }
    }

    public double MaxLatencyMs
    {
        get => _maxLatencyMs;
        set { if (Math.Abs(_maxLatencyMs - value) > 0.01) { _maxLatencyMs = value; OnPropertyChanged(); OnPropertyChanged(nameof(LatencySummaryDisplay)); } }
    }

    public double AvgLatencyMs
    {
        get => _avgLatencyMs;
        set { if (Math.Abs(_avgLatencyMs - value) > 0.01) { _avgLatencyMs = value; OnPropertyChanged(); OnPropertyChanged(nameof(LatencySummaryDisplay)); } }
    }

    public double JitterMs
    {
        get => _jitterMs;
        set { if (Math.Abs(_jitterMs - value) > 0.01) { _jitterMs = value; OnPropertyChanged(); OnPropertyChanged(nameof(JitterDisplay)); } }
    }

    public double TotalUptimeSeconds
    {
        get => _totalUptimeSeconds;
        set
        {
            if (Math.Abs(_totalUptimeSeconds - value) > 0.01)
            {
                _totalUptimeSeconds = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalUptimeDisplay));
                OnPropertyChanged(nameof(UptimePercent));
                OnPropertyChanged(nameof(UptimeSlaDisplay));
            }
        }
    }

    public double TotalDowntimeSeconds
    {
        get => _totalDowntimeSeconds;
        set
        {
            if (Math.Abs(_totalDowntimeSeconds - value) > 0.01)
            {
                _totalDowntimeSeconds = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalDowntimeDisplay));
                OnPropertyChanged(nameof(UptimePercent));
                OnPropertyChanged(nameof(UptimeSlaDisplay));
            }
        }
    }

    public int OutageCount
    {
        get => _outageCount;
        set { if (_outageCount != value) { _outageCount = value; OnPropertyChanged(); } }
    }

    public string LastPacketLossTime
    {
        get => _lastPacketLossTime;
        set { if (_lastPacketLossTime != value) { _lastPacketLossTime = value; OnPropertyChanged(); } }
    }

    public string LastLossReason
    {
        get => _lastLossReason;
        set { if (_lastLossReason != value) { _lastLossReason = value; OnPropertyChanged(); } }
    }

    public bool IsSelectedForPing
    {
        get => _isSelectedForPing;
        set
        {
            if (_isSelectedForPing != value)
            {
                _isSelectedForPing = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StateBadgeText));
            }
        }
    }

    public static List<ContinuousPingTarget> FilterSelectedTargets(IEnumerable<ContinuousPingTarget> targets)
    {
        return targets
            .Where(t => t.IsSelectedForPing && !string.IsNullOrWhiteSpace(t.Host))
            .ToList();
    }

    [JsonIgnore]
    public List<long> LatencyHistory { get; } = new(64);

    [JsonIgnore]
    public List<DateTime> ProbeSampleTimes { get; } = new(64);

    [JsonIgnore]
    public string StateBadgeText
    {
        get
        {
            if (!_isSelectedForPing) return "⏸ Unselected";
            if (_totalSent == 0) return "⚪ Waiting";
            if (_consecutiveDrops >= 2) return "🔴 OFFLINE";
            if (_consecutiveDrops == 1) return "🟠 Packet Drop";
            if (_status.StartsWith("HIGH LATENCY", StringComparison.OrdinalIgnoreCase))
                return $"🟡 Slow ({_currentLatency} ms)";
            return _currentLatency >= 0 ? $"🟢 Online ({_currentLatency} ms)" : "🟢 Online";
        }
    }

    [JsonIgnore]
    public string LastWentOfflineDisplay
    {
        get
        {
            if (_activeLossStartedLocal.HasValue)
                return $"{_activeLossStartedLocal.Value:yyyy-MM-dd HH:mm:ss} (Now)";
            if (_lastWentOfflineAtLocal.HasValue)
                return _lastWentOfflineAtLocal.Value.ToString("yyyy-MM-dd HH:mm:ss");
            return "Never";
        }
    }

    [JsonIgnore]
    public string OfflineDurationSummaryDisplay
    {
        get
        {
            if (_consecutiveDrops > 0 && _activeLossStartedLocal.HasValue)
            {
                double currentSec = Math.Max(0, _totalDowntimeSeconds > 0
                    ? (DateTime.Now - _activeLossStartedLocal.Value).TotalSeconds
                    : 0);
                // Prefer accumulated live slice if unit test uses synthetic future timestamps
                double displayActive = Math.Max(currentSec, _lastOutageDurationSeconds);
                return $"NOW {FormatDuration(displayActive)} (Total {TotalDowntimeDisplay})";
            }
            if (_totalDowntimeSeconds > 0)
            {
                return _lastOutageDurationSeconds > 0 && _outageCount > 1
                    ? $"Total {TotalDowntimeDisplay} (Last {FormatDuration(_lastOutageDurationSeconds)})"
                    : TotalDowntimeDisplay;
            }
            return "00s (100% Up)";
        }
    }

    [JsonIgnore]
    public string SimpleOfflineSummary
    {
        get
        {
            if (_activeLossStartedLocal.HasValue)
            {
                return $"Offline since {_activeLossStartedLocal.Value:HH:mm:ss} ({FormatDuration(_lastOutageDurationSeconds)})";
            }
            if (_lastWentOfflineAtLocal.HasValue && _lastRecoveredAtLocal.HasValue)
            {
                return $"Last offline {_lastWentOfflineAtLocal.Value:HH:mm:ss} → {_lastRecoveredAtLocal.Value:HH:mm:ss} ({FormatDuration(_lastOutageDurationSeconds)})";
            }
            return "No offline events";
        }
    }

    [JsonIgnore]
    public string LatencyAndLossSimpleDisplay
    {
        get
        {
            if (_totalSent == 0) return "Waiting...";
            string rttText = _totalReceived > 0
                ? (_currentLatency >= 0 ? $"{_currentLatency} ms (avg {_avgLatencyMs:0.#})" : $"avg {_avgLatencyMs:0.#} ms")
                : "No Reply";
            return _totalLost > 0 ? $"{rttText} • {PacketLossPercent:0.#}% loss" : $"{rttText} • 0% loss";
        }
    }

    [JsonIgnore]
    public double PacketLossPercent => _totalSent > 0 ? Math.Round((_totalLost * 100.0) / _totalSent, 2) : 0.0;

    [JsonIgnore]
    public string PacketLossDisplay => _totalSent > 0 ? $"{PacketLossPercent:0.0}% ({_totalLost}/{_totalSent})" : "0.0% (0/0)";

    [JsonIgnore]
    public double UptimePercent
    {
        get
        {
            double totalDuration = _totalUptimeSeconds + _totalDowntimeSeconds;
            if (totalDuration > 0.1)
            {
                return Math.Round((_totalUptimeSeconds * 100.0) / totalDuration, 2);
            }
            if (_totalSent > 0)
            {
                return Math.Round((_totalReceived * 100.0) / _totalSent, 2);
            }
            return 100.0;
        }
    }

    [JsonIgnore]
    public string UptimeSlaDisplay => _totalSent > 0 ? $"{UptimePercent:0.00}%" : "--";

    [JsonIgnore]
    public string LatencyDisplay => _currentLatency >= 0 ? $"{_currentLatency} ms" : "--";

    [JsonIgnore]
    public string LatencySummaryDisplay
    {
        get
        {
            if (_totalReceived == 0) return "--";
            string curr = _currentLatency >= 0 ? $"{_currentLatency} ms" : "DROP";
            return $"{curr} (avg {_avgLatencyMs:0.#} / max {_maxLatencyMs:0})";
        }
    }

    [JsonIgnore]
    public string JitterDisplay => _totalReceived >= 2 ? $"{_jitterMs:0.0} ms" : "--";

    [JsonIgnore]
    public string TotalUptimeDisplay => FormatDuration(_totalUptimeSeconds);

    [JsonIgnore]
    public string TotalDowntimeDisplay => FormatDuration(_totalDowntimeSeconds);

    [JsonIgnore]
    public string CurrentStreakDisplay
    {
        get
        {
            if (!_stateChangedAtLocal.HasValue) return "Standby";
            double secs = Math.Max(0, (DateTime.Now - _stateChangedAtLocal.Value).TotalSeconds);
            string label = _consecutiveDrops > 0 ? "DOWN" : "UP";
            return $"{label} {FormatDuration(secs)}";
        }
    }

    [JsonIgnore]
    public string RecentPulseStrip
    {
        get
        {
            if (LatencyHistory.Count == 0) return "";
            int take = Math.Min(16, LatencyHistory.Count);
            int start = LatencyHistory.Count - take;
            var sb = new StringBuilder(take);
            for (int i = start; i < LatencyHistory.Count; i++)
            {
                long rtt = LatencyHistory[i];
                sb.Append(rtt switch
                {
                    < 0 => '✕',
                    <= 15 => '▁',
                    <= 40 => '▃',
                    <= 90 => '▅',
                    <= 150 => '▆',
                    _ => '█'
                });
            }
            return sb.ToString();
        }
    }

    public static string FormatDuration(double totalSeconds)
    {
        if (totalSeconds < 0.5) return "00s";
        var ts = TimeSpan.FromSeconds(totalSeconds);
        if (ts.TotalDays >= 1)
            return $"{(int)ts.TotalDays}d {ts.Hours:00}h {ts.Minutes:00}m";
        if (ts.TotalHours >= 1)
            return $"{(int)ts.TotalHours:00}h {ts.Minutes:00}m {ts.Seconds:00}s";
        return $"{ts.Minutes:00}m {ts.Seconds:00}s";
    }

    public void ResetMetrics()
    {
        _currentLatency = -1L;
        _status = "STANDBY";
        _consecutiveDrops = 0;
        _lastAuditTime = "-";
        _totalSent = 0;
        _totalReceived = 0;
        _totalLost = 0;
        _minLatencyMs = -1;
        _maxLatencyMs = -1;
        _avgLatencyMs = 0;
        _jitterMs = 0;
        _totalUptimeSeconds = 0;
        _totalDowntimeSeconds = 0;
        _outageCount = 0;
        _lastPacketLossTime = "None";
        _lastLossReason = "None";
        _previousSuccessRtt = -1;
        _rttSumMs = 0;
        _stateChangedAtLocal = null;
        _activeLossStartedLocal = null;
        _lastWentOfflineAtLocal = null;
        _lastRecoveredAtLocal = null;
        _lastOutageDurationSeconds = 0;
        _openIncident = null;
        LatencyHistory.Clear();
        ProbeSampleTimes.Clear();
        NotifyAll();
    }

    public NetworkMonitorIncident? RecordProbeSample(
        bool success,
        long roundtripMs,
        string reason,
        double intervalSeconds,
        DateTime timestampLocal,
        int highLatencyThresholdMs = 150)
    {
        NetworkMonitorIncident? emittedIncident = null;
        double sliceSeconds = Math.Max(0.5, intervalSeconds);
        bool wasHealthy = _consecutiveDrops == 0;
        bool hadState = _stateChangedAtLocal.HasValue;

        _totalSent++;
        _lastAuditTime = timestampLocal.ToString("yyyy-MM-dd HH:mm:ss");

        if (success)
        {
            long safeRtt = Math.Max(0, roundtripMs);
            _totalReceived++;
            _currentLatency = safeRtt;
            _totalUptimeSeconds += sliceSeconds;
            _rttSumMs += safeRtt;

            if (_minLatencyMs < 0 || safeRtt < _minLatencyMs) _minLatencyMs = safeRtt;
            if (_maxLatencyMs < 0 || safeRtt > _maxLatencyMs) _maxLatencyMs = safeRtt;
            _avgLatencyMs = _rttSumMs / _totalReceived;

            if (_previousSuccessRtt >= 0)
            {
                double delta = Math.Abs(safeRtt - _previousSuccessRtt);
                _jitterMs = _totalReceived <= 2 ? delta : (_jitterMs * 0.75) + (delta * 0.25);
            }
            _previousSuccessRtt = safeRtt;

            LatencyHistory.Add(safeRtt);
            ProbeSampleTimes.Add(timestampLocal);
            if (LatencyHistory.Count > 60) LatencyHistory.RemoveAt(0);
            if (ProbeSampleTimes.Count > 60) ProbeSampleTimes.RemoveAt(0);

            if (!wasHealthy && _activeLossStartedLocal.HasValue)
            {
                double lossDur = Math.Max(sliceSeconds, (timestampLocal - _activeLossStartedLocal.Value).TotalSeconds);
                string durText = FormatDuration(lossDur);
                _lastWentOfflineAtLocal = _activeLossStartedLocal.Value;
                _lastRecoveredAtLocal = timestampLocal;
                _lastOutageDurationSeconds = lossDur;
                _lastPacketLossTime = $"{_activeLossStartedLocal.Value:HH:mm:ss} → {timestampLocal:HH:mm:ss} ({durText})";

                if (_openIncident != null)
                {
                    _openIncident.RecoveryTimestamp = timestampLocal.ToString("yyyy-MM-dd HH:mm:ss");
                    _openIncident.DurationDisplay = durText;
                    _openIncident.EventType = "RECOVERED";
                }
                else
                {
                    emittedIncident = new NetworkMonitorIncident
                    {
                        Timestamp = _activeLossStartedLocal.Value.ToString("yyyy-MM-dd HH:mm:ss"),
                        RecoveryTimestamp = timestampLocal.ToString("yyyy-MM-dd HH:mm:ss"),
                        Host = _host,
                        Description = _description,
                        Category = _category,
                        EventType = "RECOVERED",
                        DurationDisplay = durText,
                        DropsInEvent = _consecutiveDrops,
                        Reason = $"Restored at {safeRtt} ms"
                    };
                }

                _activeLossStartedLocal = null;
                _openIncident = null;
                _stateChangedAtLocal = timestampLocal;
            }
            else if (!hadState)
            {
                _stateChangedAtLocal = timestampLocal;
            }

            _consecutiveDrops = 0;

            if (safeRtt > highLatencyThresholdMs)
            {
                _status = $"HIGH LATENCY ({safeRtt}ms)";
                if (_totalLost > 0 && _status == $"HIGH LATENCY ({safeRtt}ms)" && wasHealthy)
                {
                    _lastLossReason = $"Spike {safeRtt}ms > {highLatencyThresholdMs}ms";
                }
            }
            else
            {
                _status = _totalLost > 0 && PacketLossPercent >= 1.0 ? "ONLINE (LOSS HISTORY)" : "ONLINE";
            }
        }
        else
        {
            _totalLost++;
            _consecutiveDrops++;
            _currentLatency = -1;
            _totalDowntimeSeconds += sliceSeconds;
            _lastLossReason = string.IsNullOrWhiteSpace(reason) ? "RequestTimedOut" : reason;

            LatencyHistory.Add(-1);
            ProbeSampleTimes.Add(timestampLocal);
            if (LatencyHistory.Count > 60) LatencyHistory.RemoveAt(0);
            if (ProbeSampleTimes.Count > 60) ProbeSampleTimes.RemoveAt(0);

            if (wasHealthy)
            {
                _outageCount++;
                _activeLossStartedLocal = timestampLocal;
                _lastWentOfflineAtLocal = timestampLocal;
                _lastOutageDurationSeconds = sliceSeconds;
                _stateChangedAtLocal = timestampLocal;
                _lastPacketLossTime = $"{timestampLocal:yyyy-MM-dd HH:mm:ss} (Ongoing)";

                _openIncident = new NetworkMonitorIncident
                {
                    Timestamp = timestampLocal.ToString("yyyy-MM-dd HH:mm:ss"),
                    RecoveryTimestamp = "Still Offline",
                    Host = _host,
                    Description = _description,
                    Category = _category,
                    EventType = "PACKET_LOSS",
                    DurationDisplay = FormatDuration(sliceSeconds),
                    DropsInEvent = _consecutiveDrops,
                    Reason = _lastLossReason
                };
                emittedIncident = _openIncident;
            }
            else if (_activeLossStartedLocal.HasValue)
            {
                double lossDur = Math.Max(sliceSeconds, (timestampLocal - _activeLossStartedLocal.Value).TotalSeconds);
                _lastOutageDurationSeconds = lossDur;
                string durText = FormatDuration(lossDur);
                _lastPacketLossTime = $"{_activeLossStartedLocal.Value:HH:mm:ss} → Active ({durText})";
                if (_openIncident != null)
                {
                    _openIncident.DropsInEvent = _consecutiveDrops;
                    _openIncident.DurationDisplay = durText;
                    _openIncident.RecoveryTimestamp = "Still Offline";
                    if (_consecutiveDrops >= 2)
                    {
                        _openIncident.EventType = "OUTAGE_DOWN";
                    }
                }
            }

            _status = _consecutiveDrops >= 2 ? "OFFLINE / DOWN" : "PACKET LOSS";
        }

        NotifyAll();
        return emittedIncident;
    }

    private void NotifyMetricProperties()
    {
        OnPropertyChanged(string.Empty);
    }

    private void NotifyAll()
    {
        OnPropertyChanged(string.Empty);
    }

    private void OnPropertyChanged([CallerMemberName] string? propName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public enum NetworkReportPeriod
{
    Yesterday,
    Today,
    Week,
    Month
}

public sealed class DailyHostNetworkRecord
{
    public string Date { get; set; } = "";
    public string Host { get; set; } = "";
    public string Category { get; set; } = "Gateway";
    public string Description { get; set; } = "";
    public long TotalSent { get; set; }
    public long TotalReceived { get; set; }
    public long TotalLost { get; set; }
    public double UptimeSeconds { get; set; }
    public double DowntimeSeconds { get; set; }
    public int OutageCount { get; set; }
    public double LatencySumMs { get; set; }
    public long LatencySamples { get; set; }
    public double MinLatencyMs { get; set; } = -1;
    public double MaxLatencyMs { get; set; } = -1;
    public double JitterSumMs { get; set; }
    public string LastLossTimestamp { get; set; } = "None";
    public string LastLossReason { get; set; } = "None";
    public List<string> LossEvents { get; set; } = [];
}

public sealed class NetworkHostPeriodRow
{
    public string Host { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public int DaysRecorded { get; set; }
    public long TotalSent { get; set; }
    public long TotalReceived { get; set; }
    public long TotalLost { get; set; }
    public double PacketLossPercent => TotalSent > 0 ? Math.Round((TotalLost * 100.0) / TotalSent, 2) : 0.0;
    public string PacketLossDisplay => TotalSent > 0 ? $"{PacketLossPercent:0.0}% ({TotalLost}/{TotalSent})" : "0.0% (0/0)";
    public double UptimePercent
    {
        get
        {
            double dur = UptimeSeconds + DowntimeSeconds;
            if (dur > 0.1) return Math.Round((UptimeSeconds * 100.0) / dur, 2);
            return TotalSent > 0 ? Math.Round((TotalReceived * 100.0) / TotalSent, 2) : 100.0;
        }
    }
    public string UptimeSlaDisplay => TotalSent > 0 ? $"{UptimePercent:0.00}%" : "--";
    public double UptimeSeconds { get; set; }
    public double DowntimeSeconds { get; set; }
    public string TotalUptimeDisplay => ContinuousPingTarget.FormatDuration(UptimeSeconds);
    public string TotalDowntimeDisplay => ContinuousPingTarget.FormatDuration(DowntimeSeconds);
    public double AvgLatencyMs { get; set; }
    public double MaxLatencyMs { get; set; }
    public double AvgJitterMs { get; set; }
    public string AvgRttDisplay => TotalReceived > 0 ? $"{AvgLatencyMs:0.#} ms (max {MaxLatencyMs:0})" : "--";
    public string AvgJitterDisplay => TotalReceived > 0 ? $"{AvgJitterMs:0.0} ms" : "--";
    public double WorstLatencyMs => MaxLatencyMs;
    public int OutageCount { get; set; }
    public string LastLossTimestamp { get; set; } = "None";
    public string LastLossReason { get; set; } = "None";
    public string SimpleStatusDisplay => TotalLost == 0 ? "🟢 Clean (100%)" : (UptimePercent >= 99.0 ? "🟡 Minor Drops" : "🔴 Unstable");
}

public sealed class MachineTypeHealthSummary
{
    public string Category { get; set; } = "Custom";
    public string Icon { get; set; } = "📦";
    public int MachineCount { get; set; }
    public int OnlineCount { get; set; }
    public int WarningCount { get; set; }
    public int OfflineCount { get; set; }
    public int OutageCount { get; set; }
    public double UptimePercent { get; set; } = 100.0;
    public double TotalUptimeSeconds { get; set; }
    public double TotalOfflineSeconds { get; set; }
    public double AvgLatencyMs { get; set; }
    public string UptimeDisplay => $"{UptimePercent:0.0}%";
    public string TotalOfflineDisplay => ContinuousPingTarget.FormatDuration(TotalOfflineSeconds);
    public string CountBreakdownDisplay => OfflineCount > 0
        ? $"{OnlineCount} Online • {OfflineCount} Offline"
        : (WarningCount > 0 ? $"{OnlineCount} Online • {WarningCount} Slow" : $"{MachineCount} All Online");

    public static string GetCategoryIcon(string? category) => (category ?? "").Trim() switch
    {
        "Gateway" => "🌐",
        "Server / ERP" => "🖥️",
        "ISP / WAN" => "☁️",
        "Switch / AP" => "🔀",
        "NVR / CCTV" => "📹",
        "Printer / Device" => "🖨️",
        "Workstation / PC" => "💻",
        _ => "📦"
    };

    public static List<MachineTypeHealthSummary> BuildFromLiveTargets(IEnumerable<ContinuousPingTarget> targets)
    {
        return targets
            .Where(t => !string.IsNullOrWhiteSpace(t.Host))
            .GroupBy(t => string.IsNullOrWhiteSpace(t.Category) ? "Custom" : t.Category.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                string catName = g.First().Category;
                if (string.IsNullOrWhiteSpace(catName)) catName = "Custom";
                int count = g.Count();
                int offline = g.Count(t => t.ConsecutiveDrops >= 2);
                int warning = g.Count(t => t.ConsecutiveDrops == 1 || t.Status.StartsWith("HIGH LATENCY", StringComparison.OrdinalIgnoreCase));
                int online = Math.Max(0, count - offline);
                double upSec = g.Sum(t => t.TotalUptimeSeconds);
                double downSec = g.Sum(t => t.TotalDowntimeSeconds);
                double dur = upSec + downSec;
                double sla = dur > 0.1
                    ? Math.Round((upSec * 100.0) / dur, 2)
                    : (g.Any(t => t.TotalSent > 0) ? Math.Round(g.Where(t => t.TotalSent > 0).Average(t => t.UptimePercent), 2) : 100.0);
                var withRtt = g.Where(t => t.CurrentLatency >= 0).ToList();
                double avgRtt = withRtt.Count > 0 ? Math.Round(withRtt.Average(t => t.CurrentLatency), 1) : 0;

                return new MachineTypeHealthSummary
                {
                    Category = catName,
                    Icon = GetCategoryIcon(catName),
                    MachineCount = count,
                    OnlineCount = online,
                    WarningCount = warning,
                    OfflineCount = offline,
                    OutageCount = g.Sum(t => t.OutageCount),
                    UptimePercent = sla,
                    TotalUptimeSeconds = upSec,
                    TotalOfflineSeconds = downSec,
                    AvgLatencyMs = avgRtt
                };
            })
            .OrderByDescending(s => s.OfflineCount)
            .ThenByDescending(s => s.TotalOfflineSeconds)
            .ThenBy(s => s.UptimePercent)
            .ThenBy(s => s.Category)
            .ToList();
    }

    public static List<MachineTypeHealthSummary> BuildFromPeriodRows(IEnumerable<NetworkHostPeriodRow> rows)
    {
        return rows
            .GroupBy(r => string.IsNullOrWhiteSpace(r.Category) ? "Custom" : r.Category.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                string catName = g.First().Category;
                if (string.IsNullOrWhiteSpace(catName)) catName = "Custom";
                double upSec = g.Sum(r => r.UptimeSeconds);
                double downSec = g.Sum(r => r.DowntimeSeconds);
                double dur = upSec + downSec;
                double sla = dur > 0.1 ? Math.Round((upSec * 100.0) / dur, 2) : 100.0;
                int offlineHosts = g.Count(r => r.TotalLost > 0);
                var withRtt = g.Where(r => r.TotalReceived > 0).ToList();
                double avgRtt = withRtt.Count > 0 ? Math.Round(withRtt.Average(r => r.AvgLatencyMs), 1) : 0;

                return new MachineTypeHealthSummary
                {
                    Category = catName,
                    Icon = GetCategoryIcon(catName),
                    MachineCount = g.Count(),
                    OnlineCount = g.Count() - offlineHosts,
                    WarningCount = 0,
                    OfflineCount = offlineHosts,
                    OutageCount = g.Sum(r => r.OutageCount),
                    UptimePercent = sla,
                    TotalUptimeSeconds = upSec,
                    TotalOfflineSeconds = downSec,
                    AvgLatencyMs = avgRtt
                };
            })
            .OrderByDescending(s => s.TotalOfflineSeconds)
            .ThenBy(s => s.UptimePercent)
            .ThenBy(s => s.Category)
            .ToList();
    }
}

public sealed class DailyNetworkTrendPoint
{
    public string Date { get; set; } = "";
    public string ShortLabel { get; set; } = "";
    public double SlaPercent { get; set; } = 100.0;
    public double OfflineSeconds { get; set; }
    public string OfflineDisplay => ContinuousPingTarget.FormatDuration(OfflineSeconds);
    public long TotalDrops { get; set; }
    public int TotalOutages { get; set; }
    public int HostCount { get; set; }
}

public sealed class NetworkPeriodReportSummary
{
    public NetworkReportPeriod Period { get; set; }
    public string PeriodTitle { get; set; } = "";
    public string DateRangeDisplay { get; set; } = "";
    public string StartDate { get; set; } = "";
    public string EndDate { get; set; } = "";
    public string? CategoryFilter { get; set; }
    public bool HasData { get; set; }
    public int HostCount { get; set; }
    public long TotalSamples { get; set; }
    public long TotalLostPackets { get; set; }
    public int TotalOutages { get; set; }
    public double OverallSlaPercent { get; set; } = 100.0;
    public double TotalUptimeSeconds { get; set; }
    public double TotalDowntimeSeconds { get; set; }
    public string TotalUptimeDisplay => ContinuousPingTarget.FormatDuration(TotalUptimeSeconds);
    public string TotalDowntimeDisplay => ContinuousPingTarget.FormatDuration(TotalDowntimeSeconds);
    public double OverallAvgRttMs { get; set; }
    public double PeakLatencyMs { get; set; }
    public string WorstHostSummary { get; set; } = "No packet loss recorded";
    public List<NetworkHostPeriodRow> HostRows { get; set; } = [];
    public List<NetworkMonitorIncident> Incidents { get; set; } = [];
    public List<MachineTypeHealthSummary> TypeBreakdowns { get; set; } = [];
    public List<DailyNetworkTrendPoint> DailyTrends { get; set; } = [];
}

public sealed class DailyNetworkHistoryStore
{
    public List<DailyHostNetworkRecord> Records { get; set; } = [];

    [JsonIgnore]
    private readonly object _sync = new();

    public void RecordSample(
        string host,
        string category,
        string description,
        DateTime timestampLocal,
        bool success,
        long rttMs,
        double jitterMs,
        double intervalSeconds,
        bool isNewOutage,
        string lossReason,
        int retentionDays = 90)
    {
        if (string.IsNullOrWhiteSpace(host)) return;

        string dateKey = timestampLocal.ToString("yyyy-MM-dd");
        double sliceSeconds = Math.Max(0.5, intervalSeconds);

        lock (_sync)
        {
            var rec = Records.Find(r =>
                string.Equals(r.Date, dateKey, StringComparison.Ordinal) &&
                string.Equals(r.Host, host, StringComparison.OrdinalIgnoreCase));

            if (rec == null)
            {
                rec = new DailyHostNetworkRecord
                {
                    Date = dateKey,
                    Host = host,
                    Category = category,
                    Description = description
                };
                Records.Add(rec);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(category)) rec.Category = category;
                if (!string.IsNullOrWhiteSpace(description)) rec.Description = description;
            }

            rec.TotalSent++;
            if (success)
            {
                long safeRtt = Math.Max(0, rttMs);
                rec.TotalReceived++;
                rec.UptimeSeconds += sliceSeconds;
                rec.LatencySumMs += safeRtt;
                rec.LatencySamples++;
                rec.JitterSumMs += Math.Max(0, jitterMs);
                if (rec.MinLatencyMs < 0 || safeRtt < rec.MinLatencyMs) rec.MinLatencyMs = safeRtt;
                if (rec.MaxLatencyMs < 0 || safeRtt > rec.MaxLatencyMs) rec.MaxLatencyMs = safeRtt;
            }
            else
            {
                rec.TotalLost++;
                rec.DowntimeSeconds += sliceSeconds;
                if (isNewOutage)
                {
                    rec.OutageCount++;
                }

                string ts = timestampLocal.ToString("yyyy-MM-dd HH:mm:ss");
                string safeReason = string.IsNullOrWhiteSpace(lossReason) ? "RequestTimedOut" : lossReason;
                rec.LastLossTimestamp = ts;
                rec.LastLossReason = safeReason;

                if (isNewOutage || rec.LossEvents.Count == 0)
                {
                    rec.LossEvents.Insert(0, $"{timestampLocal:HH:mm:ss} ({safeReason})");
                    if (rec.LossEvents.Count > 40)
                        rec.LossEvents.RemoveAt(rec.LossEvents.Count - 1);
                }
            }

            if (Records.Count > 1000 && rec.TotalSent % 30 == 1)
            {
                TrimRetentionUnlocked(timestampLocal, retentionDays);
            }
        }
    }

    public void TrimRetention(DateTime referenceLocal, int retentionDays = 90)
    {
        lock (_sync)
        {
            TrimRetentionUnlocked(referenceLocal, retentionDays);
        }
    }

    private void TrimRetentionUnlocked(DateTime referenceLocal, int retentionDays)
    {
        string cutoff = referenceLocal.Date.AddDays(-Math.Max(1, retentionDays)).ToString("yyyy-MM-dd");
        Records.RemoveAll(r => string.CompareOrdinal(r.Date, cutoff) < 0);
    }

    public List<DailyHostNetworkRecord> SnapshotRecords()
    {
        lock (_sync)
        {
            return Records.Select(r => new DailyHostNetworkRecord
            {
                Date = r.Date,
                Host = r.Host,
                Category = r.Category,
                Description = r.Description,
                TotalSent = r.TotalSent,
                TotalReceived = r.TotalReceived,
                TotalLost = r.TotalLost,
                UptimeSeconds = r.UptimeSeconds,
                DowntimeSeconds = r.DowntimeSeconds,
                OutageCount = r.OutageCount,
                LatencySumMs = r.LatencySumMs,
                LatencySamples = r.LatencySamples,
                MinLatencyMs = r.MinLatencyMs,
                MaxLatencyMs = r.MaxLatencyMs,
                JitterSumMs = r.JitterSumMs,
                LastLossTimestamp = r.LastLossTimestamp,
                LastLossReason = r.LastLossReason,
                LossEvents = [.. r.LossEvents]
            }).ToList();
        }
    }

    public NetworkPeriodReportSummary BuildReport(
        NetworkReportPeriod period,
        DateTime referenceLocal,
        IReadOnlyList<NetworkMonitorIncident>? allIncidents = null,
        string? categoryFilter = null)
    {
        DateTime today = referenceLocal.Date;
        (DateTime start, DateTime end, string title) = period switch
        {
            NetworkReportPeriod.Yesterday => (today.AddDays(-1), today.AddDays(-1), "Previous Day (Yesterday) Report"),
            NetworkReportPeriod.Today => (today, today, "Today's 24/7 Report"),
            NetworkReportPeriod.Week => (today.AddDays(-6), today, "Last 7 Days (Weekly) SLA Report"),
            NetworkReportPeriod.Month => (today.AddDays(-29), today, "Last 30 Days (Monthly) SLA Report"),
            _ => (today.AddDays(-1), today.AddDays(-1), "Previous Day Report")
        };

        string startKey = start.ToString("yyyy-MM-dd");
        string endKey = end.ToString("yyyy-MM-dd");
        bool hasCategoryFilter = !string.IsNullOrWhiteSpace(categoryFilter) &&
                                  !string.Equals(categoryFilter, "All", StringComparison.OrdinalIgnoreCase);

        List<DailyHostNetworkRecord> allMatchingWindow;
        lock (_sync)
        {
            allMatchingWindow = Records
                .Where(r => string.CompareOrdinal(r.Date, startKey) >= 0 && string.CompareOrdinal(r.Date, endKey) <= 0)
                .ToList();
        }

        List<NetworkHostPeriodRow> AggregateByHost(IEnumerable<DailyHostNetworkRecord> source) =>
            source
                .GroupBy(r => r.Host, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var latestMeta = g.OrderByDescending(x => x.Date).First();
                    long sent = g.Sum(x => x.TotalSent);
                    long recv = g.Sum(x => x.TotalReceived);
                    long lost = g.Sum(x => x.TotalLost);
                    double upSec = g.Sum(x => x.UptimeSeconds);
                    double downSec = g.Sum(x => x.DowntimeSeconds);
                    double latSum = g.Sum(x => x.LatencySumMs);
                    long latCount = g.Sum(x => x.LatencySamples);
                    double jitSum = g.Sum(x => x.JitterSumMs);
                    double maxRtt = g.Where(x => x.MaxLatencyMs >= 0).Select(x => x.MaxLatencyMs).DefaultIfEmpty(0).Max();
                    var lastLossRec = g
                        .Where(x => x.TotalLost > 0 && !string.Equals(x.LastLossTimestamp, "None", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(x => x.LastLossTimestamp)
                        .FirstOrDefault();

                    return new NetworkHostPeriodRow
                    {
                        Host = latestMeta.Host,
                        Category = latestMeta.Category,
                        Description = latestMeta.Description,
                        DaysRecorded = g.Select(x => x.Date).Distinct().Count(),
                        TotalSent = sent,
                        TotalReceived = recv,
                        TotalLost = lost,
                        UptimeSeconds = upSec,
                        DowntimeSeconds = downSec,
                        AvgLatencyMs = latCount > 0 ? Math.Round(latSum / latCount, 1) : 0,
                        MaxLatencyMs = maxRtt,
                        AvgJitterMs = latCount > 0 ? Math.Round(jitSum / latCount, 1) : 0,
                        OutageCount = g.Sum(x => x.OutageCount),
                        LastLossTimestamp = lastLossRec?.LastLossTimestamp ?? "None",
                        LastLossReason = lastLossRec?.LastLossReason ?? "None"
                    };
                })
                .OrderByDescending(r => r.DowntimeSeconds)
                .ThenByDescending(r => r.TotalLost)
                .ThenBy(r => r.UptimePercent)
                .ThenBy(r => r.Host)
                .ToList();

        var allWindowRows = AggregateByHost(allMatchingWindow);
        var typeBreakdowns = MachineTypeHealthSummary.BuildFromPeriodRows(allWindowRows);

        var matching = hasCategoryFilter
            ? allMatchingWindow.Where(r => string.Equals(r.Category, categoryFilter!.Trim(), StringComparison.OrdinalIgnoreCase)).ToList()
            : allMatchingWindow;

        var rows = hasCategoryFilter ? AggregateByHost(matching) : allWindowRows;

        var dailyTrends = matching
            .GroupBy(r => r.Date)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                double dayUp = g.Sum(x => x.UptimeSeconds);
                double dayDown = g.Sum(x => x.DowntimeSeconds);
                double dayDur = dayUp + dayDown;
                double daySla = dayDur > 0.1 ? Math.Round((dayUp * 100.0) / dayDur, 2) : 100.0;
                string shortDate = g.Key.Length == 10 ? g.Key.Substring(5) : g.Key;
                return new DailyNetworkTrendPoint
                {
                    Date = g.Key,
                    ShortLabel = shortDate,
                    SlaPercent = daySla,
                    OfflineSeconds = dayDown,
                    TotalDrops = g.Sum(x => x.TotalLost),
                    TotalOutages = g.Sum(x => x.OutageCount),
                    HostCount = g.Select(x => x.Host).Distinct(StringComparer.OrdinalIgnoreCase).Count()
                };
            })
            .ToList();

        var filteredIncidents = (allIncidents ?? Array.Empty<NetworkMonitorIncident>())
            .Where(i =>
            {
                if (hasCategoryFilter && !string.Equals(i.Category, categoryFilter!.Trim(), StringComparison.OrdinalIgnoreCase))
                    return false;
                if (i.Timestamp.Length >= 10)
                {
                    string incDate = i.Timestamp.Substring(0, 10);
                    return string.CompareOrdinal(incDate, startKey) >= 0 && string.CompareOrdinal(incDate, endKey) <= 0;
                }
                return false;
            })
            .Take(200)
            .ToList();

        double totalUp = rows.Sum(r => r.UptimeSeconds);
        double totalDown = rows.Sum(r => r.DowntimeSeconds);
        double overallSla = rows.Count > 0 && (totalUp + totalDown) > 0.1
            ? Math.Round((totalUp * 100.0) / (totalUp + totalDown), 2)
            : 100.0;
        var rowsWithRtt = rows.Where(r => r.TotalReceived > 0).ToList();
        double avgRtt = rowsWithRtt.Count > 0 ? Math.Round(rowsWithRtt.Average(r => r.AvgLatencyMs), 1) : 0;
        double peakRtt = rowsWithRtt.Count > 0 ? rowsWithRtt.Max(r => r.MaxLatencyMs) : 0;

        var worst = rows.FirstOrDefault(r => r.TotalLost > 0);
        string worstText = worst != null
            ? $"{worst.Host} (Offline {worst.TotalDowntimeDisplay}, SLA {worst.UptimeSlaDisplay})"
            : (rows.Count > 0 ? "100% Online (Zero Offline Time)" : "No historical telemetry recorded yet");

        return new NetworkPeriodReportSummary
        {
            Period = period,
            PeriodTitle = hasCategoryFilter ? $"{title} — {categoryFilter}" : title,
            DateRangeDisplay = startKey == endKey ? startKey : $"{startKey} → {endKey}",
            StartDate = startKey,
            EndDate = endKey,
            CategoryFilter = hasCategoryFilter ? categoryFilter : "All",
            HasData = rows.Count > 0,
            HostCount = rows.Count,
            TotalSamples = rows.Sum(r => r.TotalSent),
            TotalLostPackets = rows.Sum(r => r.TotalLost),
            TotalOutages = rows.Sum(r => r.OutageCount),
            OverallSlaPercent = overallSla,
            TotalUptimeSeconds = totalUp,
            TotalDowntimeSeconds = totalDown,
            OverallAvgRttMs = avgRtt,
            PeakLatencyMs = peakRtt,
            WorstHostSummary = worstText,
            HostRows = rows,
            Incidents = filteredIncidents,
            TypeBreakdowns = typeBreakdowns,
            DailyTrends = dailyTrends
        };
    }

    public static string FormatReportCsv(NetworkPeriodReportSummary report)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# SVLL 24/7 Office Network Report,{report.PeriodTitle},{report.DateRangeDisplay},OverallSLA={report.OverallSlaPercent:0.00}%,TotalSamples={report.TotalSamples},LostPackets={report.TotalLostPackets},Outages={report.TotalOutages}");
        sb.AppendLine("Host,Category,Description,DaysRecorded,SamplesSent,SamplesReceived,SamplesLost,PacketLossPct,UptimeSLA_Pct,TotalUptime,TotalDowntime,AvgRttMs,MaxRttMs,AvgJitterMs,OutageCount,LastLossTimestamp,LastLossReason");
        foreach (var r in report.HostRows)
        {
            sb.AppendLine($"\"{r.Host}\",\"{r.Category}\",\"{r.Description}\",{r.DaysRecorded},{r.TotalSent},{r.TotalReceived},{r.TotalLost},{r.PacketLossPercent:0.##},{r.UptimePercent:0.##},\"{r.TotalUptimeDisplay}\",\"{r.TotalDowntimeDisplay}\",{r.AvgLatencyMs:0.#},{r.MaxLatencyMs:0},{r.AvgJitterMs:0.#},{r.OutageCount},\"{r.LastLossTimestamp}\",\"{r.LastLossReason}\"");
        }
        if (report.Incidents.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("# Packet Loss & Outage Incident Timeline");
            sb.AppendLine("StartTimestamp,RecoveryTimestamp,Duration,Host,Category,EventType,DropsInEvent,Reason");
            foreach (var inc in report.Incidents)
            {
                sb.AppendLine($"\"{inc.Timestamp}\",\"{inc.RecoveryTimestamp}\",\"{inc.DurationDisplay}\",\"{inc.Host}\",\"{inc.Category}\",\"{inc.EventType}\",{inc.DropsInEvent},\"{inc.Reason}\"");
            }
        }
        return sb.ToString();
    }

    public static string FormatReportHtml(NetworkPeriodReportSummary report)
    {
        static string E(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");
        var rowsHtml = new StringBuilder();
        foreach (var r in report.HostRows)
        {
            string slaClass = r.UptimePercent >= 99.5 ? "ok" : (r.UptimePercent >= 95.0 ? "warn" : "bad");
            rowsHtml.AppendLine($"<tr><td><strong>{E(r.Host)}</strong></td><td>{E(r.Category)}</td><td>{E(r.Description)}</td><td>{r.DaysRecorded}</td><td>{r.TotalSent}</td><td>{r.TotalLost} ({r.PacketLossPercent:0.0}%)</td><td class='{slaClass}'><strong>{r.UptimePercent:0.00}%</strong></td><td>{E(r.TotalUptimeDisplay)}</td><td>{E(r.TotalDowntimeDisplay)}</td><td>{r.AvgLatencyMs:0.#} ms / {r.MaxLatencyMs:0} ms</td><td>{r.AvgJitterMs:0.0} ms</td><td>{r.OutageCount}</td><td>{E(r.LastLossTimestamp)}</td></tr>");
        }

        var incHtml = new StringBuilder();
        foreach (var inc in report.Incidents)
        {
            incHtml.AppendLine($"<tr><td>{E(inc.Timestamp)}</td><td>{E(inc.RecoveryTimestamp)}</td><td>{E(inc.DurationDisplay)}</td><td><strong>{E(inc.Host)}</strong></td><td>{E(inc.EventType)}</td><td>{inc.DropsInEvent}</td><td>{E(inc.Reason)}</td></tr>");
        }

        return $@"<!DOCTYPE html>
<html lang='en'>
<head>
<meta charset='utf-8'/>
<title>SVLL 24/7 Network Report - {E(report.PeriodTitle)}</title>
<style>
  body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f3f6fa; color: #0f172a; margin: 28px; }}
  .wrap {{ max-width: 1260px; margin: 0 auto; background: #fff; border: 1px solid #cbd5e1; border-radius: 12px; padding: 24px; }}
  h1 {{ margin: 0 0 6px; font-size: 22px; color: #1d4ed8; }}
  .sub {{ color: #475569; margin-bottom: 18px; font-size: 13px; }}
  .kpis {{ display: grid; grid-template-columns: repeat(5, 1fr); gap: 12px; margin-bottom: 20px; }}
  .kpi {{ background: #f8fafc; border: 1px solid #cbd5e1; border-radius: 10px; padding: 12px; }}
  .kpi .lbl {{ font-size: 11px; font-weight: 700; color: #475569; text-transform: uppercase; }}
  .kpi .val {{ font-size: 20px; font-weight: 800; margin-top: 4px; }}
  table {{ width: 100%; border-collapse: collapse; margin-top: 10px; font-size: 12px; }}
  th, td {{ border-bottom: 1px solid #e2e8f0; padding: 8px 10px; text-align: left; }}
  th {{ background: #f1f5f9; color: #0f172a; font-weight: 700; }}
  .ok {{ color: #15803d; }} .warn {{ color: #b45309; }} .bad {{ color: #b91c1c; }}
</style>
</head>
<body>
<div class='wrap'>
  <h1>SVLL IT Workstation — {E(report.PeriodTitle)}</h1>
  <div class='sub'>Reporting Window: <strong>{E(report.DateRangeDisplay)}</strong> &nbsp;|&nbsp; Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} &nbsp;|&nbsp; Peak RTT: {report.PeakLatencyMs:0} ms</div>
  <div class='kpis'>
    <div class='kpi'><div class='lbl'>Monitored Nodes</div><div class='val'>{report.HostCount}</div></div>
    <div class='kpi'><div class='lbl'>Period SLA %</div><div class='val ok'>{report.OverallSlaPercent:0.00}%</div></div>
    <div class='kpi'><div class='lbl'>Uptime / Downtime</div><div class='val'>{E(report.TotalUptimeDisplay)} / {E(report.TotalDowntimeDisplay)}</div></div>
    <div class='kpi'><div class='lbl'>Packet Drops / Outages</div><div class='val bad'>{report.TotalLostPackets} drops ({report.TotalOutages})</div></div>
    <div class='kpi'><div class='lbl'>Avg RTT</div><div class='val'>{report.OverallAvgRttMs:0.#} ms</div></div>
  </div>
  <h3>Per-Host Network Availability & Latency Breakdown</h3>
  <table>
    <thead><tr><th>Host</th><th>Category</th><th>Description</th><th>Days</th><th>Samples</th><th>Lost</th><th>SLA %</th><th>Uptime</th><th>Downtime</th><th>Avg/Max RTT</th><th>Jitter</th><th>Outages</th><th>Last Drop</th></tr></thead>
    <tbody>{(rowsHtml.Length > 0 ? rowsHtml.ToString() : "<tr><td colspan='13'>No historical data captured in this date range yet. Keep the 24/7 Monitor active to accumulate daily history.</td></tr>")}</tbody>
  </table>
  <h3>Packet Loss & Outage Incidents</h3>
  <table>
    <thead><tr><th>Started</th><th>Recovered</th><th>Duration</th><th>Host</th><th>Event</th><th>Drops</th><th>Reason</th></tr></thead>
    <tbody>{(incHtml.Length > 0 ? incHtml.ToString() : "<tr><td colspan='7'>Zero outage incidents logged in this period.</td></tr>")}</tbody>
  </table>
</div>
</body>
</html>";
    }
}
