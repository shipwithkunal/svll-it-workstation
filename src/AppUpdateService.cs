using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SVLL_IT_Workstation;

public sealed class AppUpdateInfo
{
    public string Version { get; init; } = "";
    public string Tag { get; init; } = "";
    public string SourceName { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string FileName { get; init; } = "";
    public string RelayScriptUrl { get; init; } = "";
    public string ReleaseNotes { get; init; } = "";
    public long? FileSizeBytes { get; init; }
}

public sealed class AppUpdateCheckResult
{
    public string InstalledVersion { get; init; } = BuildConstants.AppVersion;
    public string EditionKey { get; init; } = "User";
    public bool UpdateAvailable { get; init; }
    public AppUpdateInfo? LatestUpdate { get; init; }
    public AppUpdateInfo? GitHubCandidate { get; init; }
    public AppUpdateInfo? RelayCandidate { get; init; }
    public string RelayScriptUrl { get; init; } = "";
    public IReadOnlyList<string> Diagnostics { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Unified multi-channel auto-updater supporting both SVLL LAN Relay Server
/// (including irm http://192.168.10.222:5000/a or /u | iex) and GitHub Releases.
/// </summary>
public static class AppUpdateService
{
    public const string CanonicalRelayUrl = "http://192.168.10.222:5000";
    public const string PrimaryGitHubRepo = "shipwithkunal/svll-it-workstation";
    public const string SecondaryGitHubRepo = "kunal-dev-stack/svll-it-workstation";
    public const string LegacyGitHubRepo = "kunal-dev-stack/svll-workstation";

    private static readonly Regex VersionTokenRegex = new(@"\bv?(\d+(?:\.\d+){1,3})\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string GetCurrentEditionKey(bool isAdminBuild, string? mainModulePath = null)
    {
        bool isUser = !isAdminBuild;
        if (!string.IsNullOrWhiteSpace(mainModulePath))
        {
            if (mainModulePath.Contains("User", StringComparison.OrdinalIgnoreCase))
            {
                isUser = true;
            }
            else if (mainModulePath.Contains("Admin", StringComparison.OrdinalIgnoreCase))
            {
                isUser = false;
            }
        }
        return isUser ? "User" : "Admin";
    }

    public static string NormalizeVersion(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return "";
        }

        string trimmed = rawVersion.Trim().TrimStart('v', 'V');
        int metaIdx = trimmed.IndexOfAny(new[] { '-', '+', ' ' });
        if (metaIdx > 0)
        {
            trimmed = trimmed[..metaIdx];
        }

        var m = VersionTokenRegex.Match(trimmed);
        return m.Success ? m.Groups[1].Value : trimmed;
    }

    public static int CompareVersions(string? left, string? right)
    {
        string normLeft = NormalizeVersion(left);
        string normRight = NormalizeVersion(right);

        if (string.IsNullOrEmpty(normLeft) && string.IsNullOrEmpty(normRight)) return 0;
        if (string.IsNullOrEmpty(normLeft)) return -1;
        if (string.IsNullOrEmpty(normRight)) return 1;

        if (TryParseNormalizedVersion(normLeft, out var vLeft) && TryParseNormalizedVersion(normRight, out var vRight))
        {
            return vLeft.CompareTo(vRight);
        }

        return string.Compare(normLeft, normRight, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsVersionGreater(string? candidate, string? installed)
    {
        return CompareVersions(candidate, installed) > 0;
    }

    public static AppUpdateInfo? SelectBestCandidate(string installedVersion, AppUpdateInfo? relayCandidate, AppUpdateInfo? githubCandidate)
    {
        var valid = new List<AppUpdateInfo>();
        if (relayCandidate != null && !string.IsNullOrWhiteSpace(relayCandidate.Version))
        {
            valid.Add(relayCandidate);
        }
        if (githubCandidate != null && !string.IsNullOrWhiteSpace(githubCandidate.Version))
        {
            valid.Add(githubCandidate);
        }

        if (valid.Count == 0)
        {
            return null;
        }

        if (valid.Count == 1)
        {
            return valid[0];
        }

        int cmp = CompareVersions(relayCandidate!.Version, githubCandidate!.Version);
        if (cmp > 0) return relayCandidate;
        if (cmp < 0) return githubCandidate;

        // Same newest version on both channels: prefer LAN Relay if its installer URL exists, otherwise GitHub
        if (!string.IsNullOrWhiteSpace(relayCandidate.DownloadUrl) || !string.IsNullOrWhiteSpace(relayCandidate.RelayScriptUrl))
        {
            return relayCandidate;
        }
        return githubCandidate;
    }

    public static string BuildRelayScriptUrl(string? baseUrl, string editionKey)
    {
        string cleanBase = string.IsNullOrWhiteSpace(baseUrl) ? CanonicalRelayUrl : baseUrl.Trim().TrimEnd('/');
        string route = string.Equals(editionKey, "Admin", StringComparison.OrdinalIgnoreCase) ? "a" : "u";
        return $"{cleanBase}/{route}";
    }

    public static string BuildRelayPowerShellOneLiner(string relayScriptUrl)
    {
        string cleanUrl = string.IsNullOrWhiteSpace(relayScriptUrl) ? $"{CanonicalRelayUrl}/u" : relayScriptUrl.Trim();
        return $"[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; irm '{cleanUrl}' | iex";
    }

    public static async Task<AppUpdateCheckResult> CheckForUpdatesAsync(
        string installedVersion,
        string editionKey,
        string? configuredRelayUrl,
        CancellationToken ct = default)
    {
        var diagnostics = new List<string>();
        bool isUser = !string.Equals(editionKey, "Admin", StringComparison.OrdinalIgnoreCase);

        var relayBaseUrls = BuildRelayUrlList(configuredRelayUrl);
        string fallbackScriptUrl = BuildRelayScriptUrl(relayBaseUrls.FirstOrDefault() ?? CanonicalRelayUrl, editionKey);

        var relayTask = QueryBestRelayCandidateAsync(relayBaseUrls, isUser, editionKey, diagnostics, ct);
        var githubTask = QueryGitHubCandidateAsync(isUser, editionKey, installedVersion, diagnostics, ct);

        await Task.WhenAll(relayTask, githubTask).ConfigureAwait(false);

        AppUpdateInfo? relayCandidate = await relayTask.ConfigureAwait(false);
        AppUpdateInfo? githubCandidate = await githubTask.ConfigureAwait(false);

        if (relayCandidate != null && !string.IsNullOrWhiteSpace(relayCandidate.RelayScriptUrl))
        {
            fallbackScriptUrl = relayCandidate.RelayScriptUrl;
        }

        AppUpdateInfo? best = SelectBestCandidate(installedVersion, relayCandidate, githubCandidate);
        bool updateAvailable = best != null && IsVersionGreater(best.Version, installedVersion);

        return new AppUpdateCheckResult
        {
            InstalledVersion = NormalizeVersion(installedVersion),
            EditionKey = editionKey,
            UpdateAvailable = updateAvailable,
            LatestUpdate = best,
            GitHubCandidate = githubCandidate,
            RelayCandidate = relayCandidate,
            RelayScriptUrl = fallbackScriptUrl,
            Diagnostics = diagnostics
        };
    }

    public static async Task<string> DownloadUpdateAsync(
        AppUpdateInfo update,
        Action<int, string>? onProgress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl))
        {
            throw new InvalidOperationException("No installer download URL was provided by the release channel.");
        }

        string tempDir = Path.GetTempPath();
        string safeName = Path.GetFileName(update.FileName);
        if (string.IsNullOrWhiteSpace(safeName) || !safeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            safeName = $"SVLL-IT-Workstation-Update-v{NormalizeVersion(update.Version)}-Setup.exe";
        }

        string targetPath = Path.Combine(tempDir, safeName);
        CleanupStaleTempInstallers(tempDir, targetPath);

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"SVLL-Workstation/{BuildConstants.AppVersion}");

        using var response = await client.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long? totalBytes = response.Content.Headers.ContentLength;
        await using (var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
        {
            var buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;
            int lastReportedPct = -1;

            while ((bytesRead = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), ct).ConfigureAwait(false);
                totalRead += bytesRead;

                if (totalBytes.HasValue && totalBytes.Value > 0)
                {
                    int pct = Math.Clamp((int)Math.Round((double)totalRead / totalBytes.Value * 100.0), 0, 100);
                    if (pct != lastReportedPct)
                    {
                        lastReportedPct = pct;
                        double mbRead = totalRead / (1024.0 * 1024.0);
                        double mbTotal = totalBytes.Value / (1024.0 * 1024.0);
                        onProgress?.Invoke(pct, $"Downloading {safeName}: {mbRead:F1} MB / {mbTotal:F1} MB ({pct}%)");
                    }
                }
                else
                {
                    double mbRead = totalRead / (1024.0 * 1024.0);
                    onProgress?.Invoke(0, $"Downloading {safeName}: {mbRead:F1} MB...");
                }
            }
        }

        var fi = new FileInfo(targetPath);
        if (!fi.Exists || fi.Length < 1024 * 1024)
        {
            throw new InvalidOperationException($"Downloaded installer '{targetPath}' looks incomplete ({fi.Length} bytes).");
        }

        onProgress?.Invoke(100, $"Download complete ({fi.Length / (1024.0 * 1024.0):F1} MB). Launching silent installer...");
        return targetPath;
    }

    public static void LaunchDownloadedInstaller(string installerExePath)
    {
        if (string.IsNullOrWhiteSpace(installerExePath) || !File.Exists(installerExePath))
        {
            throw new FileNotFoundException("Installer file not found.", installerExePath);
        }

        StopBackgroundScheduledTasksQuietly();

        Process.Start(new ProcessStartInfo
        {
            FileName = installerExePath,
            Arguments = "/SILENT /NORESTART /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /SP-",
            UseShellExecute = true
        });
    }

    public static void LaunchRelayScriptUpdate(string relayScriptUrl)
    {
        if (!Uri.TryCreate(relayScriptUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Relay script URL must be a valid HTTP or HTTPS endpoint.", nameof(relayScriptUrl));
        }

        StopBackgroundScheduledTasksQuietly();

        string command = BuildRelayPowerShellOneLiner(uri.ToString());
        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -Command \"{command}\"",
            UseShellExecute = true,
            Verb = "runas"
        });
    }

    public static int CleanupStaleTempInstallers(string? tempDir = null, string? excludeFilePath = null)
    {
        int removed = 0;
        try
        {
            string dir = string.IsNullOrWhiteSpace(tempDir) ? Path.GetTempPath() : tempDir;
            if (!Directory.Exists(dir)) return 0;

            string? normalizedExclude = null;
            if (!string.IsNullOrWhiteSpace(excludeFilePath))
            {
                try { normalizedExclude = Path.GetFullPath(excludeFilePath); } catch { }
            }

            foreach (string pattern in new[] { "SVLL-IT-Workstation*Setup*.exe", "SVLL-Workstation*Setup*.exe" })
            {
                foreach (string file in Directory.GetFiles(dir, pattern))
                {
                    try
                    {
                        if (normalizedExclude != null &&
                            string.Equals(Path.GetFullPath(file), normalizedExclude, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        File.Delete(file);
                        removed++;
                    }
                    catch { }
                }
            }
        }
        catch { }
        return removed;
    }

    private static void StopBackgroundScheduledTasksQuietly()
    {
        try
        {
            NeonAgentService.CleanupLegacyStartupArtifacts();
        }
        catch
        {
        }
    }

    private static List<string> BuildRelayUrlList(string? configuredRelayUrl)
    {
        var urls = new List<string>();
        void AddIfValid(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate)) return;
            string clean = candidate.Trim().TrimEnd('/');
            if (!Uri.TryCreate(clean, UriKind.Absolute, out var uri)) return;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;
            if (!urls.Contains(clean, StringComparer.OrdinalIgnoreCase))
            {
                urls.Add(clean);
            }
        }

        // Canonical LAN relay first unless admin configured another live LAN server; always try both!
        if (!string.IsNullOrWhiteSpace(configuredRelayUrl) &&
            !configuredRelayUrl.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase))
        {
            AddIfValid(configuredRelayUrl);
        }
        AddIfValid(CanonicalRelayUrl);
        AddIfValid(BuildConstants.DefaultRelayUrl);
        if (!string.IsNullOrWhiteSpace(configuredRelayUrl))
        {
            AddIfValid(configuredRelayUrl);
        }

        return urls;
    }

    private static async Task<AppUpdateInfo?> QueryBestRelayCandidateAsync(
        List<string> baseUrls,
        bool isUser,
        string editionKey,
        List<string> diagnostics,
        CancellationToken ct)
    {
        AppUpdateInfo? bestRelay = null;

        foreach (string baseUrl in baseUrls)
        {
            try
            {
                var candidate = await QuerySingleRelayServerAsync(baseUrl, isUser, editionKey, ct).ConfigureAwait(false);
                if (candidate != null && (bestRelay == null || IsVersionGreater(candidate.Version, bestRelay.Version)))
                {
                    bestRelay = candidate;
                }
            }
            catch (Exception ex)
            {
                lock (diagnostics)
                {
                    diagnostics.Add($"Relay ({baseUrl}): {ex.Message}");
                }
            }
        }

        return bestRelay;
    }

    private static async Task<AppUpdateInfo?> QuerySingleRelayServerAsync(
        string baseUrl,
        bool isUser,
        string editionKey,
        CancellationToken ct)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        string scriptPath = isUser ? "/u" : "/a";
        string scriptUrl = $"{baseUrl}{scriptPath}";
        string apiVersion = "";
        string apiDownloadPath = isUser ? "/download/user" : "/download/admin";
        string apiFileName = "";
        string apiNotes = "";

        try
        {
            string verJson = await client.GetStringAsync($"{baseUrl}/api/version", ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(verJson);
            var root = doc.RootElement;

            apiVersion = ResolveEditionVersionFromApiJson(root, isUser);

            string urlProp = isUser ? "userUrl" : "adminUrl";
            if (root.TryGetProperty(urlProp, out var uEl) && !string.IsNullOrWhiteSpace(uEl.GetString()))
            {
                apiDownloadPath = uEl.GetString()!;
            }

            string fileProp = isUser ? "userFileName" : "adminFileName";
            if (root.TryGetProperty(fileProp, out var fEl) && !string.IsNullOrWhiteSpace(fEl.GetString()))
            {
                apiFileName = fEl.GetString()!;
            }

            if (root.TryGetProperty("releaseNotes", out var nEl) && !string.IsNullOrWhiteSpace(nEl.GetString()))
            {
                apiNotes = nEl.GetString()!;
            }
        }
        catch
        {
            // Continue and inspect /u or /a script directly
        }

        string scriptVersion = "";
        bool scriptReachable = false;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, scriptUrl);
            req.Headers.UserAgent.ParseAdd("WindowsPowerShell/5.1");
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                scriptReachable = true;
                string scriptText = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                scriptVersion = ExtractVersionFromRelayScript(scriptText);
            }
        }
        catch
        {
        }

        if (string.IsNullOrEmpty(apiVersion) && string.IsNullOrEmpty(scriptVersion) && !scriptReachable)
        {
            return null;
        }

        string resolvedVersion = IsVersionGreater(scriptVersion, apiVersion) ? scriptVersion : apiVersion;
        if (string.IsNullOrEmpty(resolvedVersion))
        {
            return null;
        }

        // Prevent cross-edition file mismatches: only use apiFileName if it belongs to this edition
        if (string.IsNullOrWhiteSpace(apiFileName) ||
            !apiFileName.Contains(editionKey, StringComparison.OrdinalIgnoreCase))
        {
            apiFileName = $"SVLL-IT-Workstation-{editionKey}-v{resolvedVersion}-Setup.exe";
        }

        string fullDownloadUrl = "";
        string[] relayDownloadCandidates =
        {
            $"{baseUrl}/downloads/{apiFileName}",
            $"{baseUrl}/downloads/SVLL-IT-Workstation-{editionKey}-v{resolvedVersion}-Setup.exe",
            $"{baseUrl}/downloads/SVLL-IT-Workstation-{editionKey}-Setup.exe",
            apiDownloadPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? apiDownloadPath
                : $"{baseUrl}/{apiDownloadPath.TrimStart('/')}"
        };

        bool sawExplicit404OrOlder = false;
        bool sawMethodNotAllowed = false;
        foreach (string candidateUrl in relayDownloadCandidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var headReq = new HttpRequestMessage(HttpMethod.Head, candidateUrl);
                using var headResp = await client.SendAsync(headReq, ct).ConfigureAwait(false);
                if (!headResp.IsSuccessStatusCode)
                {
                    if (headResp.StatusCode == HttpStatusCode.MethodNotAllowed)
                        sawMethodNotAllowed = true;
                    else if (headResp.StatusCode == HttpStatusCode.NotFound || headResp.StatusCode == HttpStatusCode.Gone)
                        sawExplicit404OrOlder = true;
                    continue;
                }

                string? dispFileName = headResp.Content.Headers.ContentDisposition?.FileNameStar
                    ?? headResp.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                if (!string.IsNullOrWhiteSpace(dispFileName))
                {
                    if ((isUser && dispFileName.Contains("Admin", StringComparison.OrdinalIgnoreCase)) ||
                        (!isUser && dispFileName.Contains("User", StringComparison.OrdinalIgnoreCase)))
                    {
                        sawExplicit404OrOlder = true;
                        continue;
                    }

                    string dispVer = ExtractVersionFromRelayScript(dispFileName);
                    if (!string.IsNullOrEmpty(dispVer) && CompareVersions(dispVer, resolvedVersion) < 0)
                    {
                        // Skip legacy /download/user or /download/admin route if it serves an older build than advertised
                        sawExplicit404OrOlder = true;
                        continue;
                    }
                }

                fullDownloadUrl = candidateUrl;
                break;
            }
            catch
            {
            }
        }

        if (string.IsNullOrWhiteSpace(fullDownloadUrl))
        {
            if (sawExplicit404OrOlder && !sawMethodNotAllowed)
            {
                return null;
            }
            fullDownloadUrl = $"{baseUrl}/downloads/{apiFileName}";
        }

        return new AppUpdateInfo
        {
            Version = resolvedVersion,
            Tag = $"v{resolvedVersion}",
            SourceName = $"SVLL LAN Relay ({baseUrl})",
            DownloadUrl = fullDownloadUrl,
            FileName = apiFileName,
            RelayScriptUrl = scriptUrl,
            ReleaseNotes = string.IsNullOrWhiteSpace(apiNotes)
                ? $"Official SVLL {editionKey} Edition v{resolvedVersion} ready on local relay server ({baseUrl}) — supports 1-click setup or `irm {scriptUrl} | iex`."
                : apiNotes
        };
    }

    public static string ResolveEditionVersionFromApiJson(JsonElement root, bool isUser)
    {
        string editionVerProp = isUser ? "userVersion" : "adminVersion";
        if (root.TryGetProperty(editionVerProp, out var evEl))
        {
            string editionVer = NormalizeVersion(evEl.GetString());
            if (!string.IsNullOrEmpty(editionVer))
            {
                return editionVer;
            }
        }

        string genericVer = root.TryGetProperty("version", out var vEl) ? NormalizeVersion(vEl.GetString()) : "";
        if (string.IsNullOrEmpty(genericVer))
        {
            return "";
        }

        // Prevent User edition from falsely treating an Admin-only generic 'version' field as a User update
        if (isUser && root.TryGetProperty("adminVersion", out var avEl))
        {
            string adminVer = NormalizeVersion(avEl.GetString());
            if (!string.IsNullOrEmpty(adminVer) && string.Equals(genericVer, adminVer, StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }
        }

        return genericVer;
    }

    public static string ExtractVersionFromRelayScript(string scriptText)
    {
        if (string.IsNullOrWhiteSpace(scriptText))
        {
            return "";
        }

        string highest = "";
        foreach (string line in scriptText.Split('\n').Take(100))
        {
            // Explicitly parse Setup filename tokens like -v1.5-Setup.exe without matching IPv4 addresses (e.g. 192.168.10.222)
            foreach (Match setupMatch in Regex.Matches(line, @"-v(\d+(?:\.\d+){1,2})-Setup\.exe", RegexOptions.IgnoreCase))
            {
                string ver = setupMatch.Groups[1].Value;
                if (IsVersionGreater(ver, highest))
                {
                    highest = ver;
                }
            }

            if (line.Contains("Target:", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("Version:", StringComparison.OrdinalIgnoreCase))
            {
                string sanitized = Regex.Replace(line, @"https?://\S+|\b\d{1,3}(?:\.\d{1,3}){3}(?::\d+)?\b", "", RegexOptions.IgnoreCase);
                foreach (Match match in Regex.Matches(sanitized, @"\bv?(\d+(?:\.\d+){1,2})\b", RegexOptions.IgnoreCase))
                {
                    string ver = match.Groups[1].Value;
                    if (IsVersionGreater(ver, highest))
                    {
                        highest = ver;
                    }
                }
            }
        }
        return highest;
    }

    private static async Task<AppUpdateInfo?> QueryGitHubCandidateAsync(
        bool isUser,
        string editionKey,
        string installedVersion,
        List<string> diagnostics,
        CancellationToken ct)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"SVLL-Workstation/{NormalizeVersion(installedVersion)}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        foreach (string repo in new[] { PrimaryGitHubRepo, SecondaryGitHubRepo, LegacyGitHubRepo })
        {
            try
            {
                string? json = await FetchLatestReleaseJsonAsync(client, repo, ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(json))
                {
                    continue;
                }

                using var doc = JsonDocument.Parse(json);
                JsonElement releaseObj = doc.RootElement.ValueKind == JsonValueKind.Array
                    ? doc.RootElement.EnumerateArray().FirstOrDefault(r =>
                        !(r.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True))
                    : doc.RootElement;

                if (releaseObj.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string tag = releaseObj.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? "") : "";
                string normVer = NormalizeVersion(tag);
                if (string.IsNullOrWhiteSpace(normVer))
                {
                    continue;
                }

                string notes = releaseObj.TryGetProperty("body", out var bodyEl) ? (bodyEl.GetString() ?? "") : "";
                string downloadUrl = "";
                string fileName = "";
                long? fileSize = null;

                if (releaseObj.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "") : "";
                        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                            !name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // Strictly match edition (never cross-install Admin on User or User on Admin)
                        if (name.Contains(editionKey, StringComparison.OrdinalIgnoreCase))
                        {
                            downloadUrl = asset.TryGetProperty("browser_download_url", out var urlEl) ? (urlEl.GetString() ?? "") : "";
                            fileName = name;
                            fileSize = asset.TryGetProperty("size", out var sEl) && sEl.TryGetInt64(out long sz) ? sz : null;

                            // Prefer standard or FullOffline named asset deterministically
                            if (!name.Contains("FullOffline", StringComparison.OrdinalIgnoreCase))
                            {
                                break;
                            }
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(downloadUrl))
                {
                    continue;
                }

                return new AppUpdateInfo
                {
                    Version = normVer,
                    Tag = string.IsNullOrWhiteSpace(tag) ? $"v{normVer}" : tag,
                    SourceName = $"GitHub Releases ({repo})",
                    DownloadUrl = downloadUrl,
                    FileName = string.IsNullOrWhiteSpace(fileName) ? $"SVLL-IT-Workstation-{editionKey}-v{normVer}-Setup.exe" : fileName,
                    ReleaseNotes = notes,
                    FileSizeBytes = fileSize
                };
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                lock (diagnostics)
                {
                    diagnostics.Add($"GitHub ({repo}): no published release yet (HTTP 404).");
                }
            }
            catch (Exception ex)
            {
                lock (diagnostics)
                {
                    diagnostics.Add($"GitHub ({repo}): {ex.Message}");
                }
            }
        }

        return null;
    }

    private static async Task<string?> FetchLatestReleaseJsonAsync(HttpClient client, string repo, CancellationToken ct)
    {
        using var latestResp = await client.GetAsync($"https://api.github.com/repos/{repo}/releases/latest", ct).ConfigureAwait(false);
        if (latestResp.IsSuccessStatusCode)
        {
            return await latestResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }

        if (latestResp.StatusCode == HttpStatusCode.NotFound)
        {
            // Fall back to /releases list in case only pre-releases exist
            using var listResp = await client.GetAsync($"https://api.github.com/repos/{repo}/releases?per_page=3", ct).ConfigureAwait(false);
            if (listResp.IsSuccessStatusCode)
            {
                string body = await listResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith("[") && body.Trim() != "[]")
                {
                    return body;
                }
            }
            throw new HttpRequestException("No published GitHub releases found.", null, HttpStatusCode.NotFound);
        }

        latestResp.EnsureSuccessStatusCode();
        return null;
    }

    private static bool TryParseNormalizedVersion(string raw, out Version parsed)
    {
        if (!System.Version.TryParse(raw, out var rawParsed))
        {
            parsed = new Version(0, 0, 0, 0);
            return false;
        }

        parsed = new Version(
            Math.Max(0, rawParsed.Major),
            Math.Max(0, rawParsed.Minor),
            Math.Max(0, rawParsed.Build),
            Math.Max(0, rawParsed.Revision));
        return true;
    }
}
