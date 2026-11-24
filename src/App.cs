using System;
using System.Windows;
using System.Windows.Threading;

namespace SVLL_IT_Workstation;

public class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args != null && args.Length > 0 && Array.Exists(args, a =>
            a.Equals("--install-daemon", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--install-unattended", StringComparison.OrdinalIgnoreCase)))
        {
            SvllMeshAgentService.ConfigureUnattendedAccess();
            return;
        }

        if (args != null && args.Length > 0 && Array.Exists(args, a => a.Equals("--daemon", StringComparison.OrdinalIgnoreCase)))
        {
            // Headless unattended background daemon (System service / Boot-time)
            SVLL_IT_Workstation.MainWindow.EnsureTurboFirewallConfigured();
            SVLL_IT_Workstation.MainWindow.StartTurboTransferServer();
            SvllMeshAgentService.Instance.Start();
            while (true) Thread.Sleep(30000);
        }

        // Direct standalone tool popup launcher CLI arguments (--tool <name> or --<tool>)
        if (args != null && args.Length > 0)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                string? targetTool = null;

                if (a == "--tool" && i + 1 < args.Length)
                {
                    targetTool = args[i + 1].ToLowerInvariant();
                }
                else if (a.StartsWith("--tool="))
                {
                    targetTool = a.Substring(7).ToLowerInvariant();
                }
                else if (a == "--stirling" || a == "--stirling-pdf" || a == "--pdf")
                {
                    targetTool = "stirling";
                }
                else if (a == "--prism" || a == "--prism-downloader" || a == "--download")
                {
                    targetTool = "prism";
                }
                else if (a == "--secret" || a == "--secret-knowledge" || a == "--knowledge")
                {
                    targetTool = "secret";
                }
                else if (a == "--filee" || a == "--filee-organizer" || a == "--organizer")
                {
                    targetTool = "filee";
                }
                else if (a == "--roomy" || a == "--cleanup")
                {
                    targetTool = "roomy";
                }

                if (!string.IsNullOrEmpty(targetTool))
                {
                    try
                    {
                        var toolApp = new App();
                        if (targetTool.Contains("stirling"))
                        {
                            toolApp.Run(new StirlingPdfStudioWindow());
                            return;
                        }
                        if (targetTool.Contains("prism"))
                        {
                            toolApp.Run(new PrismDownloaderWindow());
                            return;
                        }
                        if (targetTool.Contains("secret"))
                        {
                            toolApp.Run(new SecretKnowledgeVaultWindow());
                            return;
                        }
                        if (targetTool.Contains("filee"))
                        {
                            toolApp.Run(new FileeOrganizerWindow());
                            return;
                        }
                        if (targetTool.Contains("roomy"))
                        {
                            string[] roomyCandidates = new[]
                            {
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Roomy", "Roomy.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Roomy.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Roomy.exe")
                            };
                            foreach (var rc in roomyCandidates)
                            {
                                if (System.IO.File.Exists(rc))
                                {
                                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(rc) { UseShellExecute = true });
                                    return;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Failed to launch tool '{targetTool}':\n{ex.Message}", "Tool Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }
            }
        }

        AppDomain.CurrentDomain.UnhandledException += (object sender, UnhandledExceptionEventArgs e) =>
        {
            MessageBox.Show($"Fatal System Exception:\n{e.ExceptionObject}", "SVLL Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        try
        {
            var app = new App();
            app.DispatcherUnhandledException += (object sender, DispatcherUnhandledExceptionEventArgs e) =>
            {
                MessageBox.Show($"UI Thread Exception:\n{e.Exception.Message}\n\nStack:\n{e.Exception.StackTrace}", "SVLL UI Exception", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };

            app.Run(new MainWindow(args));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Application Startup Failed:\n{ex.Message}\n\n{ex.StackTrace}", "SVLL Initialization Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
