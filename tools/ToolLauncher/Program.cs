using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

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

        if (tool == "roomy")
        {
            string baseD = AppDomain.CurrentDomain.BaseDirectory;
            string[] rCandidates = new[]
            {
                Path.Combine(baseD, "Roomy.exe"),
                Path.Combine(baseD, "..", "Roomy", "Roomy.exe"),
                Path.Combine(baseD, "..", "..", "tools", "Roomy", "Roomy.exe")
            };
            foreach (var rc in rCandidates)
            {
                if (File.Exists(rc))
                {
                    Process.Start(new ProcessStartInfo(rc) { UseShellExecute = true });
                    return;
                }
            }
        }

        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates = new[]
        {
            Path.Combine(baseDir, "..", "..", "SVLL-IT-Workstation-Admin.exe"),
            Path.Combine(baseDir, "..", "..", "SVLL-IT-Workstation-User.exe"),
            Path.Combine(baseDir, "..", "SVLL-IT-Workstation-Admin.exe"),
            Path.Combine(baseDir, "..", "SVLL-IT-Workstation-User.exe"),
            Path.Combine(baseDir, "SVLL-IT-Workstation-Admin.exe"),
            Path.Combine(baseDir, "SVLL-IT-Workstation-User.exe"),
            Path.Combine(baseDir, "SVLL-IT-Workstation.exe"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\src\bin\AdminRelease\net9.0-windows7.0\SVLL-IT-Workstation-Admin.exe",
            @"D:\SVLL-WORKSTATION\svll-it-workstation\src\bin\UserRelease\net9.0-windows7.0\SVLL-IT-Workstation-User.exe",
            @"C:\Program Files\SVLL Workstation\SVLL-IT-Workstation-Admin.exe",
            @"C:\Program Files\SVLL Workstation\SVLL-IT-Workstation-User.exe"
        };

        foreach (var c in candidates)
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
