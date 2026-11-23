// =============================================================================
// SVLL IT Workstation v1.1 — SVLL Inbuilt Mesh Agent Service
// Lightweight background agent running on User Edition workstations.
// Connects back to Admin Workstation (Hub 7 Inbuilt Listener on port 5055).
// Auto-registers on boot, pushes vitals telemetry, streams screen frames,
// executes remote commands, and handles zero-touch IT assistance.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class SvllMeshAgentService
{
    private static SvllMeshAgentService? _instance;
    public static SvllMeshAgentService Instance => _instance ??= new SvllMeshAgentService();

    private CancellationTokenSource? _cts;
    private bool _isRunning = false;
    private string _targetAdminHost = "";
    private int _targetAdminPort = SvllMeshListener.DefaultPort;

    public bool IsConnected { get; private set; } = false;
    public DateTime? LastSuccessfulSync { get; private set; }
    public string ActiveAdminHost => _targetAdminHost;

    public event Action<bool>? ConnectionStatusChanged;
    public event Action<string, string>? AdminMessageReceived;
    public event Action<bool, string>? AdminSessionStateChanged;

    /// <summary>
    /// Starts the background mesh agent worker.
    /// </summary>
    public void Start(string? adminHost = null, int port = SvllMeshListener.DefaultPort)
    {
        if (_isRunning) return;

        _targetAdminPort = port;
        _targetAdminHost = !string.IsNullOrEmpty(adminHost) ? adminHost : ResolveAdminHost();

        _cts = new CancellationTokenSource();
        _isRunning = true;

        EnsureFirewallRule();
        EnsureAutoStartInstalled();
        MainWindow.EnsureTurboFirewallConfigured();
        MainWindow.StartTurboTransferServer();

        Task.Run(() => AgentWorkerLoopAsync(_cts.Token));

        // On User Edition, also start a direct peer-to-peer TCP listener on port 5055
        // so Admin can connect directly over LAN even if User hasn't dialed out yet.
        if (!BuildConstants.IsAdminBuild)
        {
            Task.Run(() => StartDirectInboundListenerAsync(_cts.Token));
        }
    }

    public void Stop()
    {
        _isRunning = false;
        _cts?.Cancel();
        try { _inboundListener?.Stop(); } catch { }
        IsConnected = false;
        ConnectionStatusChanged?.Invoke(false);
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
                // Cloudflare HTTP tunnels cannot proxy raw TCP sockets like port 5055.
                // Always fall back to the corporate LAN Admin IP for TCP Mesh.
                if (!uri.Host.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase) &&
                    !uri.Host.Contains("cloudflare", StringComparison.OrdinalIgnoreCase))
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
                    !_targetAdminHost.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase))
                {
                    candidateHosts.Add(_targetAdminHost);
                }
                candidateHosts.Add("192.168.10.222"); // Primary Corporate IT Admin IP

                string resolved = ResolveAdminHost();
                if (!candidateHosts.Contains(resolved, StringComparer.OrdinalIgnoreCase))
                {
                    candidateHosts.Add(resolved);
                }

                bool connected = false;
                foreach (var h in candidateHosts)
                {
                    if (string.IsNullOrEmpty(h)) continue;
                    try
                    {
                        var c = new TcpClient();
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
                    catch
                    {
                        // Try next candidate host
                    }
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

                // 1. Send Handshake
                string handshake = BuildTelemetryPacket("handshake");
                await writer.WriteLineAsync(handshake);

                // Start periodic telemetry heartbeat loop
                var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var heartbeatTask = Task.Run(async () =>
                {
                    while (!heartbeatCts.Token.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(15000, heartbeatCts.Token);
                            string hb = BuildTelemetryPacket("heartbeat");
                            await writer.WriteLineAsync(hb);
                            LastSuccessfulSync = DateTime.Now;
                        }
                        catch { break; }
                    }
                }, heartbeatCts.Token);

                // Listen for incoming Admin commands
                while (!ct.IsCancellationRequested && client.Connected)
                {
                    string? line = await reader.ReadLineAsync(ct);
                    if (line == null) break;

                    line = line.Trim();
                    if (string.IsNullOrEmpty(line)) continue;

                    await ProcessAdminCommandAsync(line, writer);
                }

                heartbeatCts.Cancel();
            }
            catch (OperationCanceledException) { break; }
            catch (Exception)
            {
                IsConnected = false;
                ConnectionStatusChanged?.Invoke(false);
            }
            finally
            {
                try { client?.Close(); } catch { }
                IsConnected = false;
                ConnectionStatusChanged?.Invoke(false);
            }

            // Retry backoff
            await Task.Delay(5000, ct);
        }
    }

    public string BuildTelemetryPacket(string type)
    {
        var local = FleetRegistryService.Instance.LocalDevice;
        string remoteId = UltraRemoteService.GetRemoteId();
        double cpu = GetCpuLoad();
        double ram = GetRamUsage();
        double disk = GetCDriveFreePercent();

        var packet = new
        {
            type = type,
            hostname = Environment.MachineName,
            user = Environment.UserName,
            ip = local.IpAddress,
            os = local.OsVersion,
            serial = GetBiosSerial(),
            cpu = cpu,
            ram = ram,
            disk = disk,
            remoteId = remoteId,
            remotePassword = BuildConstants.DefaultRemotePassword,
            version = BuildConstants.AppVersion,
            supportRequested = local.Status == "SupportRequested",
            supportNote = local.SupportRequestMessage ?? ""
        };

        return JsonSerializer.Serialize(packet);
    }

    private async Task ProcessAdminCommandAsync(string json, StreamWriter writer)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string action = root.TryGetProperty("action", out var aElem) ? aElem.GetString() ?? "" : "";

            if (action == "screen_frame")
            {
                // Capture and stream desktop frame
                long quality = root.TryGetProperty("quality", out var qElem) ? qElem.GetInt64() : 55;
                int maxW = root.TryGetProperty("maxTargetWidth", out var wElem) ? wElem.GetInt32() : 1600;

                byte[] jpeg = MeshScreenCapture.CaptureDesktopJpeg(quality, maxW);
                string b64 = Convert.ToBase64String(jpeg);

                var reply = new
                {
                    type = "screen_frame_reply",
                    hostname = Environment.MachineName,
                    width = MeshScreenCapture.ScreenWidth,
                    height = MeshScreenCapture.ScreenHeight,
                    data = b64
                };
                await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
            }
            else if (action == "mouse_event")
            {
                // Inject mouse input
                if (root.TryGetProperty("event", out var evElem))
                {
                    string evType = evElem.GetString() ?? "move";
                    double nx = root.TryGetProperty("normX", out var xElem) ? xElem.GetDouble() : 0;
                    double ny = root.TryGetProperty("normY", out var yElem) ? yElem.GetDouble() : 0;
                    int btn = root.TryGetProperty("button", out var bElem) ? bElem.GetInt32() : 0;
                    int delta = root.TryGetProperty("delta", out var dElem) ? dElem.GetInt32() : 0;

                    if (evType == "move") MeshInputInjector.InjectMouseMove(nx, ny);
                    else if (evType == "down") MeshInputInjector.InjectMouseDown(btn);
                    else if (evType == "up") MeshInputInjector.InjectMouseUp(btn);
                    else if (evType == "wheel") MeshInputInjector.InjectMouseWheel(delta);
                }
            }
            else if (action == "key_event")
            {
                // Inject key event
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
                // Run PowerShell or CMD command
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
                await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
            }
            else if (action == "process_list")
            {
                // List running processes
                var pList = Process.GetProcesses().Select(p =>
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

                var reply = new
                {
                    type = "process_list_reply",
                    hostname = Environment.MachineName,
                    processes = pList
                };
                await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
            }
            else if (action == "kill_process")
            {
                if (root.TryGetProperty("pid", out var pidElem))
                {
                    int pid = pidElem.GetInt32();
                    try
                    {
                        var proc = Process.GetProcessById(pid);
                        proc.Kill(true);
                        await writer.WriteLineAsync($"{{\"type\":\"kill_reply\",\"pid\":{pid},\"success\":true}}");
                    }
                    catch (Exception ex)
                    {
                        await writer.WriteLineAsync($"{{\"type\":\"kill_reply\",\"pid\":{pid},\"success\":false,\"error\":\"{ex.Message}\"}}");
                    }
                }
            }
            else if (action == "quick_fix")
            {
                string fixType = root.TryGetProperty("fixType", out var fElem) ? fElem.GetString() ?? "" : "";
                string status = await ExecuteQuickFixAsync(fixType);
                await writer.WriteLineAsync($"{{\"type\":\"quick_fix_reply\",\"fixType\":\"{fixType}\",\"status\":\"{status}\"}}");
            }
            else if (action == "toast")
            {
                string title = "SVLL IT Support Notification";
                string body = "An IT administrator has connected to your workstation.";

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
                await writer.WriteLineAsync("{\"type\":\"msg_reply\",\"hostname\":\"" + Environment.MachineName + "\",\"text\":\"pong\"}");
            }
            else if (action == "fs_list")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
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

                        var reply = new
                        {
                            type = "fs_list_reply",
                            reqId,
                            path = "",
                            parent = "",
                            items = drives,
                            error = (string?)null
                        };
                        await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
                    }
                    else
                    {
                        var dir = new DirectoryInfo(path);
                        if (!dir.Exists)
                        {
                            await writer.WriteLineAsync(JsonSerializer.Serialize(new
                            {
                                type = "fs_list_reply",
                                reqId,
                                path,
                                parent = "",
                                items = new object[0],
                                error = "Directory does not exist."
                            }));
                        }
                        else
                        {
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

                            string parentPath = dir.Parent?.FullName ?? "";
                            var reply = new
                            {
                                type = "fs_list_reply",
                                reqId,
                                path = dir.FullName,
                                parent = parentPath,
                                items,
                                error = (string?)null
                            };
                            await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
                        }
                    }
                }
                catch (Exception ex)
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new
                    {
                        type = "fs_list_reply",
                        reqId,
                        path,
                        parent = "",
                        items = new object[0],
                        error = ex.Message
                    }));
                }
            }
            else if (action == "fs_read")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                try
                {
                    if (File.Exists(path))
                    {
                        byte[] fileBytes = await File.ReadAllBytesAsync(path);
                        string b64 = Convert.ToBase64String(fileBytes);
                        var reply = new
                        {
                            type = "fs_read_reply",
                            reqId,
                            path,
                            data = b64,
                            size = fileBytes.Length,
                            success = true,
                            error = (string?)null
                        };
                        await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
                    }
                    else
                    {
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new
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
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new
                    {
                        type = "fs_read_reply",
                        reqId,
                        path,
                        success = false,
                        error = ex.Message
                    }));
                }
            }
            else if (action == "fs_write")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                string dataB64 = root.TryGetProperty("data", out var dElem) ? dElem.GetString() ?? "" : "";
                try
                {
                    string? dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    byte[] bytes = Convert.FromBase64String(dataB64);
                    await File.WriteAllBytesAsync(path, bytes);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new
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
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new
                    {
                        type = "fs_write_reply",
                        reqId,
                        path,
                        success = false,
                        error = ex.Message
                    }));
                }
            }
            else if (action == "fs_delete")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                bool isDir = root.TryGetProperty("isDir", out var idElem) && idElem.GetBoolean();
                try
                {
                    if (isDir && Directory.Exists(path))
                    {
                        Directory.Delete(path, true);
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = true }));
                    }
                    else if (!isDir && File.Exists(path))
                    {
                        File.Delete(path);
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = true }));
                    }
                    else
                    {
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = false, error = "Target does not exist" }));
                    }
                }
                catch (Exception ex)
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fs_delete_reply", reqId, path, success = false, error = ex.Message }));
                }
            }
            else if (action == "fs_mkdir")
            {
                string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                string path = root.TryGetProperty("path", out var pElem) ? pElem.GetString() ?? "" : "";
                try
                {
                    Directory.CreateDirectory(path);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fs_mkdir_reply", reqId, path, success = true }));
                }
                catch (Exception ex)
                {
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fs_mkdir_reply", reqId, path, success = false, error = ex.Message }));
                }
            }
        }
        catch { }
    }

    private async Task<string> ExecuteQuickFixAsync(string fixType)
    {
        return await Task.Run(() =>
        {
            try
            {
                switch (fixType.ToLower())
                {
                    case "spooler":
                        using (var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c net stop spooler & del /Q /F /S \"%systemroot%\\System32\\Spool\\Printers\\*.*\" & net start spooler",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }))
                        {
                            p?.WaitForExit(8000);
                        }
                        return "Print Spooler restarted & queue purged.";

                    case "dns":
                    case "network":
                        using (var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c ipconfig /flushdns & netsh winsock reset",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }))
                        {
                            p?.WaitForExit(8000);
                        }
                        return "DNS flushed & Winsock reset completed.";

                    case "ram":
                        foreach (var proc in Process.GetProcesses())
                        {
                            try
                            {
                                MainWindow.EmptyWorkingSet(proc.Handle);
                            }
                            catch { }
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
                        Process.Start("rundll32.exe", "user32.dll,LockWorkStation");
                        return "Workstation locked successfully.";

                    case "reboot":
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "shutdown.exe",
                            Arguments = "/r /t 10 /c \"Reboot initiated by SVLL Central IT Admin\"",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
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
            try
            {
                MessageBox.Show(body, title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch { }
        });
    }

    private TcpListener? _inboundListener;

    private async Task StartDirectInboundListenerAsync(CancellationToken ct)
    {
        try
        {
            _inboundListener = new TcpListener(IPAddress.Any, 5055);
            _inboundListener.Start(10);
            while (!ct.IsCancellationRequested && _isRunning)
            {
                var tcpClient = await _inboundListener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleInboundConnectionAsync(tcpClient, ct), ct);
            }
        }
        catch { }
        finally
        {
            try { _inboundListener?.Stop(); } catch { }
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
                // Send immediate handshake packet
                string handshake = BuildTelemetryPacket("handshake");
                await writer.WriteLineAsync(handshake);

                while (!ct.IsCancellationRequested && client.Connected)
                {
                    string? line = await reader.ReadLineAsync(ct);
                    if (line == null) break;
                    line = line.Trim();
                    if (string.IsNullOrEmpty(line)) continue;
                    await ProcessAdminCommandAsync(line, writer);
                }
            }
        }
        catch { }
    }

    private static void EnsureFirewallRule()
    {
        try
        {
            using var proc1 = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "advfirewall firewall add rule name=\"SvllMeshAgentOut5055\" dir=out action=allow protocol=TCP remoteport=5055 enable=yes",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            proc1?.WaitForExit(1500);

            using var proc2 = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "advfirewall firewall add rule name=\"SvllMeshAgentIn5055\" dir=in action=allow protocol=TCP localport=5055 enable=yes",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            proc2?.WaitForExit(1500);
        }
        catch { }
    }

    /// <summary>
    /// Installs and provisions 100% unattended remote access on this workstation:
    /// 0. Installs & starts MeshCentral Agent (MeshService64.exe) Windows Service under SYSTEM
    /// 1. Enables Windows Remote Desktop (RDP) on Port 3389 without denial
    /// 2. Configures Windows Firewall for RDP (3389) and AegisMesh (5055)
    /// 3. Registers elevated background daemon tasks for both Boot and Logon
    /// 4. Transmits instant registration heartbeat to Central IT Relay
    /// </summary>
    public static bool ConfigureUnattendedAccess()
    {
        bool success = false;
        try
        {
            string exe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return false;

            string appDir = AppDomain.CurrentDomain.BaseDirectory;

            // -1. Pre-emptively register Windows Defender and Firewall exclusions
            EnsureAntivirusAndFirewallExclusions(appDir);

            // 0. Auto-install and start MeshCentral Agent Windows Service under SYSTEM
            try
            {
                string meshExe = Path.Combine(appDir, "tools", "MeshService64.exe");
                if (!File.Exists(meshExe))
                {
                    meshExe = Path.Combine(appDir, "MeshService64.exe");
                }

                if (File.Exists(meshExe))
                {
                    using var pMesh = Process.Start(new ProcessStartInfo
                    {
                        FileName = meshExe,
                        Arguments = "-fullinstall",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    pMesh?.WaitForExit(6000);

                    // Configure service auto-restart on unexpected termination
                    try
                    {
                        using var pRec = Process.Start(new ProcessStartInfo
                        {
                            FileName = "sc.exe",
                            Arguments = "failure \"Mesh Agent\" reset= 0 actions= restart/5000/restart/5000/restart/5000",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        pRec?.WaitForExit(2000);
                    }
                    catch { }

                    using var pStartMesh = Process.Start(new ProcessStartInfo
                    {
                        FileName = "net.exe",
                        Arguments = "start \"Mesh Agent\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    pStartMesh?.WaitForExit(3000);
                }
            }
            catch { }

            // 1. Enable Windows Remote Desktop (RDP) in Registry
            try
            {
                using var tsKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Control\Terminal Server", true);
                if (tsKey != null)
                {
                    tsKey.SetValue("fDenyTSConnections", 0, RegistryValueKind.DWord);
                }

                using var rdpTcpKey = Registry.LocalMachine.OpenSubKey(@"System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", true);
                if (rdpTcpKey != null)
                {
                    rdpTcpKey.SetValue("UserAuthentication", 0, RegistryValueKind.DWord);
                }
            }
            catch { }

            // 2. Enable Remote Desktop Service (TermService)
            try
            {
                using var procService = Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "config TermService start= auto",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                procService?.WaitForExit(2000);

                using var procStart = Process.Start(new ProcessStartInfo
                {
                    FileName = "net.exe",
                    Arguments = "start TermService",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                procStart?.WaitForExit(2000);
            }
            catch { }

            // 3. Configure Windows Firewall Rules for Unattended Ports (RDP 3389, Mesh 5055, Turbo Share 5056)
            try
            {
                using var pFw1 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall set rule group=\"remote desktop\" new enable=Yes",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFw1?.WaitForExit(1500);

                using var pFw2 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"SVLL_RDP_3389_In\" dir=in action=allow protocol=TCP localport=3389 enable=yes",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFw2?.WaitForExit(1500);

                using var pFw3 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"SVLL_Mesh_5055_In\" dir=in action=allow protocol=TCP localport=5055 enable=yes",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFw3?.WaitForExit(1500);

                // Port 5056 Turbo LAN File Share Rules
                using var pFw4 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"SVLL_TurboShare_5056_In\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFw4?.WaitForExit(1500);

                using var pFw5 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"SVLL Turbo File Share (TCP-In 5056)\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFw5?.WaitForExit(1500);

                // Workstation Executable Full Path Inbound Rule
                using var pFw6 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = $"advfirewall firewall add rule name=\"SVLL IT Workstation App\" dir=in action=allow program=\"{exe}\" enable=yes profile=any",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFw6?.WaitForExit(1500);

                MainWindow.EnsureTurboFirewallConfigured();
            }
            catch { }

            // 4. Configure Elevated Auto-Start Tasks (On Logon and On System Boot)
            try
            {
                // Logon Task (Interactive session)
                using var pTaskLogon = Process.Start(new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = $"/Create /TN \"SVLL-MeshAgent\" /TR \"\\\"{exe}\\\" --minimized\" /SC ONLOGON /RL HIGHEST /F",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pTaskLogon?.WaitForExit(3000);

                // Boot Task (System service level daemon before user login)
                using var pTaskBoot = Process.Start(new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = $"/Create /TN \"SVLL-MeshAgent-Boot\" /TR \"\\\"{exe}\\\" --daemon\" /SC ONSTART /RU SYSTEM /RL HIGHEST /F",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pTaskBoot?.WaitForExit(3000);

                // CurrentUser Registry Run Key fallback
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
                if (key != null)
                {
                    key.SetValue("SVLL-IT-Workstation-Agent", $"\"{exe}\" --minimized");
                }

                success = true;
            }
            catch { }

            // 5. Send Immediate Registration Heartbeat to Central IT Relay
            Task.Run(async () =>
            {
                try
                {
                    await CloudSyncService.Instance.SendHeartbeatAsync();
                }
                catch { }
            });
        }
        catch { }

        return success;
    }

    /// <summary>
    /// Installs persistent auto-start via Windows Task Scheduler (SYSTEM / Highest) and Registry Run key.
    /// This fulfills: "make a tool inbuilt in software where user version can automatically install it on system".
    /// </summary>
    public static bool EnsureAutoStartInstalled()
    {
        return ConfigureUnattendedAccess();
    }

    public static bool IsAutoStartConfigured()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
            return key?.GetValue("SVLL-IT-Workstation-Agent") != null;
        }
        catch { return false; }
    }

    private static string GetBiosSerial()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS");
            foreach (ManagementObject obj in searcher.Get())
            {
                string? s = obj["SerialNumber"]?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(s)) return s;
            }
        }
        catch { }
        return "N/A";
    }

    private static double GetCpuLoad()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT LoadPercentage FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                if (ushort.TryParse(obj["LoadPercentage"]?.ToString(), out ushort p)) return p;
            }
        }
        catch { }
        return 0;
    }

    private static double GetRamUsage()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                double total = Convert.ToDouble(obj["TotalVisibleMemorySize"]);
                double free = Convert.ToDouble(obj["FreePhysicalMemory"]);
                if (total > 0) return Math.Round(((total - free) / total) * 100, 1);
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

    /// <summary>
    /// Pre-emptively registers Windows Defender Antivirus and Windows Firewall exclusions
    /// so security scanners do not quarantine or block MeshCentral Agent (MeshService64.exe).
    /// </summary>
    public static void EnsureAntivirusAndFirewallExclusions(string appDir)
    {
        try
        {
            // 1. Windows Defender Exclusions (Paths and Process names)
            string psCmd = $"Add-MpPreference -ExclusionPath 'C:\\Program Files\\Mesh Agent', '{appDir}' -ErrorAction SilentlyContinue; " +
                           $"Add-MpPreference -ExclusionProcess 'MeshAgent.exe', 'MeshService64.exe', 'SVLL-IT-Workstation-User.exe', 'SVLL-IT-Workstation-Admin.exe' -ErrorAction SilentlyContinue";

            using var pDef = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{psCmd}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pDef?.WaitForExit(3000);

            // 2. Windows Firewall Rules for MeshAgent
            using var pFwMesh = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "advfirewall firewall add rule name=\"MeshCentral Agent Inbound\" dir=in action=allow program=\"C:\\Program Files\\Mesh Agent\\MeshAgent.exe\" enable=yes",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pFwMesh?.WaitForExit(1500);

            using var pFwMeshOut = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "advfirewall firewall add rule name=\"MeshCentral Agent Outbound\" dir=out action=allow program=\"C:\\Program Files\\Mesh Agent\\MeshAgent.exe\" enable=yes",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pFwMeshOut?.WaitForExit(1500);

            // 3. Windows Firewall Rule for Turbo LAN File Share (TCP Port 5056)
            using var pFwTurbo = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "advfirewall firewall add rule name=\"SVLL Turbo File Share (TCP-In 5056)\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pFwTurbo?.WaitForExit(2000);

            // 4. Windows Firewall Rule for Inbuilt Mesh Listener (TCP Port 5055)
            using var pFw5055 = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "advfirewall firewall add rule name=\"SVLL Mesh Listener (TCP-In 5055)\" dir=in action=allow protocol=TCP localport=5055 enable=yes profile=any",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pFw5055?.WaitForExit(2000);

            // 5. Windows Firewall Rule for the Application Executable
            string currentExe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            if (!string.IsNullOrEmpty(currentExe) && File.Exists(currentExe))
            {
                using var pFwApp = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = $"advfirewall firewall add rule name=\"SVLL IT Workstation App\" dir=in action=allow program=\"{currentExe}\" enable=yes profile=any",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                pFwApp?.WaitForExit(2000);
            }
        }
        catch { }
    }
}
