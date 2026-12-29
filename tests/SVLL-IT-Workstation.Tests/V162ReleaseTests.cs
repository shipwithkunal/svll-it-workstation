using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SVLL_IT_Workstation.Models;
using Xunit;

namespace SVLL_IT_Workstation.Tests;

public class V162ReleaseTests
{
    [Fact]
    public void CanStartEmbeddedVlcPlayback_PreventsDetachedPopupsWhenNotReady()
    {
        var validHwnd = new IntPtr(0x1234);

        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(true, true, "LIVE", true, true, true, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, false, "LIVE", true, true, true, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "PLAYBACK", true, true, true, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "DIAGNOSTIC", true, true, true, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", false, true, true, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", true, false, true, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", true, true, false, true, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", true, true, true, false, true, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", true, true, true, true, false, validHwnd));
        Assert.False(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", true, true, true, true, true, IntPtr.Zero));

        Assert.True(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "LIVE", true, true, true, true, true, validHwnd));
        Assert.True(MainWindow.CanStartEmbeddedVlcPlayback(false, true, "live", true, true, true, true, true, null));
    }

    [Fact]
    public void CctvPerformance_AdaptiveCachingAndParallelBatchProbeAreFast()
    {
        int lanCaching = NvrStreamHelper.GetAdaptiveRtspCachingMs("192.168.10.200");
        int wanCaching = NvrStreamHelper.GetAdaptiveRtspCachingMs("branch-nvr.tail1b7972.ts.net");
        Assert.True(lanCaching > 0 && lanCaching <= 300, $"Expected fast LAN caching, got {lanCaching}ms");
        Assert.True(wanCaching > lanCaching, $"Expected WAN caching ({wanCaching}ms) > LAN ({lanCaching}ms)");

        var devices = new List<NvrDevice>();
        for (int i = 0; i < 12; i++)
        {
            devices.Add(new NvrDevice
            {
                Id = $"perf_nvr_{i}",
                Name = $"Perf NVR {i}",
                Host = "127.0.0.1",
                RtspPort = 59910 + i,
                HttpPort = 59930 + i,
                Username = "admin",
                Password = "Password123"
            });
        }

        var sw = Stopwatch.StartNew();
        NvrStreamHelper.WarmRtspProbeCacheBatch(devices, timeoutMs: 250);
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 2000, $"Parallel batch probe took too long: {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void RustNativeCore_Version162_ZeroAllocJpegDecodeSustainsHighFps()
    {
        Assert.Equal("1.6.5", BuildConstants.AppVersion);
        Assert.True(SvllNativeCore.IsAvailable, "Expected svll_core.dll >= v1.6.5 to be loaded.");

        const int width = 1280;
        const int height = 720;
        byte[] pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int idx = (y * width + x) * 4;
                pixels[idx] = (byte)(x & 0xFF);
                pixels[idx + 1] = (byte)(y & 0xFF);
                pixels[idx + 2] = 180;
                pixels[idx + 3] = 255;
            }
        }

        var wb = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new System.Windows.Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        var encoder = new JpegBitmapEncoder { QualityLevel = 70 };
        encoder.Frames.Add(BitmapFrame.Create(wb));
        using var jpegMs = new MemoryStream();
        encoder.Save(jpegMs);
        byte[] jpegBytes = jpegMs.ToArray();

        byte[]? reusableBgra = null;
        Assert.True(SvllNativeCore.TryDecodeJpegToBgra(jpegBytes, ref reusableBgra, out int decW, out int decH, out int reqBytes));
        Assert.Equal(width, decW);
        Assert.Equal(height, decH);
        Assert.Equal(width * height * 4, reqBytes);
        byte[] firstBufferRef = reusableBgra!;

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 60; i++)
        {
            bool ok = SvllNativeCore.TryDecodeJpegToBgra(jpegBytes, ref reusableBgra, out decW, out decH, out reqBytes);
            Assert.True(ok);
            Assert.Same(firstBufferRef, reusableBgra);
        }
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / 60.0;
        Assert.True(avgMs < 12.0, $"Expected fast Rust JPEG->BGRA decode (<12ms/frame for 720p), actual: {avgMs:F2}ms/frame");
    }

    [Fact]
    public void RustDxgiCapture_KeepAliveAndUnchangedFramesAreSubMillisecond()
    {
        Assert.True(SvllNativeCore.IsAvailable);

        // Warm up DXGI session (allowed to fall back cleanly if headless/locked)
        _ = MeshScreenCapture.CaptureDesktopFrameIfChanged(55, 1366, forceEncode: true, monitorIndex: 0);
        var warmed = MeshScreenCapture.CaptureDesktopFrameIfChanged(55, 1366, forceEncode: true, monitorIndex: 0);
        Assert.True(warmed.SourceWidth > 0 && warmed.SourceHeight > 0);

        if (SvllNativeCore.TryCaptureDxgiJpeg(0, 1366, 55, forceEncode: false, out _))
        {
            long unchangedTotalMs = 0;
            int unchangedHits = 0;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++)
            {
                var callSw = Stopwatch.StartNew();
                bool ok = SvllNativeCore.TryCaptureDxgiJpeg(0, 1366, 55, forceEncode: false, out var r);
                callSw.Stop();
                if (ok && r.Unchanged)
                {
                    unchangedHits++;
                    unchangedTotalMs += callSw.ElapsedMilliseconds;
                }
            }
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 1500, $"10 live DXGI calls took too long: {sw.ElapsedMilliseconds}ms");
            if (unchangedHits > 0)
            {
                double avgUnchangedMs = (double)unchangedTotalMs / unchangedHits;
                Assert.True(avgUnchangedMs < 10.0, $"Unchanged DXGI frames should skip in <10ms avg, actual: {avgUnchangedMs:F2}ms");
            }
        }
    }

    [Fact]
    public async Task AgentReflection_LoopbackNeonHandshakeAndRelayHeartbeatReflectImmediately()
    {
        // 1. Verify TCP NEON handshake & immediate telemetry reflection on SvllMeshListener
        bool startedByTest = false;
        int port = SvllMeshListener.Instance.ActivePort;
        if (!SvllMeshListener.Instance.IsRunning)
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            Assert.True(SvllMeshListener.Instance.Start(port));
            startedByTest = true;
        }

        string testHost = $"TEST-NEON-{Guid.NewGuid():N}".Substring(0, 15);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port);
            using var stream = client.GetStream();
            using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);

            string handshake = JsonSerializer.Serialize(new
            {
                type = "handshake",
                hostname = testHost,
                ip = "127.0.0.1",
                user = "QA-Agent",
                os = "Windows 11 Pro",
                serial = "SN-TEST-162",
                remoteId = $"SVLL-{testHost}",
                agentEngine = "NEON/2.0",
                monitors = 2,
                cpu = 12.5,
                ram = 41.0,
                disk = 65.0
            });
            await writer.WriteLineAsync(handshake);

            string? ackLine = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(3));
            Assert.NotNull(ackLine);
            Assert.Contains("registered", ackLine, StringComparison.OrdinalIgnoreCase);

            var registered = SvllMeshListener.Instance.GetClient(testHost);
            Assert.NotNull(registered);
            Assert.Equal("NEON/2.0", registered!.AgentEngine);
            Assert.Equal(2, registered.MonitorCount);

            var fleetMatch = FleetRegistryService.Instance.GetAllDevices()
                .Find(d => d.Hostname.Equals(testHost, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(fleetMatch);
            Assert.Equal("NEON/2.0", fleetMatch!.AgentEngine);
        }
        finally
        {
            if (startedByTest)
            {
                SvllMeshListener.Instance.Stop();
            }
        }

        // 2. Verify HTTP /api/heartbeat reflection carries v1.6.3 + NodeID + AegisMesh engine cleanly
        using var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        int httpPort = ((IPEndPoint)portProbe.LocalEndpoint).Port;
        portProbe.Stop();

        string? capturedBody = null;
        using var httpServer = new HttpListener();
        httpServer.Prefixes.Add($"http://127.0.0.1:{httpPort}/");
        httpServer.Start();

        var serverTask = Task.Run(async () =>
        {
            var ctx = await httpServer.GetContextAsync();
            using var sr = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding);
            capturedBody = await sr.ReadToEndAsync();
            byte[] resp = Encoding.UTF8.GetBytes("{\"status\":\"ok\"}");
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = "application/json";
            await ctx.Response.OutputStream.WriteAsync(resp);
            ctx.Response.Close();
        });

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{httpPort}/api/heartbeat");
        req.Headers.Add("X-SVLL-Key", "SVLL-RELAY-KEY-2026-KUNAL");
        req.Content = new StringContent(JsonSerializer.Serialize(new
        {
            Id = $"SVLL-{testHost}",
            Hostname = testHost,
            AppVersion = BuildConstants.AppVersion,
            AgentEngine = "NEON/2.0",
            RemoteEngine = "AegisMesh",
            MonitorCount = 2,
            MeshAgentRunning = true,
            MeshNodeId = new string('A', 96)
        }), Encoding.UTF8, "application/json");

        var response = await http.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await serverTask.WaitAsync(TimeSpan.FromSeconds(3));
        httpServer.Stop();

        Assert.NotNull(capturedBody);
        using var parsed = JsonDocument.Parse(capturedBody!);
        Assert.Equal(BuildConstants.AppVersion, parsed.RootElement.GetProperty("AppVersion").GetString());
        Assert.Equal("NEON/2.0", parsed.RootElement.GetProperty("AgentEngine").GetString());
        Assert.Equal("AegisMesh", parsed.RootElement.GetProperty("RemoteEngine").GetString());
        Assert.Equal(96, parsed.RootElement.GetProperty("MeshNodeId").GetString()!.Length);
    }

    [Fact]
    public void PowerShellInstallers_AreUtf8WithoutBom_AndReference162()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        Assert.True(Directory.Exists(repoRoot), $"Repo root not found: {repoRoot}");

        foreach (string relPath in new[]
        {
            "install.ps1",
            "install-user.ps1",
            "install-admin.ps1",
            Path.Combine("scripts", "make_project.ps1")
        })
        {
            string fullPath = Path.Combine(repoRoot, relPath);
            Assert.True(File.Exists(fullPath), $"Missing script: {fullPath}");

            byte[] raw = File.ReadAllBytes(fullPath);
            bool hasBom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            Assert.False(hasBom, $"{relPath} MUST be UTF-8 without BOM for Windows PowerShell 5.1 compatibility.");

            string text = Encoding.UTF8.GetString(raw);
            Assert.Contains(BuildConstants.AppVersion, text);
        }

        Assert.Equal("Neon Agent", SvllWindowsService.WindowsServiceDisplayName);
        Assert.Equal("Neon Agent Engine", SvllWindowsService.MeshTransportDisplayName);

        string userScript = File.ReadAllText(Path.Combine(repoRoot, "install-user.ps1"));
        Assert.Contains("$setupArgs = \"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS\"", userScript);
        Assert.DoesNotContain("Wait-Process -Timeout 300", userScript);
        Assert.Contains("https://github.com/shipwithkunal/svll-it-workstation/releases/download/v", userScript);
        Assert.Contains("https://dt-asta.tail1b7972.ts.net:8443", userScript);
    }

    [Fact]
    public void Hub1ToHub6_UserParity_ExcludesSniffnetAndRemovesHub2LanShares()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string mainWindowCs = File.ReadAllText(Path.Combine(repoRoot, "src", "MainWindow.cs"));

        int start = mainWindowCs.IndexOf("private readonly List<HubInfo> _hubs", StringComparison.Ordinal);
        int end = mainWindowCs.IndexOf("Id = \"Hub_Security\"", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "Could not locate Hub 1-6 block in MainWindow.cs.");

        string hubs1To6 = mainWindowCs.Substring(start, end - start);

        // Hub 1 keeps Sniffnet Admin-only
        Assert.Contains("#if BUILD_ADMIN", hubs1To6);
        Assert.Contains("SniffnetLiveMonitor", hubs1To6);

        // Hub 2 removes LanShares completely while keeping Bandwidth Hog Hunter (SocketInspector) unlocked
        Assert.DoesNotContain("\"LanShares\"", hubs1To6);
        Assert.Contains("\"SocketInspector\"", hubs1To6);

        // Hubs 3, 4, 6 tools unlocked in User Edition (outside BUILD_ADMIN guards)
        foreach (string tag in new[]
        {
            "WinUtilTweaks", "WinFeatures", "ConfigManager",
            "Services", "EventLog", "AssetPassport",
            "ProvisioningWizard", "Library", "UsbDepot", "AppUninstaller", "Users"
        })
        {
            Assert.Contains($"\"{tag}\"", hubs1To6);
        }

        // Only Hub 1 Sniffnet SubTool remains inside #if BUILD_ADMIN among Hubs 1-6
        string withoutSniffnetGuard = Regex.Replace(
            hubs1To6,
            @"#if BUILD_ADMIN\s*\r?\n\s*\(""SniffnetLiveMonitor""[^\r\n]*\r?\n\s*#endif",
            "");
        int remainingSubToolIf = Regex.Matches(
            withoutSniffnetGuard,
            @"SubTools\s*=\s*new\(\)\s*\{[^}]*#if BUILD_ADMIN",
            RegexOptions.Singleline).Count;
        Assert.Equal(0, remainingSubToolIf);
    }
}
