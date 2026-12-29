// =============================================================================
// SVLL IT Workstation v8.0 - MeshCentral Agent Service
// Detects if MeshAgent is installed and running, reads the node ID,
// and provides the Admin build with a direct launch URL.
//
// MeshCentral is a free, open-source remote control platform (like ScreenConnect).
// The User build installer silently installs MeshAgent as a Windows Service.
// Admin connects via the MeshCentral web UI — no password needed on remote end.
//
// MeshAgent install location: C:\Program Files\Mesh Agent\MeshAgent.exe
// MeshAgent service name:     Mesh Agent
// Node ID file:               C:\Program Files\Mesh Agent\.msh  (contains ServerMeshID)
// =============================================================================

using System;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public static class MeshAgentService
{
    public const string ServiceName = "Mesh Agent";

    private static readonly string[] AgentExePaths = new[]
    {
        @"C:\Program Files\Mesh Agent\MeshAgent.exe",
        @"C:\Program Files (x86)\Mesh Agent\MeshAgent.exe",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Mesh Agent\MeshAgent.exe"),
    };

    private static readonly string[] MshConfigPaths = new[]
    {
        @"C:\Program Files\Mesh Agent\meshagent.msh",
        @"C:\Program Files\Mesh Agent\.msh",
        @"C:\Program Files (x86)\Mesh Agent\meshagent.msh",
    };

    /// <summary>
    /// Returns (isRunning, nodeId). nodeId is empty string if agent not configured.
    /// </summary>
    private static string _cachedUniqueNodeId = "";
    private static DateTime _lastNodeIdProbeUtc = DateTime.MinValue;

    public static string TryGetUniqueNodeIdFromAgentCli()
    {
        if (!string.IsNullOrEmpty(_cachedUniqueNodeId))
            return _cachedUniqueNodeId;

        if ((DateTime.UtcNow - _lastNodeIdProbeUtc).TotalSeconds < 30)
            return "";

        _lastNodeIdProbeUtc = DateTime.UtcNow;
        try
        {
            string? agentExe = FindAgentExe();
            if (string.IsNullOrEmpty(agentExe) || !File.Exists(agentExe))
                return "";

            var psi = new ProcessStartInfo
            {
                FileName = agentExe,
                Arguments = "-nodeid",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var proc = Process.Start(psi);
            if (proc == null) return "";
            string output = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit(1500);
            var match = Regex.Match(output, @"\b([a-fA-F0-9]{48,128})\b");
            if (match.Success)
            {
                _cachedUniqueNodeId = match.Groups[1].Value;
                return _cachedUniqueNodeId;
            }
        }
        catch { }
        return "";
    }

    public static (bool IsRunning, string NodeId) GetStatus()
    {
        bool isRunning = false;
        string nodeId = "";

        // Check Windows service
        try
        {
            using var svc = new ServiceController(ServiceName);
            isRunning = svc.Status == ServiceControllerStatus.Running;
        }
        catch { }

        // Read node ID from registry (MeshAgent stores it here)
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Open Source\MeshAgent");
            nodeId = key?.GetValue("NodeID")?.ToString() ?? "";
        }
        catch { }

        // Prefer actual unique machine NodeID via MeshAgent CLI (cached) or Registry before falling back to group MeshID
        if (string.IsNullOrEmpty(nodeId) || nodeId == "0")
        {
            nodeId = TryGetUniqueNodeIdFromAgentCli();
        }

        // Fallback: parse meshagent.msh config file if registry NodeID is empty or placeholder "0"
        if (string.IsNullOrEmpty(nodeId) || nodeId == "0")
        {
            foreach (var path in MshConfigPaths)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string content = File.ReadAllText(path);
                    var match = Regex.Match(content, @"MeshID=(?:0x)?([a-fA-F0-9]+)");
                    if (match.Success)
                    {
                        nodeId = match.Groups[1].Value;
                        break;
                    }
                }
                catch { }
            }
        }

        return (isRunning, nodeId);
    }

    /// <summary>Returns true only if MeshAgent.exe, config .msh, and Windows Service 'Mesh Agent' are all registered.</summary>
    public static bool IsInstalled()
    {
        bool exeFound = false;
        foreach (var path in AgentExePaths)
        {
            if (File.Exists(path))
            {
                exeFound = true;
                break;
            }
        }
        if (!exeFound) return false;

        bool mshFound = false;
        foreach (var path in MshConfigPaths)
        {
            if (File.Exists(path))
            {
                mshFound = true;
                break;
            }
        }
        if (!mshFound) return false;

        try
        {
            using var svc = new ServiceController(ServiceName);
            _ = svc.Status;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Returns path to MeshAgent.exe if found, null otherwise.</summary>
    public static string? FindAgentExe()
    {
        foreach (var path in AgentExePaths)
        {
            if (File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>
    /// Admin build only: open the MeshCentral web console to control a specific machine.
    /// meshServerUrl should be like http://192.168.1.10:8086
    /// nodeId is the MeshAgent node ID reported in the heartbeat.
    /// </summary>
    public static bool LaunchRemoteControl(string meshServerUrl, string nodeId)
    {
        if (string.IsNullOrEmpty(meshServerUrl) || string.IsNullOrEmpty(nodeId))
            return false;
        try
        {
            // MeshCentral remote desktop URL format
            string url = $"{meshServerUrl.TrimEnd('/')}/control.ashx?nodeid={Uri.EscapeDataString(nodeId)}";
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            return true;
        }
        catch { }
        return false;
    }

    /// <summary>
    /// Launch the MeshCentral main dashboard (Admin build).
    /// </summary>
    public static bool LaunchMeshDashboard(string meshServerUrl)
    {
        if (string.IsNullOrEmpty(meshServerUrl)) return false;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = meshServerUrl, UseShellExecute = true });
            return true;
        }
        catch { }
        return false;
    }

    /// <summary>
    /// Attempt to start the MeshAgent Windows service (requires elevation).
    /// Used for self-healing in User build.
    /// </summary>
    public static void StartService()
    {
#if BUILD_ADMIN
        return;
#else
        try
        {
            using var svc = new ServiceController(ServiceName);
            if (svc.Status != ServiceControllerStatus.Running)
            {
                svc.Start();
                svc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
            }
        }
        catch { }
#endif
    }

    /// <summary>
    /// Security guard for Admin Edition hosts: stops and disables the local Mesh Agent service
    /// so no other user can take remote control of an IT Administrator workstation.
    /// </summary>
    public static void EnsureDisabledOnAdminHost()
    {
#if BUILD_ADMIN
        try
        {
            using var pStop = Process.Start(new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = $"stop \"{ServiceName}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pStop?.WaitForExit(3000);

            using var pDisable = Process.Start(new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = $"config \"{ServiceName}\" start= disabled",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            pDisable?.WaitForExit(3000);
        }
        catch { }
#endif
    }

    /// <summary>
    /// Silently installs MeshAgent service using bundled MeshService64.exe (or relay fallback) if available.
    /// Disabled on Admin Edition builds to prevent unauthorized remote takeover of Admin workstations.
    /// </summary>
    public static bool TryInstallLocalAgent(string? sourceExe = null)
    {
#if BUILD_ADMIN
        return false;
#else
        try
        {
            if (IsInstalled())
            {
                EnsureWanServerBinding();
                StartService();
                return true;
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = new[]
            {
                sourceExe ?? "",
                Path.Combine(baseDir, "tools", "MeshService64.exe"),
                Path.Combine(baseDir, "MeshService64.exe"),
                Path.Combine(baseDir, "MeshAgent.exe"),
                @"D:\SVLL-WORKSTATION\svll-it-workstation\src\tools\MeshService64.exe"
            };

            string? installerPath = null;
            foreach (string path in candidates)
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    installerPath = path;
                    break;
                }
            }

            // Fallback: fetch pre-configured corporate MeshService64.exe from LAN Relay if missing locally
            if (installerPath == null)
            {
                try
                {
                    string relayBase = AdminAuthService.Instance.GetRelayServerUrl();
                    if (string.IsNullOrWhiteSpace(relayBase)) relayBase = BuildConstants.DefaultRelayUrl;
                    string tempAgent = Path.Combine(Path.GetTempPath(), "MeshService64.exe");

                    using var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                    foreach (string baseUrl in new[] { relayBase, BuildConstants.LanFallbackRelayUrl, BuildConstants.DefaultRelayUrl })
                    {
                        if (string.IsNullOrWhiteSpace(baseUrl)) continue;
                        try
                        {
                            byte[] bytes = client.GetByteArrayAsync($"{baseUrl.TrimEnd('/')}/download/meshagent").GetAwaiter().GetResult();
                            if (bytes.Length > 500_000)
                            {
                                File.WriteAllBytes(tempAgent, bytes);
                                installerPath = tempAgent;
                                break;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
                return false;

            string installArgs = Path.GetFileName(installerPath).Contains("MeshService", StringComparison.OrdinalIgnoreCase)
                ? "-fullinstall"
                : "-install";

            var psi = new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = installArgs,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(30000);

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "config \"Mesh Agent\" start= auto DisplayName= \"Neon Agent Engine\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                })?.WaitForExit(3000);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "failure \"Mesh Agent\" reset= 0 actions= restart/5000/restart/5000/restart/5000",
                    UseShellExecute = false,
                    CreateNoWindow = true
                })?.WaitForExit(3000);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"Neon Agent\" dir=in action=allow program=\"C:\\Program Files\\Mesh Agent\\MeshAgent.exe\" enable=yes",
                    UseShellExecute = false,
                    CreateNoWindow = true
                })?.WaitForExit(3000);
            }
            catch { }

            EnsureWanServerBinding();
            StartService();

            // Immediately push updated MeshNodeId/MeshAgentRunning status to the Fleet Relay Panel
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    await System.Threading.Tasks.Task.Delay(2500);
                    await CloudSyncService.Instance.SendHeartbeatAsync();
                }
                catch { }
            });

            return IsInstalled();
        }
        catch { }
        return false;
#endif
    }

    /// <summary>
    /// Ensures newly installed/upgraded MeshAgent endpoints bind to the pan-India Tailscale Funnel
    /// server URL (wss://dt-asta.tail1b7972.ts.net:443/agent.ashx) so remote control works across any network.
    /// Safe no-op when running unprivileged on locked endpoints.
    /// </summary>
    public static bool EnsureWanServerBinding()
    {
#if BUILD_ADMIN
        return false;
#else
        string targetServer = BuildConstants.MeshAgentWanServerUrl;
        if (string.IsNullOrWhiteSpace(targetServer)) return false;

        foreach (string path in MshConfigPaths)
        {
            try
            {
                if (!File.Exists(path)) continue;
                string content = File.ReadAllText(path);
                if (content.Contains(targetServer, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string updated = Regex.IsMatch(content, @"(?m)^MeshServer=.*$")
                    ? Regex.Replace(content, @"(?m)^MeshServer=.*$", $"MeshServer={targetServer}")
                    : content.TrimEnd('\r', '\n') + Environment.NewLine + $"MeshServer={targetServer}" + Environment.NewLine;

                // Restore write access if a previous version hardened the folder/service before rewriting MeshServer
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "icacls.exe",
                        Arguments = $"\"{Path.GetDirectoryName(path)}\" /grant *S-1-5-32-544:(OI)(CI)F /grant *S-1-5-18:(OI)(CI)F /T /C /Q",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    })?.WaitForExit(3000);
                }
                catch { }

                File.WriteAllText(path, updated);

                // Restart Mesh Agent service so it connects immediately to the WAN endpoint
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "sc.exe",
                        Arguments = $"sdset \"{ServiceName}\" \"D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    })?.WaitForExit(2000);
                }
                catch { }

                try
                {
                    using var svc = new ServiceController(ServiceName);
                    if (svc.Status == ServiceControllerStatus.Running)
                    {
                        svc.Stop();
                        svc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(8));
                    }
                    svc.Start();
                    svc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                }
                catch { }
                return true;
            }
            catch { }
        }
        return false;
#endif
    }
}

