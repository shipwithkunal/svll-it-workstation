# Shree Vasu Logistics Limited (SVLL) — IT Support Workstation v1.2
## Comprehensive Project & Architecture Documentation

---

> [!NOTE]
> **Document Release**: Version 1.2 Enterprise Edition  
> **Author & Lead Engineer**: Kunal Turkar (IT Head / Lead Software Architect)  
> **Organization**: Shree Vasu Logistics Limited (SVLL)  
> **Last Updated**: November 2026

---

## 1. System Architecture Overview

The **SVLL IT Support Workstation** ecosystem is an integrated, dual-edition desktop and server infrastructure designed specifically for nationwide logistics hubs, regional transport offices, automated warehouse campuses, and fleet operations.

It solves four critical enterprise challenges:
1. **Zero-Touch Unattended Remote Access**: Inbuilt SYSTEM-level display driver hook (MeshCentral) that provides uninterrupted 60 FPS remote control, terminal access, and file management across Windows Secure Desktop, UAC elevations, and lock screens.
2. **Centralized CCTV & NVR Fleet Monitoring**: Real-time 46 NVR multi-stream matrix with hardware-accelerated LibVLC decoding, subnet diagnostic health grading, and instant RTSP camera stream validation.
3. **Automated Endpoint Telemetry & Triage**: Continuous live heartbeat syncing CPU, RAM, disk, IP/MAC, OS build, and BIOS serials to a central SQLite database.
4. **Helpdesk & Incident Management**: Ticket submission with automated diagnostic attachments and AI-assisted triage copilot.

```mermaid
flowchart TD
    subgraph WAN["Internet & Regional Branches"]
        Cloudflare["Cloudflare Quick Tunnel (WAN Gateway)<br/>authority-encourage-def-prints.trycloudflare.com"]
        RemoteClients["Remote Branch Workstations<br/>(Bhilai, Bilaspur, Jabalpur, Nagpur, etc.)"]
    end

    subgraph LAN["SVLL Corporate Headquarters (192.168.10.0/24)"]
        ServerHost["Central Server Node (192.168.10.222)"]
        RelaySvc["ASP.NET Core Relay Server (:5000)<br/>SvllRelayServer.exe + SQLite DB"]
        MeshServer["MeshCentral Remote Server (:8086 SSL)<br/>Node.js + WebSockets"]
        AdminPC["Admin Command Center Workstation<br/>DT-ASTA (192.168.10.222)"]
        ClientPC["HQ Client Workstations<br/>SVLL-SAHIL-IT (192.168.10.52), etc."]
    end

    subgraph NVRFleet["Nationwide CCTV / NVR Subnets"]
        TenduaNVR["Tendua Campus NVRs (1-10, Campuses 2-6)<br/>172.16.1.x / 192.168.11.x"]
        GarageNVR["Regional Garage NVRs<br/>Raipur, Jabalpur, Bilaspur, Nagpur"]
    end

    RemoteClients -->|HTTPS :443| Cloudflare
    Cloudflare -->|HTTP Ingress| RelaySvc
    ClientPC -->|HTTP Heartbeat :5000| RelaySvc
    ClientPC -->|WSS Sockets :8086| MeshServer
    AdminPC -->|Fleet Telemetry :5000| RelaySvc
    AdminPC -->|HTML5 Remote :8086| MeshServer
    AdminPC -->|Direct RTSP :554| NVRFleet
    ClientPC -->|Direct RTSP :554| NVRFleet
    ServerHost --> RelaySvc
    ServerHost --> MeshServer
```

---

## 2. Server Topology, IPs, Ports & URLs

### Core Endpoints

| Service / Interface | Protocol | Port | Internal Office LAN URL | External WAN / Cloudflare URL |
| :--- | :--- | :--- | :--- | :--- |
| **Relay Server & Web Panel** | HTTP | `5000` | `http://192.168.10.222:5000/` | `https://authority-encourage-def-prints.trycloudflare.com/` |
| **MeshCentral Web Console** | HTTPS / WSS | `8086` | `https://192.168.10.222:8086/` | Port Forwarded / LAN SSL |
| **AegisMesh Direct Peer Socket**| TCP Raw | `5055` | `tcp://192.168.10.222:5055` | LAN Only (Remote Shell, Telemetry & File Explorer) |
| **Turbo LAN File Share** | TCP Raw | `5056` | `tcp://192.168.10.xxx:5056` | LAN High-Speed Binary File Streaming (512KB chunks) |
| **Windows Remote Desktop** | RDP / TCP | `3389` | `mstsc /v:192.168.10.xxx` | LAN / Tailscale |
| **CCTV RTSP Video Streams** | RTSP / TCP | `554` | `rtsp://<camera-ip>:554/...` | Direct Subnet Routing |
| **NVR Web Dashboards** | HTTP | `80` / `85` | `http://<nvr-ip>:80/` | Branch Subnet |

### 1-Click Shortened Installation Routes

| Target Edition | Short Route | Command |
| :--- | :--- | :--- |
| **User Client (LAN)** | `/u` | `irm http://192.168.10.222:5000/u \| iex` |
| **User Client (WAN)** | `/u` | `irm https://authority-encourage-def-prints.trycloudflare.com/u \| iex` |
| **Admin Console (LAN)**| `/a` | `irm http://192.168.10.222:5000/a \| iex` |
| **Admin Console (WAN)**| `/a` | `irm https://authority-encourage-def-prints.trycloudflare.com/a \| iex` |
| **User Setup EXE (Direct)** | `/d/u` | `http://192.168.10.222:5000/d/u` |
| **Admin Setup EXE (Direct)**| `/d/a` | `http://192.168.10.222:5000/d/a` |
| **Standalone MeshAgent EXE** | `/d/m` | `http://192.168.10.222:5000/d/m` |

---

## 3. Master Access Passwords & Security Keys

> [!IMPORTANT]
> Keep these master credentials restricted to authorized IT Personnel.

| Credential Type | Username / Identifier | Password / Secret Key | Scope & Purpose |
| :--- | :--- | :--- | :--- |
| **IT Admin Console Password** | `N/A` (Password Only) | `SVLL@Admin2026` | Unlocks Admin Command Center, CCTV settings, and Service Desk desks. |
| **Workstation Unattended Password**| `Administrator` / `User` | `SVLL@Remote2026` | Default password for unattended remote desktop connections across all workstations. |
| **MeshCentral Web Console** | `admin` | `SVLL@Remote2026` | Full administrative root access to MeshCentral web portal (`https://192.168.10.222:8086`). |
| **Relay Server API Key** | `X-SVLL-Key` | `SVLL-RELAY-KEY-2026-KUNAL` | Shared header secret securing server-to-agent telemetry and heartbeat syncing. |
| **Default NVR Hikvision Login** | `admin` / `itexe@...` | `netzen@12345` / `Squad@321` | RTSP and web login for Hikvision NVRs. |
| **Default NVR CP Plus Login** | `admin` | `admin@12345` / `admin` | RTSP and web login for CP Plus NVRs. |

---

## 4. Dual Editions Breakdown

```mermaid
classDiagram
    class SVLL_Workstation {
        +String Version: "1.2"
        +LibVLC Video Engine
        +Telemetry Reporting
        +Ticket Filing
    }
    class Admin_Edition {
        +Hub 1: System Vitals & Task Manager
        +Hub 2: Network Operations Center
        +Hub 3: System Optimization & WinUtil
        +Hub 4: Fleet Diagnostics & Repairs
        +Hub 5: Command Playbook & WinGet
        +Hub 6: Endpoint Security & DLP Shield
        +Hub 7: CCTV & 46 NVR Surveillance (Password Protected)
        +Hub 8: IT Service Desk & Ticket Manager
        +Hub 9: Admin Command Center (MeshCentral Console, 60 FPS AegisMesh)
    }
    class User_Edition {
        +Hub 1: Quick Health & PC Overview
        +Hub 2: Remote IT Support & Helpdesk
        +Hub 3: CCTV & NVR Surveillance (Password Protected)
        +Hub 4: Logistics Utilities & Barcode Tools
        +Hub 5: Diagnostics & About
        +Inbuilt Mesh Agent Service (SYSTEM Session 0)
    }
    SVLL_Workstation <|-- Admin_Edition
    SVLL_Workstation <|-- User_Edition
```

### 👑 Admin Command Center Edition (`BUILD_ADMIN`)
- **Executable**: `SVLL-IT-Workstation-Admin.exe` (~368 MB self-contained, 161 MB packaged)
- **Target Systems**: IT Department, Network Administrators, Central NOC.
- **Key Modules**:
  1. **Hub 1: Live Monitoring & Triage**: Real-time CPU, RAM, Disk, Process Manager, Ping Watchdog, ERP Latency.
  2. **Hub 2: Network Operations Center**: IPConfig / Netsh suite, Subnet IP scanner, DNS profiles, Wi-Fi analyzer.
  3. **Hub 3: System Optimization & Servicing**: RAM booster, WinUtil tweaks, Disk & temp purge, Storage TRIM.
  4. **Hub 4: Fleet Diagnostics & Repairs**: Windows OS repair, S.M.A.R.T. drive health, Print spooler diagnostics.
  5. **Hub 5: Command Playbook & Deployment**: 37 dual-syntax playbook, USB Depot & driver finder, WinGet software manager.
  6. **Hub 6: Endpoint Security & DLP**: Zero-Trust shield, CIS security hardening, USB endpoint DLP guardian.
  7. **Hub 7: CCTV & NVR Video Wall**: 46 NVR video matrix, multi-grid layout (1x1, 2x2, 3x3, 4x4), playback timeline.
  8. **Hub 8: IT Service Desk**: Master ticket queue, AI ticket triage copilot, user response dispatch.
  9. **Hub 9: Admin Command Center**: Live fleet telemetry, 1-click MeshCentral HTML5 console, 60 FPS AegisMesh desktop, remote terminal, device editor, and decommission tools.

### 👤 User Support Edition (`BUILD_USER`)
- **Executable**: `SVLL-IT-Workstation-User.exe` (~368 MB self-contained, 161 MB packaged)
- **Target Systems**: Nationwide branch employees, warehouse billing counters, logistics coordinators.
- **Key Modules**:
  1. **Hub 1: Quick Health & Overview**: Hardware summary, Asset Passport QR code, 1-click PC speedup.
  2. **Hub 2: Remote IT Support & Helpdesk**: Ticket submission with automated screenshot attachments, Print Spooler 1-click repair.
  3. **Hub 3: CCTV Surveillance**: Secure password-protected CCTV camera wall.
  4. **Hub 4: Logistics Utilities**: Barcode & QR generator/scanner, warehouse file shares, company portal links.
  5. **Hub 5: Diagnostics & About**: IT support diagnostic bundle generator, event logs.
  6. **Inbuilt MeshCentral Daemon**: `MeshService64.exe` bundled directly into `tools\MeshService64.exe` and running under `SYSTEM` for 24/7 zero-touch maintenance.

---

## 5. Technology Stack & Component Specifications

| Layer / Subsystem | Technology | Purpose & Implementation Details |
| :--- | :--- | :--- |
| **Desktop Framework** | **.NET 9 (`net9.0-windows7.0`)** | High-performance WPF with XAML, hardware acceleration, and asynchronous multi-threading. |
| **Video Engine** | **LibVLC 3.0.x (x64 Native)** | Embedded video decoding engine with 400+ native plugins for RTSP, H.264, and H.265 NVR streams. |
| **Remote Screen Capture** | **Win32 GDI+ & Session 0 Hook** | Sub-millisecond desktop capture with low-level display driver hook for lock screen and UAC prompt handling. |
| **Input Injection** | **Win32 `SendInput`** | Normalized mouse movements, hardware mouse clicks, mouse wheel, and virtual key codes. |
| **Relay Backend** | **ASP.NET Core 8 Minimal API** | Lightweight REST telemetry sync daemon hosted via Kestrel on port 5000. |
| **Database** | **SQLite 3 (`Microsoft.Data.Sqlite`)** | Embedded, serverless SQL database storing workstation fleet records, hardware vitals, and support tickets. |
| **Remote Agent** | **MeshCentral v1.3.1 (Node.js)** | WebSockets-based management server with dual-tier security hashes and authenticated HTTPS portal on port 8086. |
| **WAN Tunnel** | **Cloudflare Quick Tunnel** | Outbound reverse proxy establishing a TLS 1.3 tunnel to edge nodes without requiring router port-forwarding. |
| **Installer Compiler** | **Inno Setup 6 (ISCC.exe)** | Enterprise setup compiler with LZMA2 solid compression, UAC admin elevation, and automated service registration. |

---

## 6. CCTV & 46 NVR Surveillance Matrix

The system includes pre-configured routing and credentials for all 46 corporate NVRs across logistics campuses:

```mermaid
flowchart LR
    subgraph CampusTendua["Tendua Campus & Hubs"]
        T1["TENDUA_1 (172.16.1.10:80)"]
        T2["TENDUA_2 (172.16.1.11:80)"]
        T9["TENDUA_9 JOCKEY (192.168.11.135:80)"]
        T10["TENDUA_10 KIMBERLY (172.16.1.227:85)"]
        T27["TENDUA_27 NEW BLDG (192.168.11.100:80)"]
        T29["TENDUA_29 CONF HALL (192.168.11.241:80)"]
        T31["TENDUA_31 ORIENT (172.16.1.31:80)"]
    end

    subgraph CampusGarages["Regional Logistics Garages"]
        G13["JABALPUR (192.168.1.13:80)"]
        G14["BILASPUR (192.168.1.14:80)"]
        G15["NAGPUR (192.168.1.15:80)"]
        G16["AMBIKAPUR (192.168.1.16:80)"]
        G32["RAIGARH (192.168.1.32:80)"]
        G40["RAIPUR 1ST FLR (192.168.8.6:80)"]
    end

    App["SVLL IT Workstation (CCTV Hub)"] -->|LibVLC Hardware Accelerated RTSP| CampusTendua
    App -->|LibVLC Hardware Accelerated RTSP| CampusGarages
```

### Stream URL Generation Logic
- **Hikvision NVRs**: `rtsp://<user>:<pass>@<ip>:554/Streaming/Channels/<channel>01` (Main Stream) or `<channel>02` (Sub Stream)
- **CP Plus NVRs**: `rtsp://<user>:<pass>@<ip>:554/cam/realmonitor?channel=<channel>&subtype=0` (Main) or `1` (Sub)

### Live Video Wall Zoom Controls (Bidirectional Zoom In & Zoom Out)
- **Double-Click Feed / Header**:
  - If digitally zoomed (> 1.0x), double-clicking immediately resets digital zoom back to 1.0x Fit.
  - If at 1.0x Fit, double-clicking toggles between 1x1 Focus view and multi-grid (2x2 Quad, 3x3 Multi, 4x4 Wall).
- **Right-Click**: Quick-resets digital magnification back to 1.0x, or returns from 1x1 Focus back to Multi-Grid.
- **Mouse Wheel**:
  - Scroll Up: Smooth digital zoom magnification (up to 8.0x) centered on cursor position.
  - Scroll Down: Steps zoom down to 1.0x Fit; when reaching 1.0x while in 1x1 Focus mode, scrolling down automatically restores Multi-Grid view.
- **Top Toolbar `[◀ Back to Multi-Grid]`**: Persistent, unobscured button displayed in Row 0 (both standard window and fullscreen mode) outside the Win32 HWND video airspace.
- **Cell Footer Buttons**:
  - `[🔄 Fit / Out]`: Resets digital zoom if magnified, or exits 1x1 Focus view.
  - `[⛶ Focus / ◀ Multi-Grid]`: Context-aware button toggling between 1x1 maximized single camera and the previous grid layout.

### Playback Studio 1-Minute Evidence Clip Extraction
- **1-Click Capture Button (`[🎬 Capture 1-Min Clip]`)**: Located directly on the 24-hour playback transport bar next to *Snap Evidence Frame*.
- **Exact Timestamp Extraction**: Captures starting from the exact current scrubber position on the 24-hour timeline (`startTime` to `startTime + 60s`).
- **Flexible Duration Selector**: Offers 30 Seconds, 1 Minute (Standard), 2 Minutes, and 5 Minutes evidence extraction chips.
- **Dedicated Capture Studio Dialog**:
  - Shows real-time progress bar (0% to 100%) and elapsed timer (`00:15 / 01:00`).
  - Native lossless RTSP stream capture via LibVLC headless pipeline to MP4 (`.mp4`).
  - `[⏹ Stop & Save Now]`: Allows early stop and save if an incident ends sooner.
  - `[▶ Play Clip]`: 1-click launch in default media player for immediate review.
  - `[📂 Open Folder]`: Opens Windows File Explorer highlighting the saved clip file.
  - **Save Path**: `%USERPROFILE%\Videos\SVLL_CCTV_Clips\SVLL_Clip_{DeviceName}_Ch{Channel}_{Timestamp}_{Duration}s.mp4`.

---

## 7. Zero-Touch Unattended Remote Access System

### The Problem Solved
Standard user-mode screen capture tools (AnyDesk, TeamViewer without driver, or plain C# `CopyFromScreen`) fail when:
1. Windows locks or enters the screensaver.
2. A UAC elevation prompt appears (Secure Desktop).
3. The machine is on the Windows login screen (Session 0).

### The Inbuilt MeshCentral Engine Solution
1. **Windows Service in Session 0**: `MeshService64.exe` installs as a permanent Windows Service named `Mesh Agent` with `LocalSystem` account privileges.
2. **Low-Level Display Driver Hook**: MeshAgent captures frames directly from the graphics subsystem via mirror driver hooks, preserving visibility during UAC prompts.
3. **WebSockets SSL**: Encrypted communication on `wss://192.168.10.222:8086/agent.ashx`.
4. **HTML5 In-Browser Control**: Any browser (Chrome, Edge, Firefox) can control the machine without downloading viewer applications.

---

## 8. Complete Installation & Deployment Guide

### A. Deploying User Edition on Client PCs (e.g. `SVLL-SAHIL-IT`)

#### Method 1: 1-Click PowerShell Command (Fastest)
1. Open **PowerShell as Administrator** on the client PC.
2. Run:
   ```powershell
   irm http://192.168.10.222:5000/u | iex
   ```
   *(If the machine is outside the office network, run: `irm https://authority-encourage-def-prints.trycloudflare.com/u | iex`)*
3. The script automatically downloads `SVLL-IT-Workstation-User-v1.2-Setup.exe`, performs a silent in-place installation, registers the `Mesh Agent` Windows service, enables RDP 3389 and firewall rules, and transmits its initial heartbeat.

#### Method 2: Manual Setup Installer
1. Download [SVLL-IT-Workstation-User-v1.2-Setup.exe](file:///d:/SVLL-WORKSTATION/svll-it-workstation/release/SVLL-IT-Workstation-User-v1.2-Setup.exe).
2. Right-click and choose **Run as Administrator**.
3. Complete the setup wizard. Unattended access is automatically configured during post-install.

---

### B. Deploying Admin Edition on IT Workstation (`DT-ASTA`)

#### Method 1: 1-Click PowerShell Command
1. Open **PowerShell as Administrator**.
2. Run:
   ```powershell
   irm http://192.168.10.222:5000/a | iex
   ```

#### Method 2: Manual Setup Installer
1. Run [SVLL-IT-Workstation-Admin-v1.2-Setup.exe](file:///d:/SVLL-WORKSTATION/svll-it-workstation/release/SVLL-IT-Workstation-Admin-v1.2-Setup.exe).
2. Follow the setup wizard.
3. Launch from the desktop icon **SVLL IT Workstation (Admin Edition)**.

---

### C. Server Maintenance Commands

#### Managing Relay Server
```powershell
# Stop Relay Server
Stop-Process -Name "SvllRelayServer" -Force

# Start Relay Server
Start-Process "C:\svll-relay\SvllRelayServer.exe" -ArgumentList "--urls http://0.0.0.0:5000" -WindowStyle Hidden
```

#### Managing MeshCentral Server
```powershell
# Check MeshCentral Process
Get-Process -Name "node"

# Restart MeshCentral
Stop-Process -Name "node" -Force
Start-Sleep -Seconds 1
Set-Location "C:\meshcentral"
Start-Process node -ArgumentList "./node_modules/meshcentral" -WindowStyle Hidden
```

---

## 9. Troubleshooting & Diagnostic Playbook

| Symptom | Probable Cause | Corrective Action |
| :--- | :--- | :--- |
| **Relay Server shows Offline on Admin Console** | `SvllRelayServer.exe` process stopped or port 5000 blocked. | Run `curl http://192.168.10.222:5000/api/health`. If failed, restart relay daemon via `C:\svll-relay\SvllRelayServer.exe`. |
| **Workstation appears Offline in Web Panel** | Client heartbeat stopped or PC turned off. | Check client PC network connection. Run `irm http://192.168.10.222:5000/u \| iex` on client to self-heal. |
| **MeshCentral Web Console not loading** | Node.js process stopped. | Check task manager for `node.exe`. Start via `cd C:\meshcentral; node ./node_modules/meshcentral`. |
| **CCTV Camera shows black screen** | NVR channel offline, RTSP credentials changed, or network unreachable. | In CCTV Hub, click **Test Stream** or open **CCTV Diagnostics** to inspect RTSP port 554 ping latency. |
| **Invalid IT Admin Password** | Password entered incorrectly. | Master admin password is `SVLL@Admin2026`. Reset config if needed in `C:\ProgramData\SVLL-IT-Workstation\admin_security.json`. |

---

## 10. File & Directory Reference

- **Git Repository**: `D:\SVLL-WORKSTATION\svll-it-workstation`
- **Release Directory**: [release](file:///d:/SVLL-WORKSTATION/svll-it-workstation/release)
- **Central Downloads Repository**: `C:\svll-relay\downloads`
- **MeshCentral Installation**: `C:\meshcentral`
- **Client Installation Directory**: `C:\Program Files\ShreeVasuLogistics\ITWorkstation`
- **Admin Installation Directory**: `C:\Program Files\ShreeVasuLogistics\ITWorkstationAdmin`
- **Mesh Agent Service Directory**: `C:\Program Files\Mesh Agent`
- **Relay SQLite Database**: `C:\svll-relay\svll_relay.db`

---

## 11. Version 1.2 Enterprise Feature Additions

### 1. CCTV Selective Zoom & 1-Click Zoom Reset
- **Instant Reset Button**: Live camera feed headers dynamically display a prominent crimson `✕ Reset Zoom (Xx)` button whenever a region is zoom-selected (`Zoom > 1.01x`). Clicking immediately snaps back to full 1.0x frame.
- **Keyboard Shortcuts**: Hitting `Escape` or `Backspace` instantly resets zoom in both live camera matrix and Playback Studio.
- **1-Minute Playback Clip Extraction**: In CCTV Playback Studio, clicking **"✂️ Capture 1-Min Clip"** extracts the active 60-second window directly into MP4 format via LibVLC with timestamp overlay.

### 2. AegisMesh Remote File Explorer (Port 5055)
- **Direct P2P File System Access**: Built on raw TCP port 5055 sockets (`SvllMeshAgentService.cs` & `SvllMeshListener.cs`), providing full remote directory navigation across drives (`C:\`, `D:\`, etc.).
- **Operations Console**: Download remote files, upload local packages, delete remote files/directories, and create folders without needing RDP or user interruption.

### 3. Turbo LAN High-Speed File Share (Port 5056)
- **High-Throughput Socket Engine**: Direct raw binary streaming socket on dedicated TCP port 5056 with 512 KB chunk buffers, `Socket.NoDelay = true`, and zero-copy streams.
- **Full UI Integration in Hub 5**: Automatic peer target discovery (AegisMesh & Fleet Registry), instant folder-to-ZIP compression, real-time MB/s speedometer, ETA calculation, and transfer history audit log.

### 4. 62+ Package WinGet + cURL Resilient Software Library
- **Dual-Engine Auto-Fallback**: Smart dual-mode attempts `winget install --silent`, and upon failure automatically switches to direct official vendor installer downloads via `curl.exe -fSL --progress-bar`.
- **10 Core Categories**: Covers Web Browsers, Remote Management, Office & PDF, Compression & Utilities, Media & Graphics, Communication & Teamwork, Hardware Diagnostics, Network Engineering, Development & Scripting, and Security/Malware Analysis.

### 5. Executive Operations Dashboard Modernization
- **5 High-Visibility KPI Cards**: Fleet Endpoints, AegisMesh Port 5055 status, CCTV Surveillance Channels, Security Health Index, and Turbo Share status.
- **Dynamic Waveform Theme Adaptation**: Real-time CPU, RAM, and Network vitals waveforms render cleanly on dark slate backgrounds (`#0F172A`) and light themes.

### 6. Deep OS & System Repair Studio (Admin Edition Exclusive)
- **Comprehensive IT Repair Suite in Hub 7**:
  - DISM Health Check & Component Store Online Restore (`dism.exe /Online /Cleanup-Image /RestoreHealth`).
  - System File Integrity Scans (`sfc /scannow`).
  - Windows Update Cache Nuclear Reset (purges `SoftwareDistribution` and `catroot2`, re-registers BITS & WUAENG).
  - Network Stack Total Reset (Winsock reset, TCP/IP re-stack, DNS flush, ARP wipe).
  - Print Spooler Emergency Flush (purges stuck queue files in `%SystemRoot%\System32\spool\PRINTERS`).
  - Defender Antivirus Force Sync & Quick Scan (`MpCmdRun.exe`).
  - BSOD Minidump & Crash Analysis (`%SystemRoot%\Minidump`).
  - SSD / NVMe Force TRIM Optimization (`Optimize-Volume -ReTrim`).

### 7. Modern UI Overhaul & Dark Mode Contrast Fix
- **Deep Slate Palette**: Polished `#0F172A` background with `#1E293B` cards, `#334155` borders, and high-contrast typography.
- **Organized Tool Layout**: Logical multi-hub categorization across Operations, CCTV, Playbooks, Automation, and Security.

---

## 12. Version 1.2 Enterprise Maintenance & Hardening Release

### 1. Antivirus / Windows Defender Exclusion Automation & Service Self-Healing
- **Automatic Defender Exclusions**: In `SvllMeshAgentService.cs` and Inno Setup `[Code] CurStepChanged`, the system automatically provisions Windows Defender exclusion paths for `C:\Program Files\Mesh Agent` and the application directory (`{app}`), as well as process exclusions for `MeshAgent.exe`, `MeshService64.exe`, `SVLL-IT-Workstation-User.exe`, and `SVLL-IT-Workstation-Admin.exe`.
- **Inbound & Outbound Firewall Rules**: Enforces explicit firewall rules for Mesh Agent (`Port 8086`) and AegisMesh (`Port 5055`), preventing firewall silent blocking.
- **Auto-Recovery on Service Crash**: Sets Windows Service failure recovery actions (`sc.exe failure "Mesh Agent" reset= 0 actions= restart/5000/restart/5000/restart/5000`) ensuring the agent automatically restarts 5 seconds after any unexpected crash or termination.

### 2. Fully Offline .NET 9 Desktop Runtime Bundling
- **Integrated Microsoft .NET 9 Setup**: Bundles official Microsoft .NET 9 Desktop Runtime x64 (`dotnet9-desktop-runtime-win-x64.exe`, 57.9 MB) inside the Inno Setup installers for both Admin and User editions.
- **Pre-Install Registry Check**: Custom Pascal script `NeedsDotNet9()` verifies `HKLM\SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App`. If .NET 9 is missing, the installer silently runs the bundled runtime installer (`/install /quiet /norestart`) before launching the workstation application.
- **100% Offline Rollout**: Zero external internet connectivity is required during fresh PC setup or OS reinstalls.

### 3. Port Obfuscation & Privacy on User Edition Executive Dashboard
- **Conditional Compilation Security**: Gated KPI dashboard cards with `#if BUILD_ADMIN` / `#else`.
- **End-User Privacy**: The User edition replaces raw networking ports with clean, professional status badges:
  - `🌐 WORKSTATION STATE`: "ONLINE" | "Connected to SVLL Corporate Network"
  - `📡 IT REMOTE AGENT`: "ACTIVE & READY" | "Background IT Support Connection"
  - `⚡ TURBO SHARE`: "LAN ACTIVE" | "Fast Peer-to-Peer File Transfer"
- Eliminates end-user confusion and avoids exposing internal socket port numbers (`5055`, `5056`, etc.).

### 4. Advanced Storage & Drive Cleanup Studio (Hub 9, Admin Edition Exclusive)
- **Visual Drive Capacity Gauge**: Instant drive selection (`C:\`, `D:\`) displaying total size, used GB, free GB, and color-coded capacity meter.
- **Deep Multi-Category System Scanner**:
  - Windows Update Download Cache (`%SystemRoot%\SoftwareDistribution\Download`)
  - Windows System Temp (`%SystemRoot%\Temp`)
  - User Temporary Data (`%TEMP%` & `%LOCALAPPDATA%\Temp`)
  - Google Chrome & Microsoft Edge Browser Caches & Code Caches
  - CBS, DISM, and Panther Setup Logs (`%SystemRoot%\Logs\CBS`, `Panther`)
  - Windows Error Reporting & Crash Dumps (`%LOCALAPPDATA%\CrashDumps`, `WER`)
  - Windows Prefetch Cache (`%SystemRoot%\Prefetch`)
  - Delivery Optimization Peer Caches (`%LOCALAPPDATA%\Microsoft\Windows\DeliveryOptimization`)
  - Windows Explorer Thumbnail Caches
  - Windows Recycle Bin (via native Win32 `SHEmptyRecycleBin`)
- **Large File Hunter (> 100 MB)**: Rapid disk crawl reporting the top 60 largest files with absolute path, size, and modified date.
- **Selective Deletion**: Checkbox-driven selection, confirmation prompts, resilient deletion skipping locked/in-use files, live progress bar, deletion log console, and dynamic recalculation of freed storage.

### 5. Daily PC & Network Problem Solutions Guide (Hub 3 Playbook)
- **Interactive Self-Help for Normal Users**: 10 common daily office IT issues designed with a 3-step visual flowchart box (`[1] -> [2] -> [3]`) and clear colored badges:
  1. Wi-Fi / Internet Disconnected & No Default Gateway
  2. Network Printer Shows Offline or Print Queue Stuck
  3. Outlook Disconnected, Password Loop, or MAPI Error
  4. Computer Running Very Slow, Lagging Mouse, or 100% Disk
  5. No Sound or Microphone Not Working in Teams / Zoom / Browser
  6. Second Monitor / Projector Shows "No Signal" or Black Screen
  7. Excel / Word Frozen, Not Responding, or Unsaved File Recovery
  8. USB Pen Drive or External Hard Disk Not Showing in This PC
  9. Windows Password Expired or Account Locked Out
  10. Blue Screen of Death (BSOD) / System Sudden Restart Survival
- **One-Click Instant Auto-Fix**: Direct buttons to flush DNS, restart the print spooler, purge Outlook credential cache tokens, compact working set RAM, and extend displays.

### 6. CCTV Live Wall Bug Fixes & Slot Focus
- **Camera Slot Focus (1x1 Matrix Mode)**: Fixed slot overwrite bug in `src/MainWindow.CctvNvr.cs`. Double-clicking any camera slot or clicking the dedicated `⛶ Focus` button temporarily focuses that slot in 1x1 view without destroying Slot 0's assigned camera. Double-clicking again restores the previous multi-grid layout (2x2, 3x3, 4x4).
- **Snapshot Capture**: Dedicated `📷 Snap` button on every camera header captures the active frame to PNG with timestamp overlay.
- **Dedicated Zoom Reset**: Prominent crimson `✕ Reset Zoom` button resets pan/crop bounds to 1.0x.
- **Bold Fullscreen Wall (F11)**: High-visibility `#0284C7` button on the top toolbar for zero-distraction security monitoring.

### 7. Baseline Profile Compliance & Auditor Studio (Hub 3)
- **4 Tailored Corporate Profiles**:
  - `🏢 SVLL Enterprise Standard (General Office)`
  - `🚀 SVLL High-Performance Workstation (CAD, Heavy Compute)`
  - `🛡️ SVLL Zero-Trust Hardened Branch (Strict Compliance & Isolation)`
  - `🔋 SVLL Mobile / Remote Field (Battery Resilient)`
- **14 Live Audited Rules**: Evaluates real OS settings via Registry, WMI, and PowerShell:
  1. Windows Defender Antivirus Real-time Protection
  2. Windows Defender Tamper Protection
  3. User Account Control (UAC) Policy Enforcement
  4. Windows Firewall Comprehensive Shield (Domain, Public, Private)
  5. Disable Link-Local Multicast Name Resolution (LLMNR to mitigate poisoning)
  6. Disable Insecure Legacy SMBv1 Protocol
  7. Enterprise Energy & Performance Power Scheme (Ultimate Performance vs Balanced)
  8. Working Set Standby Memory & Page Cache Trimming
  9. Windows Desktop Visual Effects Optimization
  10. TCP Protocol Stack Window Auto-Tuning (Normal)
  11. Corporate DNS Resolver Cache & Fast Lookup Hygiene
  12. Windows Diagnostic Telemetry Suppression (AllowTelemetry = 0)
  13. Automated Temporary & User Cache Hygiene
  14. Windows Update Delivery Optimization (P2P Bandwidth Control)
- **Live Compliance Score Dial**: Circular score gauge (`85% COMPLIANT`), progress bar, and pass/fail counts.
- **Remediation & Export**: `[ ⚡ Enforce All Compliance Rules ]`, individual `[ ⚡ Remediate Now ]` per rule, and `[ 📄 Export Audit Certificate ]` for enterprise compliance audits.

---

## 13. Release Checksums (v1.2)

| File | SHA256 Hash | Size |
| :--- | :--- | :--- |
| **`SVLL-IT-Workstation-Admin-v1.2-Setup.exe`** | `91b7618d674a7498867f4cee46a25eae85751c10888eee8727fe697e3e1f6db4` | 334.7 MB |
| **`SVLL-IT-Workstation-User-v1.2-Setup.exe`** | `76ada0055ed62fb2a28535fda40b85d0480f5e267d476afb06d9635bfb3abf69` | 334.66 MB |
| **`SVLL-IT-Workstation-v1.2-Setup.exe`** (Alias)| `76ada0055ed62fb2a28535fda40b85d0480f5e267d476afb06d9635bfb3abf69` | 334.66 MB |
| **`dotnet9-desktop-runtime-win-x64.exe`** | `83ef1d1e4438fa7419e1ad20399d86fa41e4d3a283921ea4f8ff4cbda45ae785` | 57.91 MB |
