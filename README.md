# SVLL IT Support Workstation (v1.1)

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-blue.svg)](https://microsoft.com)
[![Framework](https://img.shields.io/badge/Framework-.NET%209.0%20WPF-purple.svg)](https://dotnet.microsoft.com)
[![License](https://img.shields.io/badge/License-Proprietary%20SVLL-darkred.svg)](#)
[![Release](https://img.shields.io/badge/Release-v1.1-success.svg)](https://github.com/kunal-dev-stack/svll-it-workstation/releases/tag/v1.1)
[![Editions](https://img.shields.io/badge/Editions-User%20%7C%20Admin-blueviolet.svg)](#)

> **Enterprise IT Operations, Fleet Telemetry, Inbuilt Mesh Remote Desktop & Zero-Touch Self-Healing Platform**  
> Developed for **Shree Vasu Logistics Limited** by **Kunal Turkar**.

---

## 🚀 Overview

**SVLL IT Support Workstation v1.1** is a complete, modernized release re-architected on **Microsoft .NET 9 (`net9.0-windows7.0`)**. It delivers an **inbuilt native remote access engine (AegisMesh)** that operates seamlessly without third-party dependencies, paired with an enterprise-grade fleet diagnostics, security hardening, logistics tooling, and IT helpdesk system.

Operating under a differentiated dual-edition model:
- **👤 User Workstation Edition**: Complete client suite providing full access to live system monitoring, network triage, disk/RAM optimization, Windows OS repairs, command playbooks, endpoint security, IT ticket filing with screenshot capture, and logistics barcode tools. Features an **inbuilt background daemon** (`SvllMeshAgentDaemon`) that auto-installs elevated and securely connects to the Admin Hub over port 5055.
- **👑 Admin Command Center Edition**: All workstation tools plus the **Admin Command Center** (live fleet telemetry, 1-click 60 FPS remote desktop viewer, streaming remote PowerShell/CMD terminal, remote process manager with kill command, and 450+ channel CCTV/NVR surveillance wall) and the **IT Helpdesk Admin Desk** for fleet ticket triage.

---

## ⚡ 1-Click System Deployment (PowerShell)

Deploy or update SVLL IT Workstation on any clean PC or laptop in seconds using elevated Windows PowerShell:

### 👤 User Workstation Edition (Employees & Warehouses)
```powershell
irm https://raw.githubusercontent.com/kunal-dev-stack/svll-it-workstation/main/install-user.ps1 | iex
```
*Shortened Link:*
```powershell
irm https://tinyurl.com/svll-user-11 | iex
```

### 👑 Admin Command Center Edition (IT Engineers & NOC)
```powershell
irm https://raw.githubusercontent.com/kunal-dev-stack/svll-it-workstation/main/install-admin.ps1 | iex
```
*Shortened Link:*
```powershell
irm https://tinyurl.com/svll-admin-11 | iex
```

> **How it works:** The one-liner validates administrative rights, downloads the authentic standalone installer from GitHub Releases, performs silent in-place installation into `C:\Program Files\ShreeVasuLogistics\ITWorkstation`, creates Start Menu and Desktop shortcuts, auto-configures the background AegisMesh daemon (`--install-daemon`), and launches the application.

---

## 🏛️ Architecture & Remote Access Flow

```mermaid
flowchart TD
    subgraph UserFleet["User Workstations (Warehouses & Offices)"]
        UW["SVLL Workstation App (User v1.1)\n- Complete Workstation Tools (Hubs 1-6)\n- Helpdesk Ticket Submission & AI Bot\n- Logistics Barcode Scanner"]
        UD["Inbuilt AegisMesh Agent Daemon\n- Elevated Scheduled Task (SYSTEM)\n- Port 5055 Discovery & TCP Stream\n- GDI+ 60 FPS Screen Capture\n- Mouse & Keyboard Input Injector\n- Remote Shell & Process Manager"]
        UW <--> UD
    end

    subgraph AdminNOC["IT Admin Operations Center"]
        AC["SVLL Admin Command Center (Admin v1.1)\n- All Core Workstation Tools (Hubs 1-6)\n- Inbuilt AegisMesh TCP Listener (Port 5055)\n- 60 FPS Hardware-Accelerated Desktop Viewer\n- Interactive Remote Shell Console\n- Remote Task & Process Manager\n- 46-Campus CCTV/NVR Surveillance Wall\n- Helpdesk Resolution Desk"]
    end

    subgraph CloudRelay["Corporate Gateway & Cloud Layer"]
        GW["SVLL Relay Gateway (:5000)\n- Real-Time WebSockets\n- Fleet Telemetry Heartbeats\n- Ticket Sync API"]
        CF["Cloudflare Zero-Trust Edge Relay\n(24/7 Internet Tunnel)"]
        GW <--> CF
    end

    UD == Direct LAN / Port 5055 TCP ==> AC
    UD -->|Heartbeat Telemetry| GW
    AC -->|Fleet Polling & Sync| GW
    AC == Remote Shell / Desktop / Quick Fixes ==> UD
```

---

## 🗂️ Complete Hubs & Tools Inventory

### Hub 1: Live Monitoring & Triage (`Hub_Monitoring`)
* **Executive Dashboard**: Live CPU & RAM waveforms, network bandwidth RX/TX counters, logical disk partition storage gauges, and top 6 active high-load processes.
* **Task Manager & Processes**: Real-time process listing with PID, memory usage, CPU percentage, search filtering, and 1-click process termination.
* **24/7 Ping Watchdog**: Multi-target ping sweep across corporate gateway, DNS, local ERP, and cloud servers with acoustic downtime alarms.
* **WMS & ERP Latency**: High-precision latency inspection for logistics ERP servers and warehouse database endpoints.
* **Internet Speed Test**: Multi-threaded socket throughput testing measuring live download and upload Mbps.

### Hub 2: Network Operations Center (`Hub_Network`)
* **IPConfig & Netsh Suite**: Automated network adapter inspection, IP configuration display, flush DNS cache, ARP table clearing, and TCP/IP reset.
* **Network & DNS Profiles**: 1-Click DNS switcher between Corporate SVLL DNS, Google (8.8.8.8), Cloudflare (1.1.1.1), OpenDNS, and DHCP auto-assign.
* **Subnet IP Scanner**: High-speed concurrent ARP & ICMP scanner discovering live hosts, IP addresses, MAC addresses, and hostnames across local `/24` subnets.
* **Bandwidth Hog Hunter**: Active socket inspector identifying processes consuming outbound network bandwidth in real time.
* **Wi-Fi Diagnostics**: Wireless network scanner, signal strength analyzer, channel interference detector, and WLAN profile manager.
* **LAN File Shares**: Direct management and discovery of SMB network shares, mapped corporate drives, and network credentials.

### Hub 3: System Optimization & Servicing (`Hub_Optimization`)
* **RAM & CPU Booster**: Working set memory purge via `EmptyWorkingSet`, standby list clearing, and high-priority background optimization.
* **WinUtil Tweaks**: Automated Windows performance debloating, telemetry suppression, Cortana deactivation, and background app throttling.
* **Disk & Temp Purge**: 1-Click cleanup of Windows temp folders, user temp files, prefetch cache, crash dumps, and thumbnail databases.
* **Storage & TRIM**: Storage drive health assessment and automated SSD TRIM optimization commands.
* **Windows Features**: GUI manager to enable or disable optional Windows features (Hyper-V, WSL, Sandbox, Telnet client).
* **Windows Updates Config**: Windows Update service diagnostics, cache reset (`SoftwareDistribution` purge), and servicing health checks.
* **Baseline Profiles**: Enterprise standard configuration baseline applicator for rapid PC deployment.

### Hub 4: Fleet Diagnostics & Repairs (`Hub_Diagnostics`)
* **Detailed Task Manager**: Deep inspection of processes, threads, handles, and process memory maps.
* **Windows OS Repair**: Automated DISM (`RestoreHealth`), SFC (`scannow`), and Component Store repair execution.
* **S.M.A.R.T. Drive Health**: Real-time drive controller health telemetry, temperature monitoring, bad sector detection, and failure prediction.
* **Print Spooler Diagnostic**: 1-Click print spooler restart, stuck queue clearing (`spool\PRINTERS` purge), and printer driver check.
* **Windows Services**: Real-time service manager with search filter, startup type switching (Auto/Manual/Disabled), and start/stop controls.
* **Event Log Analyzer**: Critical system and application error parser isolating blue screens, application crashes, and disk controller warnings.
* **PC Health & Battery**: Hardware sensor inspection, battery degradation percentage, cycle count, and thermal status.
* **Asset Passport & QR**: Generates unique system passport with serial number, motherboard UUID, hardware specifications, and scannable QR code.
* **Remote Support (AegisMesh)**: Inbuilt remote client configuration card, background daemon auto-repair button, and manual reconnect cycle.
* **IT Support Bundle**: 1-Click diagnostic packager exporting system specs, routing tables, and event logs into a compressed `.zip` on the Desktop.

### Hub 5: Command Playbook & Deployment (`Hub_Playbook`)
* **New PC Setup Wizard**: Automated provisioning sequence applying corporate naming conventions, timezones, enterprise baseline, and required software.
* **IT Command Playbook**: 37 verified dual-syntax (PowerShell & CMD) troubleshooting commands with 1-click execution.
* **USB Depot & Driver Finder**: Offline hardware driver detection and automated WHQL driver installer.
* **WinGet Software Manager**: Silent installer and updater for enterprise software packages (Chrome, 7-Zip, AnyDesk, VLC, LibreOffice).
* **App Uninstaller & Force Purge**: Aggressive software uninstaller removing locked applications, leftover registry entries, and program data.
* **Local Users & Vault**: Local account creation, password reset utility, and administrator group membership management.
* **Updates & About**: Live GitHub version checker, release changelog viewer, and 1-click in-place updater.

### Hub 6: Endpoint Security & Hardening (`Hub_Security`)
* **Process & Ransomware Shield**: Real-time process anomaly watcher blocking unauthorized executables running from `%TEMP%` or `%APPDATA%`.
* **CIS Security Hardening**: 1-Click Windows hardening applying CIS benchmark guidelines (disabling SMBv1, LLMNR, NetBIOS over TCP/IP).
* **USB Endpoint DLP Guardian**: Data loss prevention controller allowing read-only or blocked USB removable storage policies across the fleet.
* **Socket & Port Threat Hunter**: Active socket analyzer detecting listening ports, rogue backdoor connections, and foreign IP communication.
* **Incident Forensics Collector**: Emergency forensic acquisition tool capturing volatile RAM artifacts, network state, and recent process histories.
* **SSL/TLS & Domain Health**: Certificate inspector verifying HTTPS validity, expiration dates, and cipher security for logistics web portals.

### Hub 7: CCTV & NVR Surveillance (`Hub_Cctv`) — *Dual Edition & PIN-Protected*
* **Live 46 NVR Video Wall & Playback**: Hardware-accelerated (LibVLC) multi-grid surveillance video wall monitoring 46 enterprise NVR nodes across SVLL campuses. Supports 1x1, 2x2, 3x3, 4x4 matrix, PTZ controls, live snapshots, and timeline playback.
* **CCTV Diagnostic & Health Studio**: Subnet camera discovery, SLA health grading, packet loss and jitter diagnostics, RTSP response latency verification, and audit report generation.

### Hub 8: IT Helpdesk & Logistics (`Hub_Helpdesk`)
* **Active Helpdesk Tickets** (*Admin Exclusive*): Enterprise NOC ticketing board with ticket assignment, resolution tracking, and direct toast alerts to user screens.
* **Submit IT Complaint**: 1-Click user ticketing form with automatic system vitals attachment, severity selection, and screenshot capture.
* **My Support Tickets**: Live ticket status tracker showing pending, in-progress, and resolved tickets with IT remarks.
* **AI IT Copilot**: Intelligent support chatbot providing automated self-healing solutions for common printing, network, and application issues.
* **Barcode Scanner / Generator**: Logistics barcode generator and camera-based barcode/QR code reader for warehouse inventory.

### Hub 9: Admin Command Center (`Hub_AdminCenter`) — *Admin Exclusive 👑*
* **Fleet & Remote Control**:
  - Live Fleet Telemetry Deck tracking all connected User workstations in real time.
  - **⚡ Take Remote**: Launches the hardware-accelerated **60 FPS AegisMesh Remote Desktop** window with coordinate-normalized mouse forwarding, full keyboard input, fullscreen mode, and latency counter.
  - **Interactive Remote Terminal**: Direct streaming PowerShell and CMD terminal into remote workstations without interrupting the user.
  - **Remote Task & Process Manager**: Inspect remote processes, memory load, and terminate hung tasks remotely with one click.
  - **1-Click Remote Quick Actions**: Spooler restart, DNS flush, temp purge, RAM boost, screen lock, and system reboot.

---

## 🌐 Setting Up Mesh Agent & Cloudflare Tunnel on Admin Host (`192.168.10.222`)

To allow client workstations from remote branch offices or home networks to connect to the Admin Hub at `192.168.10.222`:

### 1. Install Cloudflare Tunnel (`cloudflared`) on `192.168.10.222`
Open PowerShell as Administrator on `192.168.10.222`:
```powershell
winget install --id Cloudflare.cloudflared -e
```

### 2. Expose the SVLL Workstation Gateway & Mesh Socket
If using a Cloudflare Quick Tunnel (Free, instantaneous zero-config public HTTPS URL):
```powershell
cloudflared tunnel --url http://192.168.10.222:5000
```
This generates a live public URL (e.g., `https://svll-mesh-relay.trycloudflare.com`) that tunnels client heartbeats and ticket submissions directly to `192.168.10.222`.

For permanent Named Cloudflare Tunnels (e.g. `relay.shreevasulogistics.com`):
```powershell
cloudflared tunnel login
cloudflared tunnel create svll-it-relay
cloudflared tunnel route dns svll-it-relay relay.shreevasulogistics.com
cloudflared tunnel run --url http://192.168.10.222:5000 svll-it-relay
```

### 3. Open Windows Firewall on `192.168.10.222`
To allow all internal LAN workstations to connect to the Admin Inbuilt Mesh Listener:
```powershell
New-NetFirewallRule -DisplayName "SVLL AegisMesh Direct TCP" -Direction Inbound -LocalPort 5055 -Protocol TCP -Action Allow
New-NetFirewallRule -DisplayName "SVLL Gateway Relay HTTP" -Direction Inbound -LocalPort 5000 -Protocol TCP -Action Allow
```

### 4. Client Auto-Enrollment
On any user workstation on the corporate network, simply execute:
```powershell
irm http://192.168.10.222:5000/install.ps1 | iex
```
The workstation will automatically install, register with the central registry, and link directly to `192.168.10.222:5055`.

---

## 🛠️ Building & Packaging from Source

### Prerequisites
- Windows 10/11 or Windows Server (x64)
- **.NET 9.0 Windows Desktop SDK** (`dotnet --version` >= 9.0.100)
- Inno Setup 6 (`ISCC.exe`)

### 1-Click Dual Edition Build
Run the automated build script to compile both single-file executables and build the Inno Setup installers:
```powershell
powershell -ExecutionPolicy Bypass -File ".\scripts\make_project.ps1"
```

The resulting packages will be generated in `release\`:
- `SVLL-IT-Workstation-Admin-v1.1-Setup.exe` (Admin Command Center Installer)
- `SVLL-IT-Workstation-User-v1.1-Setup.exe` (User Workstation Installer)
- `CHECKSUMS.txt` (SHA-256 Checksums)

---

## 🔒 Security & Administrative Credentials
- **Default Master Admin Password**: `SVLL@Admin2026`
- **Config Storage Path**: `C:\ProgramData\SVLL-IT-Workstation\admin_security.json`
- **Audit Logs**: `%APPDATA%\SVLL_IT_Workstation\device_action_history.log`

---

## 👨‍💻 Developer & Attribution
Developed and maintained by **Kunal Turkar** (<kunal.dev.stack@gmail.com>) for **Shree Vasu Logistics Limited (SVLL)**.
