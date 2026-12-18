using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace ToolLauncher;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        string processPath = Environment.ProcessPath ?? "";
        string exeName = Path.GetFileNameWithoutExtension(processPath).ToLowerInvariant();

        string tool = exeName switch
        {
            var s when s.Contains("stirling") || s.Contains("pdf") => "stirling",
            var s when s.Contains("prism") || s.Contains("download") => "prism",
            var s when s.Contains("secret") || s.Contains("knowledge") => "secret",
            var s when s.Contains("filee") || s.Contains("organizer") => "filee",
            var s when s.Contains("roomy") => "roomy",
            _ => args.Length > 0 ? args[0] : "stirling"
        };

        string baseDir = AppDomain.CurrentDomain.BaseDirectory;

        // Direct native launch from canonical tools/repo_store if present
        string directTarget = tool switch
        {
            "stirling" => Path.Combine(baseDir, "..", "repo_store", "Stirling-PDF", "Stirling-PDF.exe"),
            "prism" => Path.Combine(baseDir, "..", "repo_store", "prism-download-manager", "prism.exe"),
            "filee" => Path.Combine(baseDir, "..", "repo_store", "Filee", "Filee.exe"),
            "roomy" => Path.Combine(baseDir, "..", "repo_store", "roomy", "Roomy.exe"),
            _ => ""
        };

        if (!string.IsNullOrEmpty(directTarget) && File.Exists(directTarget))
        {
            try
            {
                var psiDirect = new ProcessStartInfo(directTarget)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(directTarget)
                };
                if (args != null && args.Length > 0)
                {
                    psiDirect.Arguments = string.Join(" ", Array.ConvertAll(args, a => a.Contains(' ') ? $"\"{a}\"" : a));
                }
                Process.Start(psiDirect);
                return;
            }
            catch { }
        }

        if (tool == "roomy")
        {
            string[] rCandidates = new[]
            {
                Path.Combine(baseDir, "Roomy.exe"),
                Path.Combine(baseDir, "..", "Roomy", "Roomy.exe"),
                Path.Combine(baseDir, "..", "repo_store", "roomy", "Roomy.exe"),
                Path.Combine(baseDir, "..", "..", "tools", "Roomy", "Roomy.exe"),
                @"C:\Program Files\SVLL Workstation\tools\Roomy\Roomy.exe",
                @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Roomy\Roomy.exe"
            };
            foreach (var rc in rCandidates)
            {
                if (File.Exists(rc))
                {
                    Process.Start(new ProcessStartInfo(rc) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(rc) });
                    return;
                }
            }
        }
        var candidateList = new System.Collections.Generic.List<string>
        {
            Path.Combine(baseDir, "..", "..", "SVLL-IT-Workstation-Admin.exe"),
            Path.Combine(baseDir, "..", "..", "SVLL-IT-Workstation-User.exe"),
            Path.Combine(baseDir, "..", "SVLL-IT-Workstation-Admin.exe"),
            Path.Combine(baseDir, "..", "SVLL-IT-Workstation-User.exe"),
            Path.Combine(baseDir, "SVLL-IT-Workstation-Admin.exe"),
            Path.Combine(baseDir, "SVLL-IT-Workstation-User.exe"),
            Path.Combine(baseDir, "SVLL-IT-Workstation.exe"),
            @"C:\Program Files\ShreeVasuLogistics\ITWorkstationAdmin\SVLL-IT-Workstation-Admin.exe",
            @"C:\Program Files\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe",
            @"C:\Program Files\SVLL Workstation\SVLL-IT-Workstation-Admin.exe",
            @"C:\Program Files\SVLL Workstation\SVLL-IT-Workstation-User.exe",
            @"C:\Program Files (x86)\SVLL Workstation\SVLL-IT-Workstation-Admin.exe",
            @"C:\Program Files (x86)\SVLL Workstation\SVLL-IT-Workstation-User.exe",
            @"D:\SVLL-WORKSTATION\svll-it-workstation\publish-admin\SVLL-IT-Workstation-Admin.exe",
            @"D:\SVLL-WORKSTATION\svll-it-workstation\publish-user\SVLL-IT-Workstation-User.exe",
            @"D:\SVLL-WORKSTATION\svll-it-workstation\src\bin\AdminRelease\net9.0-windows7.0\SVLL-IT-Workstation-Admin.exe",
            @"D:\SVLL-WORKSTATION\svll-it-workstation\src\bin\UserRelease\net9.0-windows7.0\SVLL-IT-Workstation-User.exe"
        };

        // Check registry uninstall key for install location
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SVLL IT Workstation_is1");
            if (key != null)
            {
                string? loc = key.GetValue("InstallLocation") as string;
                if (!string.IsNullOrEmpty(loc))
                {
                    candidateList.Insert(0, Path.Combine(loc, "SVLL-IT-Workstation-Admin.exe"));
                    candidateList.Insert(1, Path.Combine(loc, "SVLL-IT-Workstation-User.exe"));
                }
            }
        }
        catch { }

        foreach (var c in candidateList)
        {
            if (File.Exists(c))
            {
                var psi = new ProcessStartInfo
                {
                    FileName = c,
                    Arguments = $"--tool {tool}",
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(c)
                };
                Process.Start(psi);
                return;
            }
        }

        MessageBox.Show($"Could not locate SVLL IT Workstation core host to launch tool '{tool}'.\nSearch path: {baseDir}", "Tool Launcher Notice", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
