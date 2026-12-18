using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SVLL_IT_Workstation;

public enum ObscuraDumpMode
{
    Markdown,
    Text,
    Html,
    Links,
    Assets,
    Original
}

public enum ObscuraWaitUntil
{
    Load,
    DomContentLoaded,
    NetworkIdle0
}

public sealed record ObscuraFetchRequest(
    string Url,
    ObscuraDumpMode DumpMode = ObscuraDumpMode.Markdown,
    ObscuraWaitUntil WaitUntil = ObscuraWaitUntil.Load,
    int TimeoutSeconds = 30,
    string? CssSelector = null,
    string? EvalJs = null,
    string? ScreenshotPath = null,
    string? OutputPath = null,
    string? ProxyUrl = null,
    bool AllowPrivateNetwork = false);

public sealed record ObscuraFetchResult(
    bool Success,
    int ExitCode,
    string OutputText,
    string ErrorText,
    string? ScreenshotPath,
    long DurationMs);

/// <summary>
/// Safe .NET 9 orchestrator for the Apache-2.0 Obscura Chromium-free headless browser
/// (h4ckf0r0day/obscura): page fetch/render, JS V8 evaluation, PNG screenshots,
/// parallel batch scraping, local CDP WebSocket server, and MCP server integration.
/// </summary>
public sealed class ObscuraService
{
    public static ObscuraService Instance { get; } = new();

    private const string ReleaseApiUrl = "https://api.github.com/repos/h4ckf0r0day/obscura/releases/latest";
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromMinutes(3) };

    private readonly object _procSync = new();
    private Process? _cdpServerProcess;
    private Process? _mcpServerProcess;
    private int _cdpPort = 9222;
    private int _mcpPort = 8080;

    public bool IsCdpServerRunning
    {
        get
        {
            lock (_procSync) { return _cdpServerProcess != null && !_cdpServerProcess.HasExited; }
        }
    }

    public bool IsMcpServerRunning
    {
        get
        {
            lock (_procSync) { return _mcpServerProcess != null && !_mcpServerProcess.HasExited; }
        }
    }

    public int ActiveCdpPort => _cdpPort;
    public int ActiveMcpPort => _mcpPort;

    public event Action<string>? ServerLogReceived;

    static ObscuraService()
    {
        SharedHttp.DefaultRequestHeaders.UserAgent.ParseAdd("SVLL-IT-Workstation-Obscura/1.6.0");
    }

    private ObscuraService() { }

    public static string? FindObscuraBinary()
    {
        string appBase = AppDomain.CurrentDomain.BaseDirectory;
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        string[] candidates =
        [
            Path.Combine(appBase, "tools", "obscura", "obscura.exe"),
            Path.Combine(appBase, "obscura", "obscura.exe"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\src\tools\obscura\obscura.exe",
            Path.Combine(localAppData, "SVLL-IT-Workstation", "tools", "obscura", "obscura.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop", "apps", "obscura", "current", "obscura.exe"),
            Path.Combine(progFiles, "Obscura", "obscura.exe")
        ];

        foreach (string path in candidates)
        {
            if (File.Exists(path)) return path;
        }

        // Check PATH cleanly
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string exe = Path.Combine(dir.Trim(), "obscura.exe");
                    if (File.Exists(exe)) return exe;
                }
                catch { }
            }
        }

        return null;
    }

    public static string GetInstalledVersion()
    {
        string? exe = FindObscuraBinary();
        if (exe == null) return "Not Installed";
        try
        {
            string? dir = Path.GetDirectoryName(exe);
            if (!string.IsNullOrEmpty(dir))
            {
                string verFile = Path.Combine(dir, "VERSION.txt");
                if (File.Exists(verFile))
                    return File.ReadAllText(verFile).Trim();
            }
            var vi = FileVersionInfo.GetVersionInfo(exe);
            return string.IsNullOrWhiteSpace(vi.ProductVersion) ? "Installed" : vi.ProductVersion;
        }
        catch
        {
            return "Installed";
        }
    }

    public static bool TryValidateHttpUrl(string? rawUrl, out Uri? parsedUri, out string error)
    {
        parsedUri = null;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            error = "URL is required.";
            return false;
        }

        string normalized = rawUrl.Trim();
        if (!normalized.Contains("://", StringComparison.Ordinal))
        {
            int colonIdx = normalized.IndexOf(':');
            int slashIdx = normalized.IndexOf('/');
            string afterColon = colonIdx >= 0
                ? normalized[(colonIdx + 1)..(slashIdx > colonIdx ? slashIdx : normalized.Length)]
                : "";
            bool hasExplicitNonPortScheme = colonIdx > 0 && (slashIdx < 0 || colonIdx < slashIdx)
                && !int.TryParse(afterColon, out _);

            if (hasExplicitNonPortScheme)
            {
                error = "Only valid http:// or https:// URLs are permitted.";
                return false;
            }

            normalized = "https://" + normalized;
        }

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "Only valid http:// or https:// URLs are permitted.";
            return false;
        }

        parsedUri = uri;
        error = "";
        return true;
    }

    public static List<string> BuildFetchArguments(ObscuraFetchRequest req)
    {
        if (!TryValidateHttpUrl(req.Url, out var uri, out string err))
            throw new ArgumentException(err, nameof(req));

        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(req.ProxyUrl))
        {
            args.Add("--proxy");
            args.Add(req.ProxyUrl.Trim());
        }

        args.Add("fetch");
        args.Add(uri!.AbsoluteUri);
        args.Add("--quiet");
        args.Add("--timeout");
        args.Add(Math.Clamp(req.TimeoutSeconds, 3, 120).ToString());

        args.Add("--wait-until");
        args.Add(req.WaitUntil switch
        {
            ObscuraWaitUntil.DomContentLoaded => "domcontentloaded",
            ObscuraWaitUntil.NetworkIdle0 => "networkidle0",
            _ => "load"
        });

        if (req.AllowPrivateNetwork)
        {
            args.Add("--allow-private-network");
        }

        if (!string.IsNullOrWhiteSpace(req.CssSelector))
        {
            args.Add("--selector");
            args.Add(req.CssSelector.Trim());
        }

        if (!string.IsNullOrWhiteSpace(req.ScreenshotPath))
        {
            args.Add("--screenshot");
            args.Add(req.ScreenshotPath.Trim());
        }

        if (!string.IsNullOrWhiteSpace(req.EvalJs))
        {
            args.Add("--eval");
            args.Add(req.EvalJs.Trim());
        }
        else
        {
            args.Add("--dump");
            args.Add(req.DumpMode switch
            {
                ObscuraDumpMode.Text => "text",
                ObscuraDumpMode.Html => "html",
                ObscuraDumpMode.Links => "links",
                ObscuraDumpMode.Assets => "assets",
                ObscuraDumpMode.Original => "original",
                _ => "markdown"
            });
        }

        if (!string.IsNullOrWhiteSpace(req.OutputPath))
        {
            args.Add("--output");
            args.Add(req.OutputPath.Trim());
        }

        return args;
    }

    public static List<string> BuildScrapeArguments(
        IEnumerable<string> rawUrls,
        int concurrency = 8,
        string? evalJs = null,
        string format = "json",
        string? proxyUrl = null,
        bool allowPrivateNetwork = false)
    {
        var validUrls = new List<string>();
        foreach (string u in rawUrls)
        {
            if (TryValidateHttpUrl(u, out var uri, out _))
                validUrls.Add(uri!.AbsoluteUri);
        }

        if (validUrls.Count == 0)
            throw new ArgumentException("At least one valid HTTP/HTTPS URL is required.", nameof(rawUrls));

        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(proxyUrl))
        {
            args.Add("--proxy");
            args.Add(proxyUrl.Trim());
        }

        args.Add("scrape");
        args.Add("--quiet");
        args.Add("--concurrency");
        args.Add(Math.Clamp(concurrency, 1, 25).ToString());
        args.Add("--format");
        args.Add(string.Equals(format, "text", StringComparison.OrdinalIgnoreCase) ? "text" : "json");

        if (allowPrivateNetwork)
            args.Add("--allow-private-network");

        if (!string.IsNullOrWhiteSpace(evalJs))
        {
            args.Add("--eval");
            args.Add(evalJs.Trim());
        }

        args.AddRange(validUrls);
        return args;
    }

    public static List<string> BuildCdpServeArguments(int port, int workers = 1, bool allowPrivateNetwork = false)
    {
        int clampedPort = Math.Clamp(port, 1024, 65535);
        int clampedWorkers = Math.Clamp(workers, 1, 8);
        var args = new List<string>
        {
            "serve",
            "--port", clampedPort.ToString(),
            "--workers", clampedWorkers.ToString()
        };
        if (allowPrivateNetwork)
            args.Add("--allow-private-network");
        return args;
    }

    public static List<string> BuildMcpServerArguments(int httpPort = 8080, bool useHttp = true, bool allowPrivateNetwork = false)
    {
        var args = new List<string> { "mcp" };
        if (useHttp)
        {
            args.Add("--http");
            args.Add("--port");
            args.Add(Math.Clamp(httpPort, 1024, 65535).ToString());
        }
        if (allowPrivateNetwork)
            args.Add("--allow-private-network");
        return args;
    }

    public async Task<ObscuraFetchResult> RunFetchAsync(ObscuraFetchRequest request, CancellationToken ct = default)
    {
        string? exe = FindObscuraBinary();
        if (exe == null)
        {
            return new ObscuraFetchResult(false, -1, "", "Obscura runtime binary not found. Click 'Install / Repair Engine' first.", null, 0);
        }

        List<string> args = BuildFetchArguments(request);
        return await ExecuteCliAsync(exe, args, request.ScreenshotPath, TimeSpan.FromSeconds(Math.Clamp(request.TimeoutSeconds + 15, 10, 140)), ct).ConfigureAwait(false);
    }

    public async Task<ObscuraFetchResult> RunBatchScrapeAsync(
        IEnumerable<string> urls,
        int concurrency,
        string? evalJs,
        string format,
        bool allowPrivateNetwork,
        CancellationToken ct = default)
    {
        string? exe = FindObscuraBinary();
        if (exe == null)
        {
            return new ObscuraFetchResult(false, -1, "", "Obscura runtime binary not found. Click 'Install / Repair Engine' first.", null, 0);
        }

        List<string> args = BuildScrapeArguments(urls, concurrency, evalJs, format, null, allowPrivateNetwork);
        return await ExecuteCliAsync(exe, args, null, TimeSpan.FromSeconds(90), ct).ConfigureAwait(false);
    }

    private static async Task<ObscuraFetchResult> ExecuteCliAsync(
        string exePath,
        IEnumerable<string> args,
        string? screenshotPath,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string a in args) psi.ArgumentList.Add(a);

        using var proc = new Process { StartInfo = psi };
        proc.Start();

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linkedCts.CancelAfter(timeout);

        Task<string> outTask = proc.StandardOutput.ReadToEndAsync(linkedCts.Token);
        Task<string> errTask = proc.StandardError.ReadToEndAsync(linkedCts.Token);

        try
        {
            await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            sw.Stop();
            return new ObscuraFetchResult(false, -1, "", "Obscura execution timed out.", null, sw.ElapsedMilliseconds);
        }

        string stdout = await outTask.ConfigureAwait(false);
        string stderr = await errTask.ConfigureAwait(false);
        sw.Stop();

        string? validShot = !string.IsNullOrEmpty(screenshotPath) && File.Exists(screenshotPath) ? screenshotPath : null;
        return new ObscuraFetchResult(proc.ExitCode == 0, proc.ExitCode, stdout, stderr, validShot, sw.ElapsedMilliseconds);
    }

    public (bool ok, string message) StartCdpServer(int port = 9222, int workers = 1, bool allowPrivateNetwork = false)
    {
        string? exe = FindObscuraBinary();
        if (exe == null) return (false, "Obscura engine binary not installed.");

        lock (_procSync)
        {
            StopProcessLocked(ref _cdpServerProcess);
            _cdpPort = Math.Clamp(port, 1024, 65535);
            _cdpServerProcess = StartManagedDaemon(exe, BuildCdpServeArguments(_cdpPort, workers, allowPrivateNetwork), "CDP");
            return _cdpServerProcess != null
                ? (true, $"CDP server listening on ws://127.0.0.1:{_cdpPort}/devtools/browser")
                : (false, "Failed to start Obscura CDP server.");
        }
    }

    public (bool ok, string message) StartMcpServer(int port = 8080, bool allowPrivateNetwork = false)
    {
        string? exe = FindObscuraBinary();
        if (exe == null) return (false, "Obscura engine binary not installed.");

        lock (_procSync)
        {
            StopProcessLocked(ref _mcpServerProcess);
            _mcpPort = Math.Clamp(port, 1024, 65535);
            _mcpServerProcess = StartManagedDaemon(exe, BuildMcpServerArguments(_mcpPort, useHttp: true, allowPrivateNetwork), "MCP");
            return _mcpServerProcess != null
                ? (true, $"Obscura MCP HTTP server listening on http://127.0.0.1:{_mcpPort}/mcp")
                : (false, "Failed to start Obscura MCP server.");
        }
    }

    public void StopCdpServer()
    {
        lock (_procSync) { StopProcessLocked(ref _cdpServerProcess); }
        ServerLogReceived?.Invoke("[CDP] Server stopped.");
    }

    public void StopMcpServer()
    {
        lock (_procSync) { StopProcessLocked(ref _mcpServerProcess); }
        ServerLogReceived?.Invoke("[MCP] Server stopped.");
    }

    public void StopAllServers()
    {
        StopCdpServer();
        StopMcpServer();
    }

    private Process? StartManagedDaemon(string exePath, IEnumerable<string> args, string label)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string a in args) psi.ArgumentList.Add(a);

        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) ServerLogReceived?.Invoke($"[{label}] {e.Data}"); };
        p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) ServerLogReceived?.Invoke($"[{label}] {e.Data}"); };
        p.Exited += (_, _) => ServerLogReceived?.Invoke($"[{label}] Process exited.");

        if (!p.Start()) return null;
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return p;
    }

    private static void StopProcessLocked(ref Process? proc)
    {
        if (proc == null) return;
        try
        {
            if (!proc.HasExited)
                proc.Kill(entireProcessTree: true);
        }
        catch { }
        finally
        {
            proc.Dispose();
            proc = null;
        }
    }

    public static async Task<(bool ok, string message)> InstallOrRepairEngineAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        try
        {
            progress?.Report("Querying latest verified Obscura release on GitHub...");
            string relJson = await SharedHttp.GetStringAsync(ReleaseApiUrl, ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(relJson);
            string tag = doc.RootElement.TryGetProperty("tag_name", out var tEl) ? (tEl.GetString() ?? "latest") : "latest";

            string zipUrl = "";
            string sumUrl = "";
            if (doc.RootElement.TryGetProperty("assets", out var assets))
            {
                foreach (var a in assets.EnumerateArray())
                {
                    string name = a.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "") : "";
                    string url = a.TryGetProperty("browser_download_url", out var uEl) ? (uEl.GetString() ?? "") : "";
                    if (name.Equals("obscura-x86_64-windows.zip", StringComparison.OrdinalIgnoreCase)) zipUrl = url;
                    else if (name.Equals("SHA256SUMS", StringComparison.OrdinalIgnoreCase)) sumUrl = url;
                }
            }

            if (string.IsNullOrEmpty(zipUrl))
                return (false, "Could not locate obscura-x86_64-windows.zip in the latest release.");

            string targetDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SVLL-IT-Workstation", "tools", "obscura");
            Directory.CreateDirectory(targetDir);

            string tempZip = Path.Combine(Path.GetTempPath(), $"obscura_{Guid.NewGuid():N}.zip");
            try
            {
                progress?.Report($"Downloading Obscura {tag} Windows package...");
                byte[] zipBytes = await SharedHttp.GetByteArrayAsync(zipUrl, ct).ConfigureAwait(false);
                await File.WriteAllBytesAsync(tempZip, zipBytes, ct).ConfigureAwait(false);

                if (!string.IsNullOrEmpty(sumUrl))
                {
                    progress?.Report("Verifying SHA256 checksum against official SHA256SUMS...");
                    string sumText = await SharedHttp.GetStringAsync(sumUrl, ct).ConfigureAwait(false);
                    string actualSha = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
                    string? expectedLine = sumText.Split('\n').FirstOrDefault(l => l.Contains("obscura-x86_64-windows.zip", StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrWhiteSpace(expectedLine) && !expectedLine.Trim().StartsWith(actualSha, StringComparison.OrdinalIgnoreCase))
                        return (false, "Downloaded Obscura archive failed SHA256 checksum verification.");
                }

                progress?.Report("Extracting runtime binaries...");
                ZipFile.ExtractToDirectory(tempZip, targetDir, overwriteFiles: true);
                await File.WriteAllTextAsync(Path.Combine(targetDir, "VERSION.txt"), tag, ct).ConfigureAwait(false);
                return (true, $"Installed Obscura {tag} to {targetDir}");
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }
        catch (Exception ex)
        {
            return (false, $"Install failed: {ex.Message}");
        }
    }
}
