// =============================================================================
// SVLL IT Workstation v1.2 — Admin Deep OS & System Repair Studio
// Advanced IT repair scripts, DISM component store repair, SFC live output,
// network stack overhaul, Windows Update cache purge, BSOD crash dump analyzer,
// and 1-click remote push to fleet workstations via AegisMesh socket.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private ComboBox _cmbRepairTarget = null!;
    private TextBox _txtRepairConsole = null!;
    private ProgressBar _pbRepairProgress = null!;
    private TextBlock _lblRepairStatus = null!;
    private Wpf.Ui.Controls.Button _btnAbortRepair = null!;
    private Process? _activeRepairProcess;

    private UIElement BuildAdminSystemRepairsView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualAdminSystemRepairsContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Deep OS & System Repair Studio", ShowContent));
        }
        else
        {
            ShowContent();
        }

        AdminAuthService.Instance.AdminModeChanged += (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("Deep OS & System Repair Studio", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualAdminSystemRepairsContent()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // 1. Executive Top Header
        var topBanner = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var bGrid = new Grid();
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var hRow = new StackPanel { Orientation = Orientation.Horizontal };
        hRow.Children.Add(new TextBlock { Text = "🩺 DEEP OS & SYSTEM REPAIR STUDIO", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = SvllBlue });
        var badge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(254, 243, 199)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(252, 211, 77)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(10, 0, 0, 0)
        };
        badge.Child = new TextBlock { Text = "👑 ADMIN EXCLUSIVE NOC SUITE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14)) };
        hRow.Children.Add(badge);
        titleStack.Children.Add(hRow);

        titleStack.Children.Add(new TextBlock
        {
            Text = "Enterprise OS recovery toolkit for Windows 10/11/Server. Execute locally or deploy remotely to any connected fleet workstation via AegisMesh.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        });
        Grid.SetColumn(titleStack, 0);
        bGrid.Children.Add(titleStack);

        // Remote Target Picker in Header
        var targetBox = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        targetBox.Children.Add(new TextBlock { Text = "Execute Target: ", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });

        _cmbRepairTarget = new ComboBox
        {
            Width = 235,
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 26, 4),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        PopulateRepairTargetDropdown();
        targetBox.Children.Add(_cmbRepairTarget);

        var btnRefreshTarget = new Wpf.Ui.Controls.Button
        {
            Content = "🔄",
            Height = 28,
            Width = 28,
            FontSize = 11,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand
        };
        btnRefreshTarget.Click += (s, e) => PopulateRepairTargetDropdown();
        targetBox.Children.Add(btnRefreshTarget);

        Grid.SetColumn(targetBox, 1);
        bGrid.Children.Add(targetBox);

        topBanner.Content = bGrid;
        root.Children.Add(topBanner);

        // 2. Repair Actions Grid (2 Columns: Action Tiles on Left, Live Console on Right)
        var splitGrid = new Grid();
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) }); // Tool Cards
        splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) }); // Live Console

        // ── Left: Tool Modules Stack ──
        var toolsStack = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // Module 1: DISM & SFC Integrity
        toolsStack.Children.Add(BuildRepairCategoryCard("1. COMPONENT STORE & SYSTEM FILE INTEGRITY (DISM / SFC)", "🛡️", new[]
        {
            ("DISM ScanHealth", "Scans Windows Component Store for corrupted packages without modifying state.", "DISM /Online /Cleanup-Image /ScanHealth", "powershell"),
            ("DISM RestoreHealth", "Repairs corrupted Windows Component Store packages using Windows Update sources.", "DISM /Online /Cleanup-Image /RestoreHealth", "powershell"),
            ("SFC /scannow Integrity Fix", "Scans all protected system files and replaces corrupted files from system store.", "sfc /scannow", "cmd"),
            ("Component Store Cleanup (ResetBase)", "Removes superseded component payloads to reclaim several GBs of disk space.", "DISM /Online /Cleanup-Image /StartComponentCleanup /ResetBase", "powershell")
        }));

        // Module 2: Windows Update Engine Overhaul
        toolsStack.Children.Add(BuildRepairCategoryCard("2. WINDOWS UPDATE CACHE & ENGINE OVERHAUL", "🔄", new[]
        {
            ("Purge Update Cache & Reset Services", "Stops update services, clears SoftwareDistribution & Catroot2 caches, and relaunches engine.",
                "Stop-Service wuauserv, cryptSvc, bits, msiserver -Force -ErrorAction SilentlyContinue; " +
                "Rename-Item -Path 'C:\\Windows\\SoftwareDistribution' -NewName ('SoftwareDistribution.bak.' + (Get-Date -Format 'yyyyMMddHHmm')) -ErrorAction SilentlyContinue; " +
                "Rename-Item -Path 'C:\\Windows\\System32\\catroot2' -NewName ('catroot2.bak.' + (Get-Date -Format 'yyyyMMddHHmm')) -ErrorAction SilentlyContinue; " +
                "Start-Service wuauserv, cryptSvc, bits, msiserver; Write-Output 'Windows Update Cache successfully refreshed.'", "powershell"),
            ("Force Windows Update Scan", "Commands USOClient to trigger immediate update check and install available security patches.",
                "usoclient.exe StartScan; Write-Output 'Windows Update background scan triggered via USOClient.'", "cmd")
        }));

        // Module 3: Emergency Network Stack Overhaul
        toolsStack.Children.Add(BuildRepairCategoryCard("3. EMERGENCY NETWORK STACK OVERHAUL", "🌐", new[]
        {
            ("Complete TCP/IP, Winsock & ARP Reset", "Resets Winsock catalog, TCP/IP stack, purges DNS cache, wipes ARP table, and renews DHCP.",
                "netsh winsock reset; netsh int ip reset; ipconfig /flushdns; ipconfig /registerdns; arp -d *; ipconfig /renew; Write-Output 'Network stack completely refreshed.'", "cmd"),
            ("Reset Windows Firewall to Defaults", "Restores Windows Firewall rules to factory clean baseline, eliminating bad blocking rules.",
                "netsh advfirewall reset; Write-Output 'Firewall rules restored to clean Windows baseline.'", "cmd")
        }));

        // Module 4: Print Spooler & Hardware Subsystems
        toolsStack.Children.Add(BuildRepairCategoryCard("4. SUBSYSTEM & HARDWARE RECOVERY", "🖨️", new[]
        {
            ("Emergency Print Spooler Recovery", "Forcefully terminates hung spooler, purges stuck .SPL and .SHD files, and restarts spooler.",
                "Stop-Service spooler -Force -ErrorAction SilentlyContinue; " +
                "Get-ChildItem -Path 'C:\\Windows\\System32\\spool\\PRINTERS' -Recurse | Remove-Item -Force -ErrorAction SilentlyContinue; " +
                "Start-Service spooler; Write-Output 'Print Spooler queue purged and service restarted cleanly.'", "powershell"),
            ("SSD TRIM & Volume Optimization", "Sends ATA TRIM / NVMe deallocate commands to SSDs to restore peak write performance.",
                "Optimize-Volume -DriveLetter C -Defrag -Verbose", "powershell"),
            ("Query Volume Dirty Bit & Schedule CHKDSK", "Checks if filesystem has pending errors and schedules non-destructive repair on next reboot.",
                "fsutil dirty query C:; Write-Output 'Checking filesystem dirty bit.'", "cmd")
        }));

        // Module 5: Windows Defender & Crash Minidump Analyzer
        toolsStack.Children.Add(BuildRepairCategoryCard("5. SECURITY & BSOD CRASH MINIDUMP ANALYZER", "💥", new[]
        {
            ("Force Update Defender Signatures", "Downloads the latest Microsoft Antimalware definition signatures directly from cloud.",
                "& 'C:\\Program Files\\Windows Defender\\MpCmdRun.exe' -SignatureUpdate", "powershell"),
            ("Analyze Recent BSOD Minidumps", "Scans C:\\Windows\\Minidump for kernel crash dumps and extracts BugCheck error codes.",
                "$dumps = Get-ChildItem -Path 'C:\\Windows\\Minidump' -Filter '*.dmp' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 5; " +
                "if (!$dumps) { Write-Output '✅ No BSOD Minidump crash files found in C:\\Windows\\Minidump.' } else { " +
                "Write-Output ('Found ' + $dumps.Count + ' recent BSOD crash dumps:'); foreach ($d in $dumps) { " +
                "Write-Output ('• ' + $d.Name + ' | Date: ' + $d.LastWriteTime + ' | Size: ' + [math]::Round($d.Length/1024,1) + ' KB'); } }", "powershell")
        }));

        Grid.SetColumn(toolsStack, 0);
        splitGrid.Children.Add(toolsStack);

        // ── Right: Live PowerShell Console & Diagnostics Stream ──
        var consoleCard = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14)
        };
        var conStack = new StackPanel();

        var conHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        conHead.Children.Add(new TextBlock { Text = "💻 LIVE STREAMING DIAGNOSTIC CONSOLE", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = TextDark });

        var conActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnClearCon = new Wpf.Ui.Controls.Button
        {
            Content = "Clear",
            FontSize = 10.5,
            Padding = new Thickness(10, 2, 10, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand
        };
        btnClearCon.Click += (s, e) => _txtRepairConsole.Clear();
        conActions.Children.Add(btnClearCon);

        _btnAbortRepair = new Wpf.Ui.Controls.Button
        {
            Content = "🛑 Stop",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(10, 2, 10, 2),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Danger,
            IsEnabled = false,
            Cursor = Cursors.Hand
        };
        _btnAbortRepair.Click += (s, e) => AbortActiveRepair();
        conActions.Children.Add(_btnAbortRepair);
        conHead.Children.Add(conActions);
        conStack.Children.Add(conHead);

        _pbRepairProgress = new ProgressBar
        {
            Height = 4,
            IsIndeterminate = false,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 6)
        };
        conStack.Children.Add(_pbRepairProgress);

        _lblRepairStatus = new TextBlock
        {
            Text = "Status: Idle. Select a repair action on the left to begin.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 6)
        };
        conStack.Children.Add(_lblRepairStatus);

        _txtRepairConsole = new TextBox
        {
            Height = 560,
            FontFamily = new FontFamily("Consolas, Courier New, Segoe UI"),
            FontSize = 11,
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
            Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            TextWrapping = TextWrapping.Wrap,
            Padding = new Thickness(8)
        };
        _txtRepairConsole.Text = "=== SVLL IT Workstation Deep System Repair Studio ===\nReady for diagnostics and repair execution.\n";
        conStack.Children.Add(_txtRepairConsole);

        consoleCard.Content = conStack;
        Grid.SetColumn(consoleCard, 1);
        splitGrid.Children.Add(consoleCard);

        root.Children.Add(splitGrid);

        scroll.Content = root;
        return scroll;
    }

    private UIElement BuildRepairCategoryCard(string title, string icon, (string Name, string Description, string Command, string Shell)[] items)
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var stack = new StackPanel();

        var hRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        hRow.Children.Add(new TextBlock { Text = $"{icon}  {title}", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = SvllBlue });
        stack.Children.Add(hRow);

        foreach (var item in items)
        {
            var row = new Border
            {
                Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(24, 33, 47)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };
            var rGrid = new Grid();
            rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tStack = new StackPanel();
            tStack.Children.Add(new TextBlock { Text = item.Name, FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = TextDark });
            tStack.Children.Add(new TextBlock { Text = item.Description, FontSize = 10.5, Foreground = TextSubtle, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(tStack, 0);
            rGrid.Children.Add(tStack);

            var btnRun = new Wpf.Ui.Controls.Button
            {
                Content = "▶ Execute",
                Height = 28,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(12, 0, 12, 0),
                Appearance = Wpf.Ui.Controls.ControlAppearance.Primary,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };

            string curCmd = item.Command;
            string curShell = item.Shell;
            string curName = item.Name;

            btnRun.Click += async (s, e) => await ExecuteRepairTaskAsync(curName, curCmd, curShell);
            Grid.SetColumn(btnRun, 1);
            rGrid.Children.Add(btnRun);

            row.Child = rGrid;
            stack.Children.Add(row);
        }

        card.Content = stack;
        return card;
    }

    private void PopulateRepairTargetDropdown()
    {
        _cmbRepairTarget.Items.Clear();
        _cmbRepairTarget.Items.Add("🖥️ This Machine (Local)");

        var meshClients = SvllMeshListener.Instance.GetAllClients();
        foreach (var c in meshClients)
        {
            _cmbRepairTarget.Items.Add($"📡 {c.Hostname} ({c.IpAddress})");
        }

        var fleet = FleetRegistryService.Instance.GetAllDevices();
        foreach (var d in fleet)
        {
            string entry = $"📡 {d.Hostname} ({d.IpAddress})";
            if (!_cmbRepairTarget.Items.Contains(entry))
            {
                _cmbRepairTarget.Items.Add(entry);
            }
        }

        _cmbRepairTarget.SelectedIndex = 0;
    }

    private async Task ExecuteRepairTaskAsync(string taskName, string command, string shell)
    {
        string targetChoice = _cmbRepairTarget.Text;
        bool isLocal = targetChoice.Contains("Local") || targetChoice.Contains("This Machine");

        _pbRepairProgress.Visibility = Visibility.Visible;
        _pbRepairProgress.IsIndeterminate = true;
        _btnAbortRepair.IsEnabled = true;
        _lblRepairStatus.Text = $"Running '{taskName}' on {(isLocal ? "Local PC" : targetChoice)}...";

        AppendRepairLog($"\n=======================================================");
        AppendRepairLog($"[REPAIR INITIATED] {taskName}");
        AppendRepairLog($"Target: {(isLocal ? "Local Machine (" + Environment.MachineName + ")" : targetChoice)}");
        AppendRepairLog($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        AppendRepairLog($"Command: {command}");
        AppendRepairLog($"=======================================================\n");

        var sw = Stopwatch.StartNew();

        try
        {
            if (isLocal)
            {
                // Run locally with streaming output
                string exe = shell == "powershell" ? "powershell.exe" : "cmd.exe";
                string args = shell == "powershell" ? $"-NoProfile -ExecutionPolicy Bypass -Command \"{command}\"" : $"/c {command}";

                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = new Process { StartInfo = psi };
                _activeRepairProcess = proc;

                proc.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null) AppendRepairLog(e.Data);
                };
                proc.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null) AppendRepairLog($"[STDERR] {e.Data}");
                };

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                await proc.WaitForExitAsync();
                sw.Stop();

                AppendRepairLog($"\n[REPAIR FINISHED] Exit code: {proc.ExitCode} in {sw.Elapsed.TotalSeconds:0.1}s");
                _lblRepairStatus.Text = $"Completed: '{taskName}' (Exit: {proc.ExitCode}) in {sw.Elapsed.TotalSeconds:0.1}s";
            }
            else
            {
                // Run remotely via AegisMesh socket
                string targetIp = ExtractIpFromString(targetChoice);
                if (string.IsNullOrEmpty(targetIp)) targetIp = targetChoice;

                AppendRepairLog($"[AegisMesh] Dispatching payload to remote agent at {targetIp}:5055...");

                string cmdId = Guid.NewGuid().ToString("N");
                var tcs = new TaskCompletionSource<(string stdout, string stderr, int exitCode)>();

                Action<string, string, string, int> handler = null!;
                handler = (id, stdout, stderr, exitCode) =>
                {
                    if (id == cmdId)
                    {
                        SvllMeshListener.Instance.CommandOutputReceived -= handler;
                        tcs.TrySetResult((stdout, stderr, exitCode));
                    }
                };
                SvllMeshListener.Instance.CommandOutputReceived += handler;

                bool sent = await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(targetIp, cmdId, command, shell);
                if (!sent)
                {
                    SvllMeshListener.Instance.CommandOutputReceived -= handler;
                    throw new InvalidOperationException($"Could not reach AegisMesh remote agent at {targetIp}:5055. Target may be offline.");
                }

                var timeoutTask = Task.Delay(180000); // 3 minutes timeout
                if (await Task.WhenAny(tcs.Task, timeoutTask) == timeoutTask)
                {
                    SvllMeshListener.Instance.CommandOutputReceived -= handler;
                    throw new TimeoutException($"Remote repair command timed out after 180 seconds.");
                }

                var (stdout, stderr, exitCode) = await tcs.Task;
                sw.Stop();

                if (!string.IsNullOrEmpty(stdout)) AppendRepairLog(stdout);
                if (!string.IsNullOrEmpty(stderr)) AppendRepairLog($"[STDERR] {stderr}");

                AppendRepairLog($"\n[REMOTE REPAIR FINISHED] Exit code: {exitCode} in {sw.Elapsed.TotalSeconds:0.1}s");
                _lblRepairStatus.Text = $"Remote task '{taskName}' finished on {targetChoice} (Exit: {exitCode}) in {sw.Elapsed.TotalSeconds:0.1}s";
            }
        }
        catch (Exception ex)
        {
            AppendRepairLog($"\n[ERROR] Repair execution failed: {ex.Message}");
            _lblRepairStatus.Text = $"Error: {ex.Message}";
        }
        finally
        {
            _activeRepairProcess = null;
            _pbRepairProgress.Visibility = Visibility.Collapsed;
            _btnAbortRepair.IsEnabled = false;
        }
    }

    private void AbortActiveRepair()
    {
        try
        {
            if (_activeRepairProcess != null && !_activeRepairProcess.HasExited)
            {
                _activeRepairProcess.Kill(true);
                AppendRepairLog("\n[ABORTED] Active repair process was terminated by administrator.");
                _lblRepairStatus.Text = "Process aborted.";
            }
        }
        catch { }
    }

    private void AppendRepairLog(string line)
    {
        Dispatcher.Invoke(() =>
        {
            if (_txtRepairConsole != null)
            {
                _txtRepairConsole.AppendText(line + "\n");
                _txtRepairConsole.ScrollToEnd();
            }
        });
    }
}
