namespace SVLL_IT_Workstation;

public class SoftwarePackage
{
    public string Name { get; set; } = "";
    public string WingetId { get; set; } = "";
    public string DirectUrl { get; set; } = "";
    public string SilentArgs { get; set; } = "/S";
    public string Category { get; set; } = "Utility";
    public string Description { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Icon { get; set; } = "📦";
    public bool IsSelected { get; set; }
    public string Status { get; set; } = "Ready";
}
