// =============================================================================
// SVLL IT Workstation v1.1 — Inbuilt Mesh Listener Service
// Embedded TCP & Telemetry Listener running inside Admin Edition (Hub 7).
// Listens on Port 5055 for live connections from SVLL Mesh Agents on User PCs.
// Provides live 60 FPS remote desktop streaming, remote interactive terminal,
// process manager, 1-click auto-repairs, acoustic downtime chimes, and fleet vitals.
// =============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public class ConnectedMeshClient
{
    public string Hostname { get; set; } = "";
    public string IpAddress { get; set; } = "";
    public string LoggedInUser { get; set; } = "";
    public string OsVersion { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public double CpuLoad { get; set; } = 0.0;
    public double RamUsage { get; set; } = 0.0;
    public double DiskFree { get; set; } = 0.0;
    public string RemoteId { get; set; } = "";
    public string RemotePassword { get; set; } = BuildConstants.DefaultRemotePassword;
    public string AgentEngine { get; set; } = "";
    public int MonitorCount { get; set; } = 1;
    public bool SupportRequested { get; set; } = false;
    public string SupportNote { get; set; } = "";
    public DateTime ConnectedAt { get; set; } = DateTime.Now;
    public DateTime LastHeartbeat { get; set; } = DateTime.Now;

    [System.Text.Json.Serialization.JsonIgnore]
    public TcpClient? Socket { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public StreamWriter? Writer { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public SemaphoreSlim WriteLock { get; } = new(1, 1);
}

public class SvllMeshListener
{
    private static SvllMeshListener? _instance;
    public static SvllMeshListener Instance => _instance ??= new SvllMeshListener();

    public const int DefaultPort = 5055;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private readonly ConcurrentDictionary<string, ConnectedMeshClient> _clients = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pendingFsRequests = new();

    public bool IsRunning { get; private set; } = false;
    public int ActivePort { get; private set; } = DefaultPort;

    public event Action<ConnectedMeshClient>? ClientConnected;
    public event Action<string>? ClientDisconnected;
    public event Action<ConnectedMeshClient>? ClientTelemetryUpdated;
    public event Action<string, string>? MessageReceived;
    public event Action<string, string>? SupportBeaconTriggered;
    public event Action<string, int, int, string>? ScreenFrameReceived;
    public event Action<string, int, int, string, bool>? ScreenFrameStatusReceived;
    public event Action<string, string, string, int>? CommandOutputReceived;
    public event Action<string, string>? ProcessListReceived;
    public event Action<string, string, string>? QuickFixReported;
    public event Action<string, List<NeonMonitorInfo>>? MonitorsListReceived;
    public event Action<string, string>? ClipboardReceived;
    public event Action<string, string>? InventoryReceived;

    public int ConnectedCount => _clients.Count;
    public ConnectedMeshClient[] GetAllClients() => _clients.Values.ToArray();

    public ConnectedMeshClient? GetClient(string hostnameOrIp)
    {
        if (string.IsNullOrEmpty(hostnameOrIp)) return null;

        if (_clients.TryGetValue(hostnameOrIp, out var client))
            return client;

        string stripped = hostnameOrIp.Replace("SVLL-", "", StringComparison.OrdinalIgnoreCase).Trim();

        return _clients.Values.FirstOrDefault(c =>
            c.Hostname.Equals(hostnameOrIp, StringComparison.OrdinalIgnoreCase) ||
            c.IpAddress.Equals(hostnameOrIp, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(c.RemoteId) && c.RemoteId.Equals(hostnameOrIp, StringComparison.OrdinalIgnoreCase)) ||
            c.Hostname.Equals(stripped, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Starts the Inbuilt Mesh Listener on the specified port.
    /// Opens the Windows Firewall rule automatically if elevated.
    /// </summary>
    public bool Start(int port = DefaultPort)
    {
        if (IsRunning) return true;

        try
        {
            ActivePort = port;
            _ = Task.Run(() => EnsureFirewallRuleOpen(port));

            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start(100);
            _cts = new CancellationTokenSource();
            IsRunning = true;

            Task.Run(() => ListenLoopAsync(_listener, _cts.Token));
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SvllMeshListener] Start failed: {ex.Message}");
            IsRunning = false;
            return false;
        }
    }

    public void Stop()
    {
        if (!IsRunning) return;

        IsRunning = false;
        _cts?.Cancel();

        try { _listener?.Stop(); } catch { }
        _listener = null;

        foreach (var c in _clients.Values)
        {
            try { c.Writer?.Dispose(); } catch { }
            try { c.Socket?.Close(); } catch { }
        }
        _clients.Clear();
    }

    private async Task ListenLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && IsRunning)
        {
            try
            {
                var socket = await listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(socket, ct), ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                if (!IsRunning) break;
                Debug.WriteLine($"[SvllMeshListener] Accept error: {ex.Message}");
                await Task.Delay(500, ct);
            }
        }
    }

    private async Task HandleClientAsync(TcpClient socket, CancellationToken ct)
    {
        string clientIp = (socket.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "";
        string registeredHostname = "";
        ConnectedMeshClient? meshClient = null;

        try
        {
            socket.NoDelay = true;
            socket.SendBufferSize = 262144;
            socket.ReceiveBufferSize = 262144;
            var stream = socket.GetStream();
            var reader = new StreamReader(stream, Encoding.UTF8);
            var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            while (!ct.IsCancellationRequested && socket.Connected)
            {
                string? line = await reader.ReadLineAsync(ct);
                if (line == null) break;

                line = line.Trim();
                if (string.IsNullOrEmpty(line)) continue;

                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var root = doc.RootElement;
                    string type = root.TryGetProperty("type", out var tElem) ? tElem.GetString() ?? "" : "";

                    if (type == "handshake" || type == "heartbeat")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? "" : "";
                        if (string.IsNullOrEmpty(host)) host = clientIp;

                        registeredHostname = host;

                        bool isNew = meshClient == null;
                        if (isNew)
                        {
                            meshClient = new ConnectedMeshClient
                            {
                                Hostname = host,
                                IpAddress = !string.IsNullOrEmpty(clientIp) ? clientIp : (root.TryGetProperty("ip", out var ipElem) ? ipElem.GetString() ?? "" : ""),
                                LoggedInUser = root.TryGetProperty("user", out var uElem) ? uElem.GetString() ?? "" : "",
                                OsVersion = root.TryGetProperty("os", out var osElem) ? osElem.GetString() ?? "" : "",
                                SerialNumber = root.TryGetProperty("serial", out var sElem) ? sElem.GetString() ?? "" : "",
                                RemoteId = root.TryGetProperty("remoteId", out var rElem) ? rElem.GetString() ?? "" : "",
                                RemotePassword = root.TryGetProperty("remotePassword", out var pElem) ? pElem.GetString() ?? BuildConstants.DefaultRemotePassword : BuildConstants.DefaultRemotePassword,
                                ConnectedAt = DateTime.Now,
                                LastHeartbeat = DateTime.Now,
                                Socket = socket,
                                Writer = writer
                            };
                            _clients[host] = meshClient;
                        }

                        if (meshClient != null)
                        {
                            meshClient.LastHeartbeat = DateTime.Now;
                            if (root.TryGetProperty("cpu", out var cpuElem)) meshClient.CpuLoad = cpuElem.GetDouble();
                            if (root.TryGetProperty("ram", out var ramElem)) meshClient.RamUsage = ramElem.GetDouble();
                            if (root.TryGetProperty("disk", out var diskElem)) meshClient.DiskFree = diskElem.GetDouble();
                            if (root.TryGetProperty("remoteId", out var rElem)) meshClient.RemoteId = rElem.GetString() ?? meshClient.RemoteId;
                            if (root.TryGetProperty("agentEngine", out var engElem)) meshClient.AgentEngine = engElem.GetString() ?? meshClient.AgentEngine;
                            if (root.TryGetProperty("monitors", out var monElem) && monElem.ValueKind == JsonValueKind.Number) meshClient.MonitorCount = monElem.GetInt32();

                            bool prevBeacon = meshClient.SupportRequested;
                            if (root.TryGetProperty("supportRequested", out var reqElem)) meshClient.SupportRequested = reqElem.GetBoolean();
                            if (root.TryGetProperty("supportNote", out var noteElem)) meshClient.SupportNote = noteElem.GetString() ?? "";

                            // If beacon newly requested, trigger chime!
                            if (!prevBeacon && meshClient.SupportRequested)
                            {
                                PlaySupportChime();
                                SupportBeaconTriggered?.Invoke(host, meshClient.SupportNote);
                            }

                            UpdateFleetRegistry(meshClient);

                            if (isNew)
                            {
                                ClientConnected?.Invoke(meshClient);
                                await meshClient.WriteLock.WaitAsync(ct);
                                try { await writer.WriteLineAsync("{\"status\":\"ok\",\"action\":\"registered\",\"serverTime\":\"" + DateTime.UtcNow.ToString("O") + "\"}"); }
                                finally { meshClient.WriteLock.Release(); }
                            }
                            else
                            {
                                ClientTelemetryUpdated?.Invoke(meshClient);
                                await meshClient.WriteLock.WaitAsync(ct);
                                try { await writer.WriteLineAsync("{\"status\":\"ok\",\"action\":\"pong\"}"); }
                                finally { meshClient.WriteLock.Release(); }
                            }
                        }
                    }
                    else if (type == "screen_frame_reply")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        int w = root.TryGetProperty("width", out var wElem) ? wElem.GetInt32() : 1920;
                        int h = root.TryGetProperty("height", out var hgElem) ? hgElem.GetInt32() : 1080;
                        string b64 = root.TryGetProperty("data", out var dElem) ? dElem.GetString() ?? "" : "";
                        ScreenFrameReceived?.Invoke(host, w, h, b64);
                        ScreenFrameStatusReceived?.Invoke(host, w, h, b64, false);
                    }
                    else if (type == "screen_frame_unchanged")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        int w = root.TryGetProperty("width", out var wElem) ? wElem.GetInt32() : 1920;
                        int h = root.TryGetProperty("height", out var hgElem) ? hgElem.GetInt32() : 1080;
                        ScreenFrameStatusReceived?.Invoke(host, w, h, "", true);
                    }
                    else if (type == "exec_reply")
                    {
                        string cmdId = root.TryGetProperty("cmdId", out var cElem) ? cElem.GetString() ?? "" : "";
                        string stdout = root.TryGetProperty("stdout", out var oElem) ? oElem.GetString() ?? "" : "";
                        string stderr = root.TryGetProperty("stderr", out var eElem) ? eElem.GetString() ?? "" : "";
                        int exitCode = root.TryGetProperty("exitCode", out var xElem) ? xElem.GetInt32() : 0;
                        CommandOutputReceived?.Invoke(cmdId, stdout, stderr, exitCode);
                    }
                    else if (type == "process_list_reply")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        string rawJson = root.GetRawText();
                        ProcessListReceived?.Invoke(host, rawJson);
                    }
                    else if (type == "quick_fix_reply")
                    {
                        string fix = root.TryGetProperty("fixType", out var fElem) ? fElem.GetString() ?? "" : "";
                        string status = root.TryGetProperty("status", out var sElem) ? sElem.GetString() ?? "" : "";
                        QuickFixReported?.Invoke(registeredHostname, fix, status);
                    }
                    else if (type == "monitors_list_reply")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        var list = ParseMonitorList(root);
                        MonitorsListReceived?.Invoke(host, list);
                    }
                    else if (type == "clipboard_reply")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        string text = root.TryGetProperty("text", out var cElem) ? cElem.GetString() ?? "" : "";
                        ClipboardReceived?.Invoke(host, text);
                    }
                    else if (type == "neon_inventory_reply")
                    {
                        string host = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        InventoryReceived?.Invoke(host, root.GetRawText());
                    }
                    else if (type == "msg_reply")
                    {
                        string sender = root.TryGetProperty("hostname", out var hElem) ? hElem.GetString() ?? registeredHostname : registeredHostname;
                        string text = root.TryGetProperty("text", out var txtElem) ? txtElem.GetString() ?? "" : "";
                        MessageReceived?.Invoke(sender, text);
                    }
                    else if (type == "fs_list_reply" || type == "fs_read_reply" || type == "fs_write_reply" || type == "fs_delete_reply" || type == "fs_mkdir_reply")
                    {
                        string reqId = root.TryGetProperty("reqId", out var rElem) ? rElem.GetString() ?? "" : "";
                        if (!string.IsNullOrEmpty(reqId) && _pendingFsRequests.TryGetValue(reqId, out var tcs))
                        {
                            tcs.TrySetResult(root.GetRawText());
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[SvllMeshListener] JSON parse error: {ex.Message}");
                }
            }
        }
        catch { }
        finally
        {
            if (!string.IsNullOrEmpty(registeredHostname))
            {
                _clients.TryRemove(registeredHostname, out _);
                ClientDisconnected?.Invoke(registeredHostname);
            }
            try { socket.Close(); } catch { }
        }
    }

    private void PlaySupportChime()
    {
        Task.Run(() =>
        {
            try
            {
                Console.Beep(1318, 180);
                Thread.Sleep(80);
                Console.Beep(1760, 250);
            }
            catch
            {
                try { SystemSounds.Exclamation.Play(); } catch { }
            }
        });
    }

    private void UpdateFleetRegistry(ConnectedMeshClient c)
    {
        try
        {
            var item = new RemoteDeviceItem
            {
                Hostname = c.Hostname,
                IpAddress = c.IpAddress,
                LoggedInUser = c.LoggedInUser,
                OsVersion = c.OsVersion,
                SerialNumber = c.SerialNumber,
                RemoteId = c.RemoteId,
                RemotePassword = c.RemotePassword,
                RemoteEngine = "InbuiltMesh",
                AgentEngine = c.AgentEngine,
                MonitorCount = c.MonitorCount,
                CpuLoadPercent = c.CpuLoad,
                RamUsagePercent = c.RamUsage,
                DiskFreePercent = c.DiskFree,
                Status = c.SupportRequested ? "SupportRequested" : "Online",
                SupportRequestMessage = c.SupportNote,
                MeshAgentRunning = true,
                LastSeen = DateTime.Now
            };
            FleetRegistryService.Instance.RegisterOrUpdateDevice(item);
        }
        catch { }
    }

    public async Task<bool> SendRawCommandAsync(string hostnameOrIp, object packet)
    {
        var client = GetClient(hostnameOrIp);
        if (client?.Writer == null || client.Socket == null || !client.Socket.Connected)
            return false;

        await client.WriteLock.WaitAsync();
        try
        {
            string json = JsonSerializer.Serialize(packet);
            await client.Writer.WriteLineAsync(json);
            return true;
        }
        catch { return false; }
        finally
        {
            client.WriteLock.Release();
        }
    }

    public async Task<bool> RequestScreenFrameAsync(string hostnameOrIp, long quality = 50, int maxTargetWidth = 1366, bool force = false, int monitorIndex = 0)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "screen_frame",
            quality = quality,
            maxTargetWidth = maxTargetWidth,
            force = force,
            monitorIndex = monitorIndex
        });
    }

    public async Task<bool> SendMouseEventAsync(string hostnameOrIp, string evType, double normX, double normY, int button = 0, int delta = 0, int monitorIndex = 0)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "mouse_event",
            @event = evType,
            normX = normX,
            normY = normY,
            button = button,
            delta = delta,
            monitorIndex = monitorIndex
        });
    }

    public async Task<bool> RequestMonitorsAsync(string hostnameOrIp)
    {
        return await SendRawCommandAsync(hostnameOrIp, new { action = "monitors_list" });
    }

    public async Task<bool> RequestClipboardAsync(string hostnameOrIp)
    {
        return await SendRawCommandAsync(hostnameOrIp, new { action = "clipboard_get", reqId = Guid.NewGuid().ToString("N") });
    }

    public async Task<bool> SetRemoteClipboardAsync(string hostnameOrIp, string text)
    {
        return await SendRawCommandAsync(hostnameOrIp, new { action = "clipboard_set", text = text ?? "" });
    }

    public async Task<bool> RequestInventoryAsync(string hostnameOrIp)
    {
        return await SendRawCommandAsync(hostnameOrIp, new { action = "neon_inventory" });
    }

    internal static List<NeonMonitorInfo> ParseMonitorList(JsonElement root)
    {
        var list = new List<NeonMonitorInfo>();
        if (root.TryGetProperty("monitors", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                int idx = item.TryGetProperty("Index", out var iEl) ? iEl.GetInt32() : (item.TryGetProperty("index", out var ilEl) ? ilEl.GetInt32() : list.Count);
                string dev = item.TryGetProperty("DeviceName", out var dEl) ? dEl.GetString() ?? $"Display {idx + 1}" : $"Display {idx + 1}";
                int left = item.TryGetProperty("Left", out var lEl) ? lEl.GetInt32() : 0;
                int top = item.TryGetProperty("Top", out var tEl) ? tEl.GetInt32() : 0;
                int width = item.TryGetProperty("Width", out var wEl) ? wEl.GetInt32() : 1920;
                int height = item.TryGetProperty("Height", out var hEl) ? hEl.GetInt32() : 1080;
                bool primary = item.TryGetProperty("IsPrimary", out var pEl) && pEl.GetBoolean();
                list.Add(new NeonMonitorInfo(idx, dev, left, top, width, height, primary));
            }
        }
        return list;
    }

    public async Task<bool> SendKeyEventAsync(string hostnameOrIp, string evType, ushort keyCode)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "key_event",
            @event = evType,
            keyCode = (int)keyCode
        });
    }

    public async Task<bool> ExecuteRemoteCommandAsync(string hostnameOrIp, string cmdId, string command, string shell = "powershell")
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "exec_cmd",
            cmdId = cmdId,
            command = command,
            shell = shell
        });
    }

    public async Task<bool> RequestProcessListAsync(string hostnameOrIp)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "process_list"
        });
    }

    public async Task<bool> KillRemoteProcessAsync(string hostnameOrIp, int pid)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "kill_process",
            pid = pid
        });
    }

    public async Task<bool> ExecuteQuickFixAsync(string hostnameOrIp, string fixType)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "quick_fix",
            fixType = fixType
        });
    }

    public async Task<bool> SendToastAsync(string hostnameOrIp, string title, string body)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "toast",
            payload = new { title = title, body = body }
        });
    }

    public async Task<bool> SendMessageToUserAsync(string hostnameOrIp, string title, string message)
    {
        return await SendToastAsync(hostnameOrIp, title, message);
    }

    public async Task<bool> SetSessionBannerAsync(string hostnameOrIp, bool active, string adminName)
    {
        return await SendRawCommandAsync(hostnameOrIp, new
        {
            action = "session_banner",
            active = active,
            adminName = adminName
        });
    }

    public async Task<string> RequestDirectoryListingAsync(string hostOrIp, string path, int timeoutMs = 12000)
    {
        string reqId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFsRequests[reqId] = tcs;

        bool sent = await SendRawCommandAsync(hostOrIp, new
        {
            action = "fs_list",
            reqId,
            path
        });

        if (!sent)
        {
            _pendingFsRequests.TryRemove(reqId, out _);
            throw new InvalidOperationException($"Unable to send command to AegisMesh client '{hostOrIp}'. Client might be offline.");
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        using (cts.Token.Register(() => tcs.TrySetCanceled()))
        {
            try
            {
                return await tcs.Task;
            }
            finally
            {
                _pendingFsRequests.TryRemove(reqId, out _);
            }
        }
    }

    public async Task<byte[]> DownloadFileAsync(string hostOrIp, string remotePath, int timeoutMs = 45000)
    {
        string reqId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFsRequests[reqId] = tcs;

        bool sent = await SendRawCommandAsync(hostOrIp, new
        {
            action = "fs_read",
            reqId,
            path = remotePath
        });

        if (!sent)
        {
            _pendingFsRequests.TryRemove(reqId, out _);
            throw new InvalidOperationException($"Unable to reach '{hostOrIp}' for file download.");
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        using (cts.Token.Register(() => tcs.TrySetCanceled()))
        {
            try
            {
                string json = await tcs.Task;
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                bool ok = root.TryGetProperty("success", out var s) && s.GetBoolean();
                if (!ok)
                {
                    string err = root.TryGetProperty("error", out var e) ? e.GetString() ?? "Unknown error" : "Failed";
                    throw new InvalidOperationException(err);
                }
                string b64 = root.TryGetProperty("data", out var d) ? d.GetString() ?? "" : "";
                return Convert.FromBase64String(b64);
            }
            finally
            {
                _pendingFsRequests.TryRemove(reqId, out _);
            }
        }
    }

    public async Task<bool> UploadFileAsync(string hostOrIp, string remotePath, byte[] data, int timeoutMs = 45000)
    {
        string reqId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFsRequests[reqId] = tcs;

        string b64 = Convert.ToBase64String(data);
        bool sent = await SendRawCommandAsync(hostOrIp, new
        {
            action = "fs_write",
            reqId,
            path = remotePath,
            data = b64
        });

        if (!sent)
        {
            _pendingFsRequests.TryRemove(reqId, out _);
            return false;
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        using (cts.Token.Register(() => tcs.TrySetCanceled()))
        {
            try
            {
                string json = await tcs.Task;
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty("success", out var s) && s.GetBoolean();
            }
            catch
            {
                return false;
            }
            finally
            {
                _pendingFsRequests.TryRemove(reqId, out _);
            }
        }
    }

    public async Task<bool> DeleteRemoteItemAsync(string hostOrIp, string remotePath, bool isDir, int timeoutMs = 12000)
    {
        string reqId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFsRequests[reqId] = tcs;

        bool sent = await SendRawCommandAsync(hostOrIp, new
        {
            action = "fs_delete",
            reqId,
            path = remotePath,
            isDir
        });

        if (!sent)
        {
            _pendingFsRequests.TryRemove(reqId, out _);
            return false;
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        using (cts.Token.Register(() => tcs.TrySetCanceled()))
        {
            try
            {
                string json = await tcs.Task;
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty("success", out var s) && s.GetBoolean();
            }
            catch
            {
                return false;
            }
            finally
            {
                _pendingFsRequests.TryRemove(reqId, out _);
            }
        }
    }

    public async Task<bool> CreateRemoteDirectoryAsync(string hostOrIp, string remotePath, int timeoutMs = 12000)
    {
        string reqId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFsRequests[reqId] = tcs;

        bool sent = await SendRawCommandAsync(hostOrIp, new
        {
            action = "fs_mkdir",
            reqId,
            path = remotePath
        });

        if (!sent)
        {
            _pendingFsRequests.TryRemove(reqId, out _);
            return false;
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        using (cts.Token.Register(() => tcs.TrySetCanceled()))
        {
            try
            {
                string json = await tcs.Task;
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty("success", out var s) && s.GetBoolean();
            }
            catch
            {
                return false;
            }
            finally
            {
                _pendingFsRequests.TryRemove(reqId, out _);
            }
        }
    }

    private static void EnsureFirewallRuleOpen(int port)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = $"advfirewall firewall add rule name=\"SvllMeshListenerPort{port}\" dir=in action=allow protocol=TCP localport={port} enable=yes",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            proc?.WaitForExit(2000);
        }
        catch { }
    }
}
