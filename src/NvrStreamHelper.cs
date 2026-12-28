using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public class NvrTestResult
{
    public bool PingSuccess { get; set; }
    public long PingLatencyMs { get; set; } = -1;
    public bool HttpPortOpen { get; set; }
    public bool RtspPortOpen { get; set; }
    public bool AuthSuccess { get; set; }
    public int SnapshotByteCount { get; set; }
    public string Message { get; set; } = "";
    public bool OverallSuccess => (PingSuccess || HttpPortOpen) && (AuthSuccess || RtspPortOpen);
}

public static class NvrStreamHelper
{
    private static readonly HttpClient _sharedClient;
    private static readonly ConcurrentDictionary<string, HttpClient> _authClientCache = new();
    private static readonly ConcurrentDictionary<string, (bool Reachable, DateTime CheckedUtc)> _rtspProbeCache = new();
    private static readonly ConcurrentDictionary<string, Task<bool>> _inFlightProbes = new();

    static NvrStreamHelper()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 8,
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            },
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        _sharedClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(6)
        };
    }

    /// <summary>
    /// Calculates grid layout dimensions capable of displaying any number of channels from a single NVR/DVR.
    /// Supports 1x1, 2x2 (4), 3x3 (9), 4x4 (16), 5x5 (25), 6x6 (36), 7x7 (49), 8x8 (64), or larger dynamic grids.
    /// </summary>
    public static (int GridSize, int Rows, int Cols) CalculateOptimalGridDimensions(int channelCount)
    {
        int count = Math.Max(1, channelCount);
        if (count == 1) return (1, 1, 1);
        if (count <= 4) return (4, 2, 2);
        if (count <= 9) return (9, 3, 3);
        if (count <= 16) return (16, 4, 4);
        if (count <= 25) return (25, 5, 5);
        if (count <= 36) return (36, 6, 6);
        if (count <= 49) return (49, 7, 7);
        if (count <= 64) return (64, 8, 8);

        int cols = (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (int)Math.Ceiling(count / (double)cols);
        return (rows * cols, rows, cols);
    }

    /// <summary>
    /// Determines whether playback footage is available on the NVR for the given calendar day up through today.
    /// </summary>
    public static bool HasPlaybackPreviewOnDate(DateTime day, int retentionDays, DateTime? referenceToday = null)
    {
        DateTime today = (referenceToday ?? DateTime.Today).Date;
        int safeDays = retentionDays > 0 ? retentionDays : 30;
        DateTime cutoff = today.AddDays(-safeDays);
        DateTime target = day.Date;
        return target >= cutoff && target <= today;
    }

    public static int GetAdaptiveRtspCachingMs(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return 300;
        string h = host.Trim();
        if (IPAddress.TryParse(h, out var ip))
        {
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4)
            {
                bool isPrivate = b[0] == 10 ||
                                 b[0] == 127 ||
                                 (b[0] == 192 && b[1] == 168) ||
                                 (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
                return isPrivate ? 220 : 550;
            }
        }
        return 550;
    }

    /// <summary>
    /// Probes host TCP reachability once per endpoint with short-lived caching and request coalescing
    /// so opening multi-channel NVRs (16–64 cameras) never spawns duplicate TCP connection storms.
    /// </summary>
    public static async Task<bool> FastProbeEndpointCachedAsync(string host, int port, int timeoutMs, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        int targetPort = port > 0 ? port : 554;
        string key = $"{host.Trim().ToLowerInvariant()}:{targetPort}";

        if (_rtspProbeCache.TryGetValue(key, out var cached) &&
            (DateTime.UtcNow - cached.CheckedUtc).TotalSeconds < 3.0)
        {
            return cached.Reachable;
        }

        Task<bool> probeTask = _inFlightProbes.GetOrAdd(key, _ => ProbeOnceAsync(host.Trim(), targetPort, timeoutMs));
        try
        {
            bool result = await probeTask.WaitAsync(token);
            _rtspProbeCache[key] = (result, DateTime.UtcNow);
            return result;
        }
        finally
        {
            _inFlightProbes.TryRemove(key, out _);
        }
    }

    public static void WarmRtspProbeCacheBatch(IEnumerable<NvrDevice> devices, int timeoutMs = 750)
    {
        if (devices == null) return;
        var targets = new List<(string Key, string HostPort)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var d in devices)
        {
            if (string.IsNullOrWhiteSpace(d.CleanHost)) continue;
            int port = d.RtspPort > 0 ? d.RtspPort : 554;
            string host = d.CleanHost.Trim();
            string key = $"{host.ToLowerInvariant()}:{port}";
            if (seen.Add(key))
            {
                targets.Add((key, $"{host}:{port}"));
            }
        }

        if (targets.Count == 0) return;

        bool[]? results = SvllNativeCore.TryProbeTcpBatch(targets.Select(t => t.HostPort).ToArray(), timeoutMs);
        if (results == null || results.Length != targets.Count) return;

        DateTime now = DateTime.UtcNow;
        for (int i = 0; i < targets.Count; i++)
        {
            _rtspProbeCache[targets[i].Key] = (results[i], now);
        }
    }

    private static async Task<bool> ProbeOnceAsync(string host, int port, int timeoutMs)
    {
        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(timeoutMs);
            await client.ConnectAsync(host, port, cts.Token);
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    public static string BuildRtspUrl(NvrDevice device, int channel, StreamQuality? overrideQuality = null)
    {
        var quality = overrideQuality ?? device.Quality;
        string user = Uri.EscapeDataString(device.Username ?? "admin");
        string pass = Uri.EscapeDataString(device.Password ?? "");
        string host = device.CleanHost;
        int rtspPort = device.RtspPort > 0 ? device.RtspPort : 554;
        string creds = string.IsNullOrEmpty(pass) ? user : $"{user}:{pass}";

        if (!string.IsNullOrWhiteSpace(device.CustomRtspTemplate))
        {
            return device.CustomRtspTemplate
                .Replace("{user}", user)
                .Replace("{pass}", pass)
                .Replace("{host}", host)
                .Replace("{port}", rtspPort.ToString())
                .Replace("{rtspPort}", rtspPort.ToString())
                .Replace("{httpPort}", device.HttpPort.ToString())
                .Replace("{channel}", channel.ToString())
                .Replace("{subtype}", quality == StreamQuality.SubStream ? "1" : "0");
        }

        switch (device.Brand)
        {
            case NvrBrand.Hikvision:
                // Hikvision: channel 1 main = 101, sub = 102; channel 2 main = 201, sub = 202
                int subNum = quality == StreamQuality.SubStream ? 2 : 1;
                return $"rtsp://{creds}@{host}:{rtspPort}/Streaming/Channels/{channel}0{subNum}";

            case NvrBrand.CpPlus:
            case NvrBrand.Dahua:
                // Dahua / CP PLUS: subtype=0 (main), subtype=1 (extra/sub)
                int subtype = quality == StreamQuality.SubStream ? 1 : 0;
                return $"rtsp://{creds}@{host}:{rtspPort}/cam/realmonitor?channel={channel}&subtype={subtype}";

            case NvrBrand.Uniview:
                // Uniview: s0 (main), s1 (sub)
                string unvStream = quality == StreamQuality.SubStream ? "s1" : "s0";
                return $"rtsp://{creds}@{host}:{rtspPort}/unicast/c{channel}/{unvStream}/live";

            case NvrBrand.GenericRtsp:
            default:
                int genericSub = quality == StreamQuality.SubStream ? 2 : 1;
                return $"rtsp://{creds}@{host}:{rtspPort}/h264Preview_{channel:D2}_{(quality == StreamQuality.SubStream ? "sub" : "main")}";
        }
    }

    public static string BuildRtspPlaybackUrl(NvrDevice device, int channel, DateTime startTime, DateTime endTime, float scale = 1.0f)
    {
        string user = Uri.EscapeDataString(device.Username ?? "admin");
        string pass = Uri.EscapeDataString(device.Password ?? "");
        string host = device.CleanHost;
        int rtspPort = device.RtspPort > 0 ? device.RtspPort : 554;
        string creds = string.IsNullOrEmpty(pass) ? user : $"{user}:{pass}";

        string scaleStr = Math.Abs(scale - 1.0f) > 0.01f ? $"&scale={scale:0.0}" : "";
        string dahuaRateStr = Math.Abs(scale - 1.0f) > 0.01f ? $"&rate={scale:0.0}" : "";

        switch (device.Brand)
        {
            case NvrBrand.Hikvision:
                // Format: YYYYMMDDTHHmmssZ - Note: Use camera local recording time directly (no UTC conversion) so requested exact time matches camera clock
                string hikStart = startTime.ToString("yyyyMMddTHHmmssZ");
                string hikEnd = endTime.ToString("yyyyMMddTHHmmssZ");
                return $"rtsp://{creds}@{host}:{rtspPort}/Streaming/tracks/{channel}01?starttime={hikStart}&endtime={hikEnd}{scaleStr}";

            case NvrBrand.CpPlus:
            case NvrBrand.Dahua:
                // Format: YYYY_MM_DD_HH_mm_ss
                string dahuaStart = startTime.ToString("yyyy_MM_dd_HH_mm_ss");
                string dahuaEnd = endTime.ToString("yyyy_MM_dd_HH_mm_ss");
                return $"rtsp://{creds}@{host}:{rtspPort}/cam/playback?channel={channel}&starttime={dahuaStart}&endtime={dahuaEnd}{dahuaRateStr}";

            case NvrBrand.Uniview:
                string unvStart = startTime.ToString("yyyyMMddTHHmmssZ");
                return $"rtsp://{creds}@{host}:{rtspPort}/unicast/c{channel}/s0/playback?starttime={unvStart}{scaleStr}";

            case NvrBrand.GenericRtsp:
            default:
                string genStart = startTime.ToString("yyyyMMddHHmmss");
                return $"rtsp://{creds}@{host}:{rtspPort}/playback?channel={channel}&starttime={genStart}{scaleStr}";
        }
    }

    public static string BuildWebPlaybackUrl(NvrDevice device, int channel, DateTime date)
    {
        string host = device.Host?.Trim() ?? "127.0.0.1";
        int port = device.HttpPort > 0 ? device.HttpPort : 80;
        return $"http://{host}:{port}/#playback?channel={channel}&date={date:yyyy-MM-dd}";
    }

    public static string BuildSnapshotUrl(NvrDevice device, int channel)
    {
        string host = device.CleanHost;
        int httpPort = device.HttpPort > 0 ? device.HttpPort : 80;

        if (!string.IsNullOrWhiteSpace(device.CustomSnapshotTemplate))
        {
            return device.CustomSnapshotTemplate
                .Replace("{host}", host)
                .Replace("{httpPort}", httpPort.ToString())
                .Replace("{port}", httpPort.ToString())
                .Replace("{channel}", channel.ToString())
                .Replace("{user}", Uri.EscapeDataString(device.Username ?? ""))
                .Replace("{pass}", Uri.EscapeDataString(device.Password ?? ""));
        }

        switch (device.Brand)
        {
            case NvrBrand.Hikvision:
                return $"http://{host}:{httpPort}/ISAPI/Streaming/channels/{channel}01/picture";

            case NvrBrand.CpPlus:
            case NvrBrand.Dahua:
                return $"http://{host}:{httpPort}/cgi-bin/snapshot.cgi?channel={channel}";

            case NvrBrand.Uniview:
                return $"http://{host}:{httpPort}/images/snapshot.jpg?channel={channel}";

            case NvrBrand.GenericRtsp:
            default:
                return $"http://{host}:{httpPort}/snapshot.jpg?channel={channel}";
        }
    }

    public static string BuildWebPortalUrl(NvrDevice device)
    {
        if (!string.IsNullOrWhiteSpace(device.WebLink) && (device.WebLink.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || device.WebLink.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            return device.WebLink;
        }
        string host = device.CleanHost;
        int port = device.HttpPort > 0 ? device.HttpPort : 80;
        return $"http://{host}:{port}/";
    }

    public static async Task<byte[]?> FetchSnapshotBytesAsync(NvrDevice device, int channel, CancellationToken ct = default)
    {
        string primaryUrl = BuildSnapshotUrl(device, channel);
        byte[]? result = await FetchWithAuthAsync(primaryUrl, device.Username, device.Password, ct);
        if (result != null && result.Length > 200) return result;

        // Fallback URLs based on brand
        if (device.Brand == NvrBrand.Hikvision)
        {
            // Alternative Hikvision snapshot endpoints
            string alt1 = $"http://{device.CleanHost}:{device.HttpPort}/Streaming/Channels/{channel}01/picture";
            result = await FetchWithAuthAsync(alt1, device.Username, device.Password, ct);
            if (result != null && result.Length > 200) return result;

            string alt2 = $"http://{device.CleanHost}:{device.HttpPort}/ISAPI/Streaming/channels/{channel}/picture";
            result = await FetchWithAuthAsync(alt2, device.Username, device.Password, ct);
            if (result != null && result.Length > 200) return result;
        }
        else if (device.Brand == NvrBrand.CpPlus || device.Brand == NvrBrand.Dahua)
        {
            string alt1 = $"http://{device.CleanHost}:{device.HttpPort}/cgi-bin/snapshot.cgi?chn={channel}";
            result = await FetchWithAuthAsync(alt1, device.Username, device.Password, ct);
            if (result != null && result.Length > 200) return result;
        }

        return result;
    }

    private static async Task<byte[]?> FetchWithAuthAsync(string url, string username, string password, CancellationToken ct)
    {
        try
        {
            var uri = new Uri(url);
            string cacheKey = $"{uri.Scheme}://{uri.Authority}|{username}|{password}";
            HttpClient client = _authClientCache.GetOrAdd(cacheKey, _ =>
            {
                var handler = new SocketsHttpHandler
                {
                    Credentials = new NetworkCredential(username, password),
                    PreAuthenticate = true,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                    MaxConnectionsPerServer = 8,
                    SslOptions = new System.Net.Security.SslClientAuthenticationOptions
                    {
                        RemoteCertificateValidationCallback = (_, _, _, _) => true
                    },
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
                };
                return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
            });

            if (_authClientCache.Count > 64)
            {
                // Keep snapshot client cache bounded across fleet audits
                _authClientCache.Clear();
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            if (!string.IsNullOrEmpty(username))
            {
                var credBytes = System.Text.Encoding.ASCII.GetBytes($"{username}:{password}");
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", Convert.ToBase64String(credBytes));
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.IsSuccessStatusCode)
            {
                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                if (bytes != null && bytes.Length > 100)
                {
                    return bytes;
                }
            }
        }
        catch { }

        return null;
    }

    public static async Task<NvrTestResult> TestConnectivityAsync(NvrDevice device)
    {
        var result = new NvrTestResult();
        string host = device.CleanHost;

        if (string.IsNullOrEmpty(host))
        {
            result.Message = "Error: Host / IP Address is empty.";
            return result;
        }

        // 1. ICMP Ping Test + TCP Port Tests (Native Rust fast-path)
        int httpPort = device.HttpPort > 0 ? device.HttpPort : 80;
        int rtspPort = device.RtspPort > 0 ? device.RtspPort : 554;

        if (SvllNativeCore.TryProbeHostsIcmp(new[] { host }, 900, out var icmpList) && icmpList.Count == 1)
        {
            result.PingSuccess = icmpList[0].Reachable;
            result.PingLatencyMs = icmpList[0].LatencyMs;
            bool[]? tcpFlags = SvllNativeCore.TryProbeTcpBatch(new[] { $"{host}:{httpPort}", $"{host}:{rtspPort}" }, 900);
            if (tcpFlags != null && tcpFlags.Length == 2)
            {
                result.HttpPortOpen = tcpFlags[0];
                result.RtspPortOpen = tcpFlags[1];
            }
            else
            {
                result.HttpPortOpen = await CheckTcpPortAsync(host, httpPort, 1500);
                result.RtspPortOpen = await CheckTcpPortAsync(host, rtspPort, 1500);
            }
        }
        else
        {
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(host, 1500);
                if (reply.Status == IPStatus.Success)
                {
                    result.PingSuccess = true;
                    result.PingLatencyMs = reply.RoundtripTime;
                }
            }
            catch { }

            // 2. TCP Port Tests (HTTP Port & RTSP Port)
            result.HttpPortOpen = await CheckTcpPortAsync(host, httpPort, 2000);
            result.RtspPortOpen = await CheckTcpPortAsync(host, rtspPort, 2000);
        }

        // 3. HTTP Auth & Snapshot Test
        try
        {
            using var cts = new CancellationTokenSource(4000);
            var snapshot = await FetchSnapshotBytesAsync(device, 1, cts.Token);
            if (snapshot != null && snapshot.Length > 200)
            {
                result.AuthSuccess = true;
                result.SnapshotByteCount = snapshot.Length;
            }
        }
        catch { }

        // Formulate informative status message
        if (result.AuthSuccess)
        {
            result.Message = $"SUCCESS: Connected to {device.Brand} NVR! Ping: {result.PingLatencyMs}ms, HTTP :{httpPort} (Open), RTSP :{rtspPort} ({(result.RtspPortOpen ? "Open" : "Closed")}), Snapshot: {result.SnapshotByteCount / 1024} KB received.";
        }
        else if (result.RtspPortOpen && result.HttpPortOpen)
        {
            result.Message = $"PORTS OPEN: Both HTTP :{httpPort} and RTSP :{rtspPort} open. (Snapshot auth pending or credentials required for HTTP).";
        }
        else if (result.RtspPortOpen)
        {
            result.Message = $"RTSP READY: Port :{rtspPort} is OPEN and streaming. (HTTP port :{httpPort} not responding).";
        }
        else if (result.PingSuccess)
        {
            result.Message = $"HOST REACHABLE: Ping {result.PingLatencyMs}ms OK, but ports HTTP :{httpPort} & RTSP :{rtspPort} are not responding. Check firewall/NVR IP.";
        }
        else
        {
            result.Message = $"UNREACHABLE: No ping or port response from {host}. Verify device is powered on and reachable on the branch LAN/VPN.";
        }

        return result;
    }

    private static async Task<bool> CheckTcpPortAsync(string host, int port, int timeoutMs)
    {
        try
        {
            using var client = new TcpClient();
            var connectTask = client.ConnectAsync(host, port);
            var delayTask = Task.Delay(timeoutMs);
            var completed = await Task.WhenAny(connectTask, delayTask);
            return completed == connectTask && client.Connected;
        }
        catch
        {
            return false;
        }
    }

    public static bool LaunchInVlc(string rtspUrl, out string statusMessage)
    {
        string[] candidates = new[]
        {
            @"C:\Program Files\VideoLAN\VLC\vlc.exe",
            @"C:\Program Files (x86)\VideoLAN\VLC\vlc.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"VideoLAN\VLC\vlc.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"VideoLAN\VLC\vlc.exe")
        };

        string? vlcPath = null;
        foreach (var c in candidates)
        {
            if (File.Exists(c))
            {
                vlcPath = c;
                break;
            }
        }

        if (vlcPath != null)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = vlcPath,
                    Arguments = $"\"{rtspUrl}\" --network-caching=300 --no-video-title-show",
                    UseShellExecute = true
                });
                statusMessage = "Launched stream in VLC Media Player.";
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Failed to start VLC: {ex.Message}";
                return false;
            }
        }

        // Fallback: Copy RTSP URL to clipboard and notify
        try
        {
            System.Windows.Clipboard.SetText(rtspUrl);
            statusMessage = "VLC is not installed. Stream RTSP URL copied to clipboard! (You can paste it into VLC, OBS, or SmartPSS).";
            return false;
        }
        catch
        {
            statusMessage = "RTSP Stream: " + rtspUrl;
            return false;
        }
    }
}

