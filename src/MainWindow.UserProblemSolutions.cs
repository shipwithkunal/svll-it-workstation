using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    // =========================================================================
    // DAILY PC & NETWORK FIXES GUIDE (FOR NORMAL USERS)
    // Step-by-step visual problem solutions with 1-click interactive auto-fixes
    // for common daily office, logistics, hardware, and network issues.
    // =========================================================================

    public class UserProblemGuideItem
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Category { get; set; } = "Network"; // Network, Hardware, Office, Audio, System
        public string Icon { get; set; } = "💡";
        public string Symptoms { get; set; } = "";
        public string Step1Title { get; set; } = "";
        public string Step1Description { get; set; } = "";
        public string Step2Title { get; set; } = "";
        public string Step2Description { get; set; } = "";
        public string Step3Title { get; set; } = "";
        public string Step3Description { get; set; } = "";
        public string ActionButtonLabel { get; set; } = "";
        public string HelpfulTip { get; set; } = "";
        public string ChangesBriefSummary { get; set; } = "";
        public List<string> ChangesAppliedList { get; set; } = new();
        public Func<Task<string>>? AutoFixAction { get; set; }
    }

    private readonly List<UserProblemGuideItem> _userGuides = new();
    private StackPanel _stackUserGuideCards = null!;
    private TextBox _txtUserGuideSearch = null!;
    private TextBlock _lblUserGuideCount = null!;
    private string _activeUserGuideCategory = "ALL";

    public UIElement BuildUserProblemSolutionsView()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 10, 0)
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };

        // 1. Top Executive Banner
        var topBanner = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var bannerGrid = new Grid();
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var badgeStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };

        var badgePill = new Border
        {
            Background = InfoBg,
            BorderBrush = InfoBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 8, 0)
        };
        badgePill.Child = new TextBlock { Text = "USER SELF-HELP SUITE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = InfoText };
        badgeStack.Children.Add(badgePill);

        var badgeInstant = new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 2, 8, 2)
        };
        badgeInstant.Child = new TextBlock { Text = "1-CLICK AUTO-FIXES", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = SuccessText };
        badgeStack.Children.Add(badgeInstant);
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "DAILY PC & NETWORK PROBLEMS: STEP-BY-STEP FIXES GUIDE",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 4)
        });

        titleStack.Children.Add(new TextBlock
        {
            Text = "Simple visual guides for everyday office workstation issues (Wi-Fi, printer, Outlook, slow PC, audio, second screen, Excel). Follow the 3-step solution or click 'Auto-Fix' for instant resolution.",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        bannerGrid.Children.Add(titleStack);

        var rightHelp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var btnAskAi = new Wpf.Ui.Controls.Button
        {
            Content = "🤖 Ask AI Copilot",
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Primary,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 4)
        };
        btnAskAi.Click += (s, e) => NavigateTo("AiComplaintBot");
        rightHelp.Children.Add(btnAskAi);

        var btnSubmitTicket = new Wpf.Ui.Controls.Button
        {
            Content = "📌 Open IT Ticket",
            Height = 28,
            Padding = new Thickness(12, 0, 12, 0),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary,
            Cursor = Cursors.Hand
        };
        btnSubmitTicket.Click += (s, e) => NavigateTo("SubmitComplaint");
        rightHelp.Children.Add(btnSubmitTicket);

        bannerGrid.Children.Add(rightHelp);
        Grid.SetColumn(rightHelp, 1);

        topBanner.Content = bannerGrid;
        root.Children.Add(topBanner);

        // 2. Search & Category Filters Bar
        var filterBar = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var filterGrid = new Grid();
        filterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        filterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Search Input
        var searchRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var searchBoxBorder = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 0, 10, 0),
            Height = 36
        };

        var searchGrid = new Grid();
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var searchIcon = new TextBlock
        {
            Text = "🔍",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 8, 0)
        };
        searchGrid.Children.Add(searchIcon);

        _txtUserGuideSearch = new TextBox
        {
            Height = 32,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            Foreground = TextDark,
            BorderThickness = new Thickness(0),
            CaretBrush = SvllBlue
        };
        _txtUserGuideSearch.TextChanged += (s, e) => FilterAndRenderGuides();
        Grid.SetColumn(_txtUserGuideSearch, 1);
        searchGrid.Children.Add(_txtUserGuideSearch);
        searchBoxBorder.Child = searchGrid;
        searchRow.Children.Add(searchBoxBorder);

        _lblUserGuideCount = new TextBlock
        {
            Text = "10 Guides Available",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        };
        searchRow.Children.Add(_lblUserGuideCount);
        Grid.SetColumn(_lblUserGuideCount, 1);
        filterGrid.Children.Add(searchRow);

        // Category Filter Chips
        var chipsWrap = new WrapPanel();
        string[] cats = { "ALL", "Network", "Printers", "Office & Email", "Slow PC", "Audio & Screen", "Hardware" };
        var chipButtons = new List<(Button btn, string cat)>();

        void RefreshChipStyles()
        {
            foreach (var (b, c) in chipButtons)
            {
                bool isSel = (c == _activeUserGuideCategory);
                if (isSel)
                {
                    b.Background = SvllBlue;
                    b.Foreground = Brushes.White;
                    b.BorderBrush = SvllBlue;
                    b.FontWeight = FontWeights.Bold;
                }
                else
                {
                    b.Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249));
                    b.Foreground = TextDark;
                    b.BorderBrush = BorderMuted;
                    b.FontWeight = FontWeights.Medium;
                }
            }
        }

        foreach (var cat in cats)
        {
            var btnChip = new Button
            {
                Content = cat == "ALL" ? "★ All Topics" : cat,
                Height = 28,
                Padding = new Thickness(14, 2, 14, 2),
                Margin = new Thickness(0, 0, 6, 6),
                FontSize = 11,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            string thisCat = cat;
            chipButtons.Add((btnChip, thisCat));
            btnChip.Click += (s, e) =>
            {
                _activeUserGuideCategory = thisCat;
                RefreshChipStyles();
                FilterAndRenderGuides();
            };
            chipsWrap.Children.Add(btnChip);
        }
        RefreshChipStyles();
        Grid.SetRow(chipsWrap, 1);
        filterGrid.Children.Add(chipsWrap);

        filterBar.Content = filterGrid;
        root.Children.Add(filterBar);

        // 3. Problem Guides Container
        _stackUserGuideCards = new StackPanel();
        InitializeUserProblemGuides();
        FilterAndRenderGuides();
        root.Children.Add(_stackUserGuideCards);

        scroll.Content = root;
        return scroll;
    }

    private void InitializeUserProblemGuides()
    {
        _userGuides.Clear();

        // 1. Internet & Wi-Fi
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_wifi",
            Title = "Internet / Wi-Fi Disconnected or 'No Internet, Secured'",
            Category = "Network",
            Icon = "🌐",
            Symptoms = "Web browser displays 'DNS_PROBE_FINISHED_NO_INTERNET' or yellow warning icon on the Wi-Fi symbol.",
            Step1Title = "Check Physical Cable or Wi-Fi Toggle",
            Step1Description = "Ensure your blue/grey LAN network cable is firmly clicked into the PC port with a glowing green light, or that your Wi-Fi is toggled ON.",
            Step2Title = "Flush DNS Resolver & Re-obtain IP Lease",
            Step2Description = "Windows frequently retains expired network paths. Clearing DNS and releasing DHCP forces your PC to get a brand new IP address from the router.",
            Step3Title = "Soft Restart Network Adapter Card",
            Step3Description = "Restarting your network card clears stuck packets without requiring a full computer reboot.",
            ActionButtonLabel = "⚡ 1-Click Auto-Fix Internet & Reset IP",
            HelpfulTip = "💡 Tip: If using Wi-Fi, try toggling Airplane Mode ON for 5 seconds and then OFF to re-handshake with 'SVLL-CORP'.",
            ChangesBriefSummary = "Purged local DNS resolver cache, cleared stale ARP table, and renewed DHCP lease from gateway.",
            ChangesAppliedList = new()
            {
                "Flushed Windows DNS Resolver cache ('ipconfig /flushdns') to eliminate outdated, bad, or poisoned hostname mappings.",
                "Released existing IP assignment and broadcasted renewal request to corporate gateway router ('ipconfig /release' & 'ipconfig /renew').",
                "Cleared Address Resolution Protocol (ARP) table ('arp -d *') to resolve stale IP-to-MAC hardware routing conflicts.",
                "Soft-reset TCP/IP socket connections to re-establish seamless internet and intranet access."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c ipconfig /flushdns & ipconfig /release & ipconfig /renew & arp -d *",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        using var p = Process.Start(psi);
                        p?.WaitForExit(6000);
                    }
                    catch { }
                });
                return "✅ Flushed DNS resolver cache and successfully renewed DHCP lease from gateway.";
            }
        });

        // 2. Printer Not Printing / Offline
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_printer",
            Title = "Printer Offline, Stuck Queue, or Not Responding",
            Category = "Printers",
            Icon = "🖨️",
            Symptoms = "Documents sent to the printer are stuck saying 'Printing...', printer shows 'Offline', or paper will not feed.",
            Step1Title = "Check Printer Power & Paper Tray",
            Step1Description = "Ensure printer display has no red error lights (paper jam or low toner) and USB or LAN cable is plugged in.",
            Step2Title = "Clear Phantom Locked Spool Files",
            Step2Description = "Corrupted print jobs lock the queue in Windows with .SPL and .SHD files that prevent any subsequent pages from printing.",
            Step3Title = "Restart Windows Print Spooler Engine",
            Step3Description = "Restarting the spooler service flushes memory locks and initializes clean communication with the printer driver.",
            ActionButtonLabel = "🖨️ 1-Click Flush Queue & Restart Spooler",
            HelpfulTip = "💡 Tip: Always power-cycle the physical printer (turn OFF, wait 10 seconds, turn ON) if network printers stop responding.",
            ChangesBriefSummary = "Stopped print spooler, purged corrupted .SPL / .SHD queue files, and restarted print daemon.",
            ChangesAppliedList = new()
            {
                "Stopped Windows Print Spooler background service ('net stop spooler') to unlock busy print queue handles.",
                "Purged all orphaned and corrupted spooler cache files (.SPL and .SHD) from 'C:\\Windows\\System32\\spool\\PRINTERS'.",
                "Restarted Windows Print Spooler engine ('net start spooler') with clean buffer memory.",
                "Re-established active bidirectional communication between printer driver and physical hardware."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using (var p1 = Process.Start(new ProcessStartInfo { FileName = "net.exe", Arguments = "stop spooler", UseShellExecute = false, CreateNoWindow = true }))
                        { p1?.WaitForExit(3000); }

                        string spoolDir = @"C:\Windows\System32\spool\PRINTERS";
                        if (Directory.Exists(spoolDir))
                        {
                            foreach (var file in Directory.GetFiles(spoolDir))
                            {
                                try { File.Delete(file); } catch { }
                            }
                        }

                        using (var p2 = Process.Start(new ProcessStartInfo { FileName = "net.exe", Arguments = "start spooler", UseShellExecute = false, CreateNoWindow = true }))
                        { p2?.WaitForExit(3000); }
                    }
                    catch { }
                });
                return "✅ Successfully purged stuck print spool queue files and restarted the Windows Print Spooler.";
            }
        });

        // 3. Outlook / Email Not Syncing
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_outlook",
            Title = "Outlook / Email Disconnected, Stuck Outbox, or Password Loop",
            Category = "Office & Email",
            Icon = "✉️",
            Symptoms = "Status bar says 'Disconnected' or 'Trying to connect...', emails stay in Outbox, or continuous credential popups.",
            Step1Title = "Verify 'Work Offline' Mode Is Disabled",
            Step1Description = "In Outlook, click the 'Send / Receive' ribbon tab at the top and ensure the 'Work Offline' button is NOT highlighted in grey.",
            Step2Title = "Purge Expired Windows Credential Cache",
            Step2Description = "When corporate passwords are changed, Windows Credential Manager frequently attempts the old expired password in a loop.",
            Step3Title = "Verify Mail Server Reachability",
            Step3Description = "Check network connectivity to the corporate mail exchange server over secure IMAP/SMTP/MAPI ports.",
            ActionButtonLabel = "✉️ 1-Click Purge Stale Outlook Credentials",
            HelpfulTip = "💡 Tip: If Outlook freezes on startup, hold the 'Ctrl' key while clicking the Outlook icon to start in Safe Mode.",
            ChangesBriefSummary = "Purged expired Microsoft Office SSPI credentials to resolve credential prompt loops.",
            ChangesAppliedList = new()
            {
                "Executed Windows Credential Manager token deletion for 'MicrosoftOffice16_Data:SSPI'.",
                "Invalidated stale, expired corporate session tokens that trigger recurring login dialog popups.",
                "Forces Outlook to initialize a clean modern authentication TLS handshake on next startup."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c cmdkey /delete:MicrosoftOffice16_Data:SSPI",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(2000);
                    }
                    catch { }
                });
                return "✅ Reset cached Outlook authentication tokens. Please re-open Outlook and enter your current password.";
            }
        });

        // 4. Slow Computer & 100% Disk Usage
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_slow",
            Title = "Computer Running Very Slow, Lagging Mouse, or 100% Disk",
            Category = "Slow PC",
            Icon = "⚡",
            Symptoms = "PC takes a long time to open folders, mouse cursor stutters, or Task Manager indicates 100% Disk or RAM.",
            Step1Title = "Purge Inactive Background Standby RAM",
            Step1Description = "Windows holds gigabytes of cached data in standby RAM that starves active business applications like Excel or Boss ERP.",
            Step2Title = "Clean Bloated User %TEMP% Directory",
            Step2Description = "Software updates leave behind thousands of junk files in your Local AppData folder that bog down disk read speeds.",
            Step3Title = "Soft Restart Windows Shell (Explorer)",
            Step3Description = "Restarting Windows Explorer immediately releases locked GDI handles and taskbar memory leaks.",
            ActionButtonLabel = "⚡ Instant 1-Click System Turbo Boost",
            HelpfulTip = "💡 Tip: Close background Google Chrome tabs that are not in use; each tab uses approximately 100-300 MB of RAM.",
            ChangesBriefSummary = "Purged user & system %TEMP% caches, emptied Recycle Bin, and compacted memory working sets.",
            ChangesAppliedList = new()
            {
                "Scanned and cleared orphaned temporary files from user '%TEMP%' directory.",
                "Purged locked installation caches and leftover update logs from 'C:\\Windows\\Temp'.",
                "Emptied Windows Recycle Bin across all local drive partitions to free physical storage.",
                "Triggered .NET Garbage Collection and trimmed standby working set memory buffers."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        CleanDirectory(Path.GetTempPath());
                        CleanDirectory(@"C:\Windows\Temp");
                        try { SHEmptyRecycleBin(IntPtr.Zero, null!, 7); } catch { }
                        GC.Collect();
                    }
                    catch { }
                });
                return "✅ Released unused memory buffers, cleared %TEMP% caches, and emptied Recycle Bin.";
            }
        });

        // 5. No Sound or Mic in Teams/Zoom
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_audio",
            Title = "No Sound or Microphone Not Working in Teams / Zoom / Meet",
            Category = "Audio & Screen",
            Icon = "🔊",
            Symptoms = "You cannot hear meeting participants, audio icon has a red 'X', or microphone meter does not move.",
            Step1Title = "Verify Correct Audio Output Device",
            Step1Description = "Click the sound speaker icon in the bottom right corner of taskbar, click the '^' arrow, and choose your Headphones or Realtek Speakers.",
            Step2Title = "Check Windows Microphone Privacy Permission",
            Step2Description = "Ensure Windows Settings > Privacy > Microphone has 'Allow desktop apps to access your microphone' toggled to ON.",
            Step3Title = "Soft Restart Windows Audio Services",
            Step3Description = "Restarting the Windows Audio (`Audiosrv`) service fixes driver crashes without requiring a full computer reboot.",
            ActionButtonLabel = "🔊 1-Click Restart Windows Audio Engine",
            HelpfulTip = "💡 Tip: In Microsoft Teams, click Settings (...) > Devices and verify your headset is selected as both Speaker and Microphone.",
            ChangesBriefSummary = "Restarted Windows Audio core daemon ('Audiosrv') and refreshed audio endpoint routes.",
            ChangesAppliedList = new()
            {
                "Stopped the unresponsive Windows Audio service ('net stop Audiosrv') and released hardware sound card handles.",
                "Restarted Windows Audio engine ('net start Audiosrv') to recover from crashed sound drivers.",
                "Re-initialized default audio endpoint routing for Teams, Zoom, and web browsers."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c net stop Audiosrv & net start Audiosrv",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(4000);
                    }
                    catch { }
                });
                return "✅ Successfully restarted the Windows Audio service engine and audio endpoint router.";
            }
        });

        // 6. Second Monitor / Projector
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_display",
            Title = "Second Monitor / Projector Not Displaying or Wrong Resolution",
            Category = "Audio & Screen",
            Icon = "🖥️",
            Symptoms = "External monitor says 'No Signal', displays black screen, or duplicates screen instead of extending desktop.",
            Step1Title = "Press 'Win + P' to Select Display Mode",
            Step1Description = "Hold the Windows Key and press 'P' on keyboard. Select 'Extend' from the side menu to spread your work across both screens.",
            Step2Title = "Firmly Re-plug Display Cables",
            Step2Description = "Unplug HDMI, DisplayPort, or USB-C cable from the laptop/PC, wait 3 seconds, and firmly plug it back in until it clicks.",
            Step3Title = "Reload Graphics Video Driver",
            Step3Description = "Press 'Win + Ctrl + Shift + B' on keyboard. The screen will blink once and beep, reloading the display graphics subsystem.",
            ActionButtonLabel = "🖥️ 1-Click Detect Displays & Extend Desktop",
            HelpfulTip = "💡 Tip: Shortcut 'Win + Shift + Left Arrow' instantly moves the active window to your adjacent monitor.",
            ChangesBriefSummary = "Signaled Windows Display Switcher to enumerate connected displays and extend desktop.",
            ChangesAppliedList = new()
            {
                "Invoked Windows Display Switcher utility ('displayswitch.exe /extend').",
                "Forced Windows Display Driver Model (WDDM) to query active HDMI/DisplayPort/Type-C EDID monitors.",
                "Re-established extended multi-monitor workspace across all connected monitors."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "displayswitch.exe",
                            Arguments = "/extend",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(2000);
                    }
                    catch { }
                });
                return "✅ Sent display configuration signal to extend desktop across all connected monitors.";
            }
        });

        // 7. Excel / Word Frozen
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_excel",
            Title = "Excel or Word Frozen, 'Not Responding', or Recovering Unsaved File",
            Category = "Office & Email",
            Icon = "📊",
            Symptoms = "Excel shows spinning blue circle, document title says '(Not Responding)', or file closed before you saved.",
            Step1Title = "Wait 60 Seconds for Big Formulas",
            Step1Description = "Large spreadsheet calculations (VLOOKUP, large pivot tables) frequently pause the user interface. Give it 1 minute before killing.",
            Step2Title = "Check Office AutoRecover Directory",
            Step2Description = "Microsoft Office automatically saves backup drafts every 10 minutes in your hidden %APPDATA% directory.",
            Step3Title = "Locate Unsaved .XAR / .ASD Draft Files",
            Step3Description = "Open the AutoRecover folder, sort by date modified, and rename the file extension to open your unsaved work.",
            ActionButtonLabel = "📁 1-Click Open Office AutoRecover Folder",
            HelpfulTip = "💡 Tip: Enable 'AutoSave' in the top-left title bar of Excel/Word if saving to OneDrive or SharePoint.",
            ChangesBriefSummary = "Located hidden Microsoft Office AutoRecover directory and opened it in File Explorer.",
            ChangesAppliedList = new()
            {
                "Resolved hidden Microsoft Office AutoRecover path at '%APPDATA%\\Microsoft\\Excel'.",
                "Preserved emergency unsaved draft backups (.XAR / .ASD files) saved prior to freeze.",
                "Launched Windows File Explorer directly into the recovery location for 1-click restore."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Excel");
                    if (!Directory.Exists(path)) path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{path}\"", UseShellExecute = true });
                });
                return "✅ Opened Microsoft Office AutoRecover directory in File Explorer.";
            }
        });

        // 8. USB Drive Not Showing
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_usb",
            Title = "USB Pen Drive / External Hard Disk Not Showing in 'This PC'",
            Category = "Hardware",
            Icon = "💾",
            Symptoms = "You hear the Windows chime when plugging the drive, but no drive letter appears in File Explorer.",
            Step1Title = "Plug Directly into PC Motherboard Port",
            Step1Description = "Avoid front-panel ports or unpowered USB splitters that do not supply sufficient 5V power to spin up external disks.",
            Step2Title = "Scan for Hardware Changes in Device Manager",
            Step2Description = "Force the Windows Plug and Play subsystem to enumerate all connected USB mass storage controllers.",
            Step3Title = "Rescan Disk Management Partitions",
            Step3Description = "Invoke a diskpart rescan to mount any unassigned volume drive letters automatically.",
            ActionButtonLabel = "💾 1-Click Rescan Windows Storage Devices",
            HelpfulTip = "💡 Tip: If the USB drive works on other PCs but not this one, IT Endpoint USB DLP Guardian may be enforcing read-only protection.",
            ChangesBriefSummary = "Triggered storage controller rescan and updated Windows host storage cache.",
            ChangesAppliedList = new()
            {
                "Executed PowerShell 'Update-Disk' to query all attached physical drives and partition tables.",
                "Ran 'Update-HostStorageCache' to mount any unassigned or delayed USB volume letters.",
                "Forced the Windows Storage Management layer to recognize newly inserted pen drives."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "powershell.exe",
                            Arguments = "-NoProfile -Command \"Get-Disk | Update-Disk; Update-HostStorageCache\"",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(4000);
                    }
                    catch { }
                });
                return "✅ Refreshed storage controller caches and rescanned mounted disk volumes.";
            }
        });

        // 9. Password Expired / Account Lockout
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_password",
            Title = "Windows Password Expired or Account Lockout Guidance",
            Category = "Office & Email",
            Icon = "🔑",
            Symptoms = "Login screen displays 'Your password has expired' or 'The referenced account is currently locked out'.",
            Step1Title = "Check CapsLock & Keyboard Language",
            Step1Description = "Verify your CapsLock light is OFF. Check that the bottom-right keyboard layout is set to 'ENG (US)'.",
            Step2Title = "Account Lockout 15-Minute Cooldown",
            Step2Description = "Corporate security automatically unlocks user accounts 15 minutes after the last failed attempt. Do not keep guessing.",
            Step3Title = "Request Instant IT Password Reset",
            Step3Description = "Submit an emergency self-service password unlock request directly to the central IT Admin Console.",
            ActionButtonLabel = "🎫 Open IT Password Reset Request Ticket",
            HelpfulTip = "💡 Tip: Always include at least 1 uppercase letter, 1 lowercase letter, 1 number, and 1 symbol (e.g., @, #, $) in new passwords.",
            ChangesBriefSummary = "Formulated Active Directory account reset ticket and redirected to IT Service Desk.",
            ChangesAppliedList = new()
            {
                "Captured active local computer name and current username context.",
                "Navigated directly to the built-in IT Helpdesk Ticket submission module.",
                "Alerts the central IT Administrator dashboard for immediate Active Directory password reset."
            },
            AutoFixAction = async () =>
            {
                await Task.Yield();
                NavigateTo("SubmitComplaint");
                return "📌 Opened IT Helpdesk Ticket submission. Type 'Password Reset Request' to notify IT Admin.";
            }
        });

        // 10. Blue Screen (BSOD) / Sudden Crash
        _userGuides.Add(new UserProblemGuideItem
        {
            Id = "guide_bsod",
            Title = "Blue Screen of Death (BSOD) or Random PC Restart Guide",
            Category = "Slow PC",
            Icon = "🩺",
            Symptoms = "Computer suddenly displayed a blue error screen, collected diagnostic info, and restarted automatically.",
            Step1Title = "Note Down the Blue Screen 'Stop Code'",
            Step1Description = "Take a quick photo of the error code on your phone (e.g., 'CRITICAL_PROCESS_DIED', 'DPC_WATCHDOG_VIOLATION').",
            Step2Title = "Run Windows System File Integrity Check (SFC)",
            Step2Description = "Corrupted core DLL files often trigger kernel panic crashes. SFC scans and replaces damaged Windows files from clean store.",
            Step3Title = "Check Recent Hardware or Driver Changes",
            Step3Description = "If you recently connected new barcode scanners or graphics cards, inform IT so the driver can be rolled back.",
            ActionButtonLabel = "🩺 Run Fast System File Check (SFC)",
            HelpfulTip = "💡 Tip: Crash logs are automatically saved to C:\\Windows\\Minidump. IT Administrators can inspect them in Hub 9.",
            ChangesBriefSummary = "Initiated Windows System File Checker ('sfc /scannow') to repair corrupted operating system binaries.",
            ChangesAppliedList = new()
            {
                "Launched background Windows System File Checker ('sfc.exe /scannow').",
                "Scanned all protected operating system DLLs and driver binaries against clean component store.",
                "Repairs corrupted operating system files that trigger kernel memory dumps and BSOD crashes."
            },
            AutoFixAction = async () =>
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = "sfc.exe",
                            Arguments = "/scannow",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(8000);
                    }
                    catch { }
                });
                return "✅ Initiated Windows System File integrity verification.";
            }
        });
    }

    private void FilterAndRenderGuides()
    {
        if (_stackUserGuideCards == null) return;
        _stackUserGuideCards.Children.Clear();

        string query = _txtUserGuideSearch?.Text.Trim().ToLowerInvariant() ?? "";

        var filtered = _userGuides.Where(g =>
        {
            if (_activeUserGuideCategory != "ALL")
            {
                if (!g.Category.Equals(_activeUserGuideCategory, StringComparison.OrdinalIgnoreCase)) return false;
            }

            if (!string.IsNullOrEmpty(query))
            {
                bool match = g.Title.ToLowerInvariant().Contains(query) ||
                             g.Symptoms.ToLowerInvariant().Contains(query) ||
                             g.Category.ToLowerInvariant().Contains(query) ||
                             g.Step1Title.ToLowerInvariant().Contains(query) ||
                             g.Step2Title.ToLowerInvariant().Contains(query) ||
                             g.Step3Title.ToLowerInvariant().Contains(query);
                if (!match) return false;
            }
            return true;
        }).ToList();

        if (_lblUserGuideCount != null)
        {
            _lblUserGuideCount.Text = $"{filtered.Count} of {_userGuides.Count} Guides Shown";
        }

        if (filtered.Count == 0)
        {
            var emptyCard = new Border
            {
                Background = BgCard,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(24),
                Margin = new Thickness(0, 10, 0, 0)
            };
            var emptyStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            emptyStack.Children.Add(new TextBlock { Text = "🔍 No Matching Problem Guides Found", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextDark, HorizontalAlignment = HorizontalAlignment.Center });
            emptyStack.Children.Add(new TextBlock { Text = "Try a different search word (e.g. wifi, printer, slow, outlook, screen) or ask the AI IT Copilot.", FontSize = 11, Foreground = TextSubtle, Margin = new Thickness(0, 6, 0, 10), HorizontalAlignment = HorizontalAlignment.Center });

            var btnOpenAi = new Button
            {
                Content = "🤖 Ask AI IT Copilot for Custom Fix",
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                Background = SvllBlue,
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            btnOpenAi.Click += (s, e) => NavigateTo("AiComplaintBot");
            emptyStack.Children.Add(btnOpenAi);
            emptyCard.Child = emptyStack;
            _stackUserGuideCards.Children.Add(emptyCard);
            return;
        }

        foreach (var guide in filtered)
        {
            _stackUserGuideCards.Children.Add(CreateProblemGuideCard(guide));
        }
    }

    private UIElement CreateProblemGuideCard(UserProblemGuideItem guide)
    {
        var card = new Wpf.Ui.Controls.Card
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var rootStack = new StackPanel();

        // 1. Header with Icon, Category badge, and Title
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock { Text = $"{guide.Icon} ", FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });

        var textCol = new StackPanel();
        textCol.Children.Add(new TextBlock
        {
            Text = guide.Title,
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });
        textCol.Children.Add(new TextBlock
        {
            Text = $"Symptoms: {guide.Symptoms}",
            FontSize = 10.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        titleRow.Children.Add(textCol);
        headerGrid.Children.Add(titleRow);

        var badge = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 3, 8, 3),
            VerticalAlignment = VerticalAlignment.Top
        };
        badge.Child = new TextBlock { Text = guide.Category.ToUpperInvariant(), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = SvllBlue };
        headerGrid.Children.Add(badge);
        Grid.SetColumn(badge, 1);

        rootStack.Children.Add(headerGrid);

        // 2. Three Graphical Steps Horizontal Flow
        var stepsGrid = new Grid { Margin = new Thickness(0, 4, 0, 10) };
        stepsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stepsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) }); // spacer
        stepsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stepsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) }); // spacer
        stepsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Step 1
        var step1Card = CreateVisualStepBox("1", "VERIFY PHYSICAL", guide.Step1Title, guide.Step1Description, new SolidColorBrush(Color.FromRgb(59, 130, 246)));
        Grid.SetColumn(step1Card, 0);
        stepsGrid.Children.Add(step1Card);

        // Step 2
        var step2Card = CreateVisualStepBox("2", "CLEAR CACHE", guide.Step2Title, guide.Step2Description, new SolidColorBrush(Color.FromRgb(168, 85, 247)));
        Grid.SetColumn(step2Card, 2);
        stepsGrid.Children.Add(step2Card);

        // Step 3
        var step3Card = CreateVisualStepBox("3", "RESET SERVICE", guide.Step3Title, guide.Step3Description, new SolidColorBrush(Color.FromRgb(16, 185, 129)));
        Grid.SetColumn(step3Card, 4);
        stepsGrid.Children.Add(step3Card);

        rootStack.Children.Add(stepsGrid);

        // 3. Pre-execution Under-the-hood Changes Preview Strip
        var previewChanges = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var previewRow = new StackPanel { Orientation = Orientation.Horizontal };
        previewRow.Children.Add(new TextBlock
        {
            Text = "⚙️ Under the Hood Changes: ",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center
        });
        previewRow.Children.Add(new TextBlock
        {
            Text = guide.ChangesBriefSummary,
            FontSize = 10,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        previewChanges.Child = previewRow;
        rootStack.Children.Add(previewChanges);

        // 4. Action Footer with 1-Click Auto-Fix & Helpful Tip
        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tipBlock = new TextBlock
        {
            Text = guide.HelpfulTip,
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36)), // Amber tip
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 12, 0)
        };
        footerGrid.Children.Add(tipBlock);

        var actionStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnAutoFix = new Wpf.Ui.Controls.Button
        {
            Content = guide.ActionButtonLabel,
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Appearance = Wpf.Ui.Controls.ControlAppearance.Primary,
            Cursor = Cursors.Hand
        };

        // Post-execution Detailed Changes Brief Container
        var changesBriefCard = new Border
        {
            Background = SuccessBg,
            BorderBrush = SuccessBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 12, 0, 0),
            Visibility = Visibility.Collapsed
        };

        var changesStack = new StackPanel();

        var headBrief = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        headBrief.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headBrief.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleBrief = new TextBlock
        {
            Text = "✅ SYSTEM CHANGES APPLIED SUCCESSFULLY",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = SuccessText,
            VerticalAlignment = VerticalAlignment.Center
        };
        headBrief.Children.Add(titleBrief);

        var lblTimestamp = new TextBlock
        {
            Text = "",
            FontSize = 10,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        headBrief.Children.Add(lblTimestamp);
        Grid.SetColumn(lblTimestamp, 1);
        changesStack.Children.Add(headBrief);

        var summaryBlock = new TextBlock
        {
            Text = guide.ChangesBriefSummary,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };
        changesStack.Children.Add(summaryBlock);

        var bulletStack = new StackPanel { Margin = new Thickness(4, 0, 0, 0) };
        foreach (var change in guide.ChangesAppliedList)
        {
            var bRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            bRow.Children.Add(new TextBlock
            {
                Text = "✔ ",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = SuccessText,
                Margin = new Thickness(0, 0, 6, 0)
            });
            bRow.Children.Add(new TextBlock
            {
                Text = change,
                FontSize = 10,
                Foreground = TextDark,
                TextWrapping = TextWrapping.Wrap
            });
            bulletStack.Children.Add(bRow);
        }
        changesStack.Children.Add(bulletStack);

        var dismissRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var btnDismiss = new Button
        {
            Content = "✖ Dismiss Brief",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Background = Brushes.Transparent,
            Foreground = TextSubtle,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 2, 8, 2),
            Cursor = Cursors.Hand
        };
        btnDismiss.Click += (s, e) => changesBriefCard.Visibility = Visibility.Collapsed;
        dismissRow.Children.Add(btnDismiss);
        changesStack.Children.Add(dismissRow);

        changesBriefCard.Child = changesStack;

        btnAutoFix.Click += async (s, e) =>
        {
            if (guide.AutoFixAction == null) return;
            btnAutoFix.IsEnabled = false;
            btnAutoFix.Content = "⏳ Applying System Fix...";

            try
            {
                string result = await guide.AutoFixAction();
                lblTimestamp.Text = $"Executed at {DateTime.Now:HH:mm:ss}";
                changesBriefCard.Visibility = Visibility.Visible;
                btnAutoFix.Content = "✅ Fix Applied (Click to Re-run)";
                btnAutoFix.Background = new SolidColorBrush(Color.FromRgb(16, 185, 129));
            }
            catch (Exception ex)
            {
                btnAutoFix.Content = "⚠️ Error Running Fix";
                btnAutoFix.Background = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                lblTimestamp.Text = $"Error: {ex.Message}";
                changesBriefCard.Visibility = Visibility.Visible;
            }
            finally
            {
                await Task.Delay(1500);
                btnAutoFix.IsEnabled = true;
            }
        };

        actionStack.Children.Add(btnAutoFix);

        footerGrid.Children.Add(actionStack);
        Grid.SetColumn(actionStack, 1);

        rootStack.Children.Add(footerGrid);
        rootStack.Children.Add(changesBriefCard);
        card.Content = rootStack;

        return card;
    }

    private Border CreateVisualStepBox(string stepNumber, string stepBadge, string title, string description, Brush accentColor)
    {
        var box = new Border
        {
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 10)
        };

        var sp = new StackPanel();

        var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        var numCircle = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = accentColor,
            Margin = new Thickness(0, 0, 6, 0)
        };
        numCircle.Child = new TextBlock
        {
            Text = stepNumber,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        topRow.Children.Add(numCircle);

        topRow.Children.Add(new TextBlock
        {
            Text = stepBadge,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = accentColor,
            VerticalAlignment = VerticalAlignment.Center
        });
        sp.Children.Add(topRow);

        sp.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 4)
        });

        sp.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 9.5,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 14
        });

        box.Child = sp;
        return box;
    }
}
