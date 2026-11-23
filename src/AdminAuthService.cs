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
    public const string DefaultAdminPassword = "Asta@#9131";
    public const string LegacyAdminPassword = "SVLL@Admin2026";
    private readonly string _configFilePath;
    private AdminSecurityConfig _config = new();

#if BUILD_ADMIN
    public bool IsAdminMode { get; private set; } = true;
#else
    public bool IsAdminMode { get; private set; } = false;
#endif
    public event Action<bool>? AdminModeChanged;

    private AdminAuthService()
    {
        _configFilePath = Path.Combine(MainWindow.AuditLogDirectory, "admin_security.json");
        LoadConfig();
    }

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

            if (!Directory.Exists(MainWindow.AuditLogDirectory))
            {
                Directory.CreateDirectory(MainWindow.AuditLogDirectory);
            }

            if (File.Exists(_configFilePath))
            {
                string json = File.ReadAllText(_configFilePath);
                var loaded = JsonSerializer.Deserialize<AdminSecurityConfig>(json);
                if (loaded != null)
                {
                    if (!string.IsNullOrEmpty(loaded.PasswordHash))
                        _config.PasswordHash = loaded.PasswordHash;
                    if (!string.IsNullOrEmpty(loaded.PasswordSalt))
                        _config.PasswordSalt = loaded.PasswordSalt;
                    if (!string.IsNullOrEmpty(loaded.RelayServerUrl))
                        _config.RelayServerUrl = loaded.RelayServerUrl;
                    if (!string.IsNullOrEmpty(loaded.MeshCentralUrl))
                        _config.MeshCentralUrl = loaded.MeshCentralUrl;
                    return;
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
            if (!Directory.Exists(MainWindow.AuditLogDirectory))
            {
                Directory.CreateDirectory(MainWindow.AuditLogDirectory);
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

    public bool VerifyCredentials(string? id, string? inputPassword)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrEmpty(inputPassword)) return false;

        bool idMatches = string.Equals(id.Trim(), DefaultAdminId, StringComparison.OrdinalIgnoreCase);
        if (!idMatches) return false;

        if (string.Equals(inputPassword, DefaultAdminPassword, StringComparison.Ordinal)) return true;
        if (string.Equals(inputPassword, LegacyAdminPassword, StringComparison.Ordinal)) return true;
        if (VerifyPassword(inputPassword)) return true;

        return false;
    }

    public bool VerifyPassword(string inputPassword)
    {
        if (string.IsNullOrEmpty(inputPassword)) return false;
        if (string.Equals(inputPassword, DefaultAdminPassword, StringComparison.Ordinal)) return true;
        if (string.Equals(inputPassword, LegacyAdminPassword, StringComparison.Ordinal)) return true;
        if (string.IsNullOrEmpty(_config.PasswordSalt) || string.IsNullOrEmpty(_config.PasswordHash)) return false;
        string computed = HashPasswordWithSalt(inputPassword, _config.PasswordSalt);
        return string.Equals(computed, _config.PasswordHash, StringComparison.Ordinal);
    }

    public bool UnlockAdmin(string id, string inputPassword)
    {
        if (VerifyCredentials(id, inputPassword))
        {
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
        IsAdminMode = false;
        AdminModeChanged?.Invoke(false);
    }

    public bool ChangePassword(string oldPassword, string newPassword)
    {
        if (!VerifyPassword(oldPassword)) return false;
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4) return false;

        SetPasswordInternal(newPassword);
        return true;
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
        if (!string.IsNullOrEmpty(_config.RelayServerUrl))
            return _config.RelayServerUrl;

        if (BuildConstants.IsAdminBuild)
            return "http://192.168.10.222:5000";

        return BuildConstants.DefaultRelayUrl;
    }
    public string GetMeshCentralUrl() => !string.IsNullOrEmpty(_config.MeshCentralUrl) ? _config.MeshCentralUrl : BuildConstants.DefaultMeshCentralUrl;
}
