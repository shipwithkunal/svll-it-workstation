using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SvllRelayServer;

public sealed class PanelUserAccount
{
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "Operator"; // MasterAdmin | Operator | Viewer
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public bool CanRemoteControl { get; set; } = true;
    public bool CanEditDevices { get; set; } = false;
    public bool CanManageTickets { get; set; } = true;
    public string AllowedBranches { get; set; } = "*"; // "*" or comma-separated branches
    public bool Enabled { get; set; } = true;
    public string CreatedAtUtc { get; set; } = "";
}

public sealed class PanelCustomizationSettings
{
    public string PanelTitle { get; set; } = "SVLL Neon Control Panel";
    public string Subtitle { get; set; } = "Simple Workstation Remote & Fleet Management";
    public int RefreshSeconds { get; set; } = 6;
    public string DefaultTheme { get; set; } = "dark";
    public bool CompactCards { get; set; } = false;
    public bool ShowDeployBanner { get; set; } = true;
}

public sealed class PanelSessionInfo
{
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "Operator";
    public bool IsMasterAdmin { get; set; }
    public bool CanRemoteControl { get; set; }
    public bool CanEditDevices { get; set; }
    public bool CanManageTickets { get; set; }
    public string AllowedBranches { get; set; } = "*";
}

public sealed class RelaySecurityConfig
{
    public string MasterUsername { get; set; } = "Admin";
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public int IdleTimeoutMinutes { get; set; } = 15;
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutSeconds { get; set; } = 60;
    public List<PanelUserAccount> Users { get; set; } = new();
    public PanelCustomizationSettings Customization { get; set; } = new();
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

    public static void UpdateSettings(
        int? idleTimeoutMinutes = null,
        int? maxFailedAttempts = null,
        int? lockoutSeconds = null,
        string? newPassword = null,
        string? masterUsername = null,
        PanelCustomizationSettings? customization = null)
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
            if (!string.IsNullOrWhiteSpace(masterUsername))
                cfg.MasterUsername = masterUsername.Trim();

            if (!string.IsNullOrWhiteSpace(newPassword) && newPassword.Length >= 4)
            {
                var (hash, salt) = HashSecret(newPassword);
                cfg.PasswordSalt = salt;
                cfg.PasswordHash = hash;
            }

            if (customization != null)
            {
                cfg.Customization ??= new PanelCustomizationSettings();
                if (!string.IsNullOrWhiteSpace(customization.PanelTitle))
                    cfg.Customization.PanelTitle = customization.PanelTitle.Trim();
                if (!string.IsNullOrWhiteSpace(customization.Subtitle))
                    cfg.Customization.Subtitle = customization.Subtitle.Trim();
                cfg.Customization.RefreshSeconds = Math.Clamp(customization.RefreshSeconds <= 0 ? 6 : customization.RefreshSeconds, 3, 60);
                cfg.Customization.DefaultTheme = string.Equals(customization.DefaultTheme, "light", StringComparison.OrdinalIgnoreCase) ? "light" : "dark";
                cfg.Customization.CompactCards = customization.CompactCards;
                cfg.Customization.ShowDeployBanner = customization.ShowDeployBanner;
            }

            SaveSecurityConfig(cfg);
        }
    }

    private static void SaveSecurityConfig(RelaySecurityConfig cfg)
    {
        string? dir = Path.GetDirectoryName(ConfigPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static (string Hash, string Salt) HashSecret(string secret)
    {
        string salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(secret + salt + "SVLL_SECURE_ADMIN_SALT_v7"));
        return (Convert.ToBase64String(hash), salt);
    }

    public static bool VerifySecret(string? candidate, string? storedHashBase64, string? storedSalt)
    {
        if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(storedHashBase64) || string.IsNullOrEmpty(storedSalt))
            return false;
        return VerifySaltedHash(candidate, storedHashBase64, storedSalt);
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

    public static bool ValidateMasterPassword(string? password)
    {
        if (string.IsNullOrEmpty(password)) return false;

        // 1. Check dedicated Relay Security config (managed via Hub 10 / Master Admin) first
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

    public static bool ValidateCredentials(string? username, string? password) =>
        ValidateCredentials(username, password, out _);

    public static bool ValidateCredentials(string? username, string? password, out PanelSessionInfo session)
    {
        session = new PanelSessionInfo();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        string trimmedUser = username.Trim();
        var relayCfg = GetSecurityConfig();
        string masterId = string.IsNullOrWhiteSpace(relayCfg.MasterUsername) ? DefaultAdminId : relayCfg.MasterUsername.Trim();

        if (string.Equals(trimmedUser, masterId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmedUser, DefaultAdminId, StringComparison.OrdinalIgnoreCase))
        {
            if (!ValidateMasterPassword(password)) return false;
            session = new PanelSessionInfo
            {
                Username = masterId,
                DisplayName = "Master Admin",
                Role = "MasterAdmin",
                IsMasterAdmin = true,
                CanRemoteControl = true,
                CanEditDevices = true,
                CanManageTickets = true,
                AllowedBranches = "*"
            };
            return true;
        }

        var user = relayCfg.Users.FirstOrDefault(u =>
            u.Enabled && string.Equals(u.Username.Trim(), trimmedUser, StringComparison.OrdinalIgnoreCase));
        if (user == null) return false;
        if (!VerifySaltedHash(password, user.PasswordHash, user.PasswordSalt)) return false;

        session = new PanelSessionInfo
        {
            Username = user.Username.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(user.DisplayName) ? user.Username.Trim() : user.DisplayName.Trim(),
            Role = string.IsNullOrWhiteSpace(user.Role) ? "Operator" : user.Role.Trim(),
            IsMasterAdmin = false,
            CanRemoteControl = user.CanRemoteControl,
            CanEditDevices = user.CanEditDevices,
            CanManageTickets = user.CanManageTickets,
            AllowedBranches = string.IsNullOrWhiteSpace(user.AllowedBranches) ? "*" : user.AllowedBranches.Trim()
        };
        return true;
    }

    public static List<object> ListUsersSafe()
    {
        var cfg = GetSecurityConfig();
        return cfg.Users.Select(u => (object)new
        {
            username = u.Username,
            displayName = u.DisplayName,
            role = u.Role,
            canRemoteControl = u.CanRemoteControl,
            canEditDevices = u.CanEditDevices,
            canManageTickets = u.CanManageTickets,
            allowedBranches = u.AllowedBranches,
            enabled = u.Enabled,
            createdAtUtc = u.CreatedAtUtc
        }).ToList();
    }

    public static (bool Ok, string Error) UpsertUser(
        string username,
        string? displayName,
        string? role,
        string? password,
        bool canRemoteControl,
        bool canEditDevices,
        bool canManageTickets,
        string? allowedBranches,
        bool enabled)
    {
        if (string.IsNullOrWhiteSpace(username))
            return (false, "Username is required.");
        string cleanUser = username.Trim();
        if (cleanUser.Contains('|'))
            return (false, "Username cannot contain '|'.");

        lock (ConfigLock)
        {
            var cfg = GetSecurityConfig();
            string masterId = string.IsNullOrWhiteSpace(cfg.MasterUsername) ? DefaultAdminId : cfg.MasterUsername.Trim();
            if (string.Equals(cleanUser, masterId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cleanUser, DefaultAdminId, StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Master Admin account cannot be added as a sub-user.");
            }

            var existing = cfg.Users.FirstOrDefault(u => string.Equals(u.Username, cleanUser, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
                    return (false, "Password (min 4 characters) is required for new user.");
                var (hash, salt) = HashSecret(password);
                cfg.Users.Add(new PanelUserAccount
                {
                    Username = cleanUser,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? cleanUser : displayName.Trim(),
                    Role = string.Equals(role, "Viewer", StringComparison.OrdinalIgnoreCase) ? "Viewer" : "Operator",
                    PasswordHash = hash,
                    PasswordSalt = salt,
                    CanRemoteControl = canRemoteControl,
                    CanEditDevices = canEditDevices,
                    CanManageTickets = canManageTickets,
                    AllowedBranches = string.IsNullOrWhiteSpace(allowedBranches) ? "*" : allowedBranches.Trim(),
                    Enabled = enabled,
                    CreatedAtUtc = DateTime.UtcNow.ToString("O")
                });
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(displayName)) existing.DisplayName = displayName.Trim();
                if (!string.IsNullOrWhiteSpace(role))
                    existing.Role = string.Equals(role, "Viewer", StringComparison.OrdinalIgnoreCase) ? "Viewer" : "Operator";
                if (!string.IsNullOrWhiteSpace(password))
                {
                    if (password.Length < 4) return (false, "New password must be at least 4 characters.");
                    var (hash, salt) = HashSecret(password);
                    existing.PasswordHash = hash;
                    existing.PasswordSalt = salt;
                }
                existing.CanRemoteControl = canRemoteControl;
                existing.CanEditDevices = canEditDevices;
                existing.CanManageTickets = canManageTickets;
                existing.AllowedBranches = string.IsNullOrWhiteSpace(allowedBranches) ? "*" : allowedBranches.Trim();
                existing.Enabled = enabled;
            }

            SaveSecurityConfig(cfg);
            return (true, "");
        }
    }

    public static bool DeleteUser(string username)
    {
        if (string.IsNullOrWhiteSpace(username)) return false;
        lock (ConfigLock)
        {
            var cfg = GetSecurityConfig();
            int removed = cfg.Users.RemoveAll(u => string.Equals(u.Username, username.Trim(), StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                SaveSecurityConfig(cfg);
                return true;
            }
            return false;
        }
    }

    public static PanelSessionInfo? ResolveSessionByUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username)) return null;
        string clean = username.Trim();
        var cfg = GetSecurityConfig();
        string masterId = string.IsNullOrWhiteSpace(cfg.MasterUsername) ? DefaultAdminId : cfg.MasterUsername.Trim();
        if (string.Equals(clean, masterId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(clean, DefaultAdminId, StringComparison.OrdinalIgnoreCase))
        {
            return new PanelSessionInfo
            {
                Username = masterId,
                DisplayName = "Master Admin",
                Role = "MasterAdmin",
                IsMasterAdmin = true,
                CanRemoteControl = true,
                CanEditDevices = true,
                CanManageTickets = true,
                AllowedBranches = "*"
            };
        }

        var user = cfg.Users.FirstOrDefault(u => u.Enabled && string.Equals(u.Username, clean, StringComparison.OrdinalIgnoreCase));
        if (user == null) return null;
        return new PanelSessionInfo
        {
            Username = user.Username,
            DisplayName = string.IsNullOrWhiteSpace(user.DisplayName) ? user.Username : user.DisplayName,
            Role = user.Role,
            IsMasterAdmin = false,
            CanRemoteControl = user.CanRemoteControl,
            CanEditDevices = user.CanEditDevices,
            CanManageTickets = user.CanManageTickets,
            AllowedBranches = string.IsNullOrWhiteSpace(user.AllowedBranches) ? "*" : user.AllowedBranches
        };
    }

    public static string CreateSessionToken(string username)
    {
        var info = ResolveSessionByUsername(username);
        string role = info?.Role ?? "Operator";
        long expUnix = DateTimeOffset.UtcNow.Add(GetIdleTimeout()).ToUnixTimeSeconds();
        string payload = $"{username.Trim()}|{role}|{expUnix}";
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
            string user;
            string expRaw;
            string sigHex;
            string payload;
            if (parts.Length == 3)
            {
                user = parts[0];
                expRaw = parts[1];
                sigHex = parts[2];
                payload = $"{user}|{expRaw}";
            }
            else if (parts.Length == 4)
            {
                user = parts[0];
                expRaw = parts[2];
                sigHex = parts[3];
                payload = $"{user}|{parts[1]}|{expRaw}";
            }
            else
            {
                return false;
            }

            if (!long.TryParse(expRaw, out long expUnix)) return false;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expUnix) return false;

            byte[] expectedSig = HMACSHA256.HashData(GetOrCreateSigningKey(), Encoding.UTF8.GetBytes(payload));
            byte[] providedSig = Convert.FromHexString(sigHex);

            if (expectedSig.Length != providedSig.Length || !CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
            {
                return false;
            }

            // Ensure disabled/deleted sub-users cannot keep active sessions
            if (ResolveSessionByUsername(user) == null) return false;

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

    public static PanelSessionInfo? GetSessionInfo(HttpContext ctx, string expectedApiKey)
    {
        if (ctx.Request.Cookies.TryGetValue(SessionCookieName, out string? token) &&
            TryValidateSessionToken(token, out string user))
        {
            return ResolveSessionByUsername(user);
        }

        string? key = ctx.Request.Headers["X-SVLL-Key"].FirstOrDefault();
        if (!string.IsNullOrEmpty(key) && string.Equals(key, expectedApiKey, StringComparison.Ordinal))
        {
            return new PanelSessionInfo
            {
                Username = GetSecurityConfig().MasterUsername,
                DisplayName = "Master Admin (API)",
                Role = "MasterAdmin",
                IsMasterAdmin = true,
                CanRemoteControl = true,
                CanEditDevices = true,
                CanManageTickets = true,
                AllowedBranches = "*"
            };
        }
        return null;
    }

    public static bool IsMasterAdminRequest(HttpContext ctx, string expectedApiKey) =>
        GetSessionInfo(ctx, expectedApiKey)?.IsMasterAdmin == true;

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
