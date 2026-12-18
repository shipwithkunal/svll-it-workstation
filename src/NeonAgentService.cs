// =============================================================================
// SVLL IT Workstation — NEON Remote Management Agent (v2.0)
// Upgraded high-performance .NET 9 remote management engine replacing legacy
// SvllMeshAgentService. Features:
//   • Monitor-aware low-CPU desktop streaming (primary / per-display / all)
//   • Bidirectional STA clipboard sync (clipboard_get / clipboard_set)
//   • Rich hardware, power, disk, display & network telemetry (neon_inventory)
//   • Process management & quick-fixes without native handle leaks
//   • Transparent enterprise firewall policy (zero AV-tampering / exclusions)
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class NeonAgentService
{
    public const string EngineVersion = "NEON/2.0";
    public const string TrayTaskName = "SVLL-NEON-Tray";
    public const string LegacyTrayTaskName = "SVLL-MeshAgent";

    private static NeonAgentService? _instance;
    public static NeonAgentService Instance => _instance ??= new NeonAgentService();

    private CancellationTokenSource? _cts = null;
    private TcpListener? _inboundListener;
    private bool _isRunning = false;
    private string _targetAdminHost = "";
    private int _targetAdminPort = SvllMeshListener.DefaultPort;
    private static string? _cachedBiosSerial;
    private static int _isCapturingFrame = 0;
    private static int _hasPendingCapture = 0;
    private static long _pendingQuality = 50;
    private static int _pendingMaxW = 1366;
    private static bool _pendingForce = false;
    private static int _pendingMonitorIdx = 0;
#if !BUILD_ADMIN
    private static int _isBootSetupDone = 0;
#endif
    private static long _meshPrevIdle, _meshPrevKernel, _meshPrevUser;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long lpIdleTime, out long lpKernelTime, out long lpUserTime);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    public bool IsConnected { get; private set; } = false;
    public DateTime? LastSuccessfulSync { get; private set; }
    public string ActiveAdminHost => _targetAdminHost;

    public event Action<bool>? ConnectionStatusChanged;
    public event Action<string, string>? AdminMessageReceived;
    public event Action<bool, string>? AdminSessionStateChanged;

    /// <summary>
    /// Starts the background NEON agent worker (User Edition) and direct P2P listener on port 5055.
    /// </summary>
    public void Start(string? adminHost = null, int port = SvllMeshListener.DefaultPort)
    {
#if BUILD_ADMIN
        return;
#else
        if (_isRunning) return;

        _targetAdminPort = port;
        _targetAdminHost = !string.IsNullOrEmpty(adminHost) ? adminHost : ResolveAdminHost();

        _cts = new CancellationTokenSource();
        _isRunning = true;
        try { SystemEvents.PowerModeChanged += OnPowerModeChanged; } catch { }

        if (Interlocked.CompareExchange(ref _isBootSetupDone, 1, 0) == 0)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    EnsureFirewallRule();
                    CleanupLegacyStartupArtifacts();
                    RespectStartupApprovalState();
                    MainWindow.EnsureTurboFirewallConfigured();
                }
                catch { }
            });
        }
        MainWindow.StartTurboTransferServer();

        Task.Run(() => AgentWorkerLoopAsync(_cts.Token));
        Task.Run(() => StartDirectInboundListenerAsync(_cts.Token));
#endif
    }

    public void Stop()
    {
        _isRunning = false;
        try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
        try { _cts?.Cancel(); } catch { }
        try { _inboundListener?.Stop(); } catch { }
        MeshScreenCapture.ReleaseBuffers();
        IsConnected = false;
        ConnectionStatusChanged?.Invoke(false);
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume && _isRunning)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    Thread.Sleep(4000);
                    SvllWindowsService.EnsureMeshAgentHealthy();
                }
                catch { }
            });
        }
    }

    public void SetAdminHost(string host)
    {
        _targetAdminHost = host.Trim();
    }

    private string ResolveAdminHost()
    {
        try
        {
            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
            if (string.IsNullOrEmpty(relayUrl)) relayUrl = BuildConstants.DefaultRelayUrl;

            if (Uri.TryCreate(relayUrl, UriKind.Absolute, out var uri))
            {
                if (!uri.Host.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase) &&
                    !uri.Host.Contains("cloudflare", StringComparison.OrdinalIgnoreCase) &&
                    !uri.Host.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase))
                {
                    return uri.Host;
                }
            }
        }
        catch { }

        return "192.168.10.222";
    }

    private async Task AgentWorkerLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _isRunning)
        {
            TcpClient? client = null;
            try
            {
                var candidateHosts = new List<string>();
                if (!string.IsNullOrEmpty(_targetAdminHost) &&
                    !_targetAdminHost.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase) &&
                    !_targetAdminHost.Contains(".ts.net", StringComparison.OrdinalIgnoreCase))
                {
                    candidateHosts.Add(_targetAdminHost);
                }
                string resolved = ResolveAdminHost();
                if (!candidateHosts.Contains(resolved, StringComparer.OrdinalIgnoreCase))
                {
                    candidateHosts.Add(resolved);
                }
                if (!candidateHosts.Contains("192.168.10.222", StringComparer.OrdinalIgnoreCase))
                {
                    candidateHosts.Add("192.168.10.222");
                }

                bool connected = false;
                foreach (var h in candidateHosts)
                {
                    if (string.IsNullOrEmpty(h)) continue;
                    try
                    {
                        var c = new TcpClient();
                        c.NoDelay = true;
                        c.SendBufferSize = 262144;
                        c.ReceiveBufferSize = 262144;
                        c.ReceiveTimeout = 45000;
                        c.SendTimeout = 15000;
                        using var timeoutCts = new CancellationTokenSource(3500);
                        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
                        await c.ConnectAsync(h, _targetAdminPort, linked.Token);
                        if (c.Connected)
                        {
                            client = c;
                            connected = true;
                            break;
                        }
                        c.Dispose();
                    }
                    catch { }
                }

                if (!connected || client == null)
                {
                    IsConnected = false;
                    ConnectionStatusChanged?.Invoke(false);
                    await Task.Delay(4000, ct);
                    continue;
                }

                IsConnected = true;
                ConnectionStatusChanged?.Invoke(true);

                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                var writeLock = new SemaphoreSlim(1, 1);

                await WriteLineLockedAsync(writer, writeLock, BuildTelemetryPacket("handshake"));

                using var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                long lastActivityTicks = DateTime.UtcNow.Ticks;
                _ = Task.Run(async () =>
                {
                    while (!heartbeatCts.Token.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(15000, heartbeatCts.Token);
                            await WriteLineLockedAsync(writer, writeLock, BuildTelemetryPacket("heartbeat"));
                            LastSuccessfulSync = DateTime.Now;

                            // Break half-open TCP sockets if no server response/pong arrived for >60s
                            long elapsedMs = (DateTime.UtcNow.Ticks - Interlocked.Read(ref lastActivityTicks)) / TimeSpan.TicksPerMillisecond;
                            if (elapsedMs > 60000)
                            {
                                try { client.Close(); } catch { }
                                break;
                            }
                        }
                        catch
                        {
                            try { client.Close(); } catch { }
                            break;
                        }
                    }
                }, heartbeatCts.Token);

                while (!ct.IsCancellationRequested && client.Connected)
                {
                    string? line = await reader.ReadLineAsync(ct);
                    if (line == null) break;

                    Interlocked.Exchange(ref lastActivityTicks, DateTime.UtcNow.Ticks);
                    line = line.Trim();
                    if (string.IsNullOrEmpty(line)) continue;

                    await ProcessAdminCommandAsync(line, writer, writeLock);
                }

                heartbeatCts.Cancel();
            }
            catch (OperationCanceledException) { break; }
            catch
            {
                IsConnected = false;
                ConnectionStatusChanged?.Invoke(false);
            }
            finally
            {
                try { client?.Close(); } catch { }
                MeshScreenCapture.ReleaseBuffers();
                IsConnected = false;
                ConnectionStatusChanged?.Invoke(false);
            }

            try { await Task.Delay(5000, ct); } catch (OperationCanceledException) { break; }
        }
    }

    public string BuildTelemetryPacket(string type)
    {
        var local = FleetRegistryService.Instance.LocalDevice;
        string remoteId = UltraRemoteService.GetRemoteId();
        var (acOnline, batteryPct) = GetPowerStatus();

        var packet = new
        {
            type = type,
            agentEngine = EngineVersion,
            hostname = Environment.MachineName,
            user = Environment.UserName,
            ip = local.IpAddress,
            os = local.OsVersion,
            serial = GetBiosSerial(),
            cpu = GetCpuLoad(),
            ram = GetRamUsage(),
            disk = GetCDriveFreePercent(),
            uptimeSec = Environment.TickCount64 / 1000,
            acOnline = acOnline,
            batteryPercent = batteryPct,
            monitors = MeshScreenCapture.GetMonitors().Count,
            remoteId = remoteId,
            remotePassword = BuildConstants.DefaultRemotePassword,
            version = BuildConstants.AppVersion,
            supportRequested = local.Status == "SupportRequested",
            supportNote = local.SupportRequestMessage ?? ""
        };

        return JsonSerializer.Serialize(packet);
    }

    internal static object BuildInventorySnapshot()
    {
        var monitors = MeshScreenCapture.GetMonitors();
        var (acOnline, batteryPct) = GetPowerStatus();

        var disks = new List<object>();
        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
            {
                disks.Add(new
                {
                    name = d.Name,
                    label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Local Disk" : d.VolumeLabel,
                    freeGb = Math.Round(d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 1),
                    totalGb = Math.Round(d.TotalSize / (1024.0 * 1024.0 * 1024.0), 1)
                });
            }
        }
        catch { }

        var nics = new List<object>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
            {
                string ipv4 = nic.GetIPProperties().UnicastAddresses
                    .Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(u => u.Address.ToString())
                    .FirstOrDefault() ?? "";
                if (string.IsNullOrEmpty(ipv4)) continue;

                nics.Add(new
                {
                    name = nic.Name,
                    type = nic.NetworkInterfaceType.ToString(),
                    speedMbps = nic.Speed > 0 ? nic.Speed / 1_000_000 : 0,
                    ipv4 = ipv4,
                    mac = nic.GetPhysicalAddress()?.ToString() ?? ""
                });
            }
        }
        catch { }

        return new
        {
            type = "neon_inventory_reply",
            agentEngine = EngineVersion,
            hostname = Environment.MachineName,
            user = Environment.UserName,
            os = Environment.OSVersion.VersionString,
            cpuCores = Environment.ProcessorCount,
            cpuLoad = GetCpuLoad(),
            ramUsage = GetRamUsage(),
            uptimeSeconds = Environment.TickCount64 / 1000,
            acOnline = acOnline,
            batteryPercent = batteryPct,
            monitors = monitors,
            disks = disks,
            nics = nics,
            serviceName = SvllWindowsService.WindowsServiceName,
            appVersion = BuildConstants.AppVersion
        };
    }

    private static async Task WriteLineLockedAsync(StreamWriter writer, SemaphoreSlim writeLock, string text)
    {
        await writeLock.WaitAsync();
        try
        {
            await writer.WriteLineAsync(text);
        }
        finally
        {
            writeLock.Release();
        }
    }

    private static async Task CaptureAndSendPendingFrameAsync(StreamWriter writer, SemaphoreSlim writeLock)
    {
        long curQ = Volatile.Read(ref _pendingQuality);
        int curW = Volatile.Read(ref _pendingMaxW);
        bool curForce = _pendingForce;
        _pendingForce = false;
        int curMon = Volatile.Read(ref _pendingMonitorIdx);

        var frame = MeshScreenCapture.CaptureDesktopFrameIfChanged(curQ, curW, curForce, curMon);
        string? b64 = (!frame.Unchanged && frame.JpegBytes != null)
            ? Convert.ToBase64String(frame.JpegBytes)
            : null;

        if (frame.Unchanged || b64 == null)
        {
            await Task.Delay(6);
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
            {
                type = "screen_frame_unchanged",
                hostname = Environment.MachineName,
                width = frame.SourceWidth,
                height = frame.SourceHeight,
                monitorIndex = curMon
            }));
            return;
        }

        await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
        {
            type = "screen_frame_reply",
            hostname = Environment.MachineName,
            width = frame.SourceWidth,
            height = frame.SourceHeight,
            monitorIndex = curMon,
            data = b64
        }));
    }

    private async Task ProcessAdminCommandAsync(string json, StreamWriter writer, SemaphoreSlim writeLock)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string action = root.TryGetProperty("action", out var aElem) ? aElem.GetString() ?? "" : "";

            if (action == "screen_frame")
            {
                long quality = root.TryGetProperty("quality", out var qElem) ? qElem.GetInt64() : 50;
                int maxW = root.TryGetProperty("maxTargetWidth", out var wElem) ? wElem.GetInt32() : 1366;
                bool force = root.TryGetProperty("force", out var fElem) && fElem.ValueKind == JsonValueKind.True;
                int monitorIdx = root.TryGetProperty("monitorIndex", out var mElem) ? mElem.GetInt32() : 0;

                // Always coalesce into pending slot if a capture is currently in flight (never drop requests!)
                Volatile.Write(ref _pendingQuality, quality);
                Volatile.Write(ref _pendingMaxW, maxW);
                _pendingForce |= force;
                Volatile.Write(ref _pendingMonitorIdx, monitorIdx);
                Volatile.Write(ref _hasPendingCapture, 1);

                if (Interlocked.CompareExchange(ref _isCapturingFrame, 1, 0) != 0)
                    return;

                _ = Task.Run(async () =>
                {
                    while (true)
                    {
                        try
                        {
                            while (Interlocked.Exchange(ref _hasPendingCapture, 0) == 1)
                            {
                                await CaptureAndSendPendingFrameAsync(writer, writeLock);
                            }
                        }
                        catch { }
                        finally
                        {
                            Interlocked.Exchange(ref _isCapturingFrame, 0);
                        }

                        if (Volatile.Read(ref _hasPendingCapture) != 1 ||
                            Interlocked.CompareExchange(ref _isCapturingFrame, 1, 0) != 0)
                        {
                            break;
                        }
                    }
                });
            }
            else if (action == "monitors_list")
            {
                var reply = new
                {
                    type = "monitors_list_reply",
                    hostname = Environment.MachineName,
                    monitors = MeshScreenCapture.GetMonitors()
                };
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(reply));
            }
            else if (action == "clipboard_get")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string text = await ReadClipboardTextSafeAsync();
                var reply = new
                {
                    type = "clipboard_reply",
                    reqId = reqId,
                    hostname = Environment.MachineName,
                    text = text
                };
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(reply));
            }
            else if (action == "clipboard_set")
            {
                string text = root.TryGetProperty("text", out var tElem) ? tElem.GetString() ?? "" : "";
                bool ok = await WriteClipboardTextSafeAsync(text);
                var reply = new
                {
                    type = "clipboard_set_reply",
                    hostname = Environment.MachineName,
                    success = ok
                };
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(reply));
            }
            else if (action == "neon_inventory")
            {
                var inv = BuildInventorySnapshot();
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(inv));
            }
            else if (action == "mouse_event")
            {
                if (root.TryGetProperty("event", out var evElem))
                {
                    string evType = evElem.GetString() ?? "move";
                    double nx = root.TryGetProperty("normX", out var xElem) ? xElem.GetDouble() : 0;
                    double ny = root.TryGetProperty("normY", out var yElem) ? yElem.GetDouble() : 0;
                    int btn = root.TryGetProperty("button", out var bElem) ? bElem.GetInt32() : 0;
                    int delta = root.TryGetProperty("delta", out var dElem) ? dElem.GetInt32() : 0;
                    int monitorIdx = root.TryGetProperty("monitorIndex", out var mElem) ? mElem.GetInt32() : 0;

                    if (evType == "move")
                    {
                        MeshInputInjector.InjectMouseMove(nx, ny, monitorIdx);
                    }
                    else if (evType == "down")
                    {
                        MeshInputInjector.InjectMouseMove(nx, ny, monitorIdx);
                        MeshInputInjector.InjectMouseDown(btn);
                    }
                    else if (evType == "up")
                    {
                        MeshInputInjector.InjectMouseMove(nx, ny, monitorIdx);
                        MeshInputInjector.InjectMouseUp(btn);
                    }
                    else if (evType == "wheel")
                    {
                        MeshInputInjector.InjectMouseMove(nx, ny, monitorIdx);
                        MeshInputInjector.InjectMouseWheel(delta);
                    }
                }
            }
            else if (action == "key_event")
            {
                if (root.TryGetProperty("keyCode", out var kElem))
                {
                    ushort vk = (ushort)kElem.GetInt32();
                    string evType = root.TryGetProperty("event", out var evElem) ? evElem.GetString() ?? "press" : "press";

                    if (evType == "down") MeshInputInjector.InjectKeyDown(vk);
                    else if (evType == "up") MeshInputInjector.InjectKeyUp(vk);
                    else MeshInputInjector.SendKeyPress(vk);
                }
            }
            else if (action == "exec_cmd")
            {
                string cmdId = root.TryGetProperty("cmdId", out var cElem) ? cElem.GetString() ?? "" : Guid.NewGuid().ToString("N");
                string command = root.TryGetProperty("command", out var cmdElem) ? cmdElem.GetString() ?? "" : "";
                string shell = root.TryGetProperty("shell", out var sElem) ? sElem.GetString() ?? "powershell" : "powershell";

                var res = await MeshCommandExecutor.ExecuteAsync(cmdId, command, shell);
                var reply = new
                {
                    type = "exec_reply",
                    cmdId = res.CommandId,
                    stdout = res.Stdout,
                    stderr = res.Stderr,
                    exitCode = res.ExitCode
                };
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(reply));
            }
            else if (action == "process_list")
            {
                var procs = Process.GetProcesses();
                object pList;
                try
                {
                    pList = procs.Select(p =>
                    {
                        try
                        {
                            return new
                            {
                                pid = p.Id,
                                name = p.ProcessName,
                                memMb = Math.Round(p.WorkingSet64 / (1024.0 * 1024.0), 1),
                                responding = p.Responding
                            };
                        }
                        catch
                        {
                            return new { pid = p.Id, name = p.ProcessName, memMb = 0.0, responding = true };
                        }
                    }).OrderByDescending(x => x.memMb).Take(150).ToList();
                }
                finally
                {
                    foreach (var p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }

                var reply = new
                {
                    type = "process_list_reply",
                    hostname = Environment.MachineName,
                    processes = pList
                };
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(reply));
            }
            else if (action == "kill_process")
            {
                if (root.TryGetProperty("pid", out var pidElem))
                {
                    int pid = pidElem.GetInt32();
                    try
                    {
                        using var proc = Process.GetProcessById(pid);
                        proc.Kill(true);
                        await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "kill_reply", pid, success = true }));
                    }
                    catch (Exception ex)
                    {
                        await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "kill_reply", pid, success = false, error = ex.Message }));
                    }
                }
            }
            else if (action == "quick_fix")
            {
                string fixType = root.TryGetProperty("fixType", out var fElem) ? fElem.GetString() ?? "" : "";
                string status = await ExecuteQuickFixAsync(fixType);
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "quick_fix_reply", fixType, status }));
            }
            else if (action == "toast")
            {
                string title = "SVLL IT Support Notification";
                string body = "An IT administrator has connected to your workstation via NEON.";

                if (root.TryGetProperty("payload", out var pElem))
                {
                    if (pElem.TryGetProperty("title", out var tElem)) title = tElem.GetString() ?? title;
                    if (pElem.TryGetProperty("body", out var bElem)) body = bElem.GetString() ?? body;
                }

                ShowWindowsNotification(title, body);
                AdminMessageReceived?.Invoke(title, body);
            }
            else if (action == "session_banner")
            {
                bool active = root.TryGetProperty("active", out var actElem) && actElem.GetBoolean();
                string adminName = root.TryGetProperty("adminName", out var admElem) ? admElem.GetString() ?? "IT Support" : "IT Support";
                AdminSessionStateChanged?.Invoke(active, adminName);
            }
            else if (action == "ping")
            {
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "msg_reply", hostname = Environment.MachineName, text = "pong", agentEngine = EngineVersion }));
            }
            else if (action == "fs_list")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                await HandleFsListAsync(reqId, path, writer, writeLock);
            }
            else if (action == "fs_read")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                await HandleFsReadAsync(reqId, path, writer, writeLock);
            }
            else if (action == "fs_write")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                string dataB64 = root.TryGetProperty("data", out var dElem) ? dElem.GetString() ?? "" : "";
                await HandleFsWriteAsync(reqId, path, dataB64, writer, writeLock);
            }
            else if (action == "fs_delete")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                bool isDir = root.TryGetProperty("isDir", out var idElem) && idElem.GetBoolean();
                await HandleFsDeleteAsync(reqId, path, isDir, writer, writeLock);
            }
            else if (action == "fs_mkdir")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                await HandleFsMkdirAsync(reqId, path, writer, writeLock);
            }
        }
        catch { }
    }

    private static Task<string> ReadClipboardTextSafeAsync()
    {
        return RunStaAsync(() =>
        {
            if (!Clipboard.ContainsText()) return "";
            string txt = Clipboard.GetText() ?? "";
            return txt.Length > 262144 ? txt.Substring(0, 262144) : txt;
        }, fallback: "");
    }

    private static Task<bool> WriteClipboardTextSafeAsync(string text)
    {
        return RunStaAsync(() =>
        {
            Clipboard.SetText(text ?? "");
            return true;
        }, fallback: false);
    }

    private static Task<T> RunStaAsync<T>(Func<T> action, T fallback, int timeoutMs = 1500)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var thread = new Thread(() =>
            {
                try { tcs.TrySetResult(action()); }
                catch { tcs.TrySetResult(fallback); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            _ = Task.Delay(timeoutMs).ContinueWith(_ => tcs.TrySetResult(fallback), TaskScheduler.Default);
        }
        catch
        {
            tcs.TrySetResult(fallback);
        }
        return tcs.Task;
    }

    private static async Task HandleFsListAsync(string reqId, string path, StreamWriter writer, SemaphoreSlim writeLock)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || path == "/" || path == "\\")
            {
                var drives = DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => new
                {
                    name = d.Name,
                    path = d.RootDirectory.FullName,
                    isDir = true,
                    size = d.TotalSize,
                    free = d.AvailableFreeSpace,
                    label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Local Disk" : d.VolumeLabel,
                    format = d.DriveFormat,
                    modified = ""
                }).ToList();

                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
                {
                    type = "fs_list_reply",
                    reqId,
                    path = "",
                    parent = "",
                    items = drives,
                    error = (string?)null
                }));
                return;
            }

            var dir = new DirectoryInfo(path);
            if (!dir.Exists)
            {
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
                {
                    type = "fs_list_reply",
                    reqId,
                    path,
                    parent = "",
                    items = Array.Empty<object>(),
                    error = "Directory does not exist."
                }));
                return;
            }

            var items = new List<object>();
            foreach (var sub in dir.GetDirectories())
            {
                try
                {
                    items.Add(new
                    {
                        name = sub.Name,
                        path = sub.FullName,
                        isDir = true,
                        size = 0L,
                        free = 0L,
                        label = "Folder",
                        format = "",
                        modified = sub.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")
                    });
                }
                catch { }
            }
            foreach (var file in dir.GetFiles())
            {
                try
                {
                    items.Add(new
                    {
                        name = file.Name,
                        path = file.FullName,
                        isDir = false,
                        size = file.Length,
                        free = 0L,
                        label = file.Extension,
                        format = "",
                        modified = file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")
                    });
                }
                catch { }
            }

            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
            {
                type = "fs_list_reply",
                reqId,
                path = dir.FullName,
                parent = dir.Parent?.FullName ?? "",
                items,
                error = (string?)null
            }));
        }
        catch (Exception ex)
        {
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
            {
                type = "fs_list_reply",
                reqId,
                path,
                parent = "",
                items = Array.Empty<object>(),
                error = ex.Message
            }));
        }
    }

    private static async Task HandleFsReadAsync(string reqId, string path, StreamWriter writer, SemaphoreSlim writeLock)
    {
        try
        {
            if (File.Exists(path))
            {
                byte[] fileBytes = await File.ReadAllBytesAsync(path);
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
                {
                    type = "fs_read_reply",
                    reqId,
                    path,
                    data = Convert.ToBase64String(fileBytes),
                    size = fileBytes.Length,
                    success = true,
                    error = (string?)null
                }));
            }
            else
            {
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
                {
                    type = "fs_read_reply",
                    reqId,
                    path,
                    success = false,
                    error = "File not found"
                }));
            }
        }
        catch (Exception ex)
        {
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
            {
                type = "fs_read_reply",
                reqId,
                path,
                success = false,
                error = ex.Message
            }));
        }
    }

    private static async Task HandleFsWriteAsync(string reqId, string path, string dataB64, StreamWriter writer, SemaphoreSlim writeLock)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            byte[] bytes = Convert.FromBase64String(dataB64);
            await File.WriteAllBytesAsync(path, bytes);
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
            {
                type = "fs_write_reply",
                reqId,
                path,
                success = true,
                size = bytes.Length
            }));
        }
        catch (Exception ex)
        {
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new
            {
                type = "fs_write_reply",
                reqId,
                path,
                success = false,
                error = ex.Message
            }));
        }
    }

    private static async Task HandleFsDeleteAsync(string reqId, string path, bool isDir, StreamWriter writer, SemaphoreSlim writeLock)
    {
        try
        {
            if (isDir && Directory.Exists(path))
            {
                Directory.Delete(path, true);
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = true }));
            }
            else if (!isDir && File.Exists(path))
            {
                File.Delete(path);
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = true }));
            }
            else
            {
                await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = false, error = "Target does not exist" }));
            }
        }
        catch (Exception ex)
        {
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = false, error = ex.Message }));
        }
    }

    private static async Task HandleFsMkdirAsync(string reqId, string path, StreamWriter writer, SemaphoreSlim writeLock)
    {
        try
        {
            Directory.CreateDirectory(path);
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "fs_mkdir_reply", reqId, path, success = true }));
        }
        catch (Exception ex)
        {
            await WriteLineLockedAsync(writer, writeLock, JsonSerializer.Serialize(new { type = "fs_mkdir_reply", reqId, path, success = false, error = ex.Message }));
        }
    }

    private async Task<string> ExecuteQuickFixAsync(string fixType)
    {
        return await Task.Run(() =>
        {
            try
            {
                switch (fixType.ToLowerInvariant())
                {
                    case "spooler":
                        RunProcessSilent("cmd.exe", "/c net stop spooler & del /Q /F /S \"%systemroot%\\System32\\Spool\\Printers\\*.*\" & net start spooler", 8000);
                        return "Print Spooler restarted & queue purged.";

                    case "dns":
                    case "network":
                        RunProcessSilent("cmd.exe", "/c ipconfig /flushdns & netsh winsock reset", 8000);
                        return "DNS flushed & Winsock reset completed.";

                    case "ram":
                        var procs = Process.GetProcesses();
                        try
                        {
                            foreach (var proc in procs)
                            {
                                try { MainWindow.EmptyWorkingSet(proc.Handle); }
                                catch { }
                            }
                        }
                        finally
                        {
                            foreach (var proc in procs)
                            {
                                try { proc.Dispose(); } catch { }
                            }
                        }
                        GC.Collect();
                        return "Physical RAM working sets trimmed & reclaimed.";

                    case "temp":
                        try
                        {
                            string tempPath = Path.GetTempPath();
                            foreach (var f in Directory.GetFiles(tempPath))
                            {
                                try { File.Delete(f); } catch { }
                            }
                        }
                        catch { }
                        return "Temporary files purged.";

                    case "lock":
                        RunProcessSilent("rundll32.exe", "user32.dll,LockWorkStation", 2000);
                        return "Workstation locked successfully.";

                    case "reboot":
                        RunProcessSilent("shutdown.exe", "/r /t 10 /c \"Reboot initiated by SVLL Central IT Admin\"", 2000);
                        return "Workstation reboot sequence initiated (10s delay).";

                    default:
                        return $"Unknown fix type: {fixType}";
                }
            }
            catch (Exception ex)
            {
                return $"Error executing fix: {ex.Message}";
            }
        });
    }

    private static void ShowWindowsNotification(string title, string body)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            try { MessageBox.Show(body, title, MessageBoxButton.OK, MessageBoxImage.Information); }
            catch { }
        });
    }

    public void StopInboundListenerOnly()
    {
        try { _inboundListener?.Stop(); } catch { }
        _inboundListener = null;
    }

    private async Task StartDirectInboundListenerAsync(CancellationToken ct)
    {
        if (SvllMeshListener.Instance.IsRunning) return;

        while (!ct.IsCancellationRequested && _isRunning && !SvllMeshListener.Instance.IsRunning)
        {
            try
            {
                _inboundListener = new TcpListener(IPAddress.Any, 5055);
                _inboundListener.Start(10);
                while (!ct.IsCancellationRequested && _isRunning && !SvllMeshListener.Instance.IsRunning)
                {
                    var tcpClient = await _inboundListener.AcceptTcpClientAsync(ct);
                    _ = Task.Run(() => HandleInboundConnectionAsync(tcpClient, ct), ct);
                }
            }
            catch (OperationCanceledException) { break; }
            catch { }
            finally
            {
                try { _inboundListener?.Stop(); } catch { }
                _inboundListener = null;
            }

            if (!ct.IsCancellationRequested && _isRunning)
            {
                try { await Task.Delay(5000, ct); } catch { break; }
            }
        }
    }

    private async Task HandleInboundConnectionAsync(TcpClient client, CancellationToken ct)
    {
        try
        {
            using (client)
            using (var stream = client.GetStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            using (var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
            {
                client.NoDelay = true;
                client.SendBufferSize = 262144;
                client.ReceiveBufferSize = 262144;
                var writeLock = new SemaphoreSlim(1, 1);
                await WriteLineLockedAsync(writer, writeLock, BuildTelemetryPacket("handshake"));

                while (!ct.IsCancellationRequested && client.Connected)
                {
                    string? line = await reader.ReadLineAsync(ct);
                    if (line == null) break;
                    line = line.Trim();
                    if (string.IsNullOrEmpty(line)) continue;
                    await ProcessAdminCommandAsync(line, writer, writeLock);
                }
            }
        }
        catch { }
        finally
        {
            MeshScreenCapture.ReleaseBuffers();
        }
    }

    private static void EnsureFirewallRule()
    {
        RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SvllNeonAgentOut5055\" dir=out action=allow protocol=TCP remoteport=5055 enable=yes", 1500);
        RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SvllNeonAgentIn5055\" dir=in action=allow protocol=TCP localport=5055 enable=yes", 1500);
    }

    /// <summary>
    /// Configures transparent Windows Firewall rules only (zero AV exclusion tampering or registry hiding).
    /// </summary>
    public static void EnsureNeonNetworkAndFirewallPolicy(string appDir)
    {
        try
        {
            RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SVLL Turbo File Share (TCP-In 5056)\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any", 2000);
            RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SVLL NEON Listener (TCP-In 5055)\" dir=in action=allow protocol=TCP localport=5055 enable=yes profile=any", 2000);

            string currentExe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            if (!string.IsNullOrEmpty(currentExe) && File.Exists(currentExe))
            {
                RunProcessSilent("netsh.exe", $"advfirewall firewall add rule name=\"SVLL NEON Workstation App\" dir=in action=allow program=\"{currentExe}\" enable=yes profile=any", 2000);
            }
        }
        catch { }
    }

    public const string AutoStartRunValueName = "SVLL-NEON-Workstation-Agent";
    public const string LegacyAutoStartRunValueName = "SVLL-IT-Workstation-Agent";
    private const string RunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedRunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string StartupApprovedRun32SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
    private const string StartupApprovedFolderSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
    private const string UserPrefsSubKeyPath = @"Software\ShreeVasuLogistics\ITWorkstation";

    /// <summary>
    /// Provisions NEON unattended remote support (RDP 3389, NEON TCP 5055, Turbo 5056, NeonAgent service).
    /// Removes forced logon/boot scheduled tasks so Windows Startup Apps preferences are strictly honored.
    /// </summary>
    public static bool ConfigureUnattendedAccess() => ConfigureUnattendedAccess(enableGuiAutoStart: null, waitForHeartbeat: false);

    public static bool ConfigureUnattendedAccess(bool? enableGuiAutoStart) => ConfigureUnattendedAccess(enableGuiAutoStart, waitForHeartbeat: false);

    public static bool ConfigureUnattendedAccess(bool? enableGuiAutoStart, bool waitForHeartbeat)
    {
#if BUILD_ADMIN
        CleanupLegacyStartupArtifacts();
        return false;
#else
        bool success = false;
        try
        {
            string exe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return false;

            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            EnsureNeonNetworkAndFirewallPolicy(appDir);

            // Enable Windows Remote Desktop (RDP)
            try
            {
                using var tsKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Control\Terminal Server", true);
                tsKey?.SetValue("fDenyTSConnections", 0, RegistryValueKind.DWord);

                using var rdpTcpKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", true);
                rdpTcpKey?.SetValue("UserAuthentication", 0, RegistryValueKind.DWord);
            }
            catch { }

            RunProcessSilent("sc.exe", "config TermService start= auto", 2000);
            RunProcessSilent("net.exe", "start TermService", 2000);
            RunProcessSilent("netsh.exe", "advfirewall firewall set rule group=\"remote desktop\" new enable=Yes", 1500);
            RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SVLL_RDP_3389_In\" dir=in action=allow protocol=TCP localport=3389 enable=yes", 1500);
            RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SVLL_NEON_5055_In\" dir=in action=allow protocol=TCP localport=5055 enable=yes", 1500);
            RunProcessSilent("netsh.exe", "advfirewall firewall add rule name=\"SVLL_TurboShare_5056_In\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any", 1500);
            RunProcessSilent("netsh.exe", $"advfirewall firewall add rule name=\"SVLL IT Workstation App\" dir=in action=allow program=\"{exe}\" enable=yes profile=any", 1500);
            MainWindow.EnsureTurboFirewallConfigured();

            try
            {
                // Bind Mesh Agent to the pan-India WAN endpoint and harden/start NeonAgent Windows service
                MeshAgentService.TryInstallLocalAgent();
                MeshAgentService.EnsureWanServerBinding();
                SvllWindowsService.InstallAndStartWindowsService(exe, lockDownPermissions: !BuildConstants.IsAdminBuild);

                // Always remove Task Scheduler logon/boot tasks so GUI auto-start cannot bypass Windows Startup Apps.
                CleanupLegacyStartupArtifacts();

                if (enableGuiAutoStart.HasValue)
                {
                    SetGuiAutoStartEnabled(enableGuiAutoStart.Value, exe);
                }
                else
                {
                    // Remove legacy forced Run entries unless the user explicitly opted into GUI auto-start
                    // and has not disabled it in Windows Startup Apps.
                    SyncGuiAutoStartState(exe);
                }

                success = true;
            }
            catch { }

            var hbTask = Task.Run(async () =>
            {
                try { await CloudSyncService.Instance.SendHeartbeatAsync(); }
                catch { }
            });
            if (waitForHeartbeat)
            {
                try { hbTask.Wait(4500); } catch { }
            }
        }
        catch { }

        return success;
#endif
    }

    /// <summary>
    /// Interprets Windows StartupApproved binary state bytes.
    /// Odd leading byte (0x01, 0x03, 0x05, 0x07...) indicates the user disabled the item in Windows Startup Apps.
    /// </summary>
    public static bool IsStartupApprovedValueDisabled(byte[]? approvalBytes)
    {
        if (approvalBytes == null || approvalBytes.Length == 0)
        {
            return false;
        }

        return (approvalBytes[0] & 0x01) == 1;
    }

    public static bool IsStartupDisabledByUser()
    {
        try
        {
            string[] entryNames = [AutoStartRunValueName, LegacyAutoStartRunValueName];
            string[] runApprovalSubKeys = [StartupApprovedRunSubKeyPath, StartupApprovedRun32SubKeyPath];

            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                foreach (var subKeyPath in runApprovalSubKeys)
                {
                    using var key = root.OpenSubKey(subKeyPath, false);
                    if (key == null) continue;
                    foreach (var entryName in entryNames)
                    {
                        if (key.GetValue(entryName) is byte[] bytes && IsStartupApprovedValueDisabled(bytes))
                        {
                            return true;
                        }
                    }
                }

                using var folderKey = root.OpenSubKey(StartupApprovedFolderSubKeyPath, false);
                if (folderKey != null)
                {
                    foreach (var shortcutName in new[] { "SVLL IT Support Workstation.lnk", "SVLL IT Workstation.lnk" })
                    {
                        if (folderKey.GetValue(shortcutName) is byte[] bytes && IsStartupApprovedValueDisabled(bytes))
                        {
                            return true;
                        }
                    }
                }
            }
        }
        catch { }

        return false;
    }

    public static bool IsGuiAutoStartOptedIn()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UserPrefsSubKeyPath, false);
            return key?.GetValue("GuiAutoStartEnabled") is int val && val == 1;
        }
        catch
        {
            return false;
        }
    }

    public static void SetGuiAutoStartEnabled(bool enabled, string? exePath = null)
    {
        try
        {
            using var prefKey = Registry.CurrentUser.CreateSubKey(UserPrefsSubKeyPath, true);
            prefKey?.SetValue("GuiAutoStartEnabled", enabled ? 1 : 0, RegistryValueKind.DWord);
        }
        catch { }

        CleanupLegacyStartupArtifacts();

        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true);
            if (!enabled || IsStartupDisabledByUser())
            {
                runKey?.DeleteValue(AutoStartRunValueName, false);
                runKey?.DeleteValue(LegacyAutoStartRunValueName, false);
                return;
            }

            string targetExe = !string.IsNullOrWhiteSpace(exePath)
                ? exePath
                : (Process.GetCurrentProcess().MainModule?.FileName ?? "");
            if (!string.IsNullOrWhiteSpace(targetExe) && File.Exists(targetExe))
            {
                runKey?.SetValue(AutoStartRunValueName, $"\"{targetExe}\" --minimized");
            }
        }
        catch { }
    }

    private static void SyncGuiAutoStartState(string exePath)
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true);
            if (IsStartupDisabledByUser() || !IsGuiAutoStartOptedIn())
            {
                runKey?.DeleteValue(AutoStartRunValueName, false);
                runKey?.DeleteValue(LegacyAutoStartRunValueName, false);
                return;
            }

            runKey?.DeleteValue(LegacyAutoStartRunValueName, false);
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
            {
                runKey?.SetValue(AutoStartRunValueName, $"\"{exePath}\" --minimized");
            }
        }
        catch { }
    }

    private static void RespectStartupApprovalState()
    {
        try
        {
            if (IsStartupDisabledByUser() || !IsGuiAutoStartOptedIn())
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true);
                runKey?.DeleteValue(AutoStartRunValueName, false);
                runKey?.DeleteValue(LegacyAutoStartRunValueName, false);
            }
        }
        catch { }
    }

    /// <summary>
    /// Removes Task Scheduler logon/boot tasks and duplicate/legacy startup Run keys or Startup folder shortcuts
    /// so Windows Startup Apps settings cleanly govern interactive startup.
    /// </summary>
    public static void CleanupLegacyStartupArtifacts()
    {
        foreach (string taskName in new[] { TrayTaskName, LegacyTrayTaskName, "SVLL-MeshAgent-Boot" })
        {
            RunProcessSilent("schtasks.exe", $"/End /TN \"{taskName}\"", 1500);
            RunProcessSilent("schtasks.exe", $"/Delete /TN \"{taskName}\" /F", 2000);
        }

        try
        {
            using var hkcuRun = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true);
            hkcuRun?.DeleteValue(LegacyAutoStartRunValueName, false);
        }
        catch { }

        try
        {
            using var hklmRun = Registry.LocalMachine.OpenSubKey(RunSubKeyPath, true);
            hklmRun?.DeleteValue(AutoStartRunValueName, false);
            hklmRun?.DeleteValue(LegacyAutoStartRunValueName, false);
        }
        catch { }

        try
        {
            foreach (var folder in new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
            })
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
                foreach (var lnk in Directory.GetFiles(folder, "*SVLL*.lnk"))
                {
                    try { File.Delete(lnk); } catch { }
                }
            }
        }
        catch { }
    }

    public static bool EnsureAutoStartInstalled()
    {
        CleanupLegacyStartupArtifacts();
        RespectStartupApprovalState();
        return IsAutoStartConfigured();
    }

    public static bool IsAutoStartConfigured()
    {
        try
        {
            if (IsStartupDisabledByUser()) return false;
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, false);
            return key?.GetValue(AutoStartRunValueName) != null;
        }
        catch { return false; }
    }

    /// <summary>
    /// Generates Task Scheduler v1.2 XML for the NEON interactive tray helper with unlimited runtime
    /// (PT0S), battery-tolerant execution, and automatic crash recovery.
    /// </summary>
    public static string BuildOnLogonTaskXml(string exePath)
    {
        string escapedExe = System.Security.SecurityElement.Escape(exePath) ?? exePath;
        return $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>SVLL NEON Remote Management Interactive Tray Helper</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <GroupId>S-1-5-32-545</GroupId>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>false</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
    <RestartOnFailure>
      <Interval>PT1M</Interval>
      <Count>99</Count>
    </RestartOnFailure>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>{escapedExe}</Command>
      <Arguments>--minimized</Arguments>
    </Exec>
  </Actions>
</Task>
""";
    }

    private static (bool AcOnline, int BatteryPercent) GetPowerStatus()
    {
        try
        {
            if (GetSystemPowerStatus(out var sps))
            {
                bool ac = sps.ACLineStatus == 1;
                int pct = sps.BatteryLifePercent <= 100 ? sps.BatteryLifePercent : -1;
                return (ac, pct);
            }
        }
        catch { }
        return (true, -1);
    }

    private static string GetBiosSerial()
    {
        if (!string.IsNullOrEmpty(_cachedBiosSerial)) return _cachedBiosSerial;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS");
            foreach (ManagementObject obj in searcher.Get())
            {
                string? s = obj["SerialNumber"]?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(s))
                {
                    _cachedBiosSerial = s;
                    return s;
                }
            }
        }
        catch { }
        _cachedBiosSerial = "N/A";
        return _cachedBiosSerial;
    }

    private static double GetCpuLoad()
    {
        try
        {
            if (GetSystemTimes(out long idle, out long kernel, out long user))
            {
                if (_meshPrevIdle != 0L)
                {
                    long dIdle = idle - _meshPrevIdle;
                    long dKernel = kernel - _meshPrevKernel;
                    long dUser = user - _meshPrevUser;
                    _meshPrevIdle = idle;
                    _meshPrevKernel = kernel;
                    _meshPrevUser = user;
                    long total = dKernel + dUser;
                    if (total > 0)
                        return Math.Clamp(Math.Round((double)(total - dIdle) / total * 100.0, 1), 0.0, 100.0);
                }
                _meshPrevIdle = idle;
                _meshPrevKernel = kernel;
                _meshPrevUser = user;
            }
        }
        catch { }
        return MainWindow.LastCpuPercentage;
    }

    private static double GetRamUsage()
    {
        try
        {
            var mem = new MainWindow.MEMORYSTATUSEX();
            if (MainWindow.GetMemoryStatus(mem))
            {
                return mem.dwMemoryLoad;
            }
        }
        catch { }
        return 0;
    }

    private static double GetCDriveFreePercent()
    {
        try
        {
            var drive = new DriveInfo("C");
            if (drive.IsReady && drive.TotalSize > 0)
            {
                return Math.Round(((double)drive.TotalFreeSpace / drive.TotalSize) * 100, 1);
            }
        }
        catch { }
        return 0;
    }

    private static void RunProcessSilent(string fileName, string arguments, int waitMs)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            p?.WaitForExit(waitMs);
        }
        catch { }
    }
}
