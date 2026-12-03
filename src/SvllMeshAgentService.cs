// =============================================================================
// SVLL IT Workstation — Legacy Compatibility Shim for NeonAgentService
// Preserves existing SvllMeshAgentService call sites while delegating all work
// to the upgraded NeonAgentService (NEON/2.0).
// =============================================================================

namespace SVLL_IT_Workstation;

public static class SvllMeshAgentService
{
    public static NeonAgentService Instance => NeonAgentService.Instance;

    public static bool ConfigureUnattendedAccess() => NeonAgentService.ConfigureUnattendedAccess();

    public static bool EnsureAutoStartInstalled() => NeonAgentService.EnsureAutoStartInstalled();

    public static bool IsAutoStartConfigured() => NeonAgentService.IsAutoStartConfigured();

    public static string BuildOnLogonTaskXml(string exePath) => NeonAgentService.BuildOnLogonTaskXml(exePath);

    public static void EnsureAntivirusAndFirewallExclusions(string appDir) =>
        NeonAgentService.EnsureNeonNetworkAndFirewallPolicy(appDir);
}
