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
            a.Equals("--service", StringComparison.OrdinalIgnoreCase)))
        {
            System.ServiceProcess.ServiceBase.Run(new SvllWindowsService());
            return;
        }

        if (args != null && args.Length > 0 && Array.Exists(args, a =>
            a.Equals("--uninstall-admin", StringComparison.OrdinalIgnoreCase)))
        {
            Environment.ExitCode = SvllWindowsService.RunAdminUninstall(args);
            return;
        }

        if (args != null && args.Length > 0 && Array.Exists(args, a =>
            a.Equals("--install-daemon", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--install-unattended", StringComparison.OrdinalIgnoreCase)))
        {
            // Watchdog timer guarantees --install-unattended never hangs Inno Setup [Run] or PowerShell scripts
            var exitGuard = Task.Run(async () =>
            {
                await Task.Delay(25000).ConfigureAwait(false);
                Environment.Exit(0);
            });
            try
            {
                NeonAgentService.ConfigureUnattendedAccess(enableGuiAutoStart: null, waitForHeartbeat: true);
            }
            catch { }
            Environment.Exit(0);
            return;
        }

        if (args != null && args.Length > 0 && Array.Exists(args, a => a.Equals("--daemon", StringComparison.OrdinalIgnoreCase)))
        {
            // Headless unattended background daemon fallback (starts telemetry, firewall, and NEON/Mesh watchdog)
            SVLL_IT_Workstation.MainWindow.EnsureTurboFirewallConfigured();
            SVLL_IT_Workstation.MainWindow.StartTurboTransferServer();
            CloudSyncService.Instance.Start(AdminAuthService.Instance.GetRelayServerUrl());
            SvllWindowsService.EnsureMeshAgentHealthy();
            NeonAgentService.Instance.Start();
            while (true)
            {
                Thread.Sleep(45000);
                SvllWindowsService.EnsureMeshAgentHealthy();
            }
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
                        SvllThemeEngine.InitializeFluentResources(toolApp, isDark: false);
                        if (targetTool.Contains("stirling"))
                        {
                            string[] stirlingCandidates = new[]
                            {
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Stirling-PDF", "Stirling-PDF.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Stirling-PDF", "StirlingPDF.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "Stirling-PDF", "Stirling-PDF.exe"),
                                @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Stirling-PDF\Stirling-PDF.exe"
                            };
                            foreach (var sc in stirlingCandidates)
                            {
                                if (System.IO.File.Exists(sc))
                                {
                                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(sc) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(sc) });
                                    return;
                                }
                            }
                            toolApp.Run(new StirlingPdfStudioWindow());
                            return;
                        }
                        if (targetTool.Contains("prism"))
                        {
                            string[] prismCandidates = new[]
                            {
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "prism-download-manager", "prism.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "prism-download-manager", "PrismDownloader.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "prism-download-manager", "prism.exe"),
                                @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\prism-download-manager\prism.exe"
                            };
                            foreach (var pc in prismCandidates)
                            {
                                if (System.IO.File.Exists(pc))
                                {
                                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(pc) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(pc) });
                                    return;
                                }
                            }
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
                            string[] fileeCandidates = new[]
                            {
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Filee", "Filee.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "Filee", "Filee.exe"),
                                @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Filee\Filee.exe"
                            };
                            foreach (var fc in fileeCandidates)
                            {
                                if (System.IO.File.Exists(fc))
                                {
                                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(fc) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(fc) });
                                    return;
                                }
                            }
                            toolApp.Run(new FileeOrganizerWindow());
                            return;
                        }
                        if (targetTool.Contains("roomy"))
                        {
                            string[] roomyCandidates = new[]
                            {
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "roomy", "Roomy.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Roomy", "Roomy.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Roomy.exe"),
                                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Roomy.exe"),
                                @"D:\SVLL-WORKSTATION\svll-it-workstation\src\tools\Roomy\Roomy.exe",
                                @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\Roomy\bin\Release\net9.0-windows10.0.19041.0\Roomy.exe"
                            };
                            foreach (var rc in roomyCandidates)
                            {
                                if (System.IO.File.Exists(rc))
                                {
                                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(rc) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(rc) });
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

        try
        {
            string profileDir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SVLL_IT_Workstation",
                "JitProfile");
            System.IO.Directory.CreateDirectory(profileDir);
            System.Runtime.ProfileOptimization.SetProfileRoot(profileDir);
            System.Runtime.ProfileOptimization.StartProfile("svll_workstation.jitprofile");
        }
        catch { }

        AppDomain.CurrentDomain.UnhandledException += (object sender, UnhandledExceptionEventArgs e) =>
        {
            MessageBox.Show($"Fatal System Exception:\n{e.ExceptionObject}", "SVLL Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        try
        {
            var app = new App();
            SvllThemeEngine.InitializeFluentResources(app, isDark: false);
            app.DispatcherUnhandledException += (object sender, DispatcherUnhandledExceptionEventArgs e) =>
            {
                MessageBox.Show($"UI Thread Exception:\n{e.Exception.Message}\n\nStack:\n{e.Exception.StackTrace}", "SVLL UI Exception", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };

            app.Run(new MainWindow(args ?? Array.Empty<string>()));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Application Startup Failed:\n{ex.Message}\n\n{ex.StackTrace}", "SVLL Initialization Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
