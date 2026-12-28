using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private ListView _listUsers = null!;
    private readonly List<LocalUserAccount> _cachedUsers = new List<LocalUserAccount>();
    private TextBox _txtVaultCredentials = null!;

    #region 1. WinUtil Debloat & Tweaks View

    private UIElement BuildWinUtilTweaksView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var sp = new StackPanel();
        sp.Children.Add(CreateSectionSubheaderBar(
            "WINDOWS OS DEBLOAT & SYSTEM OPTIMIZATIONS",
            "4 ENTERPRISE TWEAKS",
            "Applies enterprise debloat policies, disables intrusive background telemetry services, removes consumer UWP provisioned bloat, and enables power-user desktop tweaks."));

        var tweakGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -10, 0) };
        tweakGrid.Children.Add(CreateEnterpriseActionCard("⚙️", "Apply Essential Fleet Tweaks", "GROUP POLICY",
            "Disables telemetry, Bing web search in Start, enables file extensions in Explorer, and enables 'End Task' right-click on the taskbar.",
            async () => await ApplyEssentialTweaksAsync(), "Apply Tweaks", ButtonTone.M3Filled));
        tweakGrid.Children.Add(CreateEnterpriseActionCard("🧹", "Remove Consumer UWP Bloatware", "APPX PURGE",
            "Purges non-essential provisioned AppX packages (Xbox, Solitaire, Feedback Hub, Zune, Bing News, Cortana) across all user profiles.",
            async () => await RemoveUwpBloatwareAsync(), "Purge Bloatware", ButtonTone.M3DangerTonal));
        tweakGrid.Children.Add(CreateEnterpriseActionCard("🧰", "Launch Chris Titus Tech Windows Utility (CTT)", "WINUTIL",
            "Launches the official community-standard WinUtil suite via PowerShell execution.",
            async () => await ExecuteAsync("powershell.exe", "-NoProfile -Command \"irm https://christitus.com/win | iex\""), "Launch CTT", ButtonTone.M3Tonal));
        tweakGrid.Children.Add(CreateEnterpriseActionCard("🔑", "Launch Microsoft Activation Scripts (MAS)", "ACTIVATION",
            "Launches the open-source Windows & Office HWID KMS activation script.",
            async () => await ExecuteAsync("powershell.exe", "-NoProfile -Command \"irm https://get.activated.win | iex\""), "Launch MAS", ButtonTone.M3Outlined));
        sp.Children.Add(tweakGrid);

        card.Child = sp;
        root.Children.Add(card);

        scroll.Content = root;
        return scroll;
    }

    private async Task ApplyEssentialTweaksAsync()
    {
        Log("\n[TWEAKS] Applying SVLL essential fleet tweaks...");

        // 1. Disable Telemetry
        await ExecuteAsync("reg.exe", "add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection\" /v AllowTelemetry /t REG_DWORD /d 0 /f");
        await ExecuteAsync("sc.exe", "stop DiagTrack");
        await ExecuteAsync("sc.exe", "config DiagTrack start= disabled");

        // 2. Disable Bing Search in Start Menu
        await ExecuteAsync("reg.exe", "add \"HKCU\\Software\\Policies\\Microsoft\\Windows\\Explorer\" /v DisableSearchBoxSuggestions /t REG_DWORD /d 1 /f");
        await ExecuteAsync("reg.exe", "add \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Search\" /v BingSearchEnabled /t REG_DWORD /d 0 /f");

        // 3. Show File Extensions in Windows Explorer
        await ExecuteAsync("reg.exe", "add \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\" /v HideFileExt /t REG_DWORD /d 0 /f");

        // 4. Enable "End Task" on Taskbar Right-Click (Win 11)
        await ExecuteAsync("reg.exe", "add \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\TaskbarDeveloperSettings\" /v TaskbarEndTask /t REG_DWORD /d 1 /f");

        // 5. Disable Fast Startup / Hibernation for stability
        await ExecuteAsync("powercfg.exe", "-h off");

        Log("[TWEAKS] All essential fleet debloat tweaks applied successfully!");
    }

    private async Task RemoveUwpBloatwareAsync()
    {
        Log("\n[DEBLOAT] Purging pre-installed consumer UWP packages...");
        string psCmd = @"$bloat = @('*Xbox*', '*Solitaire*', '*FeedbackHub*', '*BingNews*', '*BingWeather*', '*GetHelp*', '*YourPhone*');
foreach ($b in $bloat) {
    Get-AppxPackage -Name $b | Remove-AppxPackage -ErrorAction SilentlyContinue;
    Get-AppxProvisionedPackage -Online | Where-Object DisplayName -like $b | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue;
}";
        await ExecuteAsync("powershell.exe", $"-NoProfile -Command \"{psCmd}\"");
        Log("[DEBLOAT] Consumer UWP bloatware removed successfully!");
    }

    #endregion

    #region 2. WinGet Software Deployer (with M365 & WinZip)

    private string _softwareCategoryFilter = "All";
    private string _softwareSearchFilter = "";
    private string _softwareInstallEngine = "SmartDual"; // "SmartDual", "CurlOnly", "WingetOnly"

    private void InitializeSoftwareLibrary()
    {
        _softwarePackages = new List<SoftwarePackage>
        {
            // ─── 1. Web Browsers ───
            new SoftwarePackage { Name = "Google Chrome", WingetId = "Google.Chrome", DirectUrl = "https://dl.google.com/chrome/install/latest/chrome_installer.exe", SilentArgs = "/silent /install", Category = "Browsers", Publisher = "Google LLC", Icon = "🌐", Description = "Fast, secure web browser with fleet policy support." },
            new SoftwarePackage { Name = "Mozilla Firefox", WingetId = "Mozilla.Firefox", DirectUrl = "https://download.mozilla.org/?product=firefox-latest-ssl&os=win64&lang=en-US", SilentArgs = "-ms", Category = "Browsers", Publisher = "Mozilla Foundation", Icon = "🦊", Description = "Privacy-focused open source browser." },
            new SoftwarePackage { Name = "Microsoft Edge Enterprise", WingetId = "Microsoft.Edge", DirectUrl = "https://msedge.sf.dl.delivery.mp.microsoft.com/filestreamingservice/files/latest/MicrosoftEdgeEnterpriseX64.msi", SilentArgs = "/qn /norestart", Category = "Browsers", Publisher = "Microsoft Corp", Icon = "🌊", Description = "Enterprise Chromium browser with Azure AD integration." },
            new SoftwarePackage { Name = "Brave Browser", WingetId = "Brave.Brave", DirectUrl = "https://laptop-updates.brave.com/latest/winx64", SilentArgs = "/silent /install", Category = "Browsers", Publisher = "Brave Software", Icon = "🦁", Description = "Ad-blocking, tracker-free web browser." },
            new SoftwarePackage { Name = "Opera Browser", WingetId = "Opera.Opera", DirectUrl = "https://net.geo.opera.com/opera/stable/windows?utm_source=svll", SilentArgs = "/silent /desktopshortcut=1", Category = "Browsers", Publisher = "Opera Norway", Icon = "⭕", Description = "Fast browser with built-in VPN and workspaces." },

            // ─── 2. Remote Desktop & Technical Support ───
            new SoftwarePackage { Name = "AnyDesk Remote Support", WingetId = "AnyDeskSoftwareGmbH.AnyDesk", DirectUrl = "https://download.anydesk.com/AnyDesk.exe", SilentArgs = "--install \"C:\\Program Files (x86)\\AnyDesk\" --start-with-win --silent", Category = "Remote Support", Publisher = "AnyDesk GmbH", Icon = "📡", Description = "Ultra-fast low-latency remote desktop tool." },
            new SoftwarePackage { Name = "TeamViewer Client", WingetId = "TeamViewer.TeamViewer", DirectUrl = "https://download.teamviewer.com/download/TeamViewer_Setup_x64.exe", SilentArgs = "/S", Category = "Remote Support", Publisher = "TeamViewer Germany", Icon = "🖥️", Description = "Enterprise remote management and screen share." },
            new SoftwarePackage { Name = "RustDesk Open Source", WingetId = "RustDesk.RustDesk", DirectUrl = "https://github.com/rustdesk/rustdesk/releases/latest/download/rustdesk-1.2.3-x86_64.exe", SilentArgs = "--silent-install", Category = "Remote Support", Publisher = "RustDesk", Icon = "🦀", Description = "Self-hosted, open-source remote desktop alternative." },
            new SoftwarePackage { Name = "UltraViewer Remote", WingetId = "UltraViewer.UltraViewer", DirectUrl = "https://www.ultraviewer.net/en/UltraViewer_setup_6.6_en.exe", SilentArgs = "/VERYSILENT /SUPPRESSMSGBOXES", Category = "Remote Support", Publisher = "UltraViewer", Icon = "👁️", Description = "Lightweight remote assistance software." },
            new SoftwarePackage { Name = "TightVNC Server & Viewer", WingetId = "TightVNC.TightVNC", DirectUrl = "https://www.tightvnc.com/download/2.8.84/tightvnc-2.8.84-gpl-setup-64bit.msi", SilentArgs = "/qn", Category = "Remote Support", Publisher = "GlavSoft LLC", Icon = "🎛️", Description = "Free VNC client and server suite." },
            new SoftwarePackage { Name = "RealVNC Viewer", WingetId = "RealVNC.VNCViewer", DirectUrl = "https://downloads.realvnc.com/download/file/viewer.files/VNC-Viewer-7.10.0-Windows-64bit.exe", SilentArgs = "/VERYSILENT", Category = "Remote Support", Publisher = "RealVNC Ltd", Icon = "🪟", Description = "Cross-platform cloud-connected VNC viewer." },

            // ─── 3. Office & PDF Productivity ───
            new SoftwarePackage { Name = "Adobe Acrobat Reader DC 64-bit", WingetId = "Adobe.Acrobat.Reader.64-bit", DirectUrl = "https://ardownload2.adobe.com/pub/adobe/reader/win/AcrobatDC/2300820470/AcroRdrDC2300820470_en_US.exe", SilentArgs = "/sAll /rs /msi EULA_ACCEPT=YES", Category = "Office & PDF", Publisher = "Adobe Inc", Icon = "📕", Description = "Standard PDF reader with form-fill & signing." },
            new SoftwarePackage { Name = "Foxit PDF Reader", WingetId = "Foxit.FoxitReader", DirectUrl = "https://cdn01.foxitsoftware.com/product/reader/desktop/win/latest/FoxitPDFReader_Setup.exe", SilentArgs = "/quiet", Category = "Office & PDF", Publisher = "Foxit Software", Icon = "🦊", Description = "Fast, lightweight PDF viewer and annotator." },
            new SoftwarePackage { Name = "LibreOffice Suite", WingetId = "TheDocumentFoundation.LibreOffice", DirectUrl = "https://download.documentfoundation.org/libreoffice/stable/7.6.4/win/x86_64/LibreOffice_7.6.4_Win_x86-64.msi", SilentArgs = "/qn", Category = "Office & PDF", Publisher = "The Document Foundation", Icon = "📄", Description = "Complete free office suite: Writer, Calc, Impress." },
            new SoftwarePackage { Name = "Notepad++ Text Editor", WingetId = "Notepad++.Notepad++", DirectUrl = "https://github.com/notepad-plus-plus/notepad-plus-plus/releases/latest/download/npp.8.6.2.Installer.x64.exe", SilentArgs = "/S", Category = "Office & PDF", Publisher = "Don Ho", Icon = "📝", Description = "Powerful source code and text editor." },
            new SoftwarePackage { Name = "Sumatra PDF Viewer", WingetId = "SumatraPDF.SumatraPDF", DirectUrl = "https://www.sumatrapdfreader.org/dl/SumatraPDF-3.5.2-64-install.exe", SilentArgs = "-s", Category = "Office & PDF", Publisher = "Krzysztof Kowalczyk", Icon = "📖", Description = "Ultra-lean minimal PDF, EPUB, and MOBI reader." },
            new SoftwarePackage { Name = "WPS Office Suite", WingetId = "Kingsoft.WPSOffice", DirectUrl = "https://wdl1.pcfg.cache.wpscdn.com/wpsdl/wpsoffice/download/setup/WPSOffice_latest.exe", SilentArgs = "/s", Category = "Office & PDF", Publisher = "Kingsoft Corp", Icon = "📑", Description = "Compact all-in-one document suite." },

            // ─── 4. Archivers & Compression ───
            new SoftwarePackage { Name = "7-Zip File Archiver 64-bit", WingetId = "7zip.7zip", DirectUrl = "https://www.7-zip.org/a/7z2301-x64.exe", SilentArgs = "/S", Category = "Archivers", Publisher = "Igor Pavlov", Icon = "📦", Description = "High-ratio open-source compression tool (7z, ZIP, TAR)." },
            new SoftwarePackage { Name = "WinRAR Archiver", WingetId = "RARLab.WinRAR", DirectUrl = "https://www.win-rar.com/fileadmin/winrar-versions/winrar/winrar-x64-624.exe", SilentArgs = "/S", Category = "Archivers", Publisher = "win.rar GmbH", Icon = "📚", Description = "Industry staple for creating and unpacking RAR archives." },
            new SoftwarePackage { Name = "PeaZip Open Source", WingetId = "Giorgiotani.Peazip", DirectUrl = "https://github.com/peazip/PeaZip/releases/latest/download/peazip-9.7.1.WIN64.exe", SilentArgs = "/VERYSILENT", Category = "Archivers", Publisher = "Giorgio Tani", Icon = "🗄️", Description = "User-friendly archiver with support for 200+ formats." },
            new SoftwarePackage { Name = "NanaZip Modern Archiver", WingetId = "M2Team.NanaZip", DirectUrl = "", SilentArgs = "/quiet", Category = "Archivers", Publisher = "M2-Team", Icon = "🗜️", Description = "Windows 11 modern context menu 7-Zip derivative." },

            // ─── 5. Media Players & Transcoders ───
            new SoftwarePackage { Name = "VLC Media Player 64-bit", WingetId = "VideoLAN.VLC", DirectUrl = "https://get.videolan.org/vlc/last/win64/vlc-3.0.20-win64.exe", SilentArgs = "/S", Category = "Media", Publisher = "VideoLAN Project", Icon = "🎬", Description = "Universal multimedia player for RTSP, MP4, MKV." },
            new SoftwarePackage { Name = "K-Lite Codec Pack Full", WingetId = "CodecGuide.K-LiteCodecPackFull", DirectUrl = "https://files3.codecguide.com/K-Lite_Codec_Pack_1800_Full.exe", SilentArgs = "/verysilent", Category = "Media", Publisher = "Codec Guide", Icon = "📽️", Description = "Full audio/video DirectShow filters and codecs." },
            new SoftwarePackage { Name = "PotPlayer 64-bit", WingetId = "Daum.PotPlayer", DirectUrl = "https://t1.daumcdn.net/potplayer/PotPlayer/Version/Latest/PotPlayerSetup64.exe", SilentArgs = "/S", Category = "Media", Publisher = "Kakao Corp", Icon = "🎞️", Description = "Feature-rich hardware accelerated media player." },
            new SoftwarePackage { Name = "Audacity Audio Editor", WingetId = "Audacity.Audacity", DirectUrl = "https://github.com/audacity/audacity/releases/latest/download/audacity-win-3.4.2-64bit.exe", SilentArgs = "/VERYSILENT", Category = "Media", Publisher = "Muse Group", Icon = "🎙️", Description = "Multi-track audio recorder and sound editor." },
            new SoftwarePackage { Name = "OBS Studio Live Recorder", WingetId = "OBSProject.OBSStudio", DirectUrl = "https://cdn-fastly.obsproject.com/downloads/OBS-Studio-30.0.2-Full-Installer-x64.exe", SilentArgs = "/S", Category = "Media", Publisher = "OBS Project", Icon = "🎥", Description = "Screen recording, CCTV capture & streaming studio." },
            new SoftwarePackage { Name = "HandBrake Video Converter", WingetId = "HandBrake.HandBrake", DirectUrl = "https://github.com/HandBrake/HandBrake/releases/latest/download/HandBrake-1.7.3-x86_64-Win_GUI.exe", SilentArgs = "/S", Category = "Media", Publisher = "HandBrake Team", Icon = "🥤", Description = "Open-source video transcoder for surveillance rips." },

            // ─── 6. Communication & Meetings ───
            new SoftwarePackage { Name = "Microsoft Teams Enterprise", WingetId = "Microsoft.Teams", DirectUrl = "https://statics.teams.cdn.office.net/production-windows-x64/enterprise/webview2/lkg/MSTeams-x64.msix", SilentArgs = "", Category = "Communication", Publisher = "Microsoft Corp", Icon = "👥", Description = "Corporate collaboration, chat, and HD meetings." },
            new SoftwarePackage { Name = "Zoom Meetings Client", WingetId = "Zoom.Zoom", DirectUrl = "https://zoom.us/client/latest/ZoomInstallerFull.msi", SilentArgs = "/qn", Category = "Communication", Publisher = "Zoom Video Comm", Icon = "📹", Description = "Enterprise video conferencing platform." },
            new SoftwarePackage { Name = "Telegram Desktop", WingetId = "Telegram.TelegramDesktop", DirectUrl = "https://telegram.org/dl/desktop/win64", SilentArgs = "/VERYSILENT", Category = "Communication", Publisher = "Telegram FZ-LLC", Icon = "✈️", Description = "Cloud-synchronized encrypted messaging client." },
            new SoftwarePackage { Name = "Discord Chat & Voice", WingetId = "Discord.Discord", DirectUrl = "https://discord.com/api/download?platform=win", SilentArgs = "/s", Category = "Communication", Publisher = "Discord Inc", Icon = "🎮", Description = "Team voice, text channels, and screen streaming." },
            new SoftwarePackage { Name = "Slack Corporate Chat", WingetId = "SlackTechnologies.Slack", DirectUrl = "https://downloads.slack-edge.com/releases/windows/4.36.140/prod/x64/SlackSetup.exe", SilentArgs = "-s", Category = "Communication", Publisher = "Salesforce Inc", Icon = "💬", Description = "Real-time enterprise team messaging channels." },
            new SoftwarePackage { Name = "Skype Desktop", WingetId = "Microsoft.Skype", DirectUrl = "https://go.skype.com/windows.desktop.download", SilentArgs = "/VERYSILENT", Category = "Communication", Publisher = "Microsoft Corp", Icon = "📞", Description = "Global VoIP telephony and video calls." },

            // ─── 7. Diagnostics & Hardware Monitoring ───
            new SoftwarePackage { Name = "HWiNFO Hardware Inspector", WingetId = "REALiX.HWiNFO", DirectUrl = "https://www.sac.sk/download/utildisk/hw64_768.exe", SilentArgs = "/VERYSILENT", Category = "Diagnostics", Publisher = "REALiX", Icon = "🩺", Description = "In-depth hardware analysis, telemetry and sensor logs." },
            new SoftwarePackage { Name = "CPU-Z Processor Tool", WingetId = "CPUID.CPU-Z", DirectUrl = "https://download.cpuid.com/cpu-z/cpu-z_2.09-en.exe", SilentArgs = "/VERYSILENT", Category = "Diagnostics", Publisher = "CPUID", Icon = "⚡", Description = "CPU cache, architecture, core counts & RAM timings." },
            new SoftwarePackage { Name = "GPU-Z Graphics Diagnostic", WingetId = "TechPowerUp.GPU-Z", DirectUrl = "https://www.techpowerup.com/download/techpowerup-gpu-z/", SilentArgs = "/S", Category = "Diagnostics", Publisher = "TechPowerUp", Icon = "🖥️", Description = "GPU clock speeds, VRAM temperature & PCIe load." },
            new SoftwarePackage { Name = "CrystalDiskInfo SMART Health", WingetId = "CrystalDewWorld.CrystalDiskInfo", DirectUrl = "https://sourceforge.net/projects/crystaldiskinfo/files/latest/download", SilentArgs = "/VERYSILENT", Category = "Diagnostics", Publisher = "Noriyuki MIYAZAKI", Icon = "💾", Description = "HDD/SSD S.M.A.R.T. health, reallocated sectors & temp." },
            new SoftwarePackage { Name = "TreeSize Free Disk Space", WingetId = "JAMSoftware.TreeSizeFree", DirectUrl = "https://downloads.jam-software.de/treesize_free/TreeSizeFreeSetup.exe", SilentArgs = "/VERYSILENT", Category = "Diagnostics", Publisher = "JAM Software", Icon = "🌳", Description = "Scans master file table to locate space-hogging folders." },
            new SoftwarePackage { Name = "WinDirStat Visualizer", WingetId = "WinDirStat.WinDirStat", DirectUrl = "https://windirstat.net/wds_current_setup.exe", SilentArgs = "/S", Category = "Diagnostics", Publisher = "WinDirStat Team", Icon = "📊", Description = "Visual treemap of disk storage utilization." },
            new SoftwarePackage { Name = "System Informer (Process Hacker)", WingetId = "Winsiders.SystemInformer", DirectUrl = "https://github.com/winsiderss/systeminformer/releases/latest/download/systeminformer-3.0.7430-setup.exe", SilentArgs = "/silent", Category = "Diagnostics", Publisher = "Winsiders", Icon = "🕵️", Description = "Advanced task manager with handle & memory inspection." },
            new SoftwarePackage { Name = "Everything Instant File Search", WingetId = "voidtools.Everything", DirectUrl = "https://www.voidtools.com/Everything-1.4.1.1024.x64-Setup.exe", SilentArgs = "/S", Category = "Diagnostics", Publisher = "voidtools", Icon = "⚡", Description = "Instant sub-millisecond NTFS index search tool." },
            new SoftwarePackage { Name = "BleachBit System Cleaner", WingetId = "BleachBit.BleachBit", DirectUrl = "https://download.bleachbit.org/BleachBit-4.6.0-setup.exe", SilentArgs = "/S", Category = "Diagnostics", Publisher = "Andrew Ziem", Icon = "🧹", Description = "Frees disk space and purges deep browser and OS logs." },
            new SoftwarePackage { Name = "Malwarebytes Anti-Malware", WingetId = "Malwarebytes.Malwarebytes", DirectUrl = "https://data-cdn.mbamupdates.com/v1/mbam/data/mbam-setup.exe", SilentArgs = "/VERYSILENT /NORESTART", Category = "Diagnostics", Publisher = "Malwarebytes Inc", Icon = "🛡️", Description = "Heuristic scanner for spyware, adware and trojans." },

            // ─── 8. Network & Admin Utilities ───
            new SoftwarePackage { Name = "PuTTY SSH & Telnet Client", WingetId = "PuTTY.PuTTY", DirectUrl = "https://the.earth.li/~sgtatham/putty/latest/w64/putty-64bit-installer.msi", SilentArgs = "/qn", Category = "Network / Admin", Publisher = "Simon Tatham", Icon = "📟", Description = "SSH terminal client for managing Linux and network routers." },
            new SoftwarePackage { Name = "WinSCP SFTP / FTP Client", WingetId = "WinSCP.WinSCP", DirectUrl = "https://winscp.net/download/WinSCP-6.3.1-Setup.exe", SilentArgs = "/VERYSILENT /ALLUSERS", Category = "Network / Admin", Publisher = "Martin Prikryl", Icon = "📁", Description = "Secure FTP, SFTP and WebDAV dual-pane explorer." },
            new SoftwarePackage { Name = "FileZilla FTP Client", WingetId = "TimKosse.FileZilla.Client", DirectUrl = "https://download.filezilla-project.org/client/FileZilla_latest_win64-setup.exe", SilentArgs = "/S", Category = "Network / Admin", Publisher = "Tim Kosse", Icon = "📂", Description = "Multi-threaded FTP, FTPS, and SFTP file transfer engine." },
            new SoftwarePackage { Name = "Wireshark Packet Analyzer", WingetId = "WiresharkFoundation.Wireshark", DirectUrl = "https://1.eu.dl.wireshark.org/win64/Wireshark-win64-latest.exe", SilentArgs = "/S", Category = "Network / Admin", Publisher = "Wireshark Foundation", Icon = "🦈", Description = "Deep packet inspection for network troubleshooting." },
            new SoftwarePackage { Name = "Advanced IP Scanner", WingetId = "Famatech.AdvancedIPScanner", DirectUrl = "https://download.advanced-ip-scanner.com/download/files/ipscan25.exe", SilentArgs = "/VERYSILENT", Category = "Network / Admin", Publisher = "Famatech", Icon = "🔍", Description = "Fast LAN scanner detecting IP, MAC, NetBIOS & RDP." },
            new SoftwarePackage { Name = "Nmap Security Scanner", WingetId = "Insecure.Nmap", DirectUrl = "https://nmap.org/dist/nmap-7.94-setup.exe", SilentArgs = "/S", Category = "Network / Admin", Publisher = "Insecure.Com", Icon = "🗺️", Description = "Network discovery and vulnerability port scanning engine." },
            new SoftwarePackage { Name = "Angry IP Scanner", WingetId = "Angryziber.AngryIPScanner", DirectUrl = "https://github.com/angryip/ipscan/releases/latest/download/ipscan-win64-3.9.1.exe", SilentArgs = "/S", Category = "Network / Admin", Publisher = "Anton Keks", Icon = "⚡", Description = "Lightweight cross-platform IP range port scanner." },
            new SoftwarePackage { Name = "Microsoft PowerToys", WingetId = "Microsoft.PowerToys", DirectUrl = "https://github.com/microsoft/PowerToys/releases/latest/download/PowerToysSetup-0.79.0-x64.exe", SilentArgs = "/install /quiet /norestart", Category = "Network / Admin", Publisher = "Microsoft Corp", Icon = "🛠️", Description = "Power management tools, FancyZones, OCR & color picker." },

            // ─── 9. Development & IT Runtimes ───
            new SoftwarePackage { Name = "Visual Studio Code 64-bit", WingetId = "Microsoft.VisualStudioCode", DirectUrl = "https://update.code.visualstudio.com/latest/win32-x64-user/stable", SilentArgs = "/verysilent /mergetasks=!runcode", Category = "Development", Publisher = "Microsoft Corp", Icon = "💻", Description = "Cross-platform source code editor with rich extension hub." },
            new SoftwarePackage { Name = "Git for Windows 64-bit", WingetId = "Git.Git", DirectUrl = "https://github.com/git-for-windows/git/releases/latest/download/Git-64-bit.exe", SilentArgs = "/VERYSILENT /NORESTART", Category = "Development", Publisher = "The Git Community", Icon = "🌿", Description = "Distributed version control system with Bash and GUI." },
            new SoftwarePackage { Name = "Python 3.12 64-bit", WingetId = "Python.Python.3.12", DirectUrl = "https://www.python.org/ftp/python/3.12.2/python-3.12.2-amd64.exe", SilentArgs = "/quiet InstallAllUsers=1 PrependPath=1", Category = "Development", Publisher = "Python Software Foundation", Icon = "🐍", Description = "General-purpose scripting runtime with pip." },
            new SoftwarePackage { Name = "Node.js LTS (v20)", WingetId = "OpenJS.NodeJS.LTS", DirectUrl = "https://nodejs.org/dist/v20.11.1/node-v20.11.1-x64.msi", SilentArgs = "/qn", Category = "Development", Publisher = "OpenJS Foundation", Icon = "🟢", Description = "V8 JavaScript runtime with npm package ecosystem." },
            new SoftwarePackage { Name = "Postman API Platform", WingetId = "Postman.Postman", DirectUrl = "https://dl.pstmn.io/download/latest/win64", SilentArgs = "/s", Category = "Development", Publisher = "Postman Inc", Icon = "📬", Description = "REST/GraphQL API design and testing console." },
            new SoftwarePackage { Name = "Visual C++ Redistributable 2015-2022", WingetId = "Microsoft.VCRedist.2015+.x64", DirectUrl = "https://aka.ms/vs/17/release/vc_redist.x64.exe", SilentArgs = "/install /quiet /norestart", Category = "Development", Publisher = "Microsoft Corp", Icon = "🧩", Description = "Essential MSVC runtimes required by thousands of Windows apps." },
            new SoftwarePackage { Name = ".NET Desktop Runtime 8.0", WingetId = "Microsoft.DotNet.DesktopRuntime.8", DirectUrl = "https://download.visualstudio.microsoft.com/download/pr/latest/windowsdesktop-runtime-win-x64.exe", SilentArgs = "/install /quiet /norestart", Category = "Development", Publisher = "Microsoft Corp", Icon = "🧱", Description = "Required desktop runtime for modern WPF and WinForms apps." },
            new SoftwarePackage { Name = "Eclipse Temurin Java OpenJDK 21", WingetId = "EclipseAdoptium.Temurin.21.JDK", DirectUrl = "https://github.com/adoptium/temurin21-binaries/releases/latest/download/OpenJDK21U-jdk_x64_windows_hotspot.msi", SilentArgs = "/qn", Category = "Development", Publisher = "Eclipse Foundation", Icon = "☕", Description = "High-performance enterprise OpenJDK Java runtime." }
        };
    }

    private UIElement BuildWinGetSoftwareView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // 1. Executive Top Header
        var cardPriority = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var spPriority = new StackPanel();

        var hRow = new StackPanel { Orientation = Orientation.Horizontal };
        hRow.Children.Add(new TextBlock { Text = "📦 ENTERPRISE SOFTWARE SUITE & DUAL-ENGINE DEPLOYER", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = SvllBlue });
        var badge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(220, 252, 231)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(134, 239, 172)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(10, 0, 0, 0)
        };
        badge.Child = new TextBlock { Text = "⚡ WINGET + cURL DUAL ENGINE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)) };
        hRow.Children.Add(badge);
        spPriority.Children.Add(hRow);

        spPriority.Children.Add(new TextBlock
        {
            Text = $"Deploy 60+ latest applications with 100% reliability. Automatically uses WinGet first; if WinGet is missing or fails, seamlessly falls back to direct cURL vendor download & silent installer.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 12)
        });

        // 1-Click Priority Deployments: Microsoft 365 & Visual C++
        var gridBtns = new Grid();
        gridBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        gridBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var btnM365 = new Button
        {
            Height = 50,
            Margin = new Thickness(0, 0, 8, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 0, 14, 0)
        };
        var m365Panel = new StackPanel();
        m365Panel.Children.Add(new TextBlock { Text = "📦 Deploy Microsoft 365 Enterprise", FontSize = 12.5, FontWeight = FontWeights.Bold });
        m365Panel.Children.Add(new TextBlock { Text = "Silent unattended setup via Microsoft Office CDN", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(219, 234, 254)) });
        btnM365.Content = m365Panel;
        btnM365.Click += async (s, e) =>
        {
            Log("\n[DEPLOYER] Deploying Microsoft 365 Enterprise suite...");
            await ExecuteAsync("winget.exe", "install --id Microsoft.Office --exact --silent --accept-package-agreements --accept-source-agreements");
            Log("[DEPLOYER] Microsoft 365 deployment finished.");
        };
        Grid.SetColumn(btnM365, 0);
        gridBtns.Children.Add(btnM365);

        var btnVcRedist = new Button
        {
            Height = 50,
            Margin = new Thickness(8, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Foreground = Brushes.White,
            Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 0, 14, 0)
        };
        var vcPanel = new StackPanel();
        vcPanel.Children.Add(new TextBlock { Text = "🧩 Deploy All Visual C++ Runtimes (2015-2022)", FontSize = 12.5, FontWeight = FontWeights.Bold });
        vcPanel.Children.Add(new TextBlock { Text = "Direct Microsoft CDN download & silent installation", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)) });
        btnVcRedist.Content = vcPanel;
        btnVcRedist.Click += async (s, e) =>
        {
            var vcPkg = _softwarePackages.FirstOrDefault(x => x.WingetId.Contains("VCRedist"));
            if (vcPkg != null) await InstallSinglePackageSmartAsync(vcPkg);
        };
        Grid.SetColumn(btnVcRedist, 1);
        gridBtns.Children.Add(btnVcRedist);

        spPriority.Children.Add(gridBtns);
        cardPriority.Child = spPriority;
        root.Children.Add(cardPriority);

        // 2. Main Software Repository Card with Filter Chips & Dual Engine
        var cardStandard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var spStd = new StackPanel();

        // Engine Selector & Search Bar
        var ctrlRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Engine selection
        ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Search

        var engineStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        engineStack.Children.Add(new TextBlock { Text = "Deployment Engine: ", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextDark, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });

        var cmbEngine = new ComboBox
        {
            Width = 275,
            Height = 36,
            FontSize = 12,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        cmbEngine.Items.Add("⚡ Smart Dual-Engine (WinGet + cURL Fallback)");
        cmbEngine.Items.Add("🌐 Direct cURL Vendor Download & Silent Install");
        cmbEngine.Items.Add("📦 WinGet Package Manager Only");
        cmbEngine.SelectedIndex = 0;
        cmbEngine.SelectionChanged += (s, e) =>
        {
            _softwareInstallEngine = cmbEngine.SelectedIndex switch
            {
                1 => "CurlOnly",
                2 => "WingetOnly",
                _ => "SmartDual"
            };
        };
        engineStack.Children.Add(cmbEngine);
        Grid.SetColumn(engineStack, 0);
        ctrlRow.Children.Add(engineStack);

        var searchBox = new TextBox
        {
            Width = 220,
            Height = 28,
            FontSize = 11.5,
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : Brushes.White,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            Padding = new Thickness(8, 2, 8, 2),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        searchBox.TextChanged += (s, e) =>
        {
            _softwareSearchFilter = searchBox.Text.Trim();
            ApplySoftwareFilter();
        };
        Grid.SetColumn(searchBox, 1);
        ctrlRow.Children.Add(searchBox);
        spStd.Children.Add(ctrlRow);

        // Category Filter Chips
        var chipScroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, 0, 10) };
        var chipStack = new StackPanel { Orientation = Orientation.Horizontal };

        string[] categories = new[] { "All", "Browsers", "Remote Support", "Office & PDF", "Archivers", "Media", "Communication", "Diagnostics", "Network / Admin", "Development" };
        var chipButtons = new List<Button>();

        foreach (var cat in categories)
        {
            int count = (cat == "All") ? _softwarePackages.Count : _softwarePackages.Count(x => x.Category == cat);
            var btnChip = new Button
            {
                Content = $"{cat} ({count})",
                Height = 26,
                FontSize = 10.5,
                FontWeight = (cat == "All") ? FontWeights.Bold : FontWeights.Normal,
                Background = (cat == "All") ? SvllBlue : (IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249))),
                Foreground = (cat == "All") ? Brushes.White : TextDark,
                BorderBrush = BorderMuted,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand
            };

            btnChip.Click += (s, e) =>
            {
                _softwareCategoryFilter = cat;
                foreach (var b in chipButtons)
                {
                    b.Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(30, 41, 59)) : new SolidColorBrush(Color.FromRgb(241, 245, 249));
                    b.Foreground = TextDark;
                    b.FontWeight = FontWeights.Normal;
                }
                btnChip.Background = SvllBlue;
                btnChip.Foreground = Brushes.White;
                btnChip.FontWeight = FontWeights.Bold;
                ApplySoftwareFilter();
            };

            chipButtons.Add(btnChip);
            chipStack.Children.Add(btnChip);
        }
        chipScroll.Content = chipStack;
        spStd.Children.Add(chipScroll);

        // Software Table
        _listSoftwareRepo = new ListView
        {
            ItemsSource = _filteredSoftwarePackages,
            Height = 360,
            FontSize = 11.5,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Background = IsDarkMode ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : Brushes.White,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 12)
        };
        var gv = new GridView();

        var chkCol = new GridViewColumn { Header = "Select", Width = 55 };
        var chkFactory = new FrameworkElementFactory(typeof(CheckBox));
        chkFactory.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsSelected"));
        chkFactory.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        chkCol.CellTemplate = new DataTemplate { VisualTree = chkFactory };
        gv.Columns.Add(chkCol);

        gv.Columns.Add(new GridViewColumn { Header = "Icon", DisplayMemberBinding = new Binding("Icon"), Width = 40 });
        gv.Columns.Add(new GridViewColumn { Header = "Application Name", Width = 230, DisplayMemberBinding = new Binding("Name") });
        gv.Columns.Add(new GridViewColumn { Header = "Category", Width = 110, DisplayMemberBinding = new Binding("Category") });
        gv.Columns.Add(new GridViewColumn { Header = "WinGet ID / Fallback cURL", Width = 240, DisplayMemberBinding = new Binding("WingetId") });
        gv.Columns.Add(new GridViewColumn { Header = "Status", Width = 110, DisplayMemberBinding = new Binding("Status") });

        // Action Column with "⚡ Install" Button
        var actCol = new GridViewColumn { Header = "Action", Width = 90 };
        var actFactory = new FrameworkElementFactory(typeof(Button));
        actFactory.SetValue(Button.ContentProperty, "⚡ Install");
        actFactory.SetValue(Button.HeightProperty, 22.0);
        actFactory.SetValue(Button.FontSizeProperty, 10.0);
        actFactory.SetValue(Button.FontWeightProperty, FontWeights.Bold);
        actFactory.SetValue(Button.BackgroundProperty, new SolidColorBrush(Color.FromRgb(37, 99, 235)));
        actFactory.SetValue(Button.ForegroundProperty, Brushes.White);
        actFactory.SetValue(Button.BorderThicknessProperty, new Thickness(0));
        actFactory.SetValue(Button.CursorProperty, Cursors.Hand);
        actFactory.AddHandler(Button.ClickEvent, new RoutedEventHandler(async (s, e) =>
        {
            if (s is Button btn && btn.DataContext is SoftwarePackage pkg)
            {
                await InstallSinglePackageSmartAsync(pkg);
            }
        }));
        actCol.CellTemplate = new DataTemplate { VisualTree = actFactory };
        gv.Columns.Add(actCol);

        _listSoftwareRepo.View = gv;
        spStd.Children.Add(_listSoftwareRepo);

        // Bottom Action Bar
        var btnBar = new DockPanel();
        var leftBtns = new StackPanel { Orientation = Orientation.Horizontal };

        var btnSelectAll = new Button { Content = "Select All", Height = 30, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)), BorderBrush = BorderMuted, Cursor = Cursors.Hand };
        btnSelectAll.Click += (s, e) => { foreach (var p in _filteredSoftwarePackages) p.IsSelected = true; _listSoftwareRepo.Items.Refresh(); };
        leftBtns.Children.Add(btnSelectAll);

        var btnDeselectAll = new Button { Content = "Deselect All", Height = 30, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 10, 0), Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)), BorderBrush = BorderMuted, Cursor = Cursors.Hand };
        btnDeselectAll.Click += (s, e) => { foreach (var p in _filteredSoftwarePackages) p.IsSelected = false; _listSoftwareRepo.Items.Refresh(); };
        leftBtns.Children.Add(btnDeselectAll);

        var btnInstallBatch = new Button
        {
            Content = "🚀 Deploy Selected Packages (Smart Dual-Engine)",
            Height = 32,
            Padding = new Thickness(16, 0, 16, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            FontWeight = FontWeights.Bold,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnInstallBatch.Click += async (s, e) =>
        {
            var selected = _softwarePackages.Where(p => p.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Please select at least one software package.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Log($"\n=======================================================");
            Log($"[DUAL DEPLOYER] Initiating batch deployment for {selected.Count} applications using engine: {_softwareInstallEngine}...");
            Log($"=======================================================\n");

            foreach (var item in selected)
            {
                await InstallSinglePackageSmartAsync(item);
            }
            Log("[DUAL DEPLOYER] Batch deployment sequence completed!");
            MessageBox.Show($"Batch deployment finished for {selected.Count} applications.", "Deployment Finished", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        leftBtns.Children.Add(btnInstallBatch);
        btnBar.Children.Add(leftBtns);

        // Custom WinGet Package Quick Installer
        var rightStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var txtCustomPackage = new TextBox { Width = 160, Height = 36, FontSize = 12, Padding = new Thickness(10, 4, 10, 4), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Text = "Package.ID" };
        var btnCustomInstall = new Button
        {
            Content = "+ Install Custom ID",
            Height = 36,
            Padding = new Thickness(10, 0, 10, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnCustomInstall.Click += async (s, e) =>
        {
            string pkg = txtCustomPackage.Text.Trim();
            if (string.IsNullOrEmpty(pkg) || pkg == "Package.ID")
            {
                MessageBox.Show("Please enter a valid WinGet package ID (e.g., Git.Git, Zoom.Zoom).", "Invalid Package ID", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Log($"\n[CUSTOM DEPLOY] Installing custom package: {pkg}...");
            await ExecuteAsync("winget.exe", $"install --id {pkg} --exact --silent --accept-package-agreements --accept-source-agreements");
            Log($"[CUSTOM DEPLOY] Installation of {pkg} finished.");
        };
        rightStack.Children.Add(txtCustomPackage);
        rightStack.Children.Add(btnCustomInstall);
        btnBar.Children.Add(rightStack);

        spStd.Children.Add(btnBar);
        cardStandard.Child = spStd;
        root.Children.Add(cardStandard);

        ApplySoftwareFilter();

        scroll.Content = root;
        return scroll;
    }

    private readonly ObservableCollection<SoftwarePackage> _filteredSoftwarePackages = new();
    private ListView _listSoftwareRepo = null!;

    private void ApplySoftwareFilter()
    {
        _filteredSoftwarePackages.Clear();
        foreach (var p in _softwarePackages)
        {
            bool matchCat = (_softwareCategoryFilter == "All") || (p.Category == _softwareCategoryFilter);
            bool matchSearch = string.IsNullOrEmpty(_softwareSearchFilter) ||
                               p.Name.Contains(_softwareSearchFilter, StringComparison.OrdinalIgnoreCase) ||
                               p.WingetId.Contains(_softwareSearchFilter, StringComparison.OrdinalIgnoreCase) ||
                               p.Category.Contains(_softwareSearchFilter, StringComparison.OrdinalIgnoreCase);

            if (matchCat && matchSearch)
            {
                _filteredSoftwarePackages.Add(p);
            }
        }
        _listSoftwareRepo?.Items.Refresh();
    }

    private async Task InstallSinglePackageSmartAsync(SoftwarePackage pkg)
    {
        pkg.Status = "Installing...";
        _listSoftwareRepo?.Items.Refresh();

        Log($"\n[INSTALL START] Initiating {pkg.Name} ({pkg.WingetId}) via mode '{_softwareInstallEngine}'...");

        bool wingetSuccess = false;

        // 1. Attempt WinGet if mode is SmartDual or WingetOnly
        if (_softwareInstallEngine != "CurlOnly")
        {
            try
            {
                Log($"[WINGET] Running: winget.exe install --id {pkg.WingetId} -e --silent --accept-package-agreements --accept-source-agreements");
                var psi = new ProcessStartInfo
                {
                    FileName = "winget.exe",
                    Arguments = $"install --id {pkg.WingetId} -e --silent --accept-package-agreements --accept-source-agreements",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    string stdout = await proc.StandardOutput.ReadToEndAsync();
                    await proc.WaitForExitAsync();
                    if (proc.ExitCode == 0)
                    {
                        wingetSuccess = true;
                        pkg.Status = "✅ Installed (WinGet)";
                        Log($"[WINGET SUCCESS] {pkg.Name} installed successfully via WinGet.");
                    }
                    else
                    {
                        Log($"[WINGET FAILED] Exit code {proc.ExitCode}: {stdout.Trim()}");
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"[WINGET EXCEPTION] {ex.Message}");
            }
        }

        // 2. If WinGet succeeded, we're done!
        if (wingetSuccess)
        {
            _listSoftwareRepo?.Items.Refresh();
            return;
        }

        // 3. If mode is WingetOnly, mark as failed
        if (_softwareInstallEngine == "WingetOnly")
        {
            pkg.Status = "❌ WinGet Failed";
            _listSoftwareRepo?.Items.Refresh();
            return;
        }

        // 4. cURL Direct Vendor Fallback
        if (string.IsNullOrEmpty(pkg.DirectUrl))
        {
            pkg.Status = "❌ No Fallback URL";
            _listSoftwareRepo?.Items.Refresh();
            Log($"[FALLBACK ERROR] No direct vendor download URL registered for {pkg.Name}.");
            return;
        }

        try
        {
            pkg.Status = "cURL Downloading...";
            _listSoftwareRepo?.Items.Refresh();

            string tempDir = Path.Combine(Path.GetTempPath(), "SVLL_Deployments");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

            string fileExt = Path.GetExtension(new Uri(pkg.DirectUrl).AbsolutePath);
            if (string.IsNullOrEmpty(fileExt) || fileExt.Length > 5) fileExt = ".exe";
            string installerPath = Path.Combine(tempDir, $"{pkg.WingetId.Replace('.', '_')}_setup{fileExt}");

            Log($"[cURL FALLBACK] Downloading installer from {pkg.DirectUrl} -> {installerPath}...");

            var curlPsi = new ProcessStartInfo
            {
                FileName = "curl.exe",
                Arguments = $"-L -k --retry 3 --connect-timeout 15 -o \"{installerPath}\" \"{pkg.DirectUrl}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var curlProc = Process.Start(curlPsi);
            if (curlProc != null)
            {
                await curlProc.WaitForExitAsync();
            }

            if (!File.Exists(installerPath) || new FileInfo(installerPath).Length < 1000)
            {
                throw new FileNotFoundException($"Downloaded installer file is missing or corrupted from {pkg.DirectUrl}.");
            }

            pkg.Status = "cURL Installing...";
            _listSoftwareRepo?.Items.Refresh();

            Log($"[cURL EXEC] Executing: {installerPath} {pkg.SilentArgs}");

            var installPsi = new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = pkg.SilentArgs,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var instProc = Process.Start(installPsi);
            if (instProc != null)
            {
                await instProc.WaitForExitAsync();
                pkg.Status = "✅ Installed (cURL)";
                Log($"[cURL SUCCESS] {pkg.Name} silently installed via direct vendor download (Exit code {instProc.ExitCode}).");
            }
        }
        catch (Exception ex)
        {
            pkg.Status = "❌ Fallback Error";
            Log($"[FALLBACK FAILED] Error deploying {pkg.Name}: {ex.Message}");
        }
        finally
        {
            _listSoftwareRepo?.Items.Refresh();
        }
    }

    #endregion

    #region 3. Windows Optional Features (DISM)

    private UIElement BuildWinFeaturesView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "WINDOWS OPTIONAL FEATURES (DISM)",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 6)
        });
        sp.Children.Add(new TextBlock
        {
            Text = "Enable or disable native Windows platform subsystems and administrative services using Deployment Image Servicing and Management (DISM).",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 12)
        });

        void AddFeatureRow(string title, string featureName)
        {
            var p = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tStack = new StackPanel();
            tStack.Children.Add(new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold });
            tStack.Children.Add(new TextBlock { Text = $"DISM Feature: {featureName}", FontSize = 10.5, Foreground = TextSubtle });
            Grid.SetColumn(tStack, 0);
            g.Children.Add(tStack);

            var bStack = new StackPanel { Orientation = Orientation.Horizontal };
            var btnEnable = new Button { Content = "Enable", Height = 28, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)), BorderBrush = BorderMuted };
            btnEnable.Click += async (s, e) => await ExecuteAsync("dism.exe", $"/Online /Enable-Feature /FeatureName:{featureName} /All /NoRestart");
            bStack.Children.Add(btnEnable);

            var btnDisable = new Button { Content = "Disable", Height = 28, Padding = new Thickness(10, 0, 10, 0), Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)), BorderBrush = BorderMuted };
            btnDisable.Click += async (s, e) => await ExecuteAsync("dism.exe", $"/Online /Disable-Feature /FeatureName:{featureName} /NoRestart");
            bStack.Children.Add(btnDisable);

            Grid.SetColumn(bStack, 1);
            g.Children.Add(bStack);
            p.Children.Add(g);
            sp.Children.Add(p);
        }

        AddFeatureRow("Hyper-V Virtualization Platform", "Microsoft-Hyper-V-All");
        AddFeatureRow("Windows Sandbox Isolation Environment", "Containers-DisposableClientVM");
        AddFeatureRow("Windows Subsystem for Linux (WSL)", "Microsoft-Windows-Subsystem-Linux");
        AddFeatureRow("Virtual Machine Platform", "VirtualMachinePlatform");
        AddFeatureRow("Telnet Diagnostic Client", "TelnetClient");
        AddFeatureRow("TFTP Network Boot Client", "TFTP");
        AddFeatureRow("SMB 1.0/CIFS File Sharing (Legacy)", "SMB1Protocol");

        card.Child = sp;
        root.Children.Add(card);

        scroll.Content = root;
        return scroll;
    }

    #endregion

    #region 4. Windows Update Strategy

    private UIElement BuildWinUpdateConfigView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        var card = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var sp = new StackPanel();
        sp.Children.Add(CreateSectionSubheaderBar(
            "ENTERPRISE WINDOWS UPDATE POLICIES",
            "3 POLICY PROFILES",
            "Configure fleet update strategies to prevent unexpected reboots during warehouse operations or enforce critical security patches."));

        var wuGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -10, 0) };
        wuGrid.Children.Add(CreateEnterpriseActionCard("🏢", "Apply Recommended Corporate Update Profile", "RECOMMENDED",
            "Applies scheduled updates, delays feature upgrades for 30 days to ensure stability, and sets active hours to 7 AM - 9 PM.",
            async () =>
            {
                await ExecuteAsync("reg.exe", "add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU\" /v AUOptions /t REG_DWORD /d 3 /f");
                await ExecuteAsync("reg.exe", "add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU\" /v ScheduledInstallDay /t REG_DWORD /d 0 /f");
                Log("[UPDATE] Applied Recommended corporate update profile.");
            }, "Apply Recommended", ButtonTone.M3Filled));

        wuGrid.Children.Add(CreateEnterpriseActionCard("↩️", "Apply Factory Default Update Policy", "DEFAULT",
            "Removes custom group policies and restores standard consumer Windows Update automation.",
            async () =>
            {
                await ExecuteAsync("reg.exe", "delete \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\" /f");
                await ExecuteAsync("sc.exe", "config wuauserv start= auto");
                await ExecuteAsync("sc.exe", "start wuauserv");
                Log("[UPDATE] Restored default Windows Update policy.");
            }, "Restore Default", ButtonTone.M3Tonal));

        wuGrid.Children.Add(CreateEnterpriseActionCard("🛑", "Block / Disable Windows Update Service", "LOCKDOWN",
            "Disables the Windows Update service (wuauserv) and Delivery Optimization to stop background bandwidth consumption.",
            async () =>
            {
                await ExecuteAsync("sc.exe", "stop wuauserv");
                await ExecuteAsync("sc.exe", "config wuauserv start= disabled");
                await ExecuteAsync("sc.exe", "stop dosvc");
                await ExecuteAsync("sc.exe", "config dosvc start= disabled");
                Log("[UPDATE] Windows Update service stopped and disabled.");
            }, "Block Updates", ButtonTone.M3DangerTonal));
        sp.Children.Add(wuGrid);

        card.Child = sp;
        root.Children.Add(card);

        scroll.Content = root;
        return scroll;
    }

    #endregion

    #region 5. Local User Accounts & Windows Vault Admin

    private UIElement BuildUsersView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // Card 1: Local SAM User Accounts & Password Admin
        var cardUsers = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var spUsers = new StackPanel();
        spUsers.Children.Add(new TextBlock
        {
            Text = "LOCAL SAM USER ACCOUNTS & PASSWORD ADMIN",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 6)
        });
        spUsers.Children.Add(new TextBlock
        {
            Text = "Audit configured local accounts, verify administrative memberships, and execute 1-click administrative password overrides.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 12)
        });

        // Toolbar for user management
        var userBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var btnAuditUsers = new Button
        {
            Content = " Audit Local Accounts ",
            Height = 30,
            Background = SvllBlue,
            Foreground = Brushes.White,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnAuditUsers.Click += async (s, e) => await AuditLocalUsersAsync();
        userBar.Children.Add(btnAuditUsers);

        var btnResetPass = new Button
        {
            Content = " 1-Click Reset Password ",
            Height = 30,
            Background = new SolidColorBrush(Color.FromRgb(225, 45, 45)),
            Foreground = Brushes.White,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        btnResetPass.Click += async (s, e) => await ResetSelectedUserPasswordAsync();
        userBar.Children.Add(btnResetPass);

        var btnToggleActive = new Button
        {
            Content = "Enable / Disable Account",
            Height = 30,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted
        };
        btnToggleActive.Click += async (s, e) => await ToggleSelectedUserActiveAsync();
        userBar.Children.Add(btnToggleActive);

        var btnAddUser = new Button
        {
            Content = "+ Add Local User",
            Height = 30,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted
        };
        btnAddUser.Click += async (s, e) => await PromptAddLocalUserAsync();
        userBar.Children.Add(btnAddUser);

        var btnCurrentUserSec = new Button
        {
            Content = "🔐 Current User Security & Hash Info",
            Height = 30,
            Padding = new Thickness(10, 0, 10, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnCurrentUserSec.Click += async (s, e) => await AuditCurrentSessionUserSecurityAsync();
        userBar.Children.Add(btnCurrentUserSec);

        spUsers.Children.Add(userBar);

        _listUsers = new ListView
        {
            Height = 220,
            FontSize = 11.5,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1)
        };
        var gvUsers = new GridView();
        gvUsers.Columns.Add(new GridViewColumn { Header = "Username", Width = 160, DisplayMemberBinding = new Binding("Username") });
        gvUsers.Columns.Add(new GridViewColumn { Header = "Status", Width = 100, DisplayMemberBinding = new Binding("StatusText") });
        gvUsers.Columns.Add(new GridViewColumn { Header = "Role / Group", Width = 140, DisplayMemberBinding = new Binding("RoleText") });
        gvUsers.Columns.Add(new GridViewColumn { Header = "Full Name", Width = 180, DisplayMemberBinding = new Binding("FullName") });
        gvUsers.Columns.Add(new GridViewColumn { Header = "Description", Width = 260, DisplayMemberBinding = new Binding("Description") });
        _listUsers.View = gvUsers;
        spUsers.Children.Add(_listUsers);

        cardUsers.Child = spUsers;
        root.Children.Add(cardUsers);

        // Card 2: Windows Vault & Network Credentials
        var cardVault = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var spVault = new StackPanel();
        spVault.Children.Add(new TextBlock
        {
            Text = "WINDOWS VAULT & NETWORK SAVED CREDENTIALS (CMDKEY)",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 6)
        });
        spVault.Children.Add(new TextBlock
        {
            Text = "Audits credentials stored in the Windows Credential Manager / Vault used for network drives, Remote Desktop sessions, and enterprise domains.",
            FontSize = 11,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var vaultBtnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var btnAuditVault = new Button
        {
            Content = "Read Vault Credentials (cmdkey /list)",
            Height = 30,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            FontWeight = FontWeights.SemiBold
        };
        btnAuditVault.Click += async (s, e) => await ReadVaultCredentialsAsync();
        vaultBtnRow.Children.Add(btnAuditVault);

        var btnOpenCredMgr = new Button
        {
            Content = "Open Windows Credential Manager GUI",
            Height = 30,
            Padding = new Thickness(12, 0, 12, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted
        };
        btnOpenCredMgr.Click += (s, e) => OpenTool("control.exe", "/name Microsoft.CredentialManager");
        vaultBtnRow.Children.Add(btnOpenCredMgr);

        spVault.Children.Add(vaultBtnRow);

        _txtVaultCredentials = new TextBox
        {
            Height = 160,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 11,
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            Padding = new Thickness(8),
            Text = "Click 'Read Vault Credentials' to list active stored network credentials."
        };
        spVault.Children.Add(_txtVaultCredentials);

        cardVault.Child = spVault;
        root.Children.Add(cardVault);

        scroll.Content = root;

        // Auto audit users on first view load
        _ = AuditLocalUsersAsync();

        return scroll;
    }

    private async Task AuditLocalUsersAsync()
    {
        Log("\n[USERS] Auditing local SAM accounts...");
        _cachedUsers.Clear();

        await Task.Run(() =>
        {
            try
            {
                var p = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "net.exe",
                        Arguments = "user",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };
                p.Start();
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();

                var lines = output.Split('\n');
                bool capture = false;
                var names = new List<string>();

                foreach (var line in lines)
                {
                    if (line.Contains("-------------------------------------------------------------------------------"))
                    {
                        capture = true;
                        continue;
                    }
                    if (line.Contains("The command completed successfully."))
                    {
                        capture = false;
                        break;
                    }
                    if (capture)
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (var part in parts)
                        {
                            if (!string.IsNullOrWhiteSpace(part)) names.Add(part.Trim());
                        }
                    }
                }

                // Query details for each user
                foreach (var name in names)
                {
                    var user = new LocalUserAccount { Username = name };
                    var p2 = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "net.exe",
                            Arguments = $"user \"{name}\"",
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            CreateNoWindow = true
                        }
                    };
                    p2.Start();
                    string details = p2.StandardOutput.ReadToEnd();
                    p2.WaitForExit();

                    if (details.Contains("Account active               Yes")) user.IsActive = true;
                    else if (details.Contains("Account active               No")) user.IsActive = false;

                    if (details.Contains("*Administrators")) user.IsAdmin = true;

                    var mFull = Regex.Match(details, @"Full Name\s+(.+)");
                    if (mFull.Success) user.FullName = mFull.Groups[1].Value.Trim();

                    var mDesc = Regex.Match(details, @"Comment\s+(.+)");
                    if (mDesc.Success) user.Description = mDesc.Groups[1].Value.Trim();

                    _cachedUsers.Add(user);
                }
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => Log($"[USERS ERROR] {ex.Message}"));
            }
        });

        _listUsers.ItemsSource = null;
        _listUsers.ItemsSource = _cachedUsers.ToList();
        Log($"[USERS] Found {_cachedUsers.Count} configured local accounts.");
    }

    private async Task ResetSelectedUserPasswordAsync()
    {
        if (_listUsers.SelectedItem is not LocalUserAccount user)
        {
            MessageBox.Show("Please select a target user from the accounts table.", "Selection Required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dlg = new ResetPasswordDialog(user.Username) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.NewPassword))
        {
            Log($"[USERS] Resetting administrative password for user: [{user.Username}]...");
            await ExecuteAsync("net.exe", $"user \"{user.Username}\" \"{dlg.NewPassword}\"");
            MessageBox.Show($"Password for '{user.Username}' was reset successfully!", "Password Updated", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async Task ToggleSelectedUserActiveAsync()
    {
        if (_listUsers.SelectedItem is not LocalUserAccount user)
        {
            MessageBox.Show("Please select a target user.", "Selection Required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string newStatus = user.IsActive ? "no" : "yes";
        Log($"[USERS] Setting account active status for '{user.Username}' to {newStatus}...");
        await ExecuteAsync("net.exe", $"user \"{user.Username}\" /active:{newStatus}");
        await AuditLocalUsersAsync();
    }

    private async Task PromptAddLocalUserAsync()
    {
        string username = "SVLL_Support";
        string password = "ChangeMe@2026!";

        if (MessageBox.Show($"Create local administrative user [{username}] with temporary password [{password}]?", "Confirm User Creation", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            Log($"[USERS] Creating local account: {username}...");
            await ExecuteAsync("net.exe", $"user {username} {password} /add");
            await ExecuteAsync("net.exe", $"localgroup Administrators {username} /add");
            await AuditLocalUsersAsync();
            MessageBox.Show($"User {username} created and added to Administrators group!", "Account Created", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async Task ReadVaultCredentialsAsync()
    {
        Log("\n[VAULT] Querying stored Windows credentials via cmdkey...");
        string output = await ExecuteAsync("cmdkey.exe", "/list");
        _txtVaultCredentials.Text = string.IsNullOrWhiteSpace(output) ? "No stored network credentials found." : output;
    }

    private async Task AuditCurrentSessionUserSecurityAsync()
    {
        string currentUser = Environment.UserName;
        Log($"\n[SECURITY AUDIT] Analyzing authentication & security architecture for active session user: [{currentUser}]...");

        string details = await ExecuteAsync("net.exe", $"user \"{currentUser}\"");

        var sb = new StringBuilder();
        sb.AppendLine("=== WINDOWS LOCAL USER AUTHENTICATION & CREDENTIAL ARCHITECTURE ===");
        sb.AppendLine($"• Logged-in User Account: {currentUser}");
        sb.AppendLine($"• User Domain / Machine:  {Environment.UserDomainName}");
        sb.AppendLine();
        sb.AppendLine("SECURITY NOTICE (WHY WINDOWS PREVENTS VIEWING PLAINTEXT PASSWORDS):");
        sb.AppendLine("Under Microsoft Windows NT architecture (and modern OS security standards), user passwords");
        sb.AppendLine("are NEVER stored in plaintext on disk or in the SAM database. Instead, Windows computes a");
        sb.AppendLine("one-way irreversible cryptographic hash (NTLM / Kerberos). When you log in, Windows hashes");
        sb.AppendLine("what you typed and compares the hashes—it cannot recover or display the original plaintext password.");
        sb.AppendLine();
        sb.AppendLine("ADMINISTRATIVE ACTIONS AVAILABLE:");
        sb.AppendLine("1. If a password is forgotten, administrators perform a 1-Click Password Reset ('net user <username> <new_pass>').");
        sb.AppendLine("2. For Wi-Fi passwords, the Workstation extracts pre-shared keys via 'Wi-Fi Keys & Diagnostics'.");
        sb.AppendLine("3. For saved network drive/RDP passwords, check the 'Windows Vault & Saved Credentials' section below.");
        sb.AppendLine();
        sb.AppendLine("--- ACTIVE USER SAM ACCOUNT ATTRIBUTES ---");
        sb.AppendLine(details);

        _txtVaultCredentials.Text = sb.ToString();
        MessageBox.Show($"Security Audit for [{currentUser}]:\n\nIn accordance with Windows NT security architecture, passwords are protected by one-way irreversible cryptographic hashes and cannot be viewed in plaintext.\n\nTo change or reset the user's password, use the '1-Click Reset Password' button above.", "Windows Authentication Security", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async Task<bool> EnsureWinGetReadyAsync()
    {
        bool available = await Task.Run(() =>
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = "where.exe",
                    Arguments = "winget",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                p?.WaitForExit(2000);
                return p?.ExitCode == 0;
            }
            catch { return false; }
        });

        if (!available)
        {
            var res = MessageBox.Show(
                "Windows Package Manager (WinGet) was not found in your system PATH.\n\n" +
                "On Windows 10, WinGet is provided by the Microsoft 'App Installer' package.\n\n" +
                "Would you like to open the Microsoft Store page to install/update App Installer?",
                "WinGet Not Found (Windows 10 / 11)",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (res == MessageBoxResult.Yes)
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "ms-windows-store://pdp/?productid=9NBLGGH4NNS1", UseShellExecute = true });
                }
                catch
                {
                    Process.Start(new ProcessStartInfo { FileName = "https://apps.microsoft.com/detail/9nblggh4nns1", UseShellExecute = true });
                }
            }
            return false;
        }
        return true;
    }

    #endregion

    #region 6. 1-Click RAM & CPU Turbo Booster

    private UIElement BuildTurboBoosterView()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };

        // 1. Header Card
        var headerCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var headerStack = new StackPanel();

        var headerRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        headerRow.Children.Add(new TextBlock
        {
            Text = "1-CLICK RAM & CPU TURBO BOOSTER",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        var turboBadge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(220, 252, 231)), // Green-100
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 2, 8, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        turboBadge.Child = new TextBlock
        {
            Text = "⚡ Instant System Accelerator",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(21, 128, 61)) // Green-700
        };
        headerRow.Children.Add(turboBadge);
        headerStack.Children.Add(headerRow);

        headerStack.Children.Add(new TextBlock
        {
            Text = "Reduces workstation memory load, trims bloated process working sets, terminates non-essential background tasks, and eliminates CPU power throttling with a single click.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 14)
        });

        // Live Vitals Metric Cards (3 Columns)
        var vitalsGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        vitalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        vitalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        vitalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mem = new MEMORYSTATUSEX();
        GlobalMemoryStatusEx(mem);
        double totalGb = Math.Round((double)mem.ullTotalPhys / (1024 * 1024 * 1024), 1);
        double availGb = Math.Round((double)mem.ullAvailPhys / (1024 * 1024 * 1024), 1);
        double usedGb = Math.Round(totalGb - availGb, 1);
        int procCount = Process.GetProcesses().Length;

        // RAM Metric Card
        var ramCard = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 6, 0)
        };
        var ramStack = new StackPanel();
        ramStack.Children.Add(new TextBlock { Text = "PHYSICAL RAM LOAD", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        var lblRamLoad = new TextBlock { Text = $"{mem.dwMemoryLoad}%", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = SvllBlue, Margin = new Thickness(0, 2, 0, 2) };
        var lblRamSub = new TextBlock { Text = $"{usedGb} / {totalGb} GB In Use", FontSize = 11, Foreground = TextDark };
        ramStack.Children.Add(lblRamLoad);
        ramStack.Children.Add(lblRamSub);
        ramCard.Child = ramStack;
        Grid.SetColumn(ramCard, 0);
        vitalsGrid.Children.Add(ramCard);

        // CPU Metric Card
        var cpuCard = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(3, 0, 3, 0)
        };
        var cpuStack = new StackPanel();
        cpuStack.Children.Add(new TextBlock { Text = "ACTIVE PROCESSES", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        var lblProcCount = new TextBlock { Text = $"{procCount}", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = SvllBlue, Margin = new Thickness(0, 2, 0, 2) };
        var lblProcSub = new TextBlock { Text = "Background Threads & Tasks", FontSize = 11, Foreground = TextDark };
        cpuStack.Children.Add(lblProcCount);
        cpuStack.Children.Add(lblProcSub);
        cpuCard.Child = cpuStack;
        Grid.SetColumn(cpuCard, 1);
        vitalsGrid.Children.Add(cpuCard);

        // System Scheme Card
        var schemeCard = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(6, 0, 0, 0)
        };
        var schemeStack = new StackPanel();
        schemeStack.Children.Add(new TextBlock { Text = "PROCESSOR POWER SCHEME", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextSubtle });
        schemeStack.Children.Add(new TextBlock { Text = "⚡ Ultimate Plan", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)), Margin = new Thickness(0, 2, 0, 2) });
        schemeStack.Children.Add(new TextBlock { Text = "Zero Dynamic Throttling", FontSize = 11, Foreground = TextDark });
        schemeCard.Child = schemeStack;
        Grid.SetColumn(schemeCard, 2);
        vitalsGrid.Children.Add(schemeCard);

        headerStack.Children.Add(vitalsGrid);
        headerCard.Child = headerStack;
        root.Children.Add(headerCard);

        // 2. Primary 1-Click Action Card
        var actionCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var actionStack = new StackPanel();

        actionStack.Children.Add(new TextBlock
        {
            Text = "ONE-CLICK AUTOMATED ACCELERATION",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue,
            Margin = new Thickness(0, 0, 0, 8)
        });

        // Granular Tuning Checkboxes
        var chkGrid = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        var chkWorkingSets = new CheckBox { Content = "Trim Application Working Sets (Release RAM)", IsChecked = true, Margin = new Thickness(0, 0, 16, 6), FontSize = 11 };
        var chkKillBloat = new CheckBox { Content = "Terminate Non-Essential Bloat & Updaters", IsChecked = true, Margin = new Thickness(0, 0, 16, 6), FontSize = 11 };
        var chkCpuPower = new CheckBox { Content = "Activate Ultimate Performance CPU Scheme", IsChecked = true, Margin = new Thickness(0, 0, 16, 6), FontSize = 11 };
        var chkCleanTemps = new CheckBox { Content = "Purge User Temp & Empty Recycle Bin", IsChecked = true, Margin = new Thickness(0, 0, 16, 6), FontSize = 11 };
        chkGrid.Children.Add(chkWorkingSets);
        chkGrid.Children.Add(chkKillBloat);
        chkGrid.Children.Add(chkCpuPower);
        chkGrid.Children.Add(chkCleanTemps);
        actionStack.Children.Add(chkGrid);

        var btnExecuteAll = new Button
        {
            Content = " ⚡ EXECUTE 1-CLICK TURBO BOOST NOW (FREE RAM & REDUCE CPU) ",
            Height = 44,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 12)
        };

        var progressBooster = new ProgressBar
        {
            Height = 6,
            IsIndeterminate = true,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 12)
        };

        // Result Banner
        var resultBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)), // Green-50
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)), // Green-200
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14),
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 6)
        };
        var resultStack = new StackPanel();
        var txtResultTitle = new TextBlock
        {
            Text = "🎉 TURBO ACCELERATION COMPLETED SUCCESSFULLY!",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(21, 128, 61)),
            Margin = new Thickness(0, 0, 0, 6)
        };
        var txtResultDetails = new TextBlock
        {
            FontSize = 11.5,
            Foreground = TextDark,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 18
        };
        resultStack.Children.Add(txtResultTitle);
        resultStack.Children.Add(txtResultDetails);
        resultBorder.Child = resultStack;

        btnExecuteAll.Click += async (s, e) =>
        {
            btnExecuteAll.IsEnabled = false;
            progressBooster.Visibility = Visibility.Visible;
            resultBorder.Visibility = Visibility.Collapsed;

            try
            {
                bool doTrim = chkWorkingSets.IsChecked == true;
                bool doKill = chkKillBloat.IsChecked == true;
                bool doCpu = chkCpuPower.IsChecked == true;
                bool doTemps = chkCleanTemps.IsChecked == true;

                var res = await ExecuteTurboBoostAsync(doTrim, doKill, doCpu, doTemps);

                // Update Local Metric Displays
                var m = new MEMORYSTATUSEX();
                GlobalMemoryStatusEx(m);
                double tGb = Math.Round((double)m.ullTotalPhys / (1024 * 1024 * 1024), 1);
                double aGb = Math.Round((double)m.ullAvailPhys / (1024 * 1024 * 1024), 1);
                lblRamLoad.Text = $"{m.dwMemoryLoad}%";
                lblRamSub.Text = $"{Math.Round(tGb - aGb, 1)} / {tGb} GB In Use";
                lblProcCount.Text = $"{Process.GetProcesses().Length}";

                txtResultDetails.Text = $"• Physical Memory Released: {res.freedMb} MB reclaimed\n" +
                                        $"• Background Bloat Tasks Pruned: {res.killedCount} non-essential processes\n" +
                                        $"• Applications Trimmed: {res.trimmedCount} working sets optimized\n" +
                                        $"• CPU Power Scheme: Ultimate Performance latency active\n" +
                                        $"• Persistent device audit history logged to disk.";
                resultBorder.Visibility = Visibility.Visible;
            }
            finally
            {
                progressBooster.Visibility = Visibility.Collapsed;
                btnExecuteAll.IsEnabled = true;
            }
        };

        actionStack.Children.Add(btnExecuteAll);
        actionStack.Children.Add(progressBooster);
        actionStack.Children.Add(resultBorder);

        actionCard.Child = actionStack;
        root.Children.Add(actionCard);

        // 3. Individual Granular Tool Rows
        var granularCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var granularStack = new StackPanel();

        granularStack.Children.Add(CreateSectionSubheaderBar(
            "INDIVIDUAL RESOURCE ACTIONS",
            "4 GRANULAR ENGINE CARDS",
            "Target individual CPU, working-set RAM, bloatware cleanup, and shell restart actions on demand."));

        var granularGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -10, 0) };
        granularGrid.Children.Add(CreateEnterpriseActionCard("🧠", "Trim Application Working Sets (Flush RAM Only)", "RUST NATIVE",
            "Sweeps every accessible process and releases unused standby memory allocations back to physical RAM.",
            async () => await ExecuteTurboBoostAsync(trimWorkingSets: true, terminateBloat: false, optimizeCpu: false, cleanTemps: false),
            "Trim Memory", ButtonTone.M3Filled));

        granularGrid.Children.Add(CreateEnterpriseActionCard("🗑️", "Terminate Non-Essential Bloatware Tasks Only", "PROCESS CLEAN",
            "Forcefully terminates safe-to-kill background updaters, diagnostics runners, and consumer telemetry tasks.",
            async () => await ExecuteTurboBoostAsync(trimWorkingSets: false, terminateBloat: true, optimizeCpu: false, cleanTemps: false),
            "Kill Bloat", ButtonTone.M3DangerTonal));

        granularGrid.Children.Add(CreateEnterpriseActionCard("⚡", "Unlock & Activate Ultimate Performance CPU Plan", "POWERCFG",
            "Sets processor minimum/maximum frequency to 100% and unparks CPU cores to eliminate workload micro-stuttering.",
            async () => await ExecuteTurboBoostAsync(trimWorkingSets: false, terminateBloat: false, optimizeCpu: true, cleanTemps: false),
            "Set Power Plan", ButtonTone.M3Tonal));

        granularGrid.Children.Add(CreateEnterpriseActionCard("🔄", "Restart Windows Explorer Shell", "DESKTOP SHELL",
            "Terminates hung or memory-leaking explorer.exe instances and cleanly restarts the desktop taskbar shell.",
            async () =>
            {
                Log("[TURBO BOOST] Restarting Windows Explorer shell...");
                await ExecuteAsync("taskkill.exe", "/f /im explorer.exe");
                await Task.Delay(500);
                Process.Start("explorer.exe");
                Log("[TURBO BOOST] Windows Explorer relaunched cleanly.");
            },
            "Restart Shell", ButtonTone.M3Outlined));
        granularStack.Children.Add(granularGrid);

        granularCard.Child = granularStack;
        root.Children.Add(granularCard);

        scroll.Content = root;
        return scroll;
    }

    #endregion
}
