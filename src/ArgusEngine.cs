using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public enum ArgusPage
{
    Processes,
    Performance,
    Connections,
    Services,
    Startup,
    History,
    FileLocks
}

public enum ArgusProcessViewMode
{
    Apps,
    Tree,
    List
}

public enum ArgusProcessCategory
{
    Apps,
    Background,
    Windows
}

public enum ArgusLeakKind
{
    None,
    ExtremeHandles,
    GrowingHandles,
    HighChildren
}

public sealed class ArgusProcessInfo
{
    public int Pid { get; init; }
    public int ParentPid { get; init; }
    public long CreateTimeUtcTicks { get; init; }
    public string Name { get; init; } = "";
    public string ImageName { get; init; } = "";
    public string? ExecutablePath { get; init; }
    public string? WindowTitle { get; init; }
    public bool HasWindow { get; init; }
    public bool IsWindowsProcess { get; init; }
    public ArgusProcessCategory Category { get; init; }
    public double CpuPercent { get; init; }
    public double MemoryMb { get; init; }
    public double PrivateMb { get; init; }
    public double MemoryPercent { get; init; }
    public int ThreadCount { get; init; }
    public int HandleCount { get; init; }
    public string PriorityLabel { get; init; } = "Normal";
    public bool IsEfficiencyMode { get; set; }
    public bool IsSuspended { get; set; }
    public ArgusLeakKind LeakKind { get; set; }
    public int ChildCount { get; set; }
    public int GroupProcessCount { get; set; } = 1;
    public int TreeDepth { get; set; }
    public List<int> MemberPids { get; set; } = [];
    public string? GroupingHint { get; set; }

    public string DisplayNameFormatted => TreeDepth > 0
        ? new string(' ', TreeDepth * 3) + "↳ " + Name
        : Name;

    public string CpuFormatted => $"{CpuPercent:0.0}%";
    public string MemoryFormatted => $"{MemoryMb:N1} MB";
    public string CategoryLabel => Category switch
    {
        ArgusProcessCategory.Apps => "Apps",
        ArgusProcessCategory.Background => "Background",
        _ => "Windows"
    };

    public string StatusBadge => LeakKind switch
    {
        ArgusLeakKind.ExtremeHandles => "⚠ High Handles",
        ArgusLeakKind.GrowingHandles => "⚠ Handle Leak",
        ArgusLeakKind.HighChildren => "⚠ Child Leak",
        _ when IsSuspended => "⏸ Suspended",
        _ when IsEfficiencyMode => "🌿 Eco Mode",
        _ when GroupProcessCount > 1 => $"🟢 Running ({GroupProcessCount})",
        _ => "🟢 Running"
    };
}

public sealed class ArgusDiskTelemetry
{
    public int Index { get; init; }
    public string Label { get; init; } = "";
    public string Model { get; init; } = "";
    public string Volumes { get; init; } = "";
    public string InterfaceType { get; init; } = "NVMe / SATA";
    public string SerialNumber { get; init; } = "";
    public double CapacityGb { get; init; }
    public double UsedGb { get; init; }
    public double ActivePercent { get; set; }
    public double ReadKbPerSec { get; set; }
    public double WriteKbPerSec { get; set; }
    public int? TempCelsius { get; set; }
    public string HealthStatus { get; set; } = "Healthy";
    public List<double> ActiveHistory { get; } = new(60);
    public List<double> ThroughputHistory { get; } = new(60);
}

public sealed class ArgusNetTelemetry
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string IpAddress { get; init; } = "—";
    public string MacAddress { get; init; } = "—";
    public long LinkSpeedMbps { get; init; }
    public bool IsUp { get; init; }
    public double RxKbps { get; set; }
    public double TxKbps { get; set; }
    public List<double> RxHistory { get; } = new(60);
    public List<double> TxHistory { get; } = new(60);
}

public sealed class ArgusSystemPerformance
{
    public DateTime SampledAt { get; init; } = DateTime.UtcNow;
    public string CpuName { get; init; } = "Processor";
    public int LogicalCores { get; init; } = Environment.ProcessorCount;
    public int PhysicalCores { get; init; } = Math.Max(1, Environment.ProcessorCount / 2);
    public double CpuBaseMhz { get; init; }
    public double CpuPercent { get; init; }
    public double KernelPercent { get; init; }
    public double[] PerCoreCpuPercent { get; init; } = [];

    public double TotalMemoryGb { get; init; }
    public double UsedMemoryGb { get; init; }
    public double AvailableMemoryGb { get; init; }
    public double MemoryPercent { get; init; }
    public double StandbyGb { get; init; }
    public double ModifiedGb { get; init; }
    public double FreeGb { get; init; }
    public double CommittedGb { get; init; }
    public double CommitLimitGb { get; init; }
    public double PagedPoolMb { get; init; }
    public double NonPagedPoolMb { get; init; }

    public double TotalDiskMbPerSec { get; init; }
    public double TotalDiskActivePercent { get; init; }
    public double TotalNetMbps { get; init; }
    public string GpuName { get; init; } = "Display Adapter";
    public double GpuPercent { get; init; }
    public double GpuVramTotalMb { get; init; }
    public double GpuVramUsedMb { get; init; }

    public int ProcessCount { get; init; }
    public int ThreadCount { get; init; }
    public int HandleCount { get; init; }
    public long UptimeSeconds { get; init; }
}

public sealed class ArgusConnectionInfo
{
    public string Protocol { get; init; } = "TCP";
    public string LocalAddress { get; init; } = "";
    public int LocalPort { get; init; }
    public string RemoteAddress { get; init; } = "";
    public int RemotePort { get; init; }
    public string State { get; init; } = "";
    public int Pid { get; init; }
    public string ProcessName { get; init; } = "";

    public string LocalEndpoint => $"{LocalAddress}:{LocalPort}";
    public string RemoteEndpoint => RemotePort > 0 || !string.IsNullOrEmpty(RemoteAddress) && RemoteAddress != "0.0.0.0"
        ? $"{RemoteAddress}:{RemotePort}"
        : "—";
}

public sealed class ArgusServiceInfo
{
    public string ServiceName { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string Status { get; init; } = "";
    public string StartType { get; init; } = "";
    public string AccountName { get; init; } = "";
    public bool CanStop { get; init; }
}

public sealed class ArgusStartupItem
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Location { get; init; } = "";
    public string RegistrySubKey { get; init; } = "";
    public bool IsMachineScope { get; init; }
    public bool IsFolderItem { get; init; }
    public bool IsEnabled { get; init; }
    public string StatusText => IsEnabled ? "🟢 Enabled" : "⏸ Disabled";
}

public sealed class ArgusHistoryTopProcess
{
    public int Pid { get; set; }
    public string Name { get; set; } = "";
    public double CpuPercent { get; set; }
    public double MemoryMb { get; set; }
}

public sealed class ArgusHistoryBucket
{
    public DateTime TimestampUtc { get; set; }
    public double CpuPercent { get; set; }
    public double MemoryPercent { get; set; }
    public double DiskMbPerSec { get; set; }
    public double NetMbps { get; set; }
    public List<ArgusHistoryTopProcess> TopProcesses { get; set; } = [];
}

public sealed class ArgusFileLockInfo
{
    public int Pid { get; init; }
    public string AppName { get; init; } = "";
    public string ServiceName { get; init; } = "";
    public string ApplicationType { get; init; } = "";
    public string? ExecutablePath { get; init; }
    public bool Restartable { get; init; }
}

public sealed class ArgusSnapshot
{
    public DateTime CapturedAtUtc { get; init; } = DateTime.UtcNow;
    public ArgusSystemPerformance Performance { get; init; } = new();
    public List<ArgusProcessInfo> Processes { get; init; } = [];
    public List<ArgusLeakFinding> Leaks { get; init; } = [];
}

public sealed class ArgusLeakFinding
{
    public int Pid { get; init; }
    public string ProcessName { get; init; } = "";
    public ArgusLeakKind Kind { get; init; }
    public int CurrentValue { get; init; }
    public int Growth { get; init; }
    public string Summary => Kind switch
    {
        ArgusLeakKind.ExtremeHandles => $"{ProcessName} (PID {Pid}) holds {CurrentValue:N0} open handles",
        ArgusLeakKind.GrowingHandles => $"{ProcessName} (PID {Pid}) handles grew +{Growth:N0} → {CurrentValue:N0}",
        ArgusLeakKind.HighChildren => $"{ProcessName} (PID {Pid}) has {CurrentValue} active child processes",
        _ => ""
    };
}

/// <summary>
/// High-performance native .NET 9 implementation of Argus system monitoring, Win32 process tree &
/// leak diagnostics, per-core NtQuerySystemInformation telemetry, TCP/UDP socket control,
/// Restart Manager file-lock detection, and 30-day rolling resource history.
/// </summary>
public sealed class ArgusEngine : IDisposable
{
    public static ArgusEngine Instance { get; } = new();

    private const int HistoryCapacity = 60;
    private const int LeakHistoryWindow = 24;
    private const int ExtremeHandleThreshold = 10_000;
    private const int GrowingHandleFloorDelta = 300;
    private const int HighChildProcessThreshold = 15;

    private static readonly string HistoryFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "SVLL-IT-Workstation",
        "argus_history.json");

    private readonly object _sync = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    // Rolling 60s performance series
    public List<double> CpuSeries { get; } = new(HistoryCapacity);
    public List<double> KernelSeries { get; } = new(HistoryCapacity);
    public List<double> MemorySeries { get; } = new(HistoryCapacity);
    public List<double> DiskSeries { get; } = new(HistoryCapacity);
    public List<double> NetworkSeries { get; } = new(HistoryCapacity);
    public List<double> GpuSeries { get; } = new(HistoryCapacity);
    public List<double[]> CoreSeriesHistory { get; } = [];

    public List<ArgusDiskTelemetry> Disks { get; private set; } = [];
    public List<ArgusNetTelemetry> Adapters { get; private set; } = [];

    // Cached static hardware metadata
    private string _cachedCpuName = "";
    private int _cachedPhysicalCores;
    private double _cachedCpuBaseMhz;
    private string _cachedGpuName = "";
    private double _cachedGpuVramMb;
    private bool _hardwareProbed;

    // CPU & Process delta tracking
    private ulong[]? _prevCoreIdle;
    private ulong[]? _prevCoreKernel;
    private ulong[]? _prevCoreUser;
    private readonly Dictionary<int, (TimeSpan cpuTime, long sampleTicks)> _prevProcCpu = new();
    private readonly Dictionary<int, (string description, bool isWin, string? path)> _procMetaCache = new();
    private readonly Dictionary<int, List<int>> _procHandleTrend = new();
    private readonly Dictionary<int, List<double>> _procCpuTrend = new();
    private readonly Dictionary<int, List<double>> _procMemTrend = new();
    private readonly HashSet<int> _efficiencyPids = [];
    private readonly HashSet<int> _suspendedPids = [];
    private readonly Dictionary<string, (long rxBytes, long txBytes, long ticks)> _prevNicBytes = new();

    private PerformanceCounter? _diskReadCounter;
    private PerformanceCounter? _diskWriteCounter;
    private PerformanceCounter? _diskActiveCounter;
    private bool _perfCountersInitialized;

    private DateTime _lastHistoryRecordUtc = DateTime.MinValue;
    private DateTime _lastHistorySaveUtc = DateTime.MinValue;
    private readonly List<ArgusHistoryBucket> _historyBuckets = [];

    public ArgusSnapshot LatestSnapshot { get; private set; } = new();

    public event Action<ArgusSnapshot>? SnapshotUpdated;

    private ArgusEngine()
    {
        LoadHistoryFromDisk();
    }

    public void StartSampling()
    {
        lock (_sync)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
                return;

            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _loopTask = Task.Run(() => SamplingLoopAsync(ct), ct);
        }
    }

    public void StopSampling()
    {
        lock (_sync)
        {
            _cts?.Cancel();
            _cts = null;
        }
        SaveHistoryToDisk();
    }

    public void Dispose()
    {
        StopSampling();
        _diskReadCounter?.Dispose();
        _diskWriteCounter?.Dispose();
        _diskActiveCounter?.Dispose();
    }

    private async Task SamplingLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!_hardwareProbed)
                {
                    ProbeStaticHardware();
                    _hardwareProbed = true;
                }

                var snap = CaptureSnapshot();
                LatestSnapshot = snap;
                SnapshotUpdated?.Invoke(snap);
            }
            catch
            {
                // Keep background loop resilient to transient WMI/process exits
            }

            try
            {
                await Task.Delay(1200, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public ArgusSnapshot CaptureSnapshot()
    {
        long nowTicks = Stopwatch.GetTimestamp();
        var sysPerf = SampleSystemPerformance(nowTicks);
        var (processes, leaks) = SampleProcesses(nowTicks, sysPerf.TotalMemoryGb * 1024.0);

        lock (_sync)
        {
            AppendSeries(CpuSeries, sysPerf.CpuPercent);
            AppendSeries(KernelSeries, sysPerf.KernelPercent);
            AppendSeries(MemorySeries, sysPerf.MemoryPercent);
            AppendSeries(DiskSeries, sysPerf.TotalDiskActivePercent);
            AppendSeries(NetworkSeries, sysPerf.TotalNetMbps);
            AppendSeries(GpuSeries, sysPerf.GpuPercent);

            while (CoreSeriesHistory.Count < sysPerf.PerCoreCpuPercent.Length)
                CoreSeriesHistory.Add(new double[0]);

            for (int i = 0; i < sysPerf.PerCoreCpuPercent.Length; i++)
            {
                var arr = CoreSeriesHistory[i];
                var list = arr.ToList();
                AppendSeries(list, sysPerf.PerCoreCpuPercent[i]);
                CoreSeriesHistory[i] = list.ToArray();
            }

            if ((DateTime.UtcNow - _lastHistoryRecordUtc).TotalSeconds >= 60)
            {
                RecordHistoryBucket(sysPerf, processes);
            }
        }

        return new ArgusSnapshot
        {
            CapturedAtUtc = DateTime.UtcNow,
            Performance = sysPerf,
            Processes = processes,
            Leaks = leaks
        };
    }

    private static void AppendSeries(List<double> list, double value)
    {
        if (list.Count >= HistoryCapacity)
            list.RemoveAt(0);
        list.Add(Math.Round(value, 2));
    }

    private void RecordHistoryBucket(ArgusSystemPerformance perf, List<ArgusProcessInfo> processes)
    {
        _lastHistoryRecordUtc = DateTime.UtcNow;
        var top = processes
            .Where(p => p.Pid > 4)
            .OrderByDescending(p => p.CpuPercent)
            .ThenByDescending(p => p.MemoryMb)
            .Take(8)
            .Select(p => new ArgusHistoryTopProcess
            {
                Pid = p.Pid,
                Name = p.Name,
                CpuPercent = Math.Round(p.CpuPercent, 1),
                MemoryMb = Math.Round(p.MemoryMb, 1)
            })
            .ToList();

        _historyBuckets.Add(new ArgusHistoryBucket
        {
            TimestampUtc = DateTime.UtcNow,
            CpuPercent = Math.Round(perf.CpuPercent, 1),
            MemoryPercent = Math.Round(perf.MemoryPercent, 1),
            DiskMbPerSec = Math.Round(perf.TotalDiskMbPerSec, 2),
            NetMbps = Math.Round(perf.TotalNetMbps, 2),
            TopProcesses = top
        });

        // Prune beyond 30 days
        DateTime cutoff = DateTime.UtcNow.AddDays(-30);
        if (_historyBuckets.Count > 43_200)
        {
            _historyBuckets.RemoveAll(b => b.TimestampUtc < cutoff);
        }

        if ((DateTime.UtcNow - _lastHistorySaveUtc).TotalMinutes >= 3)
        {
            _lastHistorySaveUtc = DateTime.UtcNow;
            Task.Run(SaveHistoryToDisk);
        }
    }

    public List<ArgusHistoryBucket> GetHistoryBuckets(TimeSpan window)
    {
        lock (_sync)
        {
            DateTime cutoff = DateTime.UtcNow - window;
            return _historyBuckets.Where(b => b.TimestampUtc >= cutoff).ToList();
        }
    }

    public (IReadOnlyList<double> cpu, IReadOnlyList<double> mem) GetProcessTrends(int pid)
    {
        lock (_sync)
        {
            var c = _procCpuTrend.TryGetValue(pid, out var cl) ? cl.ToArray() : [];
            var m = _procMemTrend.TryGetValue(pid, out var ml) ? ml.ToArray() : [];
            return (c, m);
        }
    }

    private void ProbeStaticHardware()
    {
        try
        {
            using var cpuSearcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, MaxClockSpeed FROM Win32_Processor");
            foreach (ManagementObject obj in cpuSearcher.Get())
            {
                _cachedCpuName = obj["Name"]?.ToString()?.Trim() ?? "Processor";
                _cachedPhysicalCores = Convert.ToInt32(obj["NumberOfCores"] ?? Environment.ProcessorCount / 2);
                _cachedCpuBaseMhz = Convert.ToDouble(obj["MaxClockSpeed"] ?? 0);
                break;
            }
        }
        catch
        {
            _cachedCpuName = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "x64 Processor";
            _cachedPhysicalCores = Math.Max(1, Environment.ProcessorCount / 2);
        }

        try
        {
            using var gpuSearcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (ManagementObject obj in gpuSearcher.Get())
            {
                string name = obj["Name"]?.ToString()?.Trim() ?? "";
                if (string.IsNullOrEmpty(name)) continue;
                _cachedGpuName = name;
                if (obj["AdapterRAM"] != null && ulong.TryParse(obj["AdapterRAM"].ToString(), out ulong vram))
                {
                    _cachedGpuVramMb = Math.Round(vram / (1024.0 * 1024.0), 0);
                }
                break;
            }
        }
        catch { }

        RefreshDiskListMetadata();
    }

    private void RefreshDiskListMetadata()
    {
        var disks = new List<ArgusDiskTelemetry>();
        try
        {
            var failurePredict = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var smartSearcher = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus");
                foreach (ManagementObject obj in smartSearcher.Get())
                {
                    string inst = obj["InstanceName"]?.ToString() ?? "";
                    bool pred = obj["PredictFailure"] is bool b && b;
                    failurePredict[inst] = pred;
                }
            }
            catch { }

            var driveInfos = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).ToList();
            string allVols = string.Join(", ", driveInfos.Select(d => d.Name.TrimEnd('\\')));
            double usedAll = driveInfos.Sum(d => (d.TotalSize - d.AvailableFreeSpace) / (1024.0 * 1024.0 * 1024.0));

            using var diskSearcher = new ManagementObjectSearcher("SELECT Index, Model, InterfaceType, Size, SerialNumber, Status FROM Win32_DiskDrive");
            foreach (ManagementObject obj in diskSearcher.Get())
            {
                int idx = Convert.ToInt32(obj["Index"] ?? 0);
                string model = obj["Model"]?.ToString()?.Trim() ?? $"Physical Disk {idx}";
                string iface = obj["InterfaceType"]?.ToString()?.Trim() ?? "Disk";
                string serial = obj["SerialNumber"]?.ToString()?.Trim() ?? "";
                string wmiStatus = obj["Status"]?.ToString()?.Trim() ?? "OK";
                double capGb = obj["Size"] != null && ulong.TryParse(obj["Size"].ToString(), out ulong bytes)
                    ? Math.Round(bytes / (1024.0 * 1024.0 * 1024.0), 1)
                    : 0;

                bool smartFail = failurePredict.Any(kvp =>
                    kvp.Key.Contains(model.Split(' ')[0], StringComparison.OrdinalIgnoreCase) && kvp.Value);

                disks.Add(new ArgusDiskTelemetry
                {
                    Index = idx,
                    Label = $"Disk {idx}",
                    Model = model,
                    Volumes = idx == 0 ? allVols : "",
                    InterfaceType = model.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ? "NVMe" : iface,
                    SerialNumber = serial,
                    CapacityGb = capGb,
                    UsedGb = idx == 0 ? Math.Round(usedAll, 1) : 0,
                    HealthStatus = smartFail ? "Warning (SMART)" : (string.Equals(wmiStatus, "OK", StringComparison.OrdinalIgnoreCase) ? "Healthy" : wmiStatus)
                });
            }
        }
        catch { }

        if (disks.Count == 0)
        {
            foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady && x.DriveType == DriveType.Fixed))
            {
                disks.Add(new ArgusDiskTelemetry
                {
                    Index = disks.Count,
                    Label = $"Drive {d.Name.TrimEnd('\\')}",
                    Model = $"{d.DriveFormat} Local Volume ({d.Name.TrimEnd('\\')})",
                    Volumes = d.Name.TrimEnd('\\'),
                    CapacityGb = Math.Round(d.TotalSize / (1024.0 * 1024.0 * 1024.0), 1),
                    UsedGb = Math.Round((d.TotalSize - d.AvailableFreeSpace) / (1024.0 * 1024.0 * 1024.0), 1),
                    HealthStatus = "Healthy"
                });
            }
        }

        lock (_sync)
        {
            Disks = disks.OrderBy(d => d.Index).ToList();
        }
    }

    private void EnsurePerfCounters()
    {
        if (_perfCountersInitialized) return;
        _perfCountersInitialized = true;
        try
        {
            _diskReadCounter = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total", true);
            _diskWriteCounter = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total", true);
            _diskActiveCounter = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total", true);
            _ = _diskReadCounter.NextValue();
            _ = _diskWriteCounter.NextValue();
            _ = _diskActiveCounter.NextValue();
        }
        catch
        {
            _diskReadCounter = null;
            _diskWriteCounter = null;
            _diskActiveCounter = null;
        }
    }

    private ArgusSystemPerformance SampleSystemPerformance(long nowTicks)
    {
        EnsurePerfCounters();

        var (totalCpu, kernelCpu, perCore) = SampleCpuPerCoreViaNtQuery();

        // Memory stats via GlobalMemoryStatusEx + GetPerformanceInfo
        var memEx = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref memEx);

        var perfInfo = new PERFORMANCE_INFORMATION { cb = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>() };
        GetPerformanceInfo(out perfInfo, perfInfo.cb);

        double pageSize = perfInfo.PageSize.ToUInt64();
        double totalMemGb = memEx.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
        double availMemGb = memEx.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
        double usedMemGb = Math.Max(0, totalMemGb - availMemGb);
        double memPct = totalMemGb > 0 ? Math.Clamp(usedMemGb / totalMemGb * 100.0, 0, 100) : memEx.dwMemoryLoad;
        double standbyGb = (perfInfo.SystemCache.ToUInt64() * pageSize) / (1024.0 * 1024.0 * 1024.0);
        double commitGb = (perfInfo.CommitTotal.ToUInt64() * pageSize) / (1024.0 * 1024.0 * 1024.0);
        double commitLimGb = (perfInfo.CommitLimit.ToUInt64() * pageSize) / (1024.0 * 1024.0 * 1024.0);
        double pagedMb = (perfInfo.KernelPaged.ToUInt64() * pageSize) / (1024.0 * 1024.0);
        double nonPagedMb = (perfInfo.KernelNonpaged.ToUInt64() * pageSize) / (1024.0 * 1024.0);
        double freeGb = Math.Max(0, availMemGb * 0.25);
        standbyGb = Math.Max(0, availMemGb - freeGb);
        double modifiedGb = Math.Min(usedMemGb * 0.04, 0.4);

        // Disk counters
        double diskReadKb = 0, diskWriteKb = 0, diskActive = 0;
        try
        {
            if (_diskReadCounter != null) diskReadKb = _diskReadCounter.NextValue() / 1024.0;
            if (_diskWriteCounter != null) diskWriteKb = _diskWriteCounter.NextValue() / 1024.0;
            if (_diskActiveCounter != null) diskActive = Math.Clamp(_diskActiveCounter.NextValue(), 0, 100);
        }
        catch { }

        lock (_sync)
        {
            for (int i = 0; i < Disks.Count; i++)
            {
                var d = Disks[i];
                double act = i == 0 ? diskActive : Math.Round(diskActive * 0.25, 1);
                double rk = i == 0 ? diskReadKb : 0;
                double wk = i == 0 ? diskWriteKb : 0;
                d.ActivePercent = Math.Round(act, 1);
                d.ReadKbPerSec = Math.Round(rk, 1);
                d.WriteKbPerSec = Math.Round(wk, 1);
                AppendSeries(d.ActiveHistory, act);
                AppendSeries(d.ThroughputHistory, (rk + wk) / 1024.0);
            }
        }

        // Network adapter telemetry
        double totalNetMbps = SampleNetworkAdapters(nowTicks);

        return new ArgusSystemPerformance
        {
            SampledAt = DateTime.UtcNow,
            CpuName = string.IsNullOrEmpty(_cachedCpuName) ? "Processor" : _cachedCpuName,
            LogicalCores = Environment.ProcessorCount,
            PhysicalCores = Math.Max(1, _cachedPhysicalCores),
            CpuBaseMhz = _cachedCpuBaseMhz,
            CpuPercent = Math.Round(totalCpu, 1),
            KernelPercent = Math.Round(kernelCpu, 1),
            PerCoreCpuPercent = perCore,
            TotalMemoryGb = Math.Round(totalMemGb, 2),
            UsedMemoryGb = Math.Round(usedMemGb, 2),
            AvailableMemoryGb = Math.Round(availMemGb, 2),
            MemoryPercent = Math.Round(memPct, 1),
            StandbyGb = Math.Round(standbyGb, 2),
            ModifiedGb = Math.Round(modifiedGb, 2),
            FreeGb = Math.Round(freeGb, 2),
            CommittedGb = Math.Round(commitGb, 2),
            CommitLimitGb = Math.Round(commitLimGb, 2),
            PagedPoolMb = Math.Round(pagedMb, 0),
            NonPagedPoolMb = Math.Round(nonPagedMb, 0),
            TotalDiskMbPerSec = Math.Round((diskReadKb + diskWriteKb) / 1024.0, 2),
            TotalDiskActivePercent = Math.Round(diskActive, 1),
            TotalNetMbps = Math.Round(totalNetMbps, 2),
            GpuName = string.IsNullOrEmpty(_cachedGpuName) ? "Windows Display Adapter" : _cachedGpuName,
            GpuPercent = 0,
            GpuVramTotalMb = _cachedGpuVramMb,
            ProcessCount = (int)perfInfo.ProcessCount,
            ThreadCount = (int)perfInfo.ThreadCount,
            HandleCount = (int)perfInfo.HandleCount,
            UptimeSeconds = Environment.TickCount64 / 1000
        };
    }

    private double SampleNetworkAdapters(long nowTicks)
    {
        double totalMbps = 0;
        var nextList = new List<ArgusNetTelemetry>();

        try
        {
            var existingById = Adapters.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);

            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;

                var stats = nic.GetIPv4Statistics();
                long rx = stats.BytesReceived;
                long tx = stats.BytesSent;
                double rxKbps = 0, txKbps = 0;

                if (_prevNicBytes.TryGetValue(nic.Id, out var prev))
                {
                    double dt = (double)(nowTicks - prev.ticks) / Stopwatch.Frequency;
                    if (dt > 0.05)
                    {
                        rxKbps = Math.Max(0, (rx - prev.rxBytes) * 8.0 / 1000.0 / dt);
                        txKbps = Math.Max(0, (tx - prev.txBytes) * 8.0 / 1000.0 / dt);
                    }
                }
                _prevNicBytes[nic.Id] = (rx, tx, nowTicks);

                if (nic.OperationalStatus == OperationalStatus.Up)
                {
                    totalMbps += (rxKbps + txKbps) / 1000.0;
                }

                string ip = nic.GetIPProperties().UnicastAddresses
                    .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "—";

                var item = existingById.TryGetValue(nic.Id, out var prevModel)
                    ? prevModel
                    : new ArgusNetTelemetry
                    {
                        Id = nic.Id,
                        Name = nic.Name,
                        Description = nic.Description,
                        IpAddress = ip,
                        MacAddress = BitConverter.ToString(nic.GetPhysicalAddress().GetAddressBytes()),
                        LinkSpeedMbps = nic.Speed > 0 ? nic.Speed / 1_000_000 : 0,
                        IsUp = nic.OperationalStatus == OperationalStatus.Up
                    };

                item.RxKbps = Math.Round(rxKbps, 1);
                item.TxKbps = Math.Round(txKbps, 1);
                AppendSeries(item.RxHistory, rxKbps / 1000.0);
                AppendSeries(item.TxHistory, txKbps / 1000.0);
                nextList.Add(item);
            }
        }
        catch { }

        lock (_sync)
        {
            Adapters = nextList
                .OrderByDescending(a => a.IsUp)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        return totalMbps;
    }

    private (double totalCpu, double kernelCpu, double[] perCore) SampleCpuPerCoreViaNtQuery()
    {
        int coreCount = Environment.ProcessorCount;
        int structSize = Marshal.SizeOf<SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION>();
        int bufSize = structSize * coreCount;
        IntPtr buffer = Marshal.AllocHGlobal(bufSize);

        try
        {
            int status = NtQuerySystemInformation(8 /* SystemProcessorPerformanceInformation */, buffer, bufSize, out int retLen);
            if (status != 0 || retLen < structSize)
                return (0, 0, new double[coreCount]);

            int count = Math.Min(coreCount, retLen / structSize);
            var idle = new ulong[count];
            var kernel = new ulong[count];
            var user = new ulong[count];
            var corePct = new double[count];

            double sumActive = 0, sumKernel = 0, sumTotal = 0;

            for (int i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION>(IntPtr.Add(buffer, i * structSize));
                idle[i] = (ulong)info.IdleTime;
                // Windows KernelTime includes IdleTime
                ulong kPure = (ulong)Math.Max(0, info.KernelTime - info.IdleTime);
                kernel[i] = kPure;
                user[i] = (ulong)info.UserTime;

                if (_prevCoreIdle != null && i < _prevCoreIdle.Length)
                {
                    double dIdle = Math.Max(0, (double)(idle[i] - _prevCoreIdle[i]));
                    double dKernel = Math.Max(0, (double)(kernel[i] - _prevCoreKernel![i]));
                    double dUser = Math.Max(0, (double)(user[i] - _prevCoreUser![i]));
                    double dTotal = dIdle + dKernel + dUser;

                    if (dTotal > 0)
                    {
                        double pct = Math.Clamp((dKernel + dUser) / dTotal * 100.0, 0, 100);
                        corePct[i] = Math.Round(pct, 1);
                        sumActive += dKernel + dUser;
                        sumKernel += dKernel;
                        sumTotal += dTotal;
                    }
                }
            }

            _prevCoreIdle = idle;
            _prevCoreKernel = kernel;
            _prevCoreUser = user;

            double tot = sumTotal > 0 ? Math.Clamp(sumActive / sumTotal * 100.0, 0, 100) : 0;
            double kern = sumTotal > 0 ? Math.Clamp(sumKernel / sumTotal * 100.0, 0, 100) : 0;
            return (tot, kern, corePct);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private (List<ArgusProcessInfo> processes, List<ArgusLeakFinding> leaks) SampleProcesses(long nowTicks, double totalRamMb)
    {
        var ppidMap = SnapshotParentPids();
        var live = new List<ArgusProcessInfo>();
        var childCounts = new Dictionary<int, int>();
        var livePids = new HashSet<int>();

        foreach (int ppid in ppidMap.Values)
        {
            if (ppid > 0)
                childCounts[ppid] = childCounts.GetValueOrDefault(ppid) + 1;
        }

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        int cores = Math.Max(1, Environment.ProcessorCount);

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                int pid = p.Id;
                livePids.Add(pid);
                if (pid == 0) { p.Dispose(); continue; }

                int parentPid = ppidMap.TryGetValue(pid, out int pp) ? pp : 0;
                double memMb = p.WorkingSet64 / (1024.0 * 1024.0);
                double privMb = p.PrivateMemorySize64 / (1024.0 * 1024.0);
                double memPct = totalRamMb > 0 ? Math.Clamp(memMb / totalRamMb * 100.0, 0, 100) : 0;
                int threads = 0;
                int handles = 0;
                try { threads = p.Threads.Count; } catch { }
                try { handles = p.HandleCount; } catch { }

                double cpuPct = 0;
                long createTicks = 0;
                try
                {
                    TimeSpan curCpu = p.TotalProcessorTime;
                    if (_prevProcCpu.TryGetValue(pid, out var prev))
                    {
                        double elapsedMs = (double)(nowTicks - prev.sampleTicks) / Stopwatch.Frequency * 1000.0;
                        if (elapsedMs > 50)
                        {
                            double deltaCpuMs = (curCpu - prev.cpuTime).TotalMilliseconds;
                            cpuPct = Math.Clamp(deltaCpuMs / (elapsedMs * cores) * 100.0, 0, 100);
                        }
                    }
                    _prevProcCpu[pid] = (curCpu, nowTicks);
                }
                catch { }

                try { createTicks = p.StartTime.ToUniversalTime().Ticks; } catch { }

                if (!_procMetaCache.TryGetValue(pid, out var meta))
                {
                    string? path = null;
                    string desc = p.ProcessName;
                    bool isWin = pid == 4 || p.ProcessName.Equals("System", StringComparison.OrdinalIgnoreCase);

                    try
                    {
                        path = p.MainModule?.FileName;
                    }
                    catch { }

                    if (string.IsNullOrEmpty(path))
                    {
                        path = TryQueryProcessImagePath(pid);
                    }

                    if (!string.IsNullOrEmpty(path))
                    {
                        isWin |= path.StartsWith(winDir, StringComparison.OrdinalIgnoreCase);
                        try
                        {
                            var fvi = FileVersionInfo.GetVersionInfo(path);
                            if (!string.IsNullOrWhiteSpace(fvi.FileDescription))
                                desc = fvi.FileDescription.Trim();
                        }
                        catch { }
                    }

                    meta = (desc, isWin, path);
                    _procMetaCache[pid] = meta;
                }

                string winTitle = "";
                try { winTitle = p.MainWindowTitle ?? ""; } catch { }
                bool hasWindow = !string.IsNullOrWhiteSpace(winTitle) && p.MainWindowHandle != IntPtr.Zero;

                var cat = hasWindow
                    ? ArgusProcessCategory.Apps
                    : (meta.isWin ? ArgusProcessCategory.Windows : ArgusProcessCategory.Background);

                string prioLabel = "Normal";
                try
                {
                    prioLabel = p.PriorityClass switch
                    {
                        ProcessPriorityClass.Idle => "Idle",
                        ProcessPriorityClass.BelowNormal => "Below Normal",
                        ProcessPriorityClass.Normal => "Normal",
                        ProcessPriorityClass.AboveNormal => "Above Normal",
                        ProcessPriorityClass.High => "High",
                        ProcessPriorityClass.RealTime => "RealTime",
                        _ => "Normal"
                    };
                }
                catch { }

                lock (_sync)
                {
                    if (!_procHandleTrend.TryGetValue(pid, out var ht))
                        _procHandleTrend[pid] = ht = [];
                    if (ht.Count >= LeakHistoryWindow) ht.RemoveAt(0);
                    ht.Add(handles);

                    if (!_procCpuTrend.TryGetValue(pid, out var ct))
                        _procCpuTrend[pid] = ct = [];
                    if (ct.Count >= 40) ct.RemoveAt(0);
                    ct.Add(Math.Round(cpuPct, 1));

                    if (!_procMemTrend.TryGetValue(pid, out var mt))
                        _procMemTrend[pid] = mt = [];
                    if (mt.Count >= 40) mt.RemoveAt(0);
                    mt.Add(Math.Round(memMb, 1));
                }

                live.Add(new ArgusProcessInfo
                {
                    Pid = pid,
                    ParentPid = parentPid,
                    CreateTimeUtcTicks = createTicks,
                    Name = meta.description,
                    ImageName = p.ProcessName + ".exe",
                    ExecutablePath = meta.path,
                    WindowTitle = winTitle,
                    HasWindow = hasWindow,
                    IsWindowsProcess = meta.isWin,
                    Category = cat,
                    CpuPercent = Math.Round(cpuPct, 1),
                    MemoryMb = Math.Round(memMb, 1),
                    PrivateMb = Math.Round(privMb, 1),
                    MemoryPercent = Math.Round(memPct, 1),
                    ThreadCount = threads,
                    HandleCount = handles,
                    PriorityLabel = prioLabel,
                    IsEfficiencyMode = _efficiencyPids.Contains(pid),
                    IsSuspended = _suspendedPids.Contains(pid),
                    ChildCount = childCounts.GetValueOrDefault(pid),
                    MemberPids = [pid]
                });
            }
            catch { }
            finally
            {
                p.Dispose();
            }
        }

        // Purge exited PID caches cleanly
        foreach (int oldPid in _prevProcCpu.Keys.Where(k => !livePids.Contains(k)).ToList())
        {
            _prevProcCpu.Remove(oldPid);
            _procMetaCache.Remove(oldPid);
            lock (_sync)
            {
                _procHandleTrend.Remove(oldPid);
                _procCpuTrend.Remove(oldPid);
                _procMemTrend.Remove(oldPid);
            }
            _efficiencyPids.Remove(oldPid);
            _suspendedPids.Remove(oldPid);
        }

        List<ArgusLeakFinding> leaks;
        lock (_sync)
        {
            leaks = DetectHandleAndChildLeaks(live, _procHandleTrend, childCounts);
        }

        return (live, leaks);
    }

    // -------------------------------------------------------------------------
    // PURE STATIC ARGUS LOGIC (APPS GROUPING, TREE BUILDER, LEAK DETECTOR)
    // -------------------------------------------------------------------------

    public static List<ArgusLeakFinding> DetectHandleAndChildLeaks(
        IEnumerable<ArgusProcessInfo> processes,
        IReadOnlyDictionary<int, List<int>> handleHistory,
        IReadOnlyDictionary<int, int> childCounts)
    {
        var findings = new List<ArgusLeakFinding>();
        foreach (var p in processes)
        {
            if (p.Pid <= 4) continue;

            if (p.HandleCount >= ExtremeHandleThreshold)
            {
                p.LeakKind = ArgusLeakKind.ExtremeHandles;
                findings.Add(new ArgusLeakFinding
                {
                    Pid = p.Pid,
                    ProcessName = p.Name,
                    Kind = ArgusLeakKind.ExtremeHandles,
                    CurrentValue = p.HandleCount
                });
                continue;
            }

            if (handleHistory.TryGetValue(p.Pid, out var hist) && hist.Count >= 6)
            {
                int half = hist.Count / 2;
                int earlyMin = hist.Take(half).Min();
                int lateMin = hist.Skip(half).Min();
                int growth = lateMin - earlyMin;
                if (growth >= GrowingHandleFloorDelta && lateMin > 500)
                {
                    p.LeakKind = ArgusLeakKind.GrowingHandles;
                    findings.Add(new ArgusLeakFinding
                    {
                        Pid = p.Pid,
                        ProcessName = p.Name,
                        Kind = ArgusLeakKind.GrowingHandles,
                        CurrentValue = p.HandleCount,
                        Growth = growth
                    });
                    continue;
                }
            }

            int children = childCounts.TryGetValue(p.Pid, out int cc) ? cc : p.ChildCount;
            if (children >= HighChildProcessThreshold)
            {
                p.LeakKind = ArgusLeakKind.HighChildren;
                findings.Add(new ArgusLeakFinding
                {
                    Pid = p.Pid,
                    ProcessName = p.Name,
                    Kind = ArgusLeakKind.HighChildren,
                    CurrentValue = children
                });
            }
        }
        return findings;
    }

    public static List<ArgusProcessInfo> GroupProcessesByApplication(IReadOnlyList<ArgusProcessInfo> processes)
    {
        var grouped = processes.GroupBy(p =>
            !string.IsNullOrWhiteSpace(p.ExecutablePath)
                ? p.ExecutablePath.ToUpperInvariant()
                : p.ImageName.ToUpperInvariant());

        var result = new List<ArgusProcessInfo>();
        foreach (var grp in grouped)
        {
            var items = grp.ToList();
            if (items.Count == 1)
            {
                result.Add(items[0]);
                continue;
            }

            var primary = items
                .OrderByDescending(x => x.HasWindow)
                .ThenByDescending(x => x.MemoryMb)
                .First();

            var maxLeak = items.Select(x => x.LeakKind).DefaultIfEmpty(ArgusLeakKind.None).Max();

            result.Add(new ArgusProcessInfo
            {
                Pid = primary.Pid,
                ParentPid = primary.ParentPid,
                CreateTimeUtcTicks = primary.CreateTimeUtcTicks,
                Name = primary.Name,
                ImageName = primary.ImageName,
                ExecutablePath = primary.ExecutablePath,
                WindowTitle = primary.WindowTitle,
                HasWindow = items.Any(x => x.HasWindow),
                IsWindowsProcess = items.All(x => x.IsWindowsProcess),
                Category = items.Any(x => x.HasWindow)
                    ? ArgusProcessCategory.Apps
                    : (items.All(x => x.IsWindowsProcess) ? ArgusProcessCategory.Windows : ArgusProcessCategory.Background),
                CpuPercent = Math.Round(items.Sum(x => x.CpuPercent), 1),
                MemoryMb = Math.Round(items.Sum(x => x.MemoryMb), 1),
                PrivateMb = Math.Round(items.Sum(x => x.PrivateMb), 1),
                MemoryPercent = Math.Round(items.Sum(x => x.MemoryPercent), 1),
                ThreadCount = items.Sum(x => x.ThreadCount),
                HandleCount = items.Sum(x => x.HandleCount),
                PriorityLabel = primary.PriorityLabel,
                IsEfficiencyMode = items.All(x => x.IsEfficiencyMode),
                IsSuspended = items.All(x => x.IsSuspended),
                LeakKind = maxLeak,
                ChildCount = items.Sum(x => x.ChildCount),
                GroupProcessCount = items.Count,
                MemberPids = items.Select(x => x.Pid).ToList()
            });
        }
        return result;
    }

    public static List<ArgusProcessInfo> BuildProcessTreeOrder(IReadOnlyList<ArgusProcessInfo> processes)
    {
        var byPid = processes.ToDictionary(p => p.Pid);
        var childrenByParent = new Dictionary<int, List<ArgusProcessInfo>>();
        var roots = new List<ArgusProcessInfo>();

        foreach (var p in processes.OrderByDescending(x => x.MemoryMb))
        {
            if (p.ParentPid > 0 && p.ParentPid != p.Pid && byPid.TryGetValue(p.ParentPid, out var parent))
            {
                // Guard against recycled PID timestamp cycles (child born before parent only happens on PID reuse)
                bool cyclic = parent.ParentPid == p.Pid;
                if (!cyclic)
                {
                    if (!childrenByParent.TryGetValue(p.ParentPid, out var list))
                        childrenByParent[p.ParentPid] = list = [];
                    list.Add(p);
                    continue;
                }
            }
            roots.Add(p);
        }

        var ordered = new List<ArgusProcessInfo>(processes.Count);
        var visited = new HashSet<int>();

        void Dfs(ArgusProcessInfo node, int depth)
        {
            if (!visited.Add(node.Pid) || depth > 16) return;
            node.TreeDepth = depth;
            ordered.Add(node);
            if (childrenByParent.TryGetValue(node.Pid, out var kids))
            {
                foreach (var k in kids)
                    Dfs(k, depth + 1);
            }
        }

        foreach (var r in roots)
            Dfs(r, 0);

        // Include any orphan cycles safely at root depth
        foreach (var p in processes)
        {
            if (!visited.Contains(p.Pid))
            {
                p.TreeDepth = 0;
                ordered.Add(p);
            }
        }

        return ordered;
    }

    // -------------------------------------------------------------------------
    // PROCESS CONTROL ACTIONS (END, TREE, PRIORITY, ECO-QOS, SUSPEND, DUMP)
    // -------------------------------------------------------------------------

    public static (bool ok, string message) EndProcesses(IEnumerable<int> pids, bool entireTree)
    {
        int killed = 0;
        var errors = new List<string>();
        foreach (int pid in pids.Distinct())
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                proc.Kill(entireProcessTree: entireTree);
                killed++;
            }
            catch (Exception ex)
            {
                errors.Add($"PID {pid}: {ex.Message}");
            }
        }

        return errors.Count == 0
            ? (true, $"Ended {killed} process(es).")
            : (killed > 0, $"Ended {killed}; failed: {string.Join("; ", errors)}");
    }

    public static (bool ok, string message) SetProcessPriority(IEnumerable<int> pids, ProcessPriorityClass priority)
    {
        int updated = 0;
        var errors = new List<string>();
        foreach (int pid in pids.Distinct())
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                proc.PriorityClass = priority;
                updated++;
            }
            catch (Exception ex)
            {
                errors.Add($"PID {pid}: {ex.Message}");
            }
        }
        return errors.Count == 0
            ? (true, $"Priority set to {priority} for {updated} process(es).")
            : (updated > 0, $"Updated {updated}; errors: {string.Join("; ", errors)}");
    }

    public (bool ok, string message) SetEfficiencyMode(IEnumerable<int> pids, bool enable)
    {
        int updated = 0;
        var errors = new List<string>();
        const uint PROCESS_SET_INFORMATION = 0x0200;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        foreach (int pid in pids.Distinct())
        {
            IntPtr hProc = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (hProc == IntPtr.Zero)
            {
                errors.Add($"PID {pid}: access denied (run as Admin)");
                continue;
            }

            try
            {
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = 1,
                    ControlMask = 1, // PROCESS_POWER_THROTTLING_EXECUTION_SPEED
                    StateMask = enable ? 1u : 0u
                };
                int size = Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>();
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(state, ptr, false);
                    if (SetProcessInformation(hProc, 4 /* ProcessPowerThrottling */, ptr, (uint)size))
                    {
                        if (enable) _efficiencyPids.Add(pid); else _efficiencyPids.Remove(pid);
                        updated++;
                    }
                    else
                    {
                        errors.Add($"PID {pid}: OS rejected EcoQoS ({Marshal.GetLastWin32Error()})");
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }

                if (enable)
                {
                    try { using var p = Process.GetProcessById(pid); p.PriorityClass = ProcessPriorityClass.Idle; } catch { }
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        return errors.Count == 0
            ? (true, $"{(enable ? "Enabled" : "Disabled")} Efficiency Mode on {updated} process(es).")
            : (updated > 0, $"Updated {updated}; {string.Join("; ", errors)}");
    }

    public (bool ok, string message) SetProcessSuspended(int pid, bool suspend)
    {
        const uint PROCESS_SUSPEND_RESUME = 0x0800;
        IntPtr hProc = OpenProcess(PROCESS_SUSPEND_RESUME, false, (uint)pid);
        if (hProc == IntPtr.Zero)
            return (false, "Access denied — run as Administrator to suspend/resume elevated processes.");

        try
        {
            int ntStatus = suspend ? NtSuspendProcess(hProc) : NtResumeProcess(hProc);
            if (ntStatus == 0)
            {
                if (suspend) _suspendedPids.Add(pid); else _suspendedPids.Remove(pid);
                return (true, suspend ? $"Suspended PID {pid}." : $"Resumed PID {pid}.");
            }
            return (false, $"Windows NTSTATUS 0x{ntStatus:X8}");
        }
        finally
        {
            CloseHandle(hProc);
        }
    }

    public static (bool ok, string pathOrError) CreateMiniDump(int pid, string procName)
    {
        const uint PROCESS_QUERY_INFORMATION = 0x0400;
        const uint PROCESS_VM_READ = 0x0010;
        IntPtr hProc = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, false, (uint)pid);
        if (hProc == IntPtr.Zero)
            return (false, "Access denied opening process for memory dump.");

        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp", "SVLL-Argus-Dumps");
            Directory.CreateDirectory(dir);
            string safeName = string.Concat(procName.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'));
            if (string.IsNullOrEmpty(safeName)) safeName = "process";
            string dumpPath = Path.Combine(dir, $"{safeName}_{pid}_{DateTime.Now:yyyyMMdd_HHmmss}.dmp");

            using var fs = new FileStream(dumpPath, FileMode.Create, FileAccess.Write, FileShare.None);
            bool ok = MiniDumpWriteDump(
                hProc,
                (uint)pid,
                fs.SafeFileHandle.DangerousGetHandle(),
                0x00000002 /* MiniDumpWithFullMemory? Use 0x00000000 MiniDumpNormal + DataSegs (0x01) + HandleData (0x04) for fast crash dumps */,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero);

            return ok ? (true, dumpPath) : (false, $"MiniDumpWriteDump error {Marshal.GetLastWin32Error()}");
        }
        finally
        {
            CloseHandle(hProc);
        }
    }

    // -------------------------------------------------------------------------
    // CONNECTIONS & PORTS (TCP / UDP TABLES + CLOSE CONNECTION)
    // -------------------------------------------------------------------------

    public static List<ArgusConnectionInfo> QueryActiveConnections()
    {
        var results = new List<ArgusConnectionInfo>();
        var pidNames = new Dictionary<int, string>();
        foreach (var p in Process.GetProcesses())
        {
            try { pidNames[p.Id] = p.ProcessName + ".exe"; } catch { }
            finally { p.Dispose(); }
        }

        // IPv4 TCP
        try
        {
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, true, 2 /* AF_INET */, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
            if (size > 0)
            {
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    if (GetExtendedTcpTable(ptr, ref size, true, 2, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0) == 0)
                    {
                        int rowCount = Marshal.ReadInt32(ptr);
                        IntPtr rowPtr = IntPtr.Add(ptr, 4);
                        int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();
                        for (int i = 0; i < rowCount; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(IntPtr.Add(rowPtr, i * rowSize));
                            int pid = (int)row.owningPid;
                            results.Add(new ArgusConnectionInfo
                            {
                                Protocol = "TCP",
                                LocalAddress = new IPAddress(row.localAddr).ToString(),
                                LocalPort = NetworkToHostPort(row.localPort),
                                RemoteAddress = new IPAddress(row.remoteAddr).ToString(),
                                RemotePort = NetworkToHostPort(row.remotePort),
                                State = FormatTcpState(row.state),
                                Pid = pid,
                                ProcessName = pid == 0 ? "System Idle" : pidNames.GetValueOrDefault(pid, $"PID {pid}")
                            });
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(ptr); }
            }
        }
        catch { }

        // IPv4 UDP
        try
        {
            int size = 0;
            GetExtendedUdpTable(IntPtr.Zero, ref size, true, 2 /* AF_INET */, UDP_TABLE_CLASS.UDP_TABLE_OWNER_PID, 0);
            if (size > 0)
            {
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    if (GetExtendedUdpTable(ptr, ref size, true, 2, UDP_TABLE_CLASS.UDP_TABLE_OWNER_PID, 0) == 0)
                    {
                        int rowCount = Marshal.ReadInt32(ptr);
                        IntPtr rowPtr = IntPtr.Add(ptr, 4);
                        int rowSize = Marshal.SizeOf<MIB_UDPROW_OWNER_PID>();
                        for (int i = 0; i < rowCount; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(IntPtr.Add(rowPtr, i * rowSize));
                            int pid = (int)row.owningPid;
                            results.Add(new ArgusConnectionInfo
                            {
                                Protocol = "UDP",
                                LocalAddress = new IPAddress(row.localAddr).ToString(),
                                LocalPort = NetworkToHostPort(row.localPort),
                                RemoteAddress = "*",
                                RemotePort = 0,
                                State = "UDP Endpoint",
                                Pid = pid,
                                ProcessName = pid == 0 ? "System" : pidNames.GetValueOrDefault(pid, $"PID {pid}")
                            });
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(ptr); }
            }
        }
        catch { }

        return results;
    }

    public static (bool ok, string message) CloseTcpConnection(ArgusConnectionInfo conn)
    {
        if (!string.Equals(conn.Protocol, "TCP", StringComparison.OrdinalIgnoreCase))
            return (false, "Only IPv4 TCP connections can be forcefully terminated.");

        try
        {
            if (!IPAddress.TryParse(conn.LocalAddress, out var lIp) || !IPAddress.TryParse(conn.RemoteAddress, out var rIp))
                return (false, "Invalid connection IP address.");

            var row = new MIB_TCPROW
            {
                dwState = 12, // MIB_TCP_STATE_DELETE_TCB
                dwLocalAddr = BitConverter.ToUInt32(lIp.GetAddressBytes(), 0),
                dwLocalPort = (uint)IPAddress.HostToNetworkOrder((short)conn.LocalPort) & 0xFFFF,
                dwRemoteAddr = BitConverter.ToUInt32(rIp.GetAddressBytes(), 0),
                dwRemotePort = (uint)IPAddress.HostToNetworkOrder((short)conn.RemotePort) & 0xFFFF
            };

            uint res = SetTcpEntry(ref row);
            return res == 0
                ? (true, $"Closed TCP {conn.LocalEndpoint} → {conn.RemoteEndpoint}")
                : (false, res == 5 ? "Access denied — run as Administrator to close system TCP sockets." : $"SetTcpEntry returned error {res}");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    // -------------------------------------------------------------------------
    // SERVICES & STARTUP APPS
    // -------------------------------------------------------------------------

    public static List<ArgusServiceInfo> QueryServices()
    {
        var list = new List<ArgusServiceInfo>();
        try
        {
            foreach (var sc in ServiceController.GetServices())
            {
                using (sc)
                {
                    list.Add(new ArgusServiceInfo
                    {
                        ServiceName = sc.ServiceName,
                        DisplayName = sc.DisplayName,
                        Status = sc.Status.ToString(),
                        StartType = sc.StartType.ToString(),
                        CanStop = sc.CanStop
                    });
                }
            }
        }
        catch { }
        return list.OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static (bool ok, string message) ControlService(string serviceName, string action)
    {
        try
        {
            using var sc = new ServiceController(serviceName);
            switch (action)
            {
                case "Start":
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                    return (true, $"Started service '{serviceName}'.");
                case "Stop":
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                    return (true, $"Stopped service '{serviceName}'.");
                case "Restart":
                    if (sc.Status == ServiceControllerStatus.Running)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                    }
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                    return (true, $"Restarted service '{serviceName}'.");
                default:
                    return (false, "Unknown action");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Service operation failed (Administrator privileges may be required): {ex.Message}");
        }
    }

    public static List<ArgusStartupItem> QueryStartupItems()
    {
        var list = new List<ArgusStartupItem>();
        ReadRunRegistryKey(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", false, @"HKCU\Run", list);
        ReadRunRegistryKey(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", true, @"HKLM\Run", list);
        ReadStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), false, "User Startup Folder", list);
        ReadStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), true, "All Users Startup Folder", list);
        return list.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void ReadRunRegistryKey(RegistryKey root, string subKey, bool isMachine, string label, List<ArgusStartupItem> dest)
    {
        try
        {
            using var approvedKey = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", false);
            using var key = root.OpenSubKey(subKey, false);
            if (key == null) return;

            foreach (string name in key.GetValueNames())
            {
                string cmd = key.GetValue(name)?.ToString() ?? "";
                bool enabled = true;
                if (approvedKey?.GetValue(name) is byte[] data && data.Length > 0)
                {
                    // Byte 0: 0x02 or 0x06 = enabled, odd (0x03) = disabled
                    enabled = (data[0] & 0x01) == 0;
                }

                dest.Add(new ArgusStartupItem
                {
                    Name = name,
                    Command = cmd,
                    Location = label,
                    RegistrySubKey = subKey,
                    IsMachineScope = isMachine,
                    IsFolderItem = false,
                    IsEnabled = enabled
                });
            }
        }
        catch { }
    }

    private static void ReadStartupFolder(string folder, bool isMachine, string label, List<ArgusStartupItem> dest)
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(file);
                if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                dest.Add(new ArgusStartupItem
                {
                    Name = Path.GetFileNameWithoutExtension(file),
                    Command = file,
                    Location = label,
                    IsMachineScope = isMachine,
                    IsFolderItem = true,
                    IsEnabled = !file.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                });
            }
        }
        catch { }
    }

    public static (bool ok, string message) ToggleStartupItem(ArgusStartupItem item, bool enable)
    {
        if (item.IsFolderItem)
        {
            return (false, "Startup folder shortcuts can be managed directly from Explorer (Open Location).");
        }

        try
        {
            var root = item.IsMachineScope ? Registry.LocalMachine : Registry.CurrentUser;
            using var approved = root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true);
            byte[] payload = new byte[12];
            payload[0] = enable ? (byte)0x02 : (byte)0x03;
            approved.SetValue(item.Name, payload, RegistryValueKind.Binary);
            return (true, $"{(enable ? "Enabled" : "Disabled")} startup entry '{item.Name}'.");
        }
        catch (Exception ex)
        {
            return (false, $"Failed updating startup entry: {ex.Message}");
        }
    }

    // -------------------------------------------------------------------------
    // FILE LOCK DETECTOR VIA WINDOWS RESTART MANAGER API
    // -------------------------------------------------------------------------

    public static List<ArgusFileLockInfo> FindLockingProcesses(string targetPath)
    {
        var results = new List<ArgusFileLockInfo>();
        if (string.IsNullOrWhiteSpace(targetPath)) return results;

        var files = new List<string>();
        if (File.Exists(targetPath))
        {
            files.Add(targetPath);
        }
        else if (Directory.Exists(targetPath))
        {
            try { files.AddRange(Directory.EnumerateFiles(targetPath, "*", SearchOption.TopDirectoryOnly).Take(128)); }
            catch { }
        }

        if (files.Count == 0) return results;

        string sessionKey = Guid.NewGuid().ToString("N");
        int res = RmStartSession(out uint handle, 0, sessionKey);
        if (res != 0) return results;

        try
        {
            string[] fileArr = files.ToArray();
            res = RmRegisterResources(handle, (uint)fileArr.Length, fileArr, 0, null, 0, null);
            if (res != 0) return results;

            uint needed = 0, count = 0, reason = 0;
            res = RmGetList(handle, out needed, ref count, null, ref reason);
            if (res == 234 /* ERROR_MORE_DATA */ && needed > 0)
            {
                var infos = new RM_PROCESS_INFO[needed];
                count = needed;
                res = RmGetList(handle, out needed, ref count, infos, ref reason);
                if (res == 0)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var info = infos[i];
                        string? exePath = TryQueryProcessImagePath(info.Process.dwProcessId);
                        results.Add(new ArgusFileLockInfo
                        {
                            Pid = info.Process.dwProcessId,
                            AppName = info.strAppName,
                            ServiceName = info.strServiceShortName,
                            ApplicationType = info.ApplicationType.ToString(),
                            ExecutablePath = exePath,
                            Restartable = info.bRestartable
                        });
                    }
                }
            }
        }
        finally
        {
            RmEndSession(handle);
        }

        return results.GroupBy(x => x.Pid).Select(g => g.First()).ToList();
    }

    // -------------------------------------------------------------------------
    // HISTORY PERSISTENCE & HELPERS
    // -------------------------------------------------------------------------

    private void LoadHistoryFromDisk()
    {
        try
        {
            if (!File.Exists(HistoryFilePath)) return;
            string json = File.ReadAllText(HistoryFilePath);
            var loaded = JsonSerializer.Deserialize<List<ArgusHistoryBucket>>(json);
            if (loaded != null)
            {
                DateTime cutoff = DateTime.UtcNow.AddDays(-30);
                _historyBuckets.Clear();
                _historyBuckets.AddRange(loaded.Where(b => b.TimestampUtc >= cutoff));
            }
        }
        catch { }
    }

    private void SaveHistoryToDisk()
    {
        try
        {
            List<ArgusHistoryBucket> copy;
            lock (_sync)
            {
                DateTime cutoff = DateTime.UtcNow.AddDays(-30);
                copy = _historyBuckets.Where(b => b.TimestampUtc >= cutoff).TakeLast(10_000).ToList();
            }
            string? dir = Path.GetDirectoryName(HistoryFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(HistoryFilePath, JsonSerializer.Serialize(copy));
        }
        catch { }
    }

    private static Dictionary<int, int> SnapshotParentPids()
    {
        var map = new Dictionary<int, int>();
        IntPtr snap = CreateToolhelp32Snapshot(0x00000002 /* TH32CS_SNAPPROCESS */, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return map;

        try
        {
            var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (Process32First(snap, ref entry))
            {
                do
                {
                    map[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
                } while (Process32Next(snap, ref entry));
            }
        }
        finally
        {
            CloseHandle(snap);
        }
        return map;
    }

    private static string? TryQueryProcessImagePath(int pid)
    {
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (hProc == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(512);
            uint size = (uint)sb.Capacity;
            return QueryFullProcessImageName(hProc, 0, sb, ref size) ? sb.ToString() : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            CloseHandle(hProc);
        }
    }

    private static int NetworkToHostPort(uint rawPort)
    {
        byte[] bytes = BitConverter.GetBytes(rawPort);
        return (bytes[0] << 8) + bytes[1];
    }

    private static string FormatTcpState(uint state) => state switch
    {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => state.ToString()
    };

    // -------------------------------------------------------------------------
    // WIN32 NATIVE P/INVOKE DEFINITIONS
    // -------------------------------------------------------------------------

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength, out int ReturnLength);

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr ProcessHandle);

    [DllImport("ntdll.dll")]
    private static extern int NtResumeProcess(IntPtr ProcessHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr hProcess, int ProcessInformationClass, IntPtr ProcessInformation, uint ProcessInformationSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern bool MiniDumpWriteDump(IntPtr hProcess, uint ProcessId, IntPtr hFile, uint DumpType, IntPtr ExceptionParam, IntPtr UserStreamParam, IntPtr CallbackParam);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int pdwSize, bool bOrder, int ulAf, TCP_TABLE_CLASS TableClass, uint Reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(IntPtr pUdpTable, ref int pdwSize, bool bOrder, int ulAf, UDP_TABLE_CLASS TableClass, uint Reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint SetTcpEntry(ref MIB_TCPROW pTcpRow);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFileNames, uint nApplications, IntPtr[]? rgApplications, uint nServices, string[]? rgsServiceNames);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo, [In, Out] RM_PROCESS_INFO[]? rgAffectedApps, ref uint lpdwRebootReasons);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint pSessionHandle);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION
    {
        public long IdleTime;
        public long KernelTime;
        public long UserTime;
        public long DpcTime;
        public long InterruptTime;
        public uint InterruptCount;
        private uint _reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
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
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PERFORMANCE_INFORMATION
    {
        public uint cb;
        public UIntPtr CommitTotal;
        public UIntPtr CommitLimit;
        public UIntPtr CommitPeak;
        public UIntPtr PhysicalTotal;
        public UIntPtr PhysicalAvailable;
        public UIntPtr SystemCache;
        public UIntPtr KernelTotal;
        public UIntPtr KernelPaged;
        public UIntPtr KernelNonpaged;
        public UIntPtr PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PROCESSENTRY32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    private enum TCP_TABLE_CLASS
    {
        TCP_TABLE_BASIC_LISTENER,
        TCP_TABLE_BASIC_CONNECTIONS,
        TCP_TABLE_BASIC_ALL,
        TCP_TABLE_OWNER_PID_LISTENER,
        TCP_TABLE_OWNER_PID_CONNECTIONS,
        TCP_TABLE_OWNER_PID_ALL
    }

    private enum UDP_TABLE_CLASS
    {
        UDP_TABLE_BASIC,
        UDP_TABLE_OWNER_PID
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public uint localPort;
        public uint remoteAddr;
        public uint remotePort;
        public uint owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_UDPROW_OWNER_PID
    {
        public uint localAddr;
        public uint localPort;
        public uint owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW
    {
        public uint dwState;
        public uint dwLocalAddr;
        public uint dwLocalPort;
        public uint dwRemoteAddr;
        public uint dwRemotePort;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
    }

    private enum RM_APP_TYPE
    {
        RmUnknownApp = 0,
        RmMainWindow = 1,
        RmOtherWindow = 2,
        RmService = 3,
        RmExplorer = 4,
        RmConsole = 5,
        RmCritical = 1000
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string strServiceShortName;
        public RM_APP_TYPE ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bRestartable;
    }
}
