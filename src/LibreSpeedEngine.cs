using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SVLL_IT_Workstation;

public sealed class LibreSpeedServer
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Sponsor { get; init; } = "";
    public string BaseUrl { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string UploadUrl { get; init; } = "";
    public string PingUrl { get; init; } = "";
    public string GetIpUrl { get; init; } = "";
    public bool IsLanServer { get; init; }
    public double PingLatencyMs { get; set; } = -1;

    public string DisplayLabel => PingLatencyMs >= 0
        ? $"{Name} ({Sponsor}) — {PingLatencyMs:0} ms"
        : $"{Name} ({Sponsor})";

    public override string ToString() => DisplayLabel;
}

public enum LibreSpeedPhase
{
    Idle,
    ResolvingIp,
    PingJitter,
    Download,
    Upload,
    Completed,
    Aborted,
    Failed
}

public sealed record LibreSpeedUpdate(
    LibreSpeedPhase Phase,
    double DownloadMbps,
    double UploadMbps,
    double PeakDownloadMbps,
    double PeakUploadMbps,
    double PingMs,
    double MinPingMs,
    double JitterMs,
    double ProgressPercent,
    string ClientIp,
    string IspInfo,
    string StatusMessage,
    double? WaveDownloadSample = null,
    double? WaveUploadSample = null);

public sealed class LibreSpeedHistoryRecord
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string ServerName { get; set; } = "";
    public string ClientIp { get; set; } = "";
    public string IspInfo { get; set; } = "";
    public double DownloadMbps { get; set; }
    public double UploadMbps { get; set; }
    public double PingMs { get; set; }
    public double JitterMs { get; set; }
    public string TimestampFormatted => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
}

public sealed class LibreSpeedStabilitySample
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public bool Success { get; init; }
    public double RttMs { get; init; }
    public string Note { get; init; } = "";
}

public sealed record LibreSpeedStabilityStats(
    double CurrentMs,
    double AverageMs,
    double MinMs,
    double MaxMs,
    double JitterMs,
    double LossPercent,
    int SampleCount,
    int AlertBreachCount);

/// <summary>
/// Faithful .NET 9 implementation of LibreSpeed (librespeed/speedtest):
/// multi-stream concurrent download & upload workers with TCP slow-start grace periods,
/// overhead compensation (1.06x), HTTP ping + RFC3550 jitter, ISP/IP resolution,
/// server latency ranking, stability continuous ping monitor, and shareable results.
/// </summary>
public sealed class LibreSpeedEngine
{
    public static LibreSpeedEngine Instance { get; } = new();

    private const double OverheadCompensationFactor = 1.06;
    private const double DownloadGraceSeconds = 1.5;
    private const double UploadGraceSeconds = 2.0;
    private const int DownloadStreams = 6;
    private const int UploadStreams = 3;
    private const int UploadChunkBytes = 2 * 1024 * 1024; // 2 MB random high-entropy block

    private static readonly string HistoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "SVLL-IT-Workstation",
        "librespeed_history.json");

    private static readonly HttpClient SharedHttp = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        MaxConnectionsPerServer = 12,
        AutomaticDecompression = DecompressionMethods.None
    })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };

    private readonly byte[] _randomUploadPayload;
    private readonly List<LibreSpeedHistoryRecord> _history = [];

    static LibreSpeedEngine()
    {
        SharedHttp.DefaultRequestHeaders.UserAgent.ParseAdd("SVLL-LibreSpeed/1.6.0");
    }

    private LibreSpeedEngine()
    {
        _randomUploadPayload = new byte[UploadChunkBytes];
        Random.Shared.NextBytes(_randomUploadPayload);
        LoadHistory();
    }

    public IReadOnlyList<LibreSpeedHistoryRecord> GetHistory() => _history.ToArray();

    public static List<LibreSpeedServer> BuildServerList(string? relayBaseUrl = null)
    {
        string cleanRelay = (relayBaseUrl ?? "http://192.168.10.222:5000").TrimEnd('/');
        return
        [
            new LibreSpeedServer
            {
                Id = "cf-global",
                Name = "Cloudflare Edge (Anycast WAN)",
                Sponsor = "Cloudflare CDN",
                BaseUrl = "https://speed.cloudflare.com",
                DownloadUrl = "https://speed.cloudflare.com/__down?bytes=50000000",
                UploadUrl = "https://speed.cloudflare.com/__up",
                PingUrl = "https://speed.cloudflare.com/__down?bytes=0",
                GetIpUrl = "https://speed.cloudflare.com/cdn-cgi/trace",
                IsLanServer = false
            },
            new LibreSpeedServer
            {
                Id = "in-blr",
                Name = "Bangalore, India",
                Sponsor = "LibreSpeed / DigitalOcean",
                BaseUrl = "https://in1.backend.librespeed.org",
                DownloadUrl = "https://in1.backend.librespeed.org/garbage.php?ckSize=50",
                UploadUrl = "https://in1.backend.librespeed.org/empty.php",
                PingUrl = "https://in1.backend.librespeed.org/empty.php",
                GetIpUrl = "https://in1.backend.librespeed.org/getIP.php",
                IsLanServer = false
            },
            new LibreSpeedServer
            {
                Id = "sg-sin",
                Name = "Singapore",
                Sponsor = "LibreSpeed / DSGroupMedia",
                BaseUrl = "https://speedtest.dsgroupmedia.com",
                DownloadUrl = "https://speedtest.dsgroupmedia.com/backend/garbage.php?ckSize=50",
                UploadUrl = "https://speedtest.dsgroupmedia.com/backend/empty.php",
                PingUrl = "https://speedtest.dsgroupmedia.com/backend/empty.php",
                GetIpUrl = "https://speedtest.dsgroupmedia.com/backend/getIP.php",
                IsLanServer = false
            },
            new LibreSpeedServer
            {
                Id = "de-fra",
                Name = "Frankfurt, Germany",
                Sponsor = "LibreSpeed / Clouvider",
                BaseUrl = "https://fra.speedtest.clouvider.net/backend",
                DownloadUrl = "https://fra.speedtest.clouvider.net/backend/garbage.php?ckSize=50",
                UploadUrl = "https://fra.speedtest.clouvider.net/backend/empty.php",
                PingUrl = "https://fra.speedtest.clouvider.net/backend/empty.php",
                GetIpUrl = "https://fra.speedtest.clouvider.net/backend/getIP.php",
                IsLanServer = false
            },
            new LibreSpeedServer
            {
                Id = "nl-ams",
                Name = "Amsterdam, Netherlands (Rust)",
                Sponsor = "LibreSpeed Rust",
                BaseUrl = "https://librespeed-rs.ir",
                DownloadUrl = "https://librespeed-rs.ir/backend/garbage?ckSize=50",
                UploadUrl = "https://librespeed-rs.ir/backend/empty",
                PingUrl = "https://librespeed-rs.ir/backend/empty",
                GetIpUrl = "https://librespeed-rs.ir/backend/getIP",
                IsLanServer = false
            },
            new LibreSpeedServer
            {
                Id = "svll-lan",
                Name = "SVLL Head Office Intranet",
                Sponsor = "Local Relay LAN Backbone",
                BaseUrl = cleanRelay,
                DownloadUrl = $"{cleanRelay}/speedtest/garbage?ckSize=50",
                UploadUrl = $"{cleanRelay}/speedtest/empty",
                PingUrl = $"{cleanRelay}/speedtest/empty",
                GetIpUrl = $"{cleanRelay}/speedtest/getIP",
                IsLanServer = true
            }
        ];
    }

    public async Task<LibreSpeedServer> SelectNearestInternetServerAsync(IList<LibreSpeedServer> servers, CancellationToken ct)
    {
        var internetCandidates = servers.Where(s => !s.IsLanServer).ToList();
        var tasks = internetCandidates.Select(async srv =>
        {
            srv.PingLatencyMs = await ProbeSingleLatencyAsync(srv.PingUrl, ct).ConfigureAwait(false);
            return srv;
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);

        return internetCandidates
            .Where(s => s.PingLatencyMs >= 0)
            .OrderBy(s => s.PingLatencyMs)
            .FirstOrDefault() ?? internetCandidates[0];
    }

    private static async Task<double> ProbeSingleLatencyAsync(string pingUrl, CancellationToken ct)
    {
        try
        {
            using var reqCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            reqCts.CancelAfter(TimeSpan.FromMilliseconds(2500));

            // Warm TLS/TCP socket
            string warmUrl = AppendCacheBuster(pingUrl);
            using (var warm = await SharedHttp.GetAsync(warmUrl, HttpCompletionOption.ResponseHeadersRead, reqCts.Token).ConfigureAwait(false)) { }

            var sw = Stopwatch.StartNew();
            using var probe = await SharedHttp.GetAsync(AppendCacheBuster(pingUrl), HttpCompletionOption.ResponseHeadersRead, reqCts.Token).ConfigureAwait(false);
            sw.Stop();
            return probe.IsSuccessStatusCode ? Math.Round(sw.Elapsed.TotalMilliseconds, 1) : -1;
        }
        catch
        {
            return -1;
        }
    }

    public async Task<LibreSpeedHistoryRecord?> RunFullBenchmarkAsync(
        LibreSpeedServer server,
        int durationSeconds,
        Action<LibreSpeedUpdate> onUpdate,
        CancellationToken ct)
    {
        string clientIp = "Detecting...";
        string ispInfo = "Detecting ISP...";
        double downloadMbps = 0, uploadMbps = 0, peakDl = 0, peakUl = 0, avgPing = 0, minPing = 0, jitterMs = 0;

        void Emit(LibreSpeedPhase phase, double progress, string msg, double? waveDl = null, double? waveUl = null)
        {
            onUpdate(new LibreSpeedUpdate(
                phase,
                Math.Round(downloadMbps, 2),
                Math.Round(uploadMbps, 2),
                Math.Round(peakDl, 2),
                Math.Round(peakUl, 2),
                Math.Round(avgPing, 1),
                Math.Round(minPing, 1),
                Math.Round(jitterMs, 1),
                Math.Clamp(progress, 0, 100),
                clientIp,
                ispInfo,
                msg,
                waveDl,
                waveUl));
        }

        try
        {
            // Phase 1: IP & ISP Resolution
            Emit(LibreSpeedPhase.ResolvingIp, 4, $"Resolving client IP & ISP via {server.Name}...");
            (clientIp, ispInfo) = await ResolveIpAndIspAsync(server, ct).ConfigureAwait(false);

            // Phase 2: LibreSpeed Multi-Sample HTTP Ping + Jitter
            Emit(LibreSpeedPhase.PingJitter, 8, $"Measuring round-trip ping & jitter against {server.Name}...");
            (avgPing, minPing, jitterMs) = await MeasurePingAndJitterAsync(server.PingUrl, 10, p =>
            {
                avgPing = p.avg;
                minPing = p.min;
                jitterMs = p.jitter;
                Emit(LibreSpeedPhase.PingJitter, 8 + p.progress * 12, $"Auditing latency sample {p.sample}/10 ({p.lastRtt:0.0} ms)...");
            }, ct).ConfigureAwait(false);

            // Phase 3: LibreSpeed Multi-Stream Download (6 concurrent streams + 1.5s TCP slow-start grace)
            Emit(LibreSpeedPhase.Download, 20, "Running 6-stream LibreSpeed download benchmark...");
            (downloadMbps, peakDl) = await MeasureDownloadAsync(server.DownloadUrl, durationSeconds, (curMbps, pk, pct) =>
            {
                downloadMbps = curMbps;
                peakDl = pk;
                Emit(LibreSpeedPhase.Download, 20 + pct * 40, $"Downloading ({DownloadStreams} streams) — {curMbps:0.00} Mbps", waveDl: curMbps);
            }, ct).ConfigureAwait(false);

            // Phase 4: LibreSpeed Multi-Stream Upload (3 concurrent POST streams + 2.0s buffer grace)
            Emit(LibreSpeedPhase.Upload, 60, "Running 3-stream LibreSpeed upload benchmark...");
            (uploadMbps, peakUl) = await MeasureUploadAsync(server.UploadUrl, Math.Max(8, durationSeconds - 2), (curMbps, pk, pct) =>
            {
                uploadMbps = curMbps;
                peakUl = pk;
                Emit(LibreSpeedPhase.Upload, 60 + pct * 38, $"Uploading ({UploadStreams} streams) — {curMbps:0.00} Mbps", waveUl: curMbps);
            }, ct).ConfigureAwait(false);

            var record = new LibreSpeedHistoryRecord
            {
                Timestamp = DateTime.Now,
                ServerName = server.Name,
                ClientIp = clientIp,
                IspInfo = ispInfo,
                DownloadMbps = Math.Round(downloadMbps, 2),
                UploadMbps = Math.Round(uploadMbps, 2),
                PingMs = Math.Round(avgPing, 1),
                JitterMs = Math.Round(jitterMs, 1)
            };

            _history.Insert(0, record);
            if (_history.Count > 100) _history.RemoveRange(100, _history.Count - 100);
            SaveHistory();

            Emit(LibreSpeedPhase.Completed, 100, $"Benchmark Complete — DL {downloadMbps:0.00} Mbps | UL {uploadMbps:0.00} Mbps | Ping {avgPing:0.0} ms");
            return record;
        }
        catch (OperationCanceledException)
        {
            Emit(LibreSpeedPhase.Aborted, 0, "Speedtest aborted by user.");
            return null;
        }
        catch (Exception ex)
        {
            Emit(LibreSpeedPhase.Failed, 0, $"Test failed: {ex.Message}");
            return null;
        }
    }

    private static async Task<(string ip, string isp)> ResolveIpAndIspAsync(LibreSpeedServer server, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(4));
            string body = await SharedHttp.GetStringAsync(AppendCacheBuster(server.GetIpUrl), cts.Token).ConfigureAwait(false);

            if (server.GetIpUrl.Contains("cdn-cgi/trace", StringComparison.OrdinalIgnoreCase))
            {
                string ip = "";
                string loc = "";
                foreach (string line in body.Split('\n'))
                {
                    if (line.StartsWith("ip=")) ip = line[3..].Trim();
                    else if (line.StartsWith("colo=")) loc = line[5..].Trim();
                }
                return (string.IsNullOrEmpty(ip) ? "Detected" : ip, string.IsNullOrEmpty(loc) ? "Cloudflare Edge" : $"Cloudflare POP ({loc})");
            }

            if (body.TrimStart().StartsWith('{'))
            {
                using var doc = JsonDocument.Parse(body);
                string processed = doc.RootElement.TryGetProperty("processedString", out var ps) ? (ps.GetString() ?? "") : "";
                string[] parts = processed.Split(" - ", 2);
                string ip = parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]) ? parts[0].Trim() : "Public IP";
                string isp = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : server.Sponsor;
                return (ip, isp);
            }

            return (body.Trim().Split('\n').FirstOrDefault() ?? "Detected", server.Sponsor);
        }
        catch
        {
            return ("Local Host", server.IsLanServer ? "SVLL LAN Backbone" : server.Sponsor);
        }
    }

    private static async Task<(double avg, double min, double jitter)> MeasurePingAndJitterAsync(
        string pingUrl,
        int count,
        Action<(int sample, double lastRtt, double avg, double min, double jitter, double progress)> onSample,
        CancellationToken ct)
    {
        var samples = new List<double>(count);
        // 1 warm-up call so TLS/HTTP handshake doesn't skew Ping
        try
        {
            using var w = await SharedHttp.GetAsync(AppendCacheBuster(pingUrl), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch { }

        double jitterAcc = 0;
        double prevRtt = -1;

        for (int i = 1; i <= count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var sw = Stopwatch.StartNew();
            try
            {
                using var resp = await SharedHttp.GetAsync(AppendCacheBuster(pingUrl), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                sw.Stop();
                double rtt = sw.Elapsed.TotalMilliseconds;
                samples.Add(rtt);

                if (prevRtt >= 0)
                {
                    // RFC 3550 exponential jitter estimator used by LibreSpeed
                    double inst = Math.Abs(rtt - prevRtt);
                    jitterAcc = i == 2 ? inst : (jitterAcc * 0.7 + inst * 0.3);
                }
                prevRtt = rtt;

                onSample((i, rtt, samples.Average(), samples.Min(), jitterAcc, (double)i / count));
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                sw.Stop();
            }
            await Task.Delay(35, ct).ConfigureAwait(false);
        }

        if (samples.Count == 0) return (0, 0, 0);
        return (samples.Average(), samples.Min(), jitterAcc);
    }

    private static async Task<(double finalMbps, double peakMbps)> MeasureDownloadAsync(
        string dlUrl,
        int durationSeconds,
        Action<double, double, double> onProgress,
        CancellationToken ct)
    {
        long totalBytes = 0;
        long graceBytes = 0;
        bool graceCaptured = false;
        double peakMbps = 0;

        using var phaseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        phaseCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(durationSeconds, 6, 20)));
        var sw = Stopwatch.StartNew();

        var streamTasks = new List<Task>(DownloadStreams);
        for (int i = 0; i < DownloadStreams; i++)
        {
            int delayMs = i * 180;
            streamTasks.Add(Task.Run(async () =>
            {
                if (delayMs > 0) await Task.Delay(delayMs, phaseCts.Token).ConfigureAwait(false);
                byte[] buf = new byte[65536];
                while (!phaseCts.IsCancellationRequested)
                {
                    try
                    {
                        using var resp = await SharedHttp.GetAsync(AppendCacheBuster(dlUrl), HttpCompletionOption.ResponseHeadersRead, phaseCts.Token).ConfigureAwait(false);
                        using var stream = await resp.Content.ReadAsStreamAsync(phaseCts.Token).ConfigureAwait(false);
                        int read;
                        while ((read = await stream.ReadAsync(buf, 0, buf.Length, phaseCts.Token).ConfigureAwait(false)) > 0)
                        {
                            Interlocked.Add(ref totalBytes, read);
                        }
                    }
                    catch (OperationCanceledException) { break; }
                    catch { await Task.Delay(120, phaseCts.Token).ConfigureAwait(false); }
                }
            }, phaseCts.Token));
        }

        double lastMbps = 0;
        double totalDur = Math.Clamp(durationSeconds, 6, 20);
        while (!phaseCts.IsCancellationRequested && sw.Elapsed.TotalSeconds < totalDur)
        {
            await Task.Delay(150, phaseCts.Token).ContinueWith(_ => { });
            if (ct.IsCancellationRequested) break;

            double elapsed = sw.Elapsed.TotalSeconds;
            long curTotal = Interlocked.Read(ref totalBytes);

            if (!graceCaptured && elapsed >= DownloadGraceSeconds)
            {
                graceBytes = curTotal;
                graceCaptured = true;
            }
            else if (graceCaptured && elapsed > DownloadGraceSeconds + 0.1)
            {
                double dt = elapsed - DownloadGraceSeconds;
                long measuredBytes = Math.Max(0, curTotal - graceBytes);
                lastMbps = ((measuredBytes * 8.0) / (dt * 1_000_000.0)) * OverheadCompensationFactor;
                if (lastMbps > peakMbps) peakMbps = lastMbps;
                onProgress(lastMbps, peakMbps, Math.Min(1.0, elapsed / totalDur));
            }
        }

        phaseCts.Cancel();
        try { await Task.WhenAll(streamTasks).ConfigureAwait(false); } catch { }
        return (lastMbps, peakMbps);
    }

    private async Task<(double finalMbps, double peakMbps)> MeasureUploadAsync(
        string ulUrl,
        int durationSeconds,
        Action<double, double, double> onProgress,
        CancellationToken ct)
    {
        long totalBytes = 0;
        long graceBytes = 0;
        bool graceCaptured = false;
        double peakMbps = 0;

        using var phaseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        phaseCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(durationSeconds, 6, 18)));
        var sw = Stopwatch.StartNew();

        var streamTasks = new List<Task>(UploadStreams);
        for (int i = 0; i < UploadStreams; i++)
        {
            int delayMs = i * 200;
            streamTasks.Add(Task.Run(async () =>
            {
                if (delayMs > 0) await Task.Delay(delayMs, phaseCts.Token).ConfigureAwait(false);
                while (!phaseCts.IsCancellationRequested)
                {
                    try
                    {
                        using var content = new ProgressByteArrayContent(_randomUploadPayload, sent => Interlocked.Add(ref totalBytes, sent));
                        using var resp = await SharedHttp.PostAsync(AppendCacheBuster(ulUrl), content, phaseCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { break; }
                    catch { await Task.Delay(150, phaseCts.Token).ConfigureAwait(false); }
                }
            }, phaseCts.Token));
        }

        double lastMbps = 0;
        double totalDur = Math.Clamp(durationSeconds, 6, 18);
        while (!phaseCts.IsCancellationRequested && sw.Elapsed.TotalSeconds < totalDur)
        {
            await Task.Delay(150, phaseCts.Token).ContinueWith(_ => { });
            if (ct.IsCancellationRequested) break;

            double elapsed = sw.Elapsed.TotalSeconds;
            long curTotal = Interlocked.Read(ref totalBytes);

            if (!graceCaptured && elapsed >= UploadGraceSeconds)
            {
                graceBytes = curTotal;
                graceCaptured = true;
            }
            else if (graceCaptured && elapsed > UploadGraceSeconds + 0.1)
            {
                double dt = elapsed - UploadGraceSeconds;
                long measuredBytes = Math.Max(0, curTotal - graceBytes);
                lastMbps = ((measuredBytes * 8.0) / (dt * 1_000_000.0)) * OverheadCompensationFactor;
                if (lastMbps > peakMbps) peakMbps = lastMbps;
                onProgress(lastMbps, peakMbps, Math.Min(1.0, elapsed / totalDur));
            }
        }

        phaseCts.Cancel();
        try { await Task.WhenAll(streamTasks).ConfigureAwait(false); } catch { }
        return (lastMbps, peakMbps);
    }

    // -------------------------------------------------------------------------
    // CONNECTION STABILITY STATS & EXPORTS (STABILITY.HTML FEATURE)
    // -------------------------------------------------------------------------

    public static LibreSpeedStabilityStats ComputeStabilityStats(
        IReadOnlyList<LibreSpeedStabilitySample> samples,
        double thresholdMs = 100.0)
    {
        if (samples.Count == 0)
            return new LibreSpeedStabilityStats(0, 0, 0, 0, 0, 0, 0, 0);

        var okRtts = samples.Where(s => s.Success).Select(s => s.RttMs).ToList();
        int failed = samples.Count - okRtts.Count;
        double lossPct = Math.Round((double)failed / samples.Count * 100.0, 1);

        if (okRtts.Count == 0)
            return new LibreSpeedStabilityStats(0, 0, 0, 0, 0, 100.0, samples.Count, 0);

        double cur = okRtts[^1];
        double avg = okRtts.Average();
        double min = okRtts.Min();
        double max = okRtts.Max();

        double jitter = 0;
        if (okRtts.Count > 1)
        {
            double diffSum = 0;
            for (int i = 1; i < okRtts.Count; i++)
                diffSum += Math.Abs(okRtts[i] - okRtts[i - 1]);
            jitter = diffSum / (okRtts.Count - 1);
        }

        int breaches = okRtts.Count(r => r > thresholdMs);
        return new LibreSpeedStabilityStats(
            Math.Round(cur, 1),
            Math.Round(avg, 1),
            Math.Round(min, 1),
            Math.Round(max, 1),
            Math.Round(jitter, 1),
            lossPct,
            samples.Count,
            breaches);
    }

    public static string BuildStabilityCsv(IEnumerable<LibreSpeedStabilitySample> samples)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Timestamp,Status,RTT_ms,Note");
        foreach (var s in samples)
        {
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0:yyyy-MM-dd HH:mm:ss.fff},{1},{2:0.0},\"{3}\"",
                s.Timestamp,
                s.Success ? "OK" : "LOSS",
                s.Success ? s.RttMs : 0,
                s.Note.Replace("\"", "\"\"")));
        }
        return sb.ToString();
    }

    public static string BuildShareSummaryText(LibreSpeedHistoryRecord rec) =>
        $"=== LIBRESPEED BENCHMARK REPORT ===\n" +
        $"Timestamp : {rec.Timestamp:yyyy-MM-dd HH:mm:ss}\n" +
        $"Server    : {rec.ServerName}\n" +
        $"Client IP : {rec.ClientIp} ({rec.IspInfo})\n" +
        $"Download  : {rec.DownloadMbps:0.00} Mbps\n" +
        $"Upload    : {rec.UploadMbps:0.00} Mbps\n" +
        $"Ping      : {rec.PingMs:0.0} ms\n" +
        $"Jitter    : {rec.JitterMs:0.0} ms\n" +
        $"Engine    : LibreSpeed Multi-Stream (SVLL IT Workstation)";

    private static string AppendCacheBuster(string url)
    {
        string sep = url.Contains('?') ? "&" : "?";
        return $"{url}{sep}r={Random.Shared.NextInt64()}";
    }

    private void LoadHistory()
    {
        try
        {
            if (!File.Exists(HistoryPath)) return;
            var loaded = JsonSerializer.Deserialize<List<LibreSpeedHistoryRecord>>(File.ReadAllText(HistoryPath));
            if (loaded != null) _history.AddRange(loaded.Take(100));
        }
        catch { }
    }

    private void SaveHistory()
    {
        try
        {
            string? dir = Path.GetDirectoryName(HistoryPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(HistoryPath, JsonSerializer.Serialize(_history.Take(100).ToList()));
        }
        catch { }
    }

    private sealed class ProgressByteArrayContent : HttpContent
    {
        private readonly byte[] _data;
        private readonly Action<int> _onChunkSent;

        public ProgressByteArrayContent(byte[] data, Action<int> onChunkSent)
        {
            _data = data;
            _onChunkSent = onChunkSent;
            Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            const int slice = 65536;
            for (int offset = 0; offset < _data.Length; offset += slice)
            {
                int count = Math.Min(slice, _data.Length - offset);
                await stream.WriteAsync(_data, offset, count).ConfigureAwait(false);
                _onChunkSent(count);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _data.Length;
            return true;
        }
    }
}
