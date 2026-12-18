// =============================================================================
// SVLL IT Workstation v1.4 — Turbo LAN File Share Engine & UI
// High-speed direct P2P socket stream on Port 5056 for near-line-rate gigabit
// file transfers (>100 MB/s) between workstations on the local network.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public class TurboTransferRecord
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string TimeDisplay => Timestamp.ToString("HH:mm:ss");
    public string Direction { get; set; } = "⬇ Received"; // "⬆ Sent" or "⬇ Received"
    public string FileName { get; set; } = "";
    public string LocalPath { get; set; } = "";
    public long SizeBytes { get; set; }
    public string SizeDisplay => FormatBytes(SizeBytes);
    public double SpeedMBs { get; set; }
    public string SpeedDisplay => $"{SpeedMBs:0.0} MB/s";
    public string Peer { get; set; } = "";
    public string Status { get; set; } = "Completed";

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
    }
}

public partial class MainWindow
{
    private const int TurboTransferPort = 5056;
    private static TcpListener? _turboListener;
    private static CancellationTokenSource? _turboListenerCts;
    private static bool _turboServerRunning = false;
    private static readonly ObservableCollection<TurboTransferRecord> _transferHistory = new();
    private static readonly string TurboDefaultSaveDir = GetDefaultTransferDirectory();

    private static string GetDefaultTransferDirectory()
    {
        try
        {
            string pubDir = Environment.GetEnvironmentVariable("PUBLIC") ?? @"C:\Users\Public";
            string pubDownloads = Path.Combine(pubDir, "Downloads", "SVLL_Transfers");
            if (!Directory.Exists(pubDownloads))
            {
                Directory.CreateDirectory(pubDownloads);
            }
            return pubDownloads;
        }
        catch { }

        try
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile) && !profile.Contains("systemprofile", StringComparison.OrdinalIgnoreCase))
            {
                string userDownloads = Path.Combine(profile, "Downloads", "SVLL_Transfers");
                if (!Directory.Exists(userDownloads)) Directory.CreateDirectory(userDownloads);
                return userDownloads;
            }
        }
        catch { }

        return @"C:\SVLL_Transfers";
    }

    // UI Controls for Turbo File Share
    private ComboBox _cmbTurboTarget = null!;
    private TextBlock _lblTurboSelectedFile = null!;
    private TextBlock _lblTurboSelectedSize = null!;
    private ProgressBar _pbTurboTransfer = null!;
    private TextBlock _lblTurboSpeed = null!;
    private TextBlock _lblTurboProgressText = null!;
    private Button _btnStartTurboSend = null!;
    private ListView _listTurboHistory = null!;

    private string _pendingSendFilePath = "";
    private long _pendingSendFileSize = 0;

    /// <summary>
    /// Automatically configures Windows Firewall rules for Turbo LAN File Share (Port 5056),
    /// Inbuilt Mesh Listener (Port 5055), and the application executable.
    /// </summary>
    public static void EnsureTurboFirewallConfigured()
    {
        Task.Run(() =>
        {
            try
            {
                // 1. Add TCP Port 5056 Inbound Rule
                using (var p1 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"SVLL Turbo File Share (TCP-In 5056)\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }))
                {
                    p1?.WaitForExit(2000);
                }

                // 2. Add TCP Port 5055 Inbound Rule
                using (var p2 = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    Arguments = "advfirewall firewall add rule name=\"SVLL Mesh Listener (TCP-In 5055)\" dir=in action=allow protocol=TCP localport=5055 enable=yes profile=any",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }))
                {
                    p2?.WaitForExit(2000);
                }

                // 3. Allow Application Executable
                string exePath = Process.GetCurrentProcess().MainModule?.FileName ?? "";
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    using var p3 = Process.Start(new ProcessStartInfo
                    {
                        FileName = "netsh.exe",
                        Arguments = $"advfirewall firewall add rule name=\"SVLL IT Workstation App\" dir=in action=allow program=\"{exePath}\" enable=yes profile=any",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    p3?.WaitForExit(2000);
                }
            }
            catch { }
        });
    }

    /// <summary>
    /// Starts the background high-speed file receiver socket on port 5056.
    /// </summary>
    public static void StartTurboTransferServer()
    {
        if (_turboServerRunning) return;

        try
        {
            if (!Directory.Exists(TurboDefaultSaveDir))
            {
                Directory.CreateDirectory(TurboDefaultSaveDir);
            }

            _turboListener = new TcpListener(IPAddress.Any, TurboTransferPort);
            _turboListener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _turboListener.Start(10);
            _turboServerRunning = true;
            _turboListenerCts = new CancellationTokenSource();

            Task.Run(async () =>
            {
                while (_turboListenerCts != null && !_turboListenerCts.IsCancellationRequested)
                {
                    try
                    {
                        var client = await _turboListener.AcceptTcpClientAsync();
                        _ = HandleIncomingTurboTransferAsync(client);
                    }
                    catch
                    {
                        break;
                    }
                }
            });

            LogGlobal($"[TURBO SHARE] High-Speed Receiver listening on port {TurboTransferPort}. Save directory: {TurboDefaultSaveDir}");
        }
        catch (Exception ex)
        {
            LogGlobal($"[TURBO SHARE] Failed to start receiver on port {TurboTransferPort}: {ex.Message}");
        }
    }

    private static async Task HandleIncomingTurboTransferAsync(TcpClient client)
    {
        string peerIp = ((IPEndPoint?)client.Client.RemoteEndPoint)?.Address.ToString() ?? "Unknown";
        client.NoDelay = true;
        client.ReceiveBufferSize = 524288; // 512 KB buffer for line-rate speed

        try
        {
            using var stream = client.GetStream();
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

            // 1. Read 4-byte Magic: "SVLL" (0x53, 0x56, 0x4C, 0x4C)
            byte[] magic = reader.ReadBytes(4);
            if (magic.Length < 4 || magic[0] != 0x53 || magic[1] != 0x56 || magic[2] != 0x4C || magic[3] != 0x4C)
            {
                client.Close();
                return;
            }

            // 2. Read 2-byte Version
            short version = reader.ReadInt16();

            // 3. Read Filename
            int nameLen = reader.ReadInt32();
            byte[] nameBytes = reader.ReadBytes(nameLen);
            string rawFileName = Encoding.UTF8.GetString(nameBytes);
            string safeFileName = Path.GetFileName(rawFileName);

            // 4. Read File Size (8 bytes)
            long totalBytes = reader.ReadInt64();

            string savePath = Path.Combine(TurboDefaultSaveDir, safeFileName);
            // Ensure unique name if file exists
            if (File.Exists(savePath))
            {
                string stem = Path.GetFileNameWithoutExtension(safeFileName);
                string ext = Path.GetExtension(safeFileName);
                savePath = Path.Combine(TurboDefaultSaveDir, $"{stem}_{DateTime.Now:yyyyMMdd_HHmmss}{ext}");
            }

            var record = new TurboTransferRecord
            {
                Direction = "⬇ Received",
                FileName = safeFileName,
                LocalPath = savePath,
                SizeBytes = totalBytes,
                Peer = peerIp,
                Status = "Transferring..."
            };

            Application.Current?.Dispatcher?.Invoke(() => _transferHistory.Insert(0, record));

            var sw = Stopwatch.StartNew();
            long receivedBytes = 0;
            byte[] buffer = new byte[262144]; // 256 KB transfer chunk

            using (var fileStream = new FileStream(savePath, FileMode.Create, FileAccess.Write, FileShare.None, 262144, FileOptions.SequentialScan))
            {
                while (receivedBytes < totalBytes)
                {
                    int toRead = (int)Math.Min(buffer.Length, totalBytes - receivedBytes);
                    int read = await stream.ReadAsync(buffer.AsMemory(0, toRead));
                    if (read == 0) break; // Unexpected EOF

                    await fileStream.WriteAsync(buffer.AsMemory(0, read));
                    receivedBytes += read;
                }
            }
            sw.Stop();

            double elapsedSec = Math.Max(0.001, sw.Elapsed.TotalSeconds);
            double speedMBs = (receivedBytes / (1024.0 * 1024.0)) / elapsedSec;

            record.SpeedMBs = speedMBs;
            record.Status = (receivedBytes == totalBytes) ? "✅ Completed" : "⚠️ Incomplete";

            Application.Current?.Dispatcher?.Invoke(() =>
            {
                LogGlobal($"[TURBO SHARE] Turbo Transfer: Received '{safeFileName}' ({FormatBytesHelper(receivedBytes)}) at {speedMBs:0.0} MB/s!");
            });

            LogGlobal($"[TURBO SHARE] Received {safeFileName} ({receivedBytes:N0} bytes) from {peerIp} at {speedMBs:0.0} MB/s.");
        }
        catch (Exception ex)
        {
            LogGlobal($"[TURBO SHARE] Error receiving transfer from {peerIp}: {ex.Message}");
        }
        finally
        {
            try { client.Close(); } catch { }
        }
    }

    private async Task SendFileViaTurboSocketAsync(string targetIp, string filePath)
    {
        if (!File.Exists(filePath))
        {
            MessageBox.Show("Selected file does not exist.", "Transfer Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var fileInfo = new FileInfo(filePath);
        long totalBytes = fileInfo.Length;
        string fileName = fileInfo.Name;

        _btnStartTurboSend.IsEnabled = false;
        _pbTurboTransfer.Visibility = Visibility.Visible;
        _pbTurboTransfer.Value = 0;
        _lblTurboSpeed.Text = "Connecting to target...";
        _lblTurboProgressText.Text = $"0% • 0 / {FormatBytesHelper(totalBytes)}";

        var record = new TurboTransferRecord
        {
            Direction = "⬆ Sent",
            FileName = fileName,
            LocalPath = filePath,
            SizeBytes = totalBytes,
            Peer = targetIp,
            Status = "Sending..."
        };
        _transferHistory.Insert(0, record);

        var sw = Stopwatch.StartNew();

        TcpClient? client = null;
        try
        {
            client = new TcpClient { NoDelay = true, SendBufferSize = 524288 };

            var connectTask = client.ConnectAsync(targetIp, TurboTransferPort);
            if (await Task.WhenAny(connectTask, Task.Delay(3500)) != connectTask)
            {
                // Auto-remediation: Port 5056 not reachable yet. Try waking receiver & firewall via InbuiltMesh
                _lblTurboSpeed.Text = $"Port 5056 standby... auto-opening firewall & waking {targetIp}...";
                try
                {
                    string fwCmd = "netsh advfirewall firewall add rule name=\"SVLL Turbo File Share (TCP-In 5056)\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any; netsh advfirewall firewall add rule name=\"SVLL_TurboShare_5056_In\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any; sc.exe start NeonAgent";
                    await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(targetIp, "turbo_wake_" + DateTime.Now.Ticks, fwCmd, "powershell");
                }
                catch { }

                await Task.Delay(2500);
                client.Dispose();
                client = new TcpClient { NoDelay = true, SendBufferSize = 524288 };
                connectTask = client.ConnectAsync(targetIp, TurboTransferPort);
                if (await Task.WhenAny(connectTask, Task.Delay(5000)) != connectTask)
                {
                    throw new TimeoutException($"Connection timed out to {targetIp}:{TurboTransferPort}.\n\nThe target PC is online, but SVLL Workstation receiver on Port 5056 is not responding.\nEnsure SVLL Workstation v1.4 is running on the target PC, or use the '🛡️ Auto-Config Port 5056' button above.");
                }
            }

            using (client)
            {
                using var stream = client.GetStream();
                using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);

                // 1. Write 4-byte Magic "SVLL"
                writer.Write(new byte[] { 0x53, 0x56, 0x4C, 0x4C });
                // 2. Write Version
                writer.Write((short)1);
                // 3. Write Filename
                byte[] nameBytes = Encoding.UTF8.GetBytes(fileName);
                writer.Write(nameBytes.Length);
                writer.Write(nameBytes);
                // 4. Write Total File Size
                writer.Write(totalBytes);
                await stream.FlushAsync();

                // 5. High-speed stream transfer
                byte[] buffer = new byte[262144]; // 256 KB chunk
                long sentBytes = 0;
                var lastUpdate = Stopwatch.StartNew();
                long lastSentBytes = 0;

                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 262144, FileOptions.SequentialScan))
                {
                    int read;
                    while ((read = await fs.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
                    {
                        await stream.WriteAsync(buffer.AsMemory(0, read));
                        sentBytes += read;

                        if (lastUpdate.ElapsedMilliseconds > 200)
                        {
                            double intervalSec = lastUpdate.Elapsed.TotalSeconds;
                            double curSpeedMBs = ((sentBytes - lastSentBytes) / (1024.0 * 1024.0)) / intervalSec;
                            double percent = (double)sentBytes / totalBytes * 100.0;
                            double remainingSec = (curSpeedMBs > 0) ? (totalBytes - sentBytes) / (curSpeedMBs * 1024.0 * 1024.0) : 0;

                            _pbTurboTransfer.Value = percent;
                            _lblTurboSpeed.Text = $"⚡ {curSpeedMBs:0.0} MB/s  •  ETA: {remainingSec:0}s";
                            _lblTurboProgressText.Text = $"{percent:0.0}%  •  {FormatBytesHelper(sentBytes)} / {FormatBytesHelper(totalBytes)}";

                            lastSentBytes = sentBytes;
                            lastUpdate.Restart();
                        }
                    }
                }

                await stream.FlushAsync();
            }
            sw.Stop();

            double totalElapsed = Math.Max(0.001, sw.Elapsed.TotalSeconds);
            double avgSpeedMBs = (totalBytes / (1024.0 * 1024.0)) / totalElapsed;

            record.SpeedMBs = avgSpeedMBs;
            record.Status = "✅ Sent";

            _pbTurboTransfer.Value = 100;
            _lblTurboSpeed.Text = $"🎉 Transferred in {totalElapsed:0.0}s at {avgSpeedMBs:0.0} MB/s!";
            _lblTurboProgressText.Text = $"100%  •  {FormatBytesHelper(totalBytes)} completed";
            _listTurboHistory.Items.Refresh();

            Log($"[TURBO SHARE] Successfully sent '{fileName}' ({FormatBytesHelper(totalBytes)}) to {targetIp} at {avgSpeedMBs:0.0} MB/s.");
            MessageBox.Show($"File transferred successfully!\n\n• File: {fileName}\n• Size: {FormatBytesHelper(totalBytes)}\n• Target: {targetIp}\n• Speed: {avgSpeedMBs:0.0} MB/s\n• Time: {totalElapsed:0.1}s", "Turbo Transfer Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            record.Status = "❌ Failed";
            _lblTurboSpeed.Text = $"Failed: {ex.Message}";
            _listTurboHistory.Items.Refresh();
            Log($"[TURBO SHARE] Send failed to {targetIp}: {ex.Message}");
            MessageBox.Show($"Transfer failed:\n{ex.Message}\n\nMake sure target machine ({targetIp}) has SVLL Workstation v1.4 installed/running.\nv1.4 automatically opens Port 5056 and starts the receiver on boot.", "Transfer Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _btnStartTurboSend.IsEnabled = true;
        }
    }

    private UIElement BuildFastFileShareView()
    {
        // Ensure receiver is active
        StartTurboTransferServer();

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // 1. Top Executive Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var hRow = new StackPanel { Orientation = Orientation.Horizontal };
        hRow.Children.Add(new TextBlock { Text = "⚡ TURBO LAN HIGH-SPEED FILE TRANSFER", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = SvllBlue });
        var badge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(220, 252, 231)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(134, 239, 172)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(10, 0, 0, 0)
        };
        badge.Child = new TextBlock { Text = "🟢 P2P GIGABIT STREAM • PORT 5056 ACTIVE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)) };
        hRow.Children.Add(badge);
        titleStack.Children.Add(hRow);

        string localIps = string.Join(", ", Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()));
        titleStack.Children.Add(new TextBlock
        {
            Text = $"Wire-speed TCP socket streaming on Port {TurboTransferPort}  •  My IP: {localIps}  •  Downloads: {TurboDefaultSaveDir}",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        });
        Grid.SetColumn(titleStack, 0);
        bannerGrid.Children.Add(titleStack);

        var rightActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var btnAutoConfigFw = new Button
        {
            Content = "🛡️ Auto-Config Port 5056",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            Cursor = Cursors.Hand
        };
        btnAutoConfigFw.Click += async (s, e) =>
        {
            EnsureTurboFirewallConfigured();
            string selectedTarget = _cmbTurboTarget != null ? ExtractIpFromString(_cmbTurboTarget.Text.Trim()) : "";
            bool remoteConfigured = false;
            bool port5056Live = false;
            if (!string.IsNullOrEmpty(selectedTarget) && selectedTarget != "127.0.0.1")
            {
                try
                {
                    string fwCmd = "netsh advfirewall firewall add rule name=\"SVLL Turbo File Share (TCP-In 5056)\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any; netsh advfirewall firewall add rule name=\"SVLL_TurboShare_5056_In\" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any; netsh advfirewall firewall add rule name=\"SVLL Mesh Listener (TCP-In 5055)\" dir=in action=allow protocol=TCP localport=5055 enable=yes profile=any; sc.exe start NeonAgent";
                    remoteConfigured = await SvllMeshListener.Instance.ExecuteRemoteCommandAsync(selectedTarget, "fw_config_" + DateTime.Now.Ticks, fwCmd, "powershell");
                }
                catch { }

                await Task.Delay(1500);
                try
                {
                    using var testClient = new TcpClient();
                    var connectTask = testClient.ConnectAsync(selectedTarget, TurboTransferPort);
                    port5056Live = await Task.WhenAny(connectTask, Task.Delay(2500)) == connectTask && testClient.Connected;
                }
                catch { }
            }

            if (port5056Live)
            {
                MessageBox.Show($"✅ SUCCESS!\n\nTarget PC ({selectedTarget}) Port 5056 is confirmed OPEN and READY for high-speed file transfers!\n\nBoth Local and Target firewalls are configured.", "Port 5056 Verified Ready", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (remoteConfigured)
            {
                MessageBox.Show($"Windows Firewall configuration command dispatched to TARGET PC ({selectedTarget}) via InbuiltMesh.\nLocal firewall rules are also applied.\n\nPort 5056 standby.", "Port 5056 Config Dispatched", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Windows Firewall rules for Turbo LAN Share (Port 5056), Mesh Agent (Port 5055), and SVLL Workstation app have been applied successfully on this machine!", "Local Port 5056 Configured", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        };
        rightActions.Children.Add(btnAutoConfigFw);

        var btnOpenDownloads = new Button
        {
            Content = "📁 Open Transfers Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)),
            Foreground = SvllBlue,
            BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)),
            Cursor = Cursors.Hand
        };
        btnOpenDownloads.Click += (s, e) =>
        {
            try
            {
                if (!Directory.Exists(TurboDefaultSaveDir)) Directory.CreateDirectory(TurboDefaultSaveDir);
                Process.Start("explorer.exe", TurboDefaultSaveDir);
            }
            catch { }
        };
        rightActions.Children.Add(btnOpenDownloads);
        Grid.SetColumn(rightActions, 1);
        bannerGrid.Children.Add(rightActions);

        topBanner.Child = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Main Transfer Layout (2 Columns: Sender on Left, History on Right)
        var mainGrid = new Grid();
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) }); // Sender Card
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // History Card

        // ── Card 1: Sender Studio ──
        var senderCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 10, 0)
        };
        var senderStack = new StackPanel();

        senderStack.Children.Add(new TextBlock
        {
            Text = "🚀 SEND FILES AT WIRE-SPEED (>100 MB/s)",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 6)
        });
        senderStack.Children.Add(new TextBlock
        {
            Text = "Send large installers, disk images, logs, or zipped folders directly to another PC on the LAN.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 12)
        });

        // Target Picker
        senderStack.Children.Add(new TextBlock { Text = "Target Destination Machine:", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextSubtle, Margin = new Thickness(0, 0, 0, 4) });
        var targetRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        targetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        targetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _cmbTurboTarget = new ComboBox
        {
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            IsEditable = true
        };
        PopulateTurboTargetDropdown();
        Grid.SetColumn(_cmbTurboTarget, 0);
        targetRow.Children.Add(_cmbTurboTarget);

        var btnRefreshTargets = new Button
        {
            Content = "🔄 Refresh Fleet",
            Height = 28,
            FontSize = 11,
            Padding = new Thickness(10, 0, 10, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnRefreshTargets.Click += (s, e) => PopulateTurboTargetDropdown();
        Grid.SetColumn(btnRefreshTargets, 1);
        targetRow.Children.Add(btnRefreshTargets);
        senderStack.Children.Add(targetRow);

        // Drag & Drop Dropzone
        var dropZone = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(24, 33, 47)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(59, 130, 246)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 12),
            AllowDrop = true,
            Cursor = Cursors.Hand
        };

        var dzStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        dzStack.Children.Add(new TextBlock { Text = "📥", FontSize = 32, HorizontalAlignment = HorizontalAlignment.Center });
        dzStack.Children.Add(new TextBlock
        {
            Text = "Drag & Drop File Here, or Click to Browse",
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 2)
        });
        dzStack.Children.Add(new TextBlock
        {
            Text = "Any size supported (ISO, ZIP, EXE, VHDX, MP4)",
            FontSize = 10.5,
            Foreground = TextSubtle,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        dropZone.Child = dzStack;

        // Wire Drag & Drop and Click
        dropZone.Drop += (s, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files.Length > 0) SelectFileForSend(files[0]);
            }
        };
        dropZone.DragOver += (s, e) =>
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        };
        dropZone.MouseLeftButtonDown += (s, e) =>
        {
            var ofd = new OpenFileDialog { Title = "Select File to Send over Turbo LAN" };
            if (ofd.ShowDialog() == true) SelectFileForSend(ofd.FileName);
        };
        senderStack.Children.Add(dropZone);

        // Selected File Preview Card
        var selFileCard = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var sfGrid = new Grid();
        sfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var sfLeft = new StackPanel();
        _lblTurboSelectedFile = new TextBlock { Text = "No file selected", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = TextDark, TextTrimming = TextTrimming.CharacterEllipsis };
        _lblTurboSelectedSize = new TextBlock { Text = "--", FontSize = 10.5, Foreground = TextSubtle };
        sfLeft.Children.Add(_lblTurboSelectedFile);
        sfLeft.Children.Add(_lblTurboSelectedSize);
        Grid.SetColumn(sfLeft, 0);
        sfGrid.Children.Add(sfLeft);

        var btnBrowseFolder = new Button
        {
            Content = "📦 Send Folder (Zip)",
            FontSize = 10.5,
            Padding = new Thickness(8, 4, 8, 4),
            Background = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnBrowseFolder.Click += async (s, e) => await PickFolderAndCompressForSendAsync();
        Grid.SetColumn(btnBrowseFolder, 1);
        sfGrid.Children.Add(btnBrowseFolder);
        selFileCard.Child = sfGrid;
        senderStack.Children.Add(selFileCard);

        // Progress Panel
        var progStack = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        _pbTurboTransfer = new ProgressBar
        {
            Height = 12,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Emerald green
            Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            Margin = new Thickness(0, 0, 0, 4)
        };
        progStack.Children.Add(_pbTurboTransfer);

        var numRow = new DockPanel();
        _lblTurboSpeed = new TextBlock { Text = "Ready to transfer.", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SvllBlue };
        _lblTurboProgressText = new TextBlock { Text = "0%", FontSize = 11, Foreground = TextSubtle, HorizontalAlignment = HorizontalAlignment.Right };
        numRow.Children.Add(_lblTurboSpeed);
        numRow.Children.Add(_lblTurboProgressText);
        progStack.Children.Add(numRow);
        senderStack.Children.Add(progStack);

        // Send Button
        _btnStartTurboSend = new Button
        {
            Content = "⚡ START TURBO WIRE-SPEED SEND",
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        _btnStartTurboSend.Click += async (s, e) =>
        {
            string target = _cmbTurboTarget.Text.Trim();
            if (string.IsNullOrEmpty(target))
            {
                MessageBox.Show("Please select or enter target IP address.", "Target Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(_pendingSendFilePath) || !File.Exists(_pendingSendFilePath))
            {
                MessageBox.Show("Please select a file to send.", "File Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Extract pure IP if format is "HOSTNAME (192.168.x.x)"
            string pureIp = ExtractIpFromString(target);
            await SendFileViaTurboSocketAsync(pureIp, _pendingSendFilePath);
        };
        senderStack.Children.Add(_btnStartTurboSend);

        senderCard.Child = senderStack;
        Grid.SetColumn(senderCard, 0);
        mainGrid.Children.Add(senderCard);

        // ── Card 2: Transfer History & Live Log ──
        var histCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16)
        };
        var histStack = new StackPanel();

        var hHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        hHead.Children.Add(new TextBlock { Text = "📋 TRANSFER HISTORY & COMPLETED FILES", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = TextDark });
        var btnClearHist = new Button
        {
            Content = "Clear",
            FontSize = 10,
            Padding = new Thickness(8, 2, 8, 2),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand
        };
        btnClearHist.Click += (s, e) => _transferHistory.Clear();
        hHead.Children.Add(btnClearHist);
        histStack.Children.Add(hHead);

        _listTurboHistory = new ListView
        {
            ItemsSource = _transferHistory,
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            Foreground = TextDark,
            BorderThickness = new Thickness(1),
            BorderBrush = BorderMuted,
            Height = 360,
            FontSize = 11
        };

        var gv = new GridView();
        gv.Columns.Add(new GridViewColumn { Header = "Time", DisplayMemberBinding = new System.Windows.Data.Binding("TimeDisplay"), Width = 60 });
        gv.Columns.Add(new GridViewColumn { Header = "Dir", DisplayMemberBinding = new System.Windows.Data.Binding("Direction"), Width = 75 });
        gv.Columns.Add(new GridViewColumn { Header = "File", DisplayMemberBinding = new System.Windows.Data.Binding("FileName"), Width = 140 });
        gv.Columns.Add(new GridViewColumn { Header = "Size", DisplayMemberBinding = new System.Windows.Data.Binding("SizeDisplay"), Width = 70 });
        gv.Columns.Add(new GridViewColumn { Header = "Speed", DisplayMemberBinding = new System.Windows.Data.Binding("SpeedDisplay"), Width = 70 });
        gv.Columns.Add(new GridViewColumn { Header = "Status", DisplayMemberBinding = new System.Windows.Data.Binding("Status"), Width = 80 });

        _listTurboHistory.View = gv;
        _listTurboHistory.MouseDoubleClick += (s, e) =>
        {
            if (_listTurboHistory.SelectedItem is TurboTransferRecord rec && File.Exists(rec.LocalPath))
            {
                try { Process.Start("explorer.exe", $"/select,\"{rec.LocalPath}\""); } catch { }
            }
        };
        histStack.Children.Add(_listTurboHistory);

        var histTip = new TextBlock
        {
            Text = "💡 Double-click any completed file in history to highlight it in Windows Explorer.",
            FontSize = 10.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 6, 0, 0)
        };
        histStack.Children.Add(histTip);

        histCard.Child = histStack;
        Grid.SetColumn(histCard, 1);
        mainGrid.Children.Add(histCard);

        root.Children.Add(mainGrid);

        scroll.Content = root;
        return scroll;
    }

    private void SelectFileForSend(string filePath)
    {
        try
        {
            var fi = new FileInfo(filePath);
            _pendingSendFilePath = filePath;
            _pendingSendFileSize = fi.Length;
            _lblTurboSelectedFile.Text = fi.Name;
            _lblTurboSelectedSize.Text = $"{FormatBytesHelper(fi.Length)}  •  {filePath}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not read file: {ex.Message}", "File Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task PickFolderAndCompressForSendAsync()
    {
        var ofd = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Select Folder to Archive and Send over Turbo LAN"
        };
        if (ofd.ShowDialog() == true && Directory.Exists(ofd.FolderName))
        {
            string folderName = Path.GetFileName(ofd.FolderName);
            if (string.IsNullOrEmpty(folderName)) folderName = "SVLL_Folder_Archive";
            string zipDest = Path.Combine(Path.GetTempPath(), $"{folderName}_{DateTime.Now:yyyyMMdd_HHmmss}.zip");

            _lblTurboSelectedFile.Text = $"Archiving {folderName}...";
            _lblTurboSelectedSize.Text = "Compressing folder into ZIP...";

            await Task.Run(() => ZipFile.CreateFromDirectory(ofd.FolderName, zipDest, CompressionLevel.Fastest, false));
            SelectFileForSend(zipDest);
        }
    }

    private void PopulateTurboTargetDropdown()
    {
        _cmbTurboTarget.Items.Clear();

        // 1. From AegisMesh connected clients
        var meshClients = SvllMeshListener.Instance.GetAllClients();
        foreach (var c in meshClients)
        {
            _cmbTurboTarget.Items.Add($"{c.Hostname} ({c.IpAddress})");
        }

        // 2. From FleetRegistryService devices
        var fleet = FleetRegistryService.Instance.GetAllDevices();
        foreach (var d in fleet)
        {
            string entry = $"{d.Hostname} ({d.IpAddress})";
            if (!_cmbTurboTarget.Items.Contains(entry))
            {
                _cmbTurboTarget.Items.Add(entry);
            }
        }

        if (_cmbTurboTarget.Items.Count > 0 && _cmbTurboTarget.SelectedIndex < 0)
        {
            _cmbTurboTarget.SelectedIndex = 0;
        }
    }

    private static string ExtractIpFromString(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        int start = input.IndexOf('(');
        int end = input.IndexOf(')');
        if (start >= 0 && end > start)
        {
            return input.Substring(start + 1, end - start - 1).Trim();
        }
        return input.Trim();
    }

    private static string FormatBytesHelper(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
    }
}
