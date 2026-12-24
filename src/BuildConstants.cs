// =============================================================================
// SVLL IT Workstation v1.5 - Build Identity Constants
// Controls which features are compiled in for Admin vs User editions.
// =============================================================================

namespace SVLL_IT_Workstation;

public static class BuildConstants
{
#if BUILD_ADMIN
    public const bool IsAdminBuild = true;
    public const string BuildEdition = "Admin Command Center";
    public const string BuildEditionBadge = "👑 ADMIN NOC COMMAND CENTER";
    public const string BuildEditionColor = "#166534"; // dark green
    public const string AppVersion = "1.6.3";
    public const string BuildVersion = "1.6.3";
#else
    public const bool IsAdminBuild = false;
    public const string BuildEdition = "User Support Edition";
    public const string BuildEditionBadge = "🔵 USER WORKSTATION";
    public const string BuildEditionColor = "#1A4BB2"; // SVLL blue
    public const string AppVersion = "1.6.3";
    public const string BuildVersion = "1.6.3";
#endif
    public const string RelayApiKey = "SVLL-RELAY-KEY-2026-KUNAL";  // shared secret, same in both builds

    /// <summary>Default pan-India Tailscale Funnel Relay &amp; MeshCentral URLs (with LAN fallback)</summary>
    public const string DefaultRelayUrl = "https://dt-asta.tail1b7972.ts.net:8443";
    public const string LanFallbackRelayUrl = "http://192.168.10.222:5000";
    public const string DefaultMeshCentralUrl = "https://dt-asta.tail1b7972.ts.net";
    public const string MeshAgentWanServerUrl = "wss://dt-asta.tail1b7972.ts.net:443/agent.ashx";

    /// <summary>Corporate unattended access password for 1-click zero-password remote control via AnyDesk</summary>
    public const string DefaultRemotePassword = "SVLL@Remote2026";
}
