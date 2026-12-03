# SVLL IT Support Workstation (`v1.5.4`) — Complete Admin, User, Build & Architecture Guide

> **Author / Maintainer:** Shree Vasu Logistics Limited IT Infrastructure  
> **Target Version:** `v1.5.4` (Dual Editions: `Admin` & `User`)  
> **Platform:** Windows 10 / Windows 11 / Windows Server (`x64`, `.NET 9.0`)

---

## 1. Executive Overview & Dual-Edition Model

**SVLL IT Support Workstation** is a unified enterprise IT management, diagnostics, remote support, CCTV monitoring, helpdesk ticketing, and endpoint security suite compiled into **two distinct editions** from a single `.NET 9` WPF codebase (`src/SVLL-IT-Workstation.csproj`) using conditional compilation constants:

| Edition | Build Config | Preprocessor Flag | Target Machines | Key Characteristics |
|---|---|---|---|---|
| **Admin Edition** | `AdminRelease` | `BUILD_ADMIN;RELEASE` | IT Admin & NOC PCs | Full 10 Hubs (including Endpoint Security, Fleet Remote Control, Hub 10 Server Management). **Protected (`AdminProtected`)**: blocks & disables `Mesh Agent` + `SvllMeshAgentService` so no one can take control of an Admin PC. Normally uninstallable. |
| **User Edition** | `UserRelease` | `BUILD_USER;RELEASE` | Employee / Branch PCs | End-user self-service diagnostics & ticketing (8 Hubs; CCTV & Admin hubs are password-locked). Runs auto-start `SvllAgent` Windows Service (`--service`), MeshCentral `"Mesh Agent"`, AegisMesh (`:5055`), and Turbo Share (`:5056`). Control Panel uninstall disabled (`Uninstallable=no`), tamper-locked ACLs. |

---

## 2. Technology Stack & Bundled Components

### 2.1 Desktop Application (`src/SVLL-IT-Workstation.csproj`)
- **Framework:** `.NET 9.0` (`net9.0-windows7.0`, `UseWPF=true`, `AllowUnsafeBlocks=true`)
- **NuGet Libraries:**
  - `WPF-UI` `4.3.0` — Fluent UI controls & theme system (Light/Dark switching via `MainWindow.ApplyTheme`)
  - `LibVLCSharp.WPF` `3.10.2` + `VideoLAN.LibVLC.Windows` `3.0.24` — Multi-camera NVR/RTSP CCTV video wall & playback
  - `PDFsharp` `6.5.0` — PDF reports & diagnostics exports
  - `QRCoder` `1.8.0` — Asset Passport & quick link QR generation
  - `System.Drawing.Common` `9.0.0`, `System.Management` `9.0.0`, `System.IO.Ports` `9.0.0` — Hardware/BIOS WMI telemetry, COM diagnostics, GDI screen capture
  - `System.ServiceProcess.ServiceController` `9.0.0` — Real Windows Service (`ServiceBase` host `SvllWindowsService`) and service health supervision

### 2.2 Central Backend Servers
1. **SVLL Fleet Relay Server (`backend/SvllRelayServer/SvllRelayServer.csproj`, Port `5000`):**
   - **Runtime:** ASP.NET Core `9.0` Minimal API hosted as a Windows Service (`Microsoft.Extensions.Hosting.WindowsServices` `9.0.0`)
   - **Database:** SQLite via `Microsoft.Data.Sqlite` `9.0.0` (`svll_relay.db` — `Devices` & `Tickets` tables)
   - **Security:** `PanelAuthService` (HMAC-SHA256 signed cookies, salted SHA-256 auth, per-IP `429` brute-force lockout, configurable idle lock via `relay_security.json`)
2. **MeshCentral Web Console (`C:\meshcentral`, Port `8086`):**
   - **Runtime:** Node.js + `meshcentral` `^1.3.1`, `node-windows` `0.1.14`, `loadavg-windows` `1.1.1`
   - **Service Wrapper:** WinSW (`C:\meshcentral\WinService\daemon\meshcentral.exe`)
   - **Database & Config:** NeDB (`C:\meshcentral\meshcentral-data\meshcentral.db`) and `C:\meshcentral\meshcentral-data\config.json`
   - **Endpoint Agent:** `MeshService64.exe` -> installs `"Mesh Agent"` (`C:\Program Files\Mesh Agent\MeshAgent.exe`) under `LocalSystem`

### 2.3 Standalone Bundled Utilities (`tools\`)
- **Roomy Disk Cleaner Studio** (`tools\Roomy\Roomy.csproj` -> `tools\Roomy\Roomy.exe`)
- **ToolLauncher Stub** (`tools\ToolLauncher\ToolLauncher.csproj`) forwarding standalone launches for **Stirling-PDF**, **Prism Download Manager**, **Filee Organizer**, and **Book of Secret Knowledge** (`App.cs` `--tool <name>`)
- **Virtual Display Driver** (`tools\usbmmidd_v2`) for headless screen sessions
- **Installer Packager:** Inno Setup 6 (`ISCC.exe`) + SHA-256 Corporate Authenticode Signing (`svll_cert.cer`)

---

## 3. Detailed System Architecture & Network Topology

### 3.1 Architecture Diagram

```mermaid
flowchart TD
    subgraph ClientPC["Client Workstation (User Edition - Win10/11 x64)"]
        S["SvllAgent Windows Service (--service, LocalSystem)"]
        MA["Mesh Agent Service (MeshAgent.exe, LocalSystem)"]
        T["SVLL Tray Helper (--minimized, User Session)"]
        S -- "45s Watchdog (auto-heal)" --> MA
        S -- "Heartbeat & Update Check" --> RELAY
        T -- "Screen Capture & UI" --> P5055["Port 5055 / 5056 TCP"]
    end

    subgraph ServerHost["Central Server Host (e.g. 192.168.10.222)"]
        RELAY["SvllRelay Windows Service (:5000 HTTP)"]
        DB[("SQLite svll_relay.db + relay_security.json")]
        DL["downloads/ + install-user.ps1 (/u) + install-admin.ps1 (/a)"]
        MESHSRV["MeshCentral Windows Service (:8086 HTTPS/WSS)"]
        MDB[("meshcentral.db + config.json")]
        RELAY --> DB
        RELAY --> DL
        MESHSRV --> MDB
    end

    subgraph AdminPC["IT Admin Console (Admin Edition - AdminProtected)"]
        ADM["SVLL-IT-Workstation-Admin.exe (10 Hubs)"]
        LST["SvllMeshListener (:5055 TCP Viewer)"]
        H10["Hub 10 Server Management"]
        ADM --> LST
        ADM --> H10
    end

    MA -- "WSS :8086" --> MESHSRV
    ADM -- "X-SVLL-Key / Panel Cookie :5000" --> RELAY
    ADM -- "Admin Web Browser :8086" --> MESHSRV
    ADM -- "60fps Remote / Push Cmd :5055" --> P5055
    H10 -- "SCM Service Control & Policy Sync" --> RELAY
    H10 -- "config.json & pass.js Sync" --> MESHSRV
```

### 3.2 Heartbeat, Self-Healing & Update Sequence

```mermaid
sequenceDiagram
    participant U as User PC (SvllAgent / App)
    participant R as SvllRelay (:5000)
    participant M as MeshCentral (:8086)
    participant A as Admin Hub 7 / Hub 10

    U->>R: POST /api/heartbeat (X-SVLL-Key, RemoteEngine, MeshAgentRunning)
    R-->>U: { registered: true, command: "provision-mesh-agent" | null }
    Note over R,U: Never sends provision command when RemoteEngine == "AdminProtected"
    alt User PC missing Mesh Agent
        U->>U: MeshAgentService.TryInstallLocalAgent() (-fullinstall)
        U->>M: Connects WSS :8086
    end
    A->>R: Poll GET /api/fleet & /panel/api/server/status
    A->>U: Optional Push Update / Remote Desktop (:5055) or Mesh Console (:8086)
```

### 3.3 Port & Protocol Matrix

| Port | Protocol | Owner Process | Purpose | Exposed To |
|---|---|---|---|---|
| **5000** | TCP (`HTTP`) | `SvllRelayServer.exe` (`SvllRelay`) | Web Fleet Dashboard, `/api/heartbeat`, `/api/tickets`, `/api/version`, `/u`, `/a`, `/downloads/*` | LAN / Routed Subnets / WireGuard VPN |
| **8086** | TCP (`HTTPS/WSS`) | Node.js `meshcentral.exe` | MeshCentral Web Admin Console & `Mesh Agent` persistent tunnel | LAN / Routed Subnets / WireGuard VPN |
| **5055** | TCP (JSON + Base64 Frames) | `SvllMeshListener` / `SvllMeshAgentService` | Inbuilt AegisMesh 60 FPS remote desktop, input injection, remote shell (`exec_cmd`), file manager, process manager | Admin <-> User PCs |
| **5056** | TCP (`HTTP`) | `MainWindow.StartTurboTransferServer` | Turbo LAN File Share receiver | LAN / VPN |
| **3389** | TCP (`RDP`) | Windows `TermService` | Fallback native Remote Desktop (`mstsc`) | LAN / VPN |

### 3.4 Data Storage Locations

| Component | Path | Contents |
|---|---|---|
| **App User Profile** | `%AppData%\SVLL_IT_Workstation\` | `admin_security.json`, `relay_client_state.json`, `complaint_tickets.csv`, `device_action_history.log` |
| **System-Wide Profile** | `C:\ProgramData\SVLL-IT-Workstation\` | `admin_security.json` (shared `RelayServerUrl` written by installers) |
| **Relay Server Root** | `C:\svll-relay\` | `SvllRelayServer.exe`, `svll_relay.db`, `relay_security.json`, `svll_panel_secret.key`, `install-*.ps1`, `downloads\` |
| **MeshCentral Root** | `C:\meshcentral\meshcentral-data\` | `config.json`, `meshcentral.db`, TLS certificates |

---

## 4. How the Tool Is Built From Source (`scripts/make_project.ps1`)

### 4.1 Prerequisites on the Build Machine
1. **Windows 10/11 or Windows Server x64**
2. **.NET 9.0 SDK** (`9.0.x`)
3. **Inno Setup 6** (`ISCC.exe` in `Program Files (x86)\Inno Setup 6` or `%LocalAppData%\Programs\Inno Setup 6`)
4. **Offline Runtime Bundle (optional for Full-Offline USB kit):** `installer\dotnet9-desktop-runtime-win-x64.exe` and `src\tools\MeshService64.exe`

### 4.2 Manual Build & Test Commands
From `d:\SVLL-WORKSTATION\svll-it-workstation`:

```powershell
# 1. Build Relay Server
dotnet publish backend\SvllRelayServer\SvllRelayServer.csproj -c Release -o backend\SvllRelayServer\bin\publish

# 2. Build Admin & User desktop binaries
dotnet build src\SVLL-IT-Workstation.csproj -c AdminRelease
dotnet build src\SVLL-IT-Workstation.csproj -c UserRelease

# 3. Run automated unit test suite (37 xUnit tests)
dotnet test tests\SVLL-IT-Workstation.Tests\SVLL-IT-Workstation.Tests.csproj
```

### 4.3 Full Release Packager Pipeline (`scripts\make_project.ps1`)
Run:
```powershell
powershell -ExecutionPolicy Bypass -File scripts\make_project.ps1
```
What the script executes automatically in order:
1. **[1/5] SDK Check:** Verifies `.NET 9` SDK.
2. **[2/5] Admin Publish:** Publishes `AdminRelease` (`BUILD_ADMIN`) into `publish-admin\`.
3. **[3/5] User Publish:** Publishes `UserRelease` (`BUILD_USER`) into `publish-user\` (automatically falls back to `publish-user-stage\` if `publish-user\` has locked files/ACLs).
4. **Companion Tools:** Compiles `Roomy.exe`, `ToolLauncher.exe` (copies stubs for Filee, Stirling-PDF, Prism, Secret Knowledge), copies `tools\repo_store` (stripping unused `.msi`, source marketing/docs folders), bundles `MeshService64.exe` and `LibVLC` runtime/plugins.
5. **[3.5/5] Corporate Authenticode Signing:** Creates/reuses a local `CN=Shree Vasu Logistics Limited` code-signing certificate (`Cert:\CurrentUser\My`), exports `installer\svll_cert.cer`, and SHA-256 signs all SVLL binaries (`31` managed/native SVLL outputs per edition).
6. **[4/5–5/5] Inno Setup Packaging & Sync:** Compiles:
   - `installer\SVLL-IT-Workstation-Admin.iss` -> `release\SVLL-IT-Workstation-Admin-v1.5.4-Setup.exe`
   - `installer\SVLL-IT-Workstation-User.iss` -> `release\SVLL-IT-Workstation-User-v1.5.4-Setup.exe`
   - Signs both setups, generates unversioned + `FullOffline` aliases, assembles `release\SVLL-USB-Offline-Deployment-Kit\` (`1-Click_Install_*.bat`, `1-Click_Trust_Corporate_Certificate.bat`, `README_USB_OFFLINE_INSTALL.txt`), generates `release\CHECKSUMS.txt`, and copies installers + `install-user.ps1`/`install-admin.ps1`/`install.ps1` directly into `C:\svll-relay\`.

---

## 5. Setting Up on a New Organization's Infrastructure

Follow these steps when deploying this platform for **another company or branch infrastructure**:

### Step 1: Customize Organization Identity, URLs, and Secrets
Before building installers for a new organization, update these settings:

| Setting | File(s) to Update | Purpose |
|---|---|---|
| **Server IP / Domain & MeshCentral URL** | `src/BuildConstants.cs`, `src/AppUpdateService.cs` (`CanonicalRelayUrl`), `src/AdminAuthService.cs`, `install-user.ps1`, `install-admin.ps1`, `install.ps1` | Point clients to the new org's server LAN IP, FQDN, or WireGuard IP instead of `192.168.10.222`. |
| **API Shared Key (`X-SVLL-Key`)** | `src/BuildConstants.cs` (`RelayApiKey`), `backend/SvllRelayServer/Program.cs` (`RelayConfig.ApiKey`), `install-user.ps1`, `install.ps1` | Must match across desktop apps, scripts, and Relay Server so rogue hosts cannot post heartbeats. |
| **Default Master Admin Password** | `src/AdminAuthService.cs` (`DefaultAdminPassword`), `backend/SvllRelayServer/PanelAuthService.cs` (`DefaultAdminPass`) | Set the organization's initial bootstrap password (or change immediately after install using Hub 10). |
| **Corporate Name & Installer GUIDs** | `src/SVLL-IT-Workstation.csproj`, `installer/SVLL-IT-Workstation-Admin.iss`, `installer/SVLL-IT-Workstation-User.iss`, `scripts/make_project.ps1` (Certificate Subject) | Replace company name, app URL, and regenerate unique Inno Setup `AppId` GUIDs if running side-by-side with another org. |

### Step 2: Provision the New Central Server (`Windows 10/11/Server x64`)
1. **Install Prerequisites:** `.NET 9.0 Hosting Bundle / ASP.NET Core Runtime` + `Node.js LTS`.
2. **Deploy SVLL Relay (`C:\svll-relay\`):**
   - Copy `backend\SvllRelayServer\bin\publish\*` + `install-user.ps1`, `install-admin.ps1`, `install.ps1` to `C:\svll-relay\`.
   - Create `C:\svll-relay\downloads\`.
   - Run `install_service.bat` (or `setup_server_autostart.bat`) **as Administrator** to register `SvllRelay` on port `5000` with `start= auto`, `sc failure ... restart/5000`, and firewall allow rule `TCP 5000`.
3. **Deploy MeshCentral (`C:\meshcentral\`):**
   - Create `C:\meshcentral`, run `npm install meshcentral node-windows loadavg-windows`.
   - Copy/adapt `meshcentral-data\config.json` (set `"cert"` to the new server's LAN IP or DNS name, `"port": 8086`, `"aliasPort": 8086`, `"newAccounts": false`, `"userSessionIdleTimeout": 15`, `"sessionTime": 15`, `"cookieIpCheck": true`, `"allowLoginToken": false`, and `maxInvalidLogin`).
   - Start MeshCentral once, create the initial `admin` web account, then register & start `meshcentral.exe` as an `Automatic` Windows Service via `C:\meshcentral\WinService\winservice.js --install` (or WinSW `.exe install` + `sc failure`).
4. **Export the New Org's `MeshService64.exe`:**
   - Log into the new org's MeshCentral web console (`https://<new-server>:8086`), create a Windows device group, download **MeshAgent 64-bit (`MeshService64.exe`)** embedded with that server's `.msh` cert/ID, and place it at `src\tools\MeshService64.exe` and `C:\svll-relay\downloads\MeshService64.exe` **before running `scripts\make_project.ps1`**.

### Step 3: Build Installers & Distribute
1. Run `powershell -ExecutionPolicy Bypass -File scripts\make_project.ps1`.
2. Install **Admin Edition** (`irm http://<server>:5000/a | iex` or USB `1-Click_Install_Admin_Offline.bat`) on IT staff PCs.
3. Deploy **User Edition** (`irm http://<server>:5000/u | iex` or USB `1-Click_Install_User_Offline.bat`) on employee workstations.

### Step 4: Remote Branch / Off-Site Access with WireGuard (Future Setup Note)
When connecting branches or laptops over **WireGuard**:
- Point the server's WireGuard interface IP (e.g., `10.8.0.1`) or routed LAN IP (`192.168.10.222` over AllowedIPs `192.168.10.0/24`) cleanly in WireGuard client profiles.
- Because WireGuard routes layer-3 IP traffic natively, **every port (`5000`, `8086`, `5055`, `5056`, `3389`, and CCTV RTSP)** will work identically from outside the office without exposing Relay or MeshCentral to public internet scanners.

---

## 6. Administrator Guide

### 6.1 Accessing Protected Admin Consoles
- **Default Master Credentials:** ID `Admin` / Password `ASTA@#9131` (or your organization's updated password).
- **Brute-Force Lockout:** `5` failed password attempts trigger a `60`-second lockout on Desktop, Relay `:5000`, and `10`-minute cooldown (`maxInvalidLogin`) on MeshCentral `:8086`.
- **Inactivity Auto-Lock:** Any unlocked Admin panel, CCTV wall, AegisMesh remote desktop window, Relay dashboard, or MeshCentral console automatically locks after **15 minutes** of inactivity (adjustable in Hub 10).

### 6.2 The 10 Hubs (Admin Edition)
1. **Hub 1 — Live Monitoring & Health:** Executive Dashboard, Task Manager & Processes, Ping Watchdog, ERP Connection Check, Internet Speed Test.
2. **Hub 2 — Network & Wi-Fi Support:** IPConfig & Netsh, DNS Profiles, Subnet IP Scanner, Bandwidth Hog Hunter, Wi-Fi Diagnostics, LAN Shares.
3. **Hub 3 — PC Speed & Cleanup:** RAM & CPU Booster, Disk & Temp Purge, Storage TRIM, Windows Updates, WinUtil Tweaks, Windows Features, Baseline Profiles.
4. **Hub 4 — Fleet Diagnostics & Support:** Print Spooler, PC Health, OS Repair, SMART Drive Health, IT Remote Assistance, Support Zip, Detailed Task Manager, Windows Services, Event Log Analyzer, Asset Passport QR.
5. **Hub 5 — IT Helpdesk & Tickets:** Submit/Track Complaints, AI Copilot, Barcode Scanner/Generator, Active Helpdesk Tickets (Admin Lock).
6. **Hub 6 — Command Playbook & Deployment:** Daily Fixes, Fast LAN File Share (`:5056`), Approved Software Store, New PC Setup Wizard, 37 Command Playbook, USB Depot, App Uninstaller & Force Purge, Local Users.
7. **Hub 7 — Endpoint Security & Hardening *(Admin only)*:** Process/Ransomware Shield, CIS Hardening, USB DLP Guardian, Socket & Port Threat Hunter, Forensics Collector, SSL/TLS Health Inspector.
8. **Hub 8 — CCTV & NVR Surveillance:** Live 46 NVR Video Wall (`LibVLCSharp`), Playback, CCTV Diagnostic & Health Studio (Admin password locked in User Edition).
9. **Hub 9 — Admin Command Center:** Live Fleet Monitor, **⚡ Take Remote (AegisMesh 60 FPS)**, **🌐 Mesh Console (:8086)**, **🛰️ Sync Mesh** (push-install Mesh Agent remotely), **⬆ Push v1.5.4** (bulk remote upgrade over `:5055`), Remote File Manager, Remote Terminal, Remote Process Kill, Deep System Repairs, Roomy, Stirling-PDF, Prism, Book of Secret Knowledge, Filee, Repo Vault.
10. **Hub 10 — Server Management *(Admin only)* (`MainWindow.ServerManagement.cs`):**
    - Live service/port health for `SvllRelay` (`:5000`), `MeshCentral` (`:8086`), and `AegisMesh/Turbo` (`:5055/:5056`)
    - Individual **Start / Stop / Restart** + **⚡ Restart ALL Servers**
    - **🛠️ Register Boot Service** (registers MeshCentral WinSW service on boot with 5s recovery) & **📦 Deploy Latest** (copies `backend\SvllRelayServer\bin\publish\*` to `C:\svll-relay\`)
    - **🔐 Change Admin Password Across All Servers** (Desktop App, Relay Web Dashboard, MeshCentral `user//admin`)
    - **⏱️ Active Auto-Lock Timer & Security Policy** (`1–240` min timeout, max failed login attempts, cooldown seconds, MeshCentral `newAccounts` lock)

### 6.3 Authorized Decommissioning on Locked User PCs
User Edition blocks Control Panel / Settings uninstallation (`Uninstallable=no`, restricted ACLs). To legitimately remove SVLL Workstation + `SvllAgent` + `Mesh Agent` from a retired PC, run (elevated, with Admin password):

```powershell
# Interactive password prompt:
& "C:\Program Files\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe" --uninstall-admin

# Or automated CLI uninstall:
& "C:\Program Files\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe" --uninstall-admin --password="<ADMIN_PASSWORD>"
```

---

## 7. End-User Guide (Employee Workstations)

### 7.1 Installing on a User PC
- **Online LAN Install (Recommended):** Open **Windows PowerShell** (standard or Admin — script self-elevates) and run:
  ```powershell
  irm http://192.168.10.222:5000/u | iex
  ```
- **Offline / USB Install:** Copy `SVLL-USB-Offline-Deployment-Kit` to the PC and run `1-Click_Install_User_Offline.bat` (or double-click `SVLL-IT-Workstation-User-v1.5.4-Setup.exe`).

### 7.2 What Runs Automatically on a User PC
- **Windows Service (`SvllAgent`, `LocalSystem`):** Starts automatically before login, shuts down cleanly on OS shutdown/reboot, keeps Relay telemetry online, and runs a 45-second watchdog verifying `"Mesh Agent"` (`MeshAgent.exe`) stays healthy and automatic.
- **Interactive Tray Helper (`SVLL-MeshAgent` Task Scheduler XML):** Launches `--minimized` on logon with no battery restrictions (`DisallowStartIfOnBatteries=false`) and unlimited runtime (`ExecutionTimeLimit=PT0S`) for screen sharing, helpdesk notifications, and Turbo Share (`:5056`).
- **End-User Features (8 Hubs):** Instant Print Spooler fix, DNS/Wi-Fi self-fix, RAM/Temp cleanup, SMART drive checks, AI IT Copilot, Submit & Track IT Complaints, Fast LAN File Share (`:5056`), and In-App **Updates** button.
- **Locked Administrative Modules:** CCTV walls, Admin Command Center, Server Settings, and Terminal Drawer prompt for Admin credentials and remain inaccessible to standard users.

---

## 8. Security Architecture Summary

- **Zero Hardcoded Backdoors:** `AdminAuthService` & `PanelAuthService` verify strictly against salted SHA-256 hashes (`CryptographicOperations.FixedTimeEquals`) once configured; retired defaults (`SVLL@Admin2026`, `Asta@#9131`) auto-migrate once cleanly without weakening custom passwords.
- **API & Web Headers:** Relay `/api/*` requires `X-SVLL-Key`; `/panel/*` enforces HMAC-SHA256 `HttpOnly` `SameSite=Strict` cookies plus `Cache-Control: no-store`, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`. Unattended passwords are masked in HTML rows.
- **Admin Workstation Isolation:** `BUILD_ADMIN` reports `RemoteEngine = "AdminProtected"`, prevents `Mesh Agent` installation/startup (`MeshAgentService.EnsureDisabledOnAdminHost`), disables `SvllMeshAgentService`, and blocks remote actions in Hub 7.
- **Tamper-Resistant User Endpoints:** User setup removes `unins000.exe` and Control Panel entries, hides `Mesh Agent` (`SystemComponent = 1`), applies restrictive `sc sdset` DACLs (`LockedServiceSddl`: full control for `SYSTEM` & `Administrators`, read-only status for `Users`), and applies `icacls` read-execute permissions for standard users on `Program Files\ShreeVasuLogistics\ITWorkstation` and `C:\Program Files\Mesh Agent`.
- **Clean Install Scripts:** `/u`, `/a`, and `/install.ps1` never echo passwords to PowerShell consoles.

---

## 9. Relay Endpoints & Maintenance Reference

### 9.1 Core Relay HTTP Endpoints (`backend/SvllRelayServer/Program.cs`)
- **Public Onboarding / Health:** `/api/health`, `/api/version`, `/u`, `/a`, `/install.ps1`, `/download/user`, `/download/admin`, `/download/meshagent`, `/downloads/{fileName}`
- **Agent API (`X-SVLL-Key` required):** `POST /api/heartbeat`, `GET /api/fleet`, `POST /api/ticket`, `GET /api/tickets`, `PATCH /api/ticket/{id}`, `DELETE /api/device/{hostname}`
- **Admin Panel API (Cookie or `X-SVLL-Key` required):** `POST /panel/login`, `POST /panel/logout`, `GET /panel/api/fleet`, `GET /panel/api/tickets`, `POST /panel/api/ticket/reply`, `POST /panel/api/device/edit`, `POST /panel/api/device/delete`, `GET /panel/api/server/status`, `POST /panel/api/server/settings`

### 9.2 Fast Diagnostic Commands (Server Host)
```powershell
# Check all server services & listening ports
Get-Service SvllRelay, SvllAgent, "Mesh Agent", "meshcentral.exe" | Format-Table Name, Status, StartType
foreach ($p in 5000, 8086, 5055, 5056) {
    "$p listening: " + (Test-NetConnection 127.0.0.1 -Port $p -WarningAction SilentlyContinue).TcpTestSucceeded
}

# Check Relay version advertisement
Invoke-RestMethod http://127.0.0.1:5000/api/version
```
