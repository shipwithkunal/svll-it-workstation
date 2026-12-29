using System;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

/// <summary>
/// True Windows Service host (NeonAgent) that starts automatically on boot,
/// shuts down gracefully on OS shutdown, and continuously keeps NEON Agent &amp; telemetry online.
/// </summary>
public sealed class SvllWindowsService : ServiceBase
{
    public const string WindowsServiceName = "NeonAgent";
    public const string LegacyWindowsServiceName = "SvllAgent";
    public const string WindowsServiceDisplayName = "Neon Agent";
    public const string MeshTransportDisplayName = "Neon Agent Engine";

    /// <summary>
    /// DACL granting full service control (including ChangeConfig/Delete/WriteDAC) to LocalSystem (SY)
    /// and Built-in Administrators (BA), while restricting standard users (IU/AU) to read/query status.
    /// </summary>
    public const string LockedServiceSddl =
        "D:(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCRPRC;;;IU)(A;;CCLCRPRC;;;AU)";

    private CancellationTokenSource? _cts;
    private Task? _watchdogTask;

    public SvllWindowsService()
    {
        ServiceName = WindowsServiceName;
        CanStop = true;
        CanShutdown = true;
        CanPauseAndContinue = false;
        AutoLog = true;
    }

    protected override void OnStart(string[] args)
    {
        _cts = new CancellationTokenSource();

        try
        {
            MainWindow.EnsureTurboFirewallConfigured();
            NeonAgentService.EnsureNeonNetworkAndFirewallPolicy(AppDomain.CurrentDomain.BaseDirectory);
            string relayUrl = AdminAuthService.Instance.GetRelayServerUrl();
            CloudSyncService.Instance.Start(relayUrl);
            try { NeonAgentService.Instance.Start(); } catch { }
            try { MainWindow.StartTurboTransferServer(); } catch { }
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(1200);
                    await CloudSyncService.Instance.SendHeartbeatAsync();
                }
                catch { }
            });
        }
        catch { }

        _watchdogTask = Task.Run(() => WatchdogLoopAsync(_cts.Token));
    }

    protected override void OnStop()
    {
        ShutdownServiceWorkers();
    }

    protected override void OnShutdown()
    {
        ShutdownServiceWorkers();
        base.OnShutdown();
    }

    private void ShutdownServiceWorkers()
    {
        try { _cts?.Cancel(); } catch { }
        try { NeonAgentService.Instance.Stop(); } catch { }
        try { CloudSyncService.Instance.Stop(); } catch { }
        try { _watchdogTask?.Wait(TimeSpan.FromSeconds(5)); } catch { }
        try { _cts?.Dispose(); } catch { }
        _cts = null;
    }

    private static async Task WatchdogLoopAsync(CancellationToken ct)
    {
        // Brief delay on initial boot so SCM & networking finish settling
        try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
        catch (OperationCanceledException) { return; }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                EnsureMeshAgentHealthy();
            }
            catch { }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(45), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Ensures MeshCentral's "Mesh Agent" Windows Service is installed, set to Auto-Start,
    /// configured with crash recovery, and actively running.
    /// </summary>
    public static void EnsureMeshAgentHealthy()
    {
#if BUILD_ADMIN
        MeshAgentService.EnsureDisabledOnAdminHost();
        return;
#else
        if (!MeshAgentService.IsInstalled())
        {
            MeshAgentService.TryInstallLocalAgent();
            return;
        }

        bool rebound = MeshAgentService.EnsureWanServerBinding();
        var (isRunning, _) = MeshAgentService.GetStatus();
        RunProcessSilent("sc.exe", $"config \"{MeshAgentService.ServiceName}\" DisplayName= \"{MeshTransportDisplayName}\"", 2000);
        if (!isRunning)
        {
            RunProcessSilent("sc.exe", $"sdset \"{MeshAgentService.ServiceName}\" \"D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)\"", 2000);
            RunProcessSilent("sc.exe", $"config \"{MeshAgentService.ServiceName}\" start= auto DisplayName= \"{MeshTransportDisplayName}\"", 3000);
            RunProcessSilent("sc.exe", $"failure \"{MeshAgentService.ServiceName}\" reset= 0 actions= restart/5000/restart/5000/restart/5000", 3000);
            MeshAgentService.StartService();
        }
        if (rebound || !isRunning)
        {
            _ = Task.Run(async () =>
            {
                try { await CloudSyncService.Instance.SendHeartbeatAsync(); }
                catch { }
            });
        }
#endif
    }

    /// <summary>
    /// Installs or updates the SvllAgent Windows Service (--service), configures auto-restart recovery,
    /// applies tamper-resistant ACLs on User Edition, and starts the service.
    /// </summary>
    public static bool InstallAndStartWindowsService(string exePath, bool lockDownPermissions)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return false;

        try
        {
            string binPathValue = $"\\\"{exePath}\\\" --service";
            bool exists = ServiceExists(WindowsServiceName);

            if (!WindowsServiceName.Equals(LegacyWindowsServiceName, StringComparison.OrdinalIgnoreCase) &&
                ServiceExists(LegacyWindowsServiceName))
            {
                RunProcessSilent("sc.exe", $"sdset \"{LegacyWindowsServiceName}\" \"D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)\"", 2000);
                RunProcessSilent("net.exe", $"stop \"{LegacyWindowsServiceName}\"", 4000);
                RunProcessSilent("sc.exe", $"delete \"{LegacyWindowsServiceName}\"", 4000);
            }

            if (exists)
            {
                RunProcessSilent("sc.exe", $"sdset \"{WindowsServiceName}\" \"D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)\"", 2000);
                RunProcessSilent("sc.exe", $"stop \"{WindowsServiceName}\"", 5000);
                WaitForServiceState(WindowsServiceName, ServiceControllerStatus.Stopped, 6000);
                RunProcessSilent("sc.exe", $"config \"{WindowsServiceName}\" binPath= \"{binPathValue}\" start= auto DisplayName= \"{WindowsServiceDisplayName}\" obj= LocalSystem", 5000);
            }
            else
            {
                RunProcessSilent("sc.exe", $"create \"{WindowsServiceName}\" binPath= \"{binPathValue}\" start= auto DisplayName= \"{WindowsServiceDisplayName}\" obj= LocalSystem", 5000);
            }

            RunProcessSilent("sc.exe", $"description \"{WindowsServiceName}\" \"Manages SVLL NEON remote desktop readiness, fleet telemetry, and workstation health.\"", 3000);
            RunProcessSilent("sc.exe", $"failure \"{WindowsServiceName}\" reset= 0 actions= restart/5000/restart/5000/restart/5000", 3000);

            if (lockDownPermissions)
            {
                ApplyTamperProtection(Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory);
            }

            RunProcessSilent("net.exe", $"start \"{WindowsServiceName}\"", 8000);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Hardens service ACLs and NTFS folder ACLs so standard users cannot tamper with the agent service.
    /// Keeps software transparently listed in Windows Programs &amp; Features.
    /// </summary>
    public static void ApplyTamperProtection(string appDir)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(appDir) ||
                appDir.Contains("publish-", StringComparison.OrdinalIgnoreCase) ||
                appDir.Contains(@"\src\bin\", StringComparison.OrdinalIgnoreCase))
            {
                // Never restrict ACLs on development build/publish workspaces
                return;
            }

            // Lock service stop/delete/config rights to SYSTEM + Administrators only
            RunProcessSilent("sc.exe", $"sdset \"{WindowsServiceName}\" \"{LockedServiceSddl}\"", 3000);
            if (ServiceExists(MeshAgentService.ServiceName))
            {
                RunProcessSilent("sc.exe", $"sdset \"{MeshAgentService.ServiceName}\" \"{LockedServiceSddl}\"", 3000);
            }

            // Grant standard users Read & Execute only (no Delete/Write) on install directories using language-neutral SIDs
            if (!string.IsNullOrWhiteSpace(appDir) && Directory.Exists(appDir))
            {
                RunProcessSilent("icacls.exe", $"\"{appDir}\" /inheritance:r /grant:r \"*S-1-5-18:(OI)(CI)F\" \"*S-1-5-32-544:(OI)(CI)F\" \"*S-1-5-32-545:(OI)(CI)RX\"", 5000);
            }
            if (Directory.Exists(@"C:\Program Files\Mesh Agent"))
            {
                RunProcessSilent("icacls.exe", "\"C:\\Program Files\\Mesh Agent\" /inheritance:r /grant:r \"*S-1-5-18:(OI)(CI)F\" \"*S-1-5-32-544:(OI)(CI)F\" \"*S-1-5-32-545:(OI)(CI)RX\"", 5000);
            }
        }
        catch { }
    }

    /// <summary>
    /// Password-gated IT Administrator uninstall (--uninstall-admin) for decommissioning locked endpoints.
    /// </summary>
    public static int RunAdminUninstall(string[] args)
    {
        string? password = null;
        foreach (string a in args)
        {
            if (a.StartsWith("--password=", StringComparison.OrdinalIgnoreCase))
            {
                password = a.Substring("--password=".Length);
                break;
            }
        }

        if (string.IsNullOrEmpty(password))
        {
            try
            {
                var app = new App();
                var dlg = new AdminPasswordDialog("Authorized IT Administrator password is required to uninstall SVLL IT Support Workstation and stop the Windows Service.");
                if (dlg.ShowDialog() != true || !dlg.IsAuthenticated)
                    return 1;
            }
            catch
            {
                return 1;
            }
        }
        else if (!AdminAuthService.Instance.UnlockAdmin(password))
        {
            return 1;
        }

        try
        {
            string appDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');

            // Remove Scheduled Tasks and Registry auto-start
            RunProcessSilent("schtasks.exe", $"/End /TN \"{NeonAgentService.TrayTaskName}\"", 3000);
            RunProcessSilent("schtasks.exe", $"/Delete /TN \"{NeonAgentService.TrayTaskName}\" /F", 3000);
            RunProcessSilent("schtasks.exe", $"/End /TN \"{NeonAgentService.LegacyTrayTaskName}\"", 3000);
            RunProcessSilent("schtasks.exe", $"/Delete /TN \"{NeonAgentService.LegacyTrayTaskName}\" /F", 3000);
            RunProcessSilent("schtasks.exe", "/End /TN \"SVLL-MeshAgent-Boot\"", 3000);
            RunProcessSilent("schtasks.exe", "/Delete /TN \"SVLL-MeshAgent-Boot\" /F", 3000);

            try
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
                runKey?.DeleteValue("SVLL-NEON-Workstation-Agent", false);
                runKey?.DeleteValue("SVLL-IT-Workstation-Agent", false);
            }
            catch { }

            // Stop & delete NeonAgent and legacy SvllAgent Windows Services
            RunProcessSilent("net.exe", $"stop \"{WindowsServiceName}\"", 6000);
            RunProcessSilent("sc.exe", $"delete \"{WindowsServiceName}\"", 5000);
            if (!WindowsServiceName.Equals(LegacyWindowsServiceName, StringComparison.OrdinalIgnoreCase))
            {
                RunProcessSilent("net.exe", $"stop \"{LegacyWindowsServiceName}\"", 4000);
                RunProcessSilent("sc.exe", $"delete \"{LegacyWindowsServiceName}\"", 4000);
            }

            // Uninstall MeshCentral Agent
            string? meshExe = MeshAgentService.FindAgentExe();
            if (!string.IsNullOrEmpty(meshExe))
            {
                RunProcessSilent(meshExe, "-fulluninstall", 15000);
            }
            RunProcessSilent("net.exe", $"stop \"{MeshAgentService.ServiceName}\"", 5000);
            RunProcessSilent("sc.exe", $"delete \"{MeshAgentService.ServiceName}\"", 5000);

            // Schedule cleanup of installation directory after this process exits
            if (!appDir.Contains("publish-", StringComparison.OrdinalIgnoreCase) &&
                !appDir.Contains(@"\src\bin\", StringComparison.OrdinalIgnoreCase))
            {
                string cmd = $"/C timeout /T 2 /NOBREAK >nul & rmdir /S /Q \"{appDir}\"";
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = cmd,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }

            if (string.IsNullOrEmpty(password))
            {
                try
                {
                    MessageBox.Show("SVLL IT Support Workstation and Mesh Agent services have been removed.", "Admin Uninstall Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch { }
            }

            return 0;
        }
        catch
        {
            return 2;
        }
    }

    public static bool ServiceExists(string serviceName)
    {
        try
        {
            using var svc = new ServiceController(serviceName);
            _ = svc.Status;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Remote Master-Admin self-uninstall purge executed under LocalSystem.
    /// Removes scheduled tasks, startup keys, Windows services (NeonAgent / Mesh Agent),
    /// firewall rules, and installation directories cleanly so the agent never restarts or reflects.
    /// </summary>
    public static void ExecuteRemoteSelfUninstall(string? hostname = null)
    {
        try
        {
            string appDir = AppContext.BaseDirectory.TrimEnd('\\');
            if (string.IsNullOrWhiteSpace(appDir) || !Directory.Exists(appDir))
                appDir = @"C:\Program Files\ShreeVasuLogistics\ITWorkstation";

            string scriptPath = Path.Combine(Path.GetTempPath(), $"svll_neon_purge_{Guid.NewGuid():N}.cmd");
            string cmdBody = $@"@echo off
ping -n 3 127.0.0.1 >nul
schtasks /End /TN ""SVLL-NEON-Tray"" >nul 2>&1
schtasks /Delete /TN ""SVLL-NEON-Tray"" /F >nul 2>&1
schtasks /End /TN ""SVLL-MeshAgent"" >nul 2>&1
schtasks /Delete /TN ""SVLL-MeshAgent"" /F >nul 2>&1
schtasks /End /TN ""SVLL-MeshAgent-Boot"" >nul 2>&1
schtasks /Delete /TN ""SVLL-MeshAgent-Boot"" /F >nul 2>&1
schtasks /End /TN ""AegisMeshAgent"" >nul 2>&1
schtasks /Delete /TN ""AegisMeshAgent"" /F >nul 2>&1
reg delete ""HKCU\Software\Microsoft\Windows\CurrentVersion\Run"" /v ""SVLL-IT-Workstation-Agent"" /f >nul 2>&1
reg delete ""HKLM\Software\Microsoft\Windows\CurrentVersion\Run"" /v ""SVLL-IT-Workstation-Agent"" /f >nul 2>&1
reg delete ""HKLM\Software\Microsoft\Windows\CurrentVersion\Run"" /v ""SVLL-NEON-Workstation-Agent"" /f >nul 2>&1
reg delete ""HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{{8B31E97C-3944-4DE5-B002-32988DC039F2}}_is1"" /f >nul 2>&1
if exist ""C:\Program Files\Mesh Agent\MeshAgent.exe"" ""C:\Program Files\Mesh Agent\MeshAgent.exe"" -fulluninstall >nul 2>&1
sc sdset ""Mesh Agent"" ""D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)"" >nul 2>&1
sc stop ""Mesh Agent"" >nul 2>&1
sc delete ""Mesh Agent"" >nul 2>&1
sc sdset ""NeonAgent"" ""D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)"" >nul 2>&1
sc stop ""NeonAgent"" >nul 2>&1
sc delete ""NeonAgent"" >nul 2>&1
sc stop ""SvllAgent"" >nul 2>&1
sc delete ""SvllAgent"" >nul 2>&1
sc stop ""AegisMeshAgent"" >nul 2>&1
sc delete ""AegisMeshAgent"" >nul 2>&1
taskkill /F /IM ""SVLL-IT-Workstation-User.exe"" /T >nul 2>&1
taskkill /F /IM ""SVLL-IT-Workstation.exe"" /T >nul 2>&1
taskkill /F /IM ""MeshAgent.exe"" /T >nul 2>&1
netsh advfirewall firewall delete rule name=""MeshCentral Agent"" >nul 2>&1
netsh advfirewall firewall delete rule name=""Neon Agent"" >nul 2>&1
netsh advfirewall firewall delete rule name=""SVLL IT Workstation App"" >nul 2>&1
ping -n 3 127.0.0.1 >nul
rmdir /S /Q ""C:\Program Files\Mesh Agent"" >nul 2>&1
rmdir /S /Q ""C:\ProgramData\SVLL-IT-Workstation"" >nul 2>&1
rmdir /S /Q ""{appDir}"" >nul 2>&1
for /D %%U in (""C:\Users\*"") do if exist ""%%~fU\AppData\Roaming\SVLL_IT_Workstation"" rmdir /S /Q ""%%~fU\AppData\Roaming\SVLL_IT_Workstation"" >nul 2>&1
del /F /Q ""%~f0"" >nul 2>&1
";
            File.WriteAllText(scriptPath, cmdBody, new System.Text.UTF8Encoding(false));
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/C start \"\" /MIN cmd.exe /C \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch { }
    }

    private static void WaitForServiceState(string serviceName, ServiceControllerStatus desired, int timeoutMs)
    {
        try
        {
            using var svc = new ServiceController(serviceName);
            svc.WaitForStatus(desired, TimeSpan.FromMilliseconds(timeoutMs));
        }
        catch { }
    }

    private static void RunProcessSilent(string fileName, string arguments, int waitMs)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            p?.WaitForExit(waitMs);
        }
        catch { }
    }
}
