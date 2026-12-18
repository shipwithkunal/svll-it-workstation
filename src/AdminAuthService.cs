using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation;

public class AdminAuthService
{
    private static AdminAuthService? _instance;
    public static AdminAuthService Instance => _instance ??= new AdminAuthService();

    public const string DefaultAdminId = "Admin";
    public const string DefaultAdminPassword = "ASTA@#9131";
    public const string LegacyAdminPassword = "SVLL@Admin2026";
    private static readonly string[] RetiredDefaultPasswords = { LegacyAdminPassword, "Asta@#9131" };
    private readonly string _configFilePath;
    private AdminSecurityConfig _config = new();

    /// <summary>
    /// Security lock always starts locked on application launch/restart so closing and reopening requires fresh authentication.
    /// </summary>
    public bool IsAdminMode { get; private set; } = false;

    /// <summary>
    /// Maximum idle duration before an unlocked Admin/CCTV session automatically re-locks.
    /// </summary>
    public TimeSpan InactivityAutoLockTimeout { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// UTC timestamp of the most recent user interaction while unlocked.
    /// </summary>
    public DateTime LastActivityUtc { get; private set; } = DateTime.UtcNow;

    public event Action<bool>? AdminModeChanged;

    private AdminAuthService()
        : this(Path.Combine(MainWindow.AuditLogDirectory, "admin_security.json"))
    {
    }

    private AdminAuthService(string configFilePath)
    {
        _configFilePath = configFilePath;
        LoadConfig();
    }

#if DEBUG
    /// <summary>Creates an isolated instance backed by a custom config file for automated tests.</summary>
    public static AdminAuthService CreateIsolatedForTesting(string configFilePath) => new(configFilePath);

    /// <summary>Toggles in-memory admin session state during automated tests without touching persisted credentials.</summary>
    internal void SetAdminUnlockedForTesting(bool unlocked)
    {
        if (unlocked)
        {
            LastActivityUtc = DateTime.UtcNow;
        }
        IsAdminMode = unlocked;
        AdminModeChanged?.Invoke(unlocked);
    }
#endif

    public void ReloadConfig() => LoadConfig();

    private void LoadConfig()
    {
        try
        {
            // First check ProgramData (configured system-wide or by installer)
            string commonPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SVLL-IT-Workstation", "admin_security.json");
            if (File.Exists(commonPath))
            {
                try
                {
                    string commonJson = File.ReadAllText(commonPath);
                    var commonLoaded = JsonSerializer.Deserialize<AdminSecurityConfig>(commonJson);
                    if (commonLoaded != null && !string.IsNullOrEmpty(commonLoaded.RelayServerUrl))
                    {
                        _config.RelayServerUrl = commonLoaded.RelayServerUrl;
                    }
                }
                catch { }
            }

            string? configDir = Path.GetDirectoryName(_configFilePath);
            if (!string.IsNullOrEmpty(configDir) && !Directory.Exists(configDir))
            {
                Directory.CreateDirectory(configDir);
            }

            if (File.Exists(_configFilePath))
            {
                string json = File.ReadAllText(_configFilePath);
                var loaded = JsonSerializer.Deserialize<AdminSecurityConfig>(json);
                if (loaded != null)
                {
                    if (!string.IsNullOrEmpty(loaded.RelayServerUrl))
                        _config.RelayServerUrl = loaded.RelayServerUrl;
                    if (!string.IsNullOrEmpty(loaded.MeshCentralUrl))
                        _config.MeshCentralUrl = loaded.MeshCentralUrl;
                    if (loaded.AutoLockMinutes > 0)
                    {
                        _config.AutoLockMinutes = Math.Clamp(loaded.AutoLockMinutes, 1, 240);
                        InactivityAutoLockTimeout = TimeSpan.FromMinutes(_config.AutoLockMinutes);
                    }

                    if (!string.IsNullOrEmpty(loaded.PasswordHash) && !string.IsNullOrEmpty(loaded.PasswordSalt))
                    {
                        _config.PasswordHash = loaded.PasswordHash;
                        _config.PasswordSalt = loaded.PasswordSalt;

                        // Auto-migrate stale legacy/retired default hashes so upgraded endpoints accept ASTA@#9131,
                        // while preserving any custom admin-configured password untouched.
                        foreach (string retired in RetiredDefaultPasswords)
                        {
                            if (VerifyHashMatch(retired, _config.PasswordHash, _config.PasswordSalt))
                            {
                                SetPasswordInternal(DefaultAdminPassword);
                                break;
                            }
                        }
                        return;
                    }
                }
            }

            // Set default password
            SetPasswordInternal(DefaultAdminPassword);
        }
        catch
        {
            SetPasswordInternal(DefaultAdminPassword);
        }
    }

    private void SaveConfig()
    {
        try
        {
            string? configDir = Path.GetDirectoryName(_configFilePath);
            if (!string.IsNullOrEmpty(configDir) && !Directory.Exists(configDir))
            {
                Directory.CreateDirectory(configDir);
            }
            string json = JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_configFilePath, json);
        }
        catch { }
    }

    private void SetPasswordInternal(string plainPassword)
    {
        byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
        string salt = Convert.ToBase64String(saltBytes);
        string hash = HashPasswordWithSalt(plainPassword, salt);

        _config.PasswordSalt = salt;
        _config.PasswordHash = hash;
        _config.LastPasswordChange = DateTime.Now;
        SaveConfig();
    }

    private static string HashPasswordWithSalt(string password, string salt)
    {
        using var sha256 = SHA256.Create();
        byte[] combined = Encoding.UTF8.GetBytes(password + salt + "SVLL_SECURE_ADMIN_SALT_v7");
        byte[] hash = sha256.ComputeHash(combined);
        return Convert.ToBase64String(hash);
    }

    private static bool VerifyHashMatch(string inputPassword, string? expectedHashBase64, string? salt)
    {
        if (string.IsNullOrEmpty(inputPassword) || string.IsNullOrEmpty(expectedHashBase64) || string.IsNullOrEmpty(salt))
            return false;
        try
        {
            byte[] computed = SHA256.HashData(Encoding.UTF8.GetBytes(inputPassword + salt + "SVLL_SECURE_ADMIN_SALT_v7"));
            byte[] expected = Convert.FromBase64String(expectedHashBase64);
            return computed.Length == expected.Length && CryptographicOperations.FixedTimeEquals(computed, expected);
        }
        catch
        {
            return false;
        }
    }

    private int _failedAttempts = 0;
    private DateTime _lockoutUntilUtc = DateTime.MinValue;
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan BruteForceLockoutDuration = TimeSpan.FromSeconds(60);

    public bool IsLockedOut(out TimeSpan remaining)
    {
        DateTime now = DateTime.UtcNow;
        if (_lockoutUntilUtc > now)
        {
            remaining = _lockoutUntilUtc - now;
            return true;
        }
        remaining = TimeSpan.Zero;
        return false;
    }

#if DEBUG
    /// <summary>Resets in-memory brute-force lockout counters during automated test execution.</summary>
    public void ResetLockoutForTesting()
    {
        _failedAttempts = 0;
        _lockoutUntilUtc = DateTime.MinValue;
    }
#endif

    public bool VerifyCredentials(string? id, string? inputPassword)
    {
        if (IsLockedOut(out _)) return false;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrEmpty(inputPassword)) return false;

        bool idMatches = string.Equals(id.Trim(), DefaultAdminId, StringComparison.OrdinalIgnoreCase);
        if (!idMatches)
        {
            RegisterFailedAttempt();
            return false;
        }

        if (VerifyPassword(inputPassword))
        {
            _failedAttempts = 0;
            _lockoutUntilUtc = DateTime.MinValue;
            return true;
        }

        RegisterFailedAttempt();
        return false;
    }

    public bool VerifyPassword(string inputPassword)
    {
        if (string.IsNullOrEmpty(inputPassword)) return false;
        if (!string.IsNullOrEmpty(_config.PasswordSalt) && !string.IsNullOrEmpty(_config.PasswordHash))
        {
            return VerifyHashMatch(inputPassword, _config.PasswordHash, _config.PasswordSalt);
        }

        byte[] inputBytes = Encoding.UTF8.GetBytes(inputPassword);
        byte[] defaultBytes = Encoding.UTF8.GetBytes(DefaultAdminPassword);
        return inputBytes.Length == defaultBytes.Length && CryptographicOperations.FixedTimeEquals(inputBytes, defaultBytes);
    }

    private void RegisterFailedAttempt()
    {
        int attempts = Interlocked.Increment(ref _failedAttempts);
        if (attempts >= MaxFailedAttempts)
        {
            _lockoutUntilUtc = DateTime.UtcNow.Add(BruteForceLockoutDuration);
            _failedAttempts = 0;
        }
    }

    public bool UnlockAdmin(string id, string inputPassword)
    {
        if (VerifyCredentials(id, inputPassword))
        {
            LastActivityUtc = DateTime.UtcNow;
            IsAdminMode = true;
            AdminModeChanged?.Invoke(true);
            return true;
        }
        return false;
    }

    public bool UnlockAdmin(string inputPassword)
    {
        return UnlockAdmin(DefaultAdminId, inputPassword);
    }

    public void LockAdmin()
    {
        if (!IsAdminMode)
        {
            return;
        }
        IsAdminMode = false;
        AdminModeChanged?.Invoke(false);
    }

    /// <summary>
    /// Refreshes the activity timestamp when Admin or CCTV panels are actively used.
    /// </summary>
    public void RecordActivity(DateTime? utcNow = null)
    {
        LastActivityUtc = utcNow ?? DateTime.UtcNow;
    }

    /// <summary>
    /// Locks Admin and CCTV access if unlocked and idle longer than InactivityAutoLockTimeout.
    /// Returns true if an automatic lock occurred.
    /// </summary>
    public bool EvaluateInactivityAutoLock(DateTime? utcNow = null)
    {
        if (!IsAdminMode)
        {
            return false;
        }

        DateTime now = utcNow ?? DateTime.UtcNow;
        if (now - LastActivityUtc >= InactivityAutoLockTimeout)
        {
            LockAdmin();
            return true;
        }

        return false;
    }

    public bool ChangePassword(string oldPassword, string newPassword)
    {
        if (!VerifyPassword(oldPassword)) return false;
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4) return false;

        SetPasswordInternal(newPassword);
        return true;
    }

    /// <summary>
    /// Sets a new admin password directly after verifying an already-unlocked Admin session.
    /// Used by Hub 10 Server Management when synchronizing unified credentials.
    /// </summary>
    public bool SetPasswordAuthenticated(string newPassword)
    {
        if (!IsAdminMode) return false;
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4) return false;

        SetPasswordInternal(newPassword);
        return true;
    }

    /// <summary>
    /// Updates and persists the inactivity auto-lock timeout (1–240 minutes).
    /// </summary>
    public void SetAutoLockTimeoutMinutes(int minutes)
    {
        int clamped = Math.Clamp(minutes, 1, 240);
        _config.AutoLockMinutes = clamped;
        InactivityAutoLockTimeout = TimeSpan.FromMinutes(clamped);
        SaveConfig();
    }

    public AdminSecurityConfig GetConfig() => _config;

    public void UpdateSharedPaths(string fleetDir, string ticketDir)
    {
        _config.SharedFleetDirectory = fleetDir;
        _config.SharedTicketDirectory = ticketDir;
        SaveConfig();
    }

    /// <summary>v8.0: Update relay server and MeshCentral URLs</summary>
    public void UpdateRelaySettings(string relayServerUrl, string meshCentralUrl = "")
    {
        _config.RelayServerUrl = relayServerUrl;
        if (!string.IsNullOrEmpty(meshCentralUrl))
            _config.MeshCentralUrl = meshCentralUrl;
        SaveConfig();
    }

    public string GetRelayServerUrl()
    {
        if (!string.IsNullOrEmpty(_config.RelayServerUrl) &&
            !_config.RelayServerUrl.Contains("trycloudflare.com", StringComparison.OrdinalIgnoreCase))
            return _config.RelayServerUrl;

        return BuildConstants.DefaultRelayUrl;
    }
    public string GetMeshCentralUrl() => !string.IsNullOrEmpty(_config.MeshCentralUrl) ? _config.MeshCentralUrl : BuildConstants.DefaultMeshCentralUrl;
}
