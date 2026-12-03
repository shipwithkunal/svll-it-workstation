using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SvllRelayServer;

public sealed class RelaySecurityConfig
{
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public int IdleTimeoutMinutes { get; set; } = 15;
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutSeconds { get; set; } = 60;
}

/// <summary>
/// Manages HMAC-SHA256 signed session cookies, dynamic security policy persistence,
/// and constant-time credential verification for the SVLL Fleet Web Dashboard and /panel/api/* endpoints.
/// </summary>
public static class PanelAuthService
{
    public const string SessionCookieName = "svll_panel_session";
    public const string DefaultAdminId = "Admin";
    private const string DefaultAdminPass = "ASTA@#9131";
    private static readonly string[] RetiredDefaultPasswords = { "SVLL@Admin2026", "Asta@#9131" };
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(15);
    public const int MaxFailedAttemptsPerIp = 5;
    public static readonly TimeSpan LockoutWindow = TimeSpan.FromSeconds(60);

    private static readonly object KeyLock = new();
    private static readonly object ConfigLock = new();
    private static readonly Dictionary<string, (int Failures, DateTime LockUntilUtc)> IpFailures = new(StringComparer.OrdinalIgnoreCase);
    private static byte[]? _hmacKey;

    private static string ConfigPath
    {
        get
        {
            string? overrideDir = Environment.GetEnvironmentVariable("SVLL_RELAY_DATA_DIR");
            string baseDir = !string.IsNullOrWhiteSpace(overrideDir) ? overrideDir : AppContext.BaseDirectory;
            return Path.Combine(baseDir, "relay_security.json");
        }
    }

    public static RelaySecurityConfig GetSecurityConfig()
    {
        lock (ConfigLock)
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var loaded = JsonSerializer.Deserialize<RelaySecurityConfig>(File.ReadAllText(ConfigPath));
                    if (loaded != null)
                    {
                        loaded.IdleTimeoutMinutes = Math.Clamp(loaded.IdleTimeoutMinutes <= 0 ? 15 : loaded.IdleTimeoutMinutes, 1, 240);
                        loaded.MaxFailedAttempts = Math.Clamp(loaded.MaxFailedAttempts <= 0 ? 5 : loaded.MaxFailedAttempts, 3, 20);
                        loaded.LockoutSeconds = Math.Clamp(loaded.LockoutSeconds <= 0 ? 60 : loaded.LockoutSeconds, 15, 3600);
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            return new RelaySecurityConfig();
        }
    }

    public static int GetIdleTimeoutMinutes() => GetSecurityConfig().IdleTimeoutMinutes;

    public static TimeSpan GetIdleTimeout() => TimeSpan.FromMinutes(GetIdleTimeoutMinutes());

    public static void UpdateSettings(int? idleTimeoutMinutes = null, int? maxFailedAttempts = null, int? lockoutSeconds = null, string? newPassword = null)
    {
        lock (ConfigLock)
        {
            var cfg = GetSecurityConfig();
            if (idleTimeoutMinutes.HasValue)
                cfg.IdleTimeoutMinutes = Math.Clamp(idleTimeoutMinutes.Value, 1, 240);
            if (maxFailedAttempts.HasValue)
                cfg.MaxFailedAttempts = Math.Clamp(maxFailedAttempts.Value, 3, 20);
            if (lockoutSeconds.HasValue)
                cfg.LockoutSeconds = Math.Clamp(lockoutSeconds.Value, 15, 3600);

            if (!string.IsNullOrWhiteSpace(newPassword) && newPassword.Length >= 4)
            {
                string salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
                byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(newPassword + salt + "SVLL_SECURE_ADMIN_SALT_v7"));
                cfg.PasswordSalt = salt;
                cfg.PasswordHash = Convert.ToBase64String(hash);
            }

            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    public static void RecordLoginFailure(string? clientIp)
    {
        if (string.IsNullOrWhiteSpace(clientIp)) return;
        var cfg = GetSecurityConfig();
        lock (IpFailures)
        {
            IpFailures.TryGetValue(clientIp, out var entry);
            int next = entry.Failures + 1;
            if (next >= cfg.MaxFailedAttempts)
            {
                IpFailures[clientIp] = (0, DateTime.UtcNow.AddSeconds(cfg.LockoutSeconds));
            }
            else
            {
                IpFailures[clientIp] = (next, entry.LockUntilUtc);
            }
        }
    }

    public static bool IsIpLockedOut(string? clientIp, out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;
        if (string.IsNullOrWhiteSpace(clientIp)) return false;

        lock (IpFailures)
        {
            if (IpFailures.TryGetValue(clientIp, out var entry) && entry.LockUntilUtc > DateTime.UtcNow)
            {
                retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((entry.LockUntilUtc - DateTime.UtcNow).TotalSeconds));
                return true;
            }
        }
        return false;
    }

    public static void ClearLoginFailures(string? clientIp)
    {
        if (string.IsNullOrWhiteSpace(clientIp)) return;
        lock (IpFailures)
        {
            IpFailures.Remove(clientIp);
        }
    }

    private static byte[] GetOrCreateSigningKey()
    {
        if (_hmacKey != null) return _hmacKey;

        lock (KeyLock)
        {
            if (_hmacKey != null) return _hmacKey;

            string keyPath = Path.Combine(AppContext.BaseDirectory, "svll_panel_secret.key");
            try
            {
                if (File.Exists(keyPath))
                {
                    byte[] loaded = Convert.FromBase64String(File.ReadAllText(keyPath).Trim());
                    if (loaded.Length >= 32)
                    {
                        _hmacKey = loaded;
                        return _hmacKey;
                    }
                }
            }
            catch
            {
            }

            byte[] generated = RandomNumberGenerator.GetBytes(32);
            try
            {
                File.WriteAllText(keyPath, Convert.ToBase64String(generated));
            }
            catch
            {
            }

            _hmacKey = generated;
            return _hmacKey;
        }
    }

    private static bool VerifySaltedHash(string candidate, string storedHashBase64, string storedSalt)
    {
        try
        {
            byte[] computed = SHA256.HashData(Encoding.UTF8.GetBytes(candidate + storedSalt + "SVLL_SECURE_ADMIN_SALT_v7"));
            byte[] expected = Convert.FromBase64String(storedHashBase64);
            return computed.Length == expected.Length && CryptographicOperations.FixedTimeEquals(computed, expected);
        }
        catch
        {
            return false;
        }
    }

    public static bool ValidateCredentials(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        if (!string.Equals(username.Trim(), DefaultAdminId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // 1. Check dedicated Relay Security config (managed via Hub 10 Server Management) first
        var relayCfg = GetSecurityConfig();
        if (!string.IsNullOrEmpty(relayCfg.PasswordHash) && !string.IsNullOrEmpty(relayCfg.PasswordSalt))
        {
            return VerifySaltedHash(password, relayCfg.PasswordHash, relayCfg.PasswordSalt);
        }

        // 2. Check if custom salted hash exists in shared system profile next
        try
        {
            string[] cfgCandidates =
            {
                @"C:\ProgramData\SVLL-IT-Workstation\admin_security.json",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation", "admin_security.json")
            };

            foreach (string cfgPath in cfgCandidates)
            {
                if (!File.Exists(cfgPath)) continue;
                using var doc = JsonDocument.Parse(File.ReadAllText(cfgPath));
                string storedHash = doc.RootElement.TryGetProperty("PasswordHash", out var hEl) ? (hEl.GetString() ?? "") : "";
                string storedSalt = doc.RootElement.TryGetProperty("PasswordSalt", out var sEl) ? (sEl.GetString() ?? "") : "";
                if (!string.IsNullOrEmpty(storedHash) && !string.IsNullOrEmpty(storedSalt))
                {
                    bool isRetiredDefault = false;
                    foreach (string retired in RetiredDefaultPasswords)
                    {
                        if (VerifySaltedHash(retired, storedHash, storedSalt))
                        {
                            isRetiredDefault = true;
                            break;
                        }
                    }

                    if (!isRetiredDefault)
                    {
                        return VerifySaltedHash(password, storedHash, storedSalt);
                    }
                }
            }
        }
        catch
        {
        }

        byte[] inputBytes = Encoding.UTF8.GetBytes(password);
        byte[] defaultBytes = Encoding.UTF8.GetBytes(DefaultAdminPass);
        return inputBytes.Length == defaultBytes.Length &&
               CryptographicOperations.FixedTimeEquals(inputBytes, defaultBytes);
    }

    public static string CreateSessionToken(string username)
    {
        long expUnix = DateTimeOffset.UtcNow.Add(GetIdleTimeout()).ToUnixTimeSeconds();
        string payload = $"{username.Trim()}|{expUnix}";
        byte[] sig = HMACSHA256.HashData(GetOrCreateSigningKey(), Encoding.UTF8.GetBytes(payload));
        string raw = $"{payload}|{Convert.ToHexString(sig)}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
    }

    public static bool TryValidateSessionToken(string? token, out string username)
    {
        username = "";
        if (string.IsNullOrWhiteSpace(token)) return false;

        try
        {
            string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(token.Trim()));
            string[] parts = decoded.Split('|');
            if (parts.Length != 3) return false;

            string user = parts[0];
            if (!long.TryParse(parts[1], out long expUnix)) return false;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expUnix) return false;

            string payload = $"{user}|{parts[1]}";
            byte[] expectedSig = HMACSHA256.HashData(GetOrCreateSigningKey(), Encoding.UTF8.GetBytes(payload));
            byte[] providedSig = Convert.FromHexString(parts[2]);

            if (expectedSig.Length != providedSig.Length || !CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
            {
                return false;
            }

            username = user;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void SetSessionCookie(HttpContext ctx, string username)
    {
        string token = CreateSessionToken(username);
        ctx.Response.Cookies.Append(SessionCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            MaxAge = GetIdleTimeout()
        });
    }

    public static void ClearSessionCookie(HttpContext ctx)
    {
        ctx.Response.Cookies.Delete(SessionCookieName, new CookieOptions { Path = "/" });
    }

    public static bool IsAuthorizedPanelRequest(HttpContext ctx, string expectedApiKey)
    {
        if (ctx.Request.Cookies.TryGetValue(SessionCookieName, out string? token) &&
            TryValidateSessionToken(token, out string user))
        {
            // Refresh sliding idle timeout on active panel usage
            SetSessionCookie(ctx, user);
            return true;
        }

        string? key = ctx.Request.Headers["X-SVLL-Key"].FirstOrDefault();
        return !string.IsNullOrEmpty(key) && string.Equals(key, expectedApiKey, StringComparison.Ordinal);
    }
}
