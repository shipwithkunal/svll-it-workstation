# SVLL IT Support Workstation v1.5.9 — Master System, Operations & Multi-Org Deployment Guide

> **Version:** `1.5.9` (`AdminRelease` & `UserRelease`)  
> **Platform:** `.NET 9` (`C# 13`), WPF (`WPF-UI 4.x` Fluent 2.0), `LibVLCSharp` (Direct3D RTSP), `ASP.NET Core` Minimal API (`SvllRelayServer`), `SQLite`, `MeshCentral` (`Node.js`), `Win32 P/Invoke`, `Inno Setup 6`  
> **Author:** Kunal Turkar (`Shree Vasu Logistics Limited`)

---

## 1. Architecture Overview & Dual-Edition Model

The platform compiles two completely separate desktop executables and offline installers from a single shared codebase using compile-time preprocessor directives (`#if BUILD_ADMIN` vs `#if BUILD_USER` defined in `src/SVLL-IT-Workstation.csproj` and `src/BuildConstants.cs`):

| Capability / Component | Admin Edition (`BUILD_ADMIN`) | User Edition (`BUILD_USER`) |
|---|---|---|
| **Executable & Install Folder** | `SVLL-IT-Workstation-Admin.exe`<br>`C:\Program Files\ShreeVasuLogistics\ITWorkstationAdmin` | `SVLL-IT-Workstation-User.exe`<br>`C:\Program Files\ShreeVasuLogistics\ITWorkstation` |
| **Figma Fluent 2.0 UI (Light & Dark)** | Yes (`ADMIN NOC v1.5.9`) | Yes (`USER SUITE v1.5.9`) |
| **Executive Dashboard, Task Mgr, Speed Test, ERP Check** | Yes | Yes |
| **Network Profiles, Subnet Scanner, Wi-Fi, LAN Shares** | Yes | Yes |
| **RAM Turbo Booster, Temp Cleanup, Disk TRIM, Spooler Reset** | Yes | Yes |
| **Helpdesk Ticketing, AI IT Copilot, Fast File Share (`:5056`)** | Yes | Yes |
| **Unattended Remote Agent (`NeonAgent` service + `Mesh Agent`)** | Explicitly disabled on Admin PC (`EnsureDisabledOnAdminHost`) for security | Installed & auto-healed continuously (`SvllWindowsService` / `NeonAgentService` / `MeshAgentService`) |
| **24/7 Office Network Monitor + Yesterday/Week/Month SLA Reports** | **Exclusive (`#if BUILD_ADMIN`)** | Not compiled into binary |
| **Fleet Command NOC, 60 FPS Remote Desktop, Terminal & Files (`:5055`)** | **Exclusive (`Hub_AdminCenter` + `SvllMeshListener`)** | Self-Service Assistance Client only (`RemoteClient`) |
| **46-NVR CCTV Video Wall & Camera Diagnostics (`LibVLCSharp`)** | Unlocked after Admin auth | Admin Password Protected |
| **Zero-Trust Security, CIS Hardening, USB DLP, Port Threat Hunter** | **Exclusive (`Hub_Security`)** | Not compiled into binary |
| **Hub 10 Server Management, Repo Vault, USB Depot, OS Repair Studio** | **Exclusive (`#if BUILD_ADMIN`)** | Not compiled into binary |

---

## 2. How to Use the Tool (Operator & End-User Manual)

### 2.1 Global Workspace Shell (`src/MainWindow.cs` & `src/SvllThemeEngine.cs`)
- **Top Status Bar:** Shows active edition badge, hostname/username, LAN IP & detected default gateway, live `CPU %` & `RAM %`, system health pill, and colored 1-click controls: **Boost**, **Ctrl+K** (Command Palette), **Locked / Admin** toggle, **Light / Dark** theme toggle (syncs WPF-UI dictionaries + Windows DWM dark title bar), **Quick ▾** jump menu, **Updates**, and **Task Mgr**.
- **Left Navigation Rail:** 276px sidebar with a live **Filter hubs & tools...** search box that filters all hubs and tools instantaneously.
- **Ctrl+K Command Palette:** Opens fuzzy command search to jump directly to any screen, tool, or remediation command.
- **Embedded Terminal Drawer (Bottom Bar):** Collapsible PowerShell / CMD command console integrated at the bottom of the workspace with command history (`↑` / `↓`).
- **Admin Authentication Lock:** Privileged consoles require Admin unlock (`AdminAuthService`). Default credentials:
  - **Admin ID:** `Admin`
  - **Default Admin Password:** `ASTA@#9131` (stored hashed with 16-byte random salt in `admin_security.json`; automatically re-locks after **15 minutes** of inactivity).

### 2.2 Hub-by-Hub Functional Guide

| Hub ID | Title | Key Sub-Tools & How to Use Them |
|---|---|---|
| `Hub_Monitoring` | **Live Monitoring & Health** | **Executive Dashboard** (CPU/RAM/Net Rx-Tx real-time sparklines, multi-drive capacity bars, top 6 RAM processes, 8 semantic color Quick Action tiles), **Task Manager & Processes** (virtualized grid, kill/end task), **24/7 Office Network Monitor** *(Admin only)*, **ERP Connection Check**, **Internet Speed Test** (CDN ingress bandwidth + jitter). |
| `Hub_Network` | **Network & Wi-Fi Support** | **IPConfig & Netsh** (1-click DNS/Winsock/ARP reset), **Network & DNS Profiles** (save & apply static IP/DNS presets per branch), **Subnet IP Scanner**, **Bandwidth Hog Hunter** *(Admin only)*, **Wi-Fi Diagnostics**, **LAN File Shares**. |
| `Hub_Optimization` | **PC Speed & Cleanup** | **RAM & CPU Booster** (`EmptyWorkingSet` trim + process cleanup + Ultimate Performance power plan), **Disk & Temp Purge**, **Storage & TRIM** (`fsutil` / S.M.A.R.T.), **Windows Updates**, **WinUtil Tweaks / Windows Features / Baseline Profiles** *(Admin only)*. |
| `Hub_Diagnostics` | **Fleet Diagnostics / Self-Service** | **Print Spooler Fix** (stops Spooler, clears `System32\Spool\Printers\*`, restarts service), **PC Health & Battery**, **Windows OS Repair** (SFC / DISM), **Drive Health Check**, **IT Remote Assistance**, **Support Bundle ZIP**, **Services / Event Log / Asset Passport QR** *(Admin only)*. |
| `Hub_Helpdesk` | **IT Helpdesk & Tickets** | **Submit IT Complaint** & **My Support Tickets** (synced to Relay SQLite DB, receives Admin toast notifications when resolved), **AI IT Copilot** (natural-language triage + automated action execution), **Barcode Scanner / Generator**, **Active Helpdesk Tickets (Admin)**. |
| `Hub_Playbook` | **Command Playbook / Daily Help** | **Daily PC & Network Solutions** (guided 1-click user fixes), **Fast LAN File Share** (direct TCP port `5056` P2P high-speed file transfer), **Approved Software Store** (WinGet + cURL silent installs), plus Admin **New PC Setup Wizard**, **USB Depot & Driver Finder**, **App Uninstaller**, and **Local Users & Vault**. |
| `Hub_Security` | **Endpoint Security & Hardening** *(Admin)* | **Process & Ransomware Shield**, **CIS Security Hardening**, **USB Endpoint DLP Guardian**, **Socket & Port Threat Hunter**, **Incident Forensics Collector**, **SSL/TLS & Domain Health Inspector**. |
| `Hub_Cctv` | **CCTV & NVR Surveillance** | Supports up to **46 NVRs** across branch campuses (`Hikvision`, `CP PLUS`, `Dahua`, `Uniview`, generic RTSP/ONVIF). Switch layouts (`1x1` up to `5x5`), double-click any camera cell to toggle 1x1 Full-HD Main Stream focus vs Sub-Stream multi-grid, digital zoom, multi-day NVR playback, and automated **CCTV Diagnostic & Health Studio** HTML/PDF audit reports. |
| `Hub_AdminCenter` | **Admin Command Center** | **Fleet & Remote Control**: Live fleet inventory synced from Relay (`:5000`) + direct `NeonAgent` TCP (`:5055`) connections; launch **AegisMesh 60 FPS Remote Desktop** (multi-monitor picker, quality presets, clipboard sync), **Remote Terminal**, **Remote File Manager**, **Remote Process Manager**, **Deep OS Repair Studio**, **Roomy Storage Analyzer**, **Stirling-PDF Studio**, **Prism Download Manager**, **Secret Knowledge Vault**, **Filee Deep Search**, and **GitHub Repo Store**. |
| `Hub_ServerManagement` | **Hub 10: Server Management** *(Admin)* | Centralized server health check, restart/service controls, relay security policy editor (idle timeout, max failed attempts, lockout seconds, password rotation). |

### 2.3 Using the 24/7 Office Network Monitor & Historical Reporting (Admin Only)
1. Navigate to **Hub 1 -> 24/7 Office Network Monitor**.
2. Click **Auto-Discover Office Presets** (auto-detects your local default gateway, `192.168.10.222` relay, `8.8.8.8`, `1.1.1.1`, `208.67.222.222`) or add custom switches, NVRs, printers, and ERP servers (`Host`, `Category`, `Description`) and click **+ Add Office Node**.
3. Set polling **Interval** (`1s`–`10s`), toggle **Auto-Run 24/7** and **Chime On** (alerts on `2+` consecutive drops), and filter by host search, category, or **Alerts / Loss Only**.
4. **Live Matrix & Waveform:** Click any host row in the live table to inspect its **60-probe RTT & Drop waveform**, live **Jitter**, **Packet Loss %**, **SLA Uptime %**, **Total Uptime**, **Total Downtime**, **Current Streak**, and **When Packet Loss Happened** (exact start, recovery, duration, and failure reason logged in the **Incident Timeline**).
5. **Previous Day (`Yesterday`) & Day / Week / Month Reports:**
   - Every probe continuously rolls up into `network_history_daily.json` (90-day retention).
   - The bottom **Previous Day Network Report & Historical SLA Archive** panel defaults to **Yesterday**, displaying SLA %, accumulated uptime/downtime, total drops/outages, worst node, and a per-host historical table.
   - Switch between **Yesterday**, **Today**, **Last 7 Days (Weekly)**, and **Last 30 Days (Monthly)** via the dropdown.
   - Click **Export Day**, **Export Week**, or **Export Month** to save an **Executive Printable HTML Report (`.html`)**, **CSV (`.csv`)**, or **JSON (`.json`)**.

---

## 3. Server Infrastructure, Ports & Configuration Reference

### 3.1 System Topology & Port Map

| Service / Channel | Port / Protocol | Bind / Endpoint | Purpose |
|---|---|---|---|
| **SVLL Relay Server** (`SvllRelay`) | **TCP `5000`** (`HTTP`) | `http://<server-ip>:5000` | Fleet heartbeats, SQLite DB (`Devices`, `Tickets`), installer downloads (`/u`, `/a`, `/download/*`), `/api/version`, authenticated Admin Web Dashboard (`/panel`). |
| **MeshCentral Web & Agent Gateway** | **TCP `8086`** (`HTTPS/WSS`) | `https://<server-ip>:8086` | HTML5 browser remote desktop, SYSTEM-level terminal, file browser, `MeshAgent` broker. |
| **NEON v2.0 Direct Agent Listener** (`SvllMeshListener`) | **TCP `5055`** (`TCP/TLS stream`) | Admin listener & User P2P | 60 FPS desktop streaming, multi-monitor switch, interactive remote shell, process manager, clipboard sync, acoustic beacons. |
| **Turbo LAN File Share** | **TCP `5056`** (`Raw TCP Stream`) | Peer-to-peer LAN | Line-rate direct workstation-to-workstation file transfers. |
| **Windows Remote Desktop (RDP)** | **TCP `3389`** | LAN Fallback | Enabled by User installer (`fDenyTSConnections = 0`) as secondary admin fallback. |
| **Cloudflare Quick / Named Tunnel** *(optional WAN)* | Outbound `443` | `DefaultRelayUrl` | Exposes local port `5000` Relay securely to remote/branch endpoints when off-LAN. |

### 3.2 Server-Side Locations & Files

| Component | Exact Server Path / Config Key | What It Controls |
|---|---|---|
| **Relay Deployment Folder** | `C:\svll-relay\` | Hosts published `SvllRelayServer.dll` / `.exe`, `install-user.ps1`, `install-admin.ps1`, `install.ps1`. |
| **Relay Windows Service** | Service Name: `SvllRelay` | Installed via `sc.exe create SvllRelay binpath="dotnet C:\svll-relay\SvllRelayServer.dll --urls http://0.0.0.0:5000" start=auto`. |
| **Relay Installer Drop Folder** | `C:\svll-relay\downloads\` | Relay dynamically scans this directory (and repo `release\`) to compute `/api/version` and serve latest `User` / `Admin` `.exe` & `MeshService64.exe`. |
| **Relay Database** | `C:\svll-relay\svll_relay.db` *(SQLite)* | Tables: `Devices` (fleet inventory, IP, serial, specs, RemoteId, AppVersion) and `Tickets` (helpdesk tickets, AI triage logs, admin replies). |
| **Relay Security Config** | `C:\svll-relay\relay_security.json` *(or `%SVLL_RELAY_DATA_DIR%`)* | Stores Web Panel admin password PBKDF2/SHA hash + salt, idle timeout minutes (`15`), max failed logins (`5`), lockout duration (`60s`). |
| **Relay API Auth Key** | `RelayConfig.ApiKey` in `backend/SvllRelayServer/Program.cs` | Requires HTTP header `X-SVLL-Key: SVLL-RELAY-KEY-2026-KUNAL` for `/api/heartbeat`, `/api/fleet`, `/api/tickets`, `/api/ticket/*`, `/api/device/*`. |
| **Relay Dashboard HTML UI** | `backend/SvllRelayServer/DashboardHtml.cs` | Renders login gate (`/panel/login`) and protected Web Command Center UI. Update via `backend/SvllRelayServer/deploy_updated_relay.bat` as Administrator. |
| **MeshCentral Server Config** | `C:\meshcentral\meshcentral-data\config.json` | Configures HTTPS port `8086`, `cert` hostname/IP (`192.168.10.222`), `newAccounts: false` (public signup disabled), `webrtc: true`, `sessionTime: 15`, `cookieIpCheck: true`. |
| **MeshCentral Custom UI Theme** | `C:\meshcentral\meshcentral-web\public\scripts\custom.js` | Synced from `backend/meshcentral-theme/public/scripts/custom.js`; injects SVLL branding & Relay portal bridge inside MeshCentral UI. |

### 3.3 Endpoint (Client) Files, Registry & Persistence

| Store / Artifact | Exact Location on Workstation | Purpose |
|---|---|---|
| **System-Wide Relay Profile** | `C:\ProgramData\SVLL-IT-Workstation\admin_security.json` | Written by installers (`install-user.ps1` / `install-admin.ps1`); overrides user Relay URL so all Windows profiles find the server immediately. |
| **User Profile Data & Logs** | `%AppData%\SVLL_IT_Workstation\` | Stores `admin_security.json`, `device_action_history.log`, `theme.pref`, `relay_client_state.json`, `cctv_nvr_devices.json`, `watchdog_targets.json`, `office_network_incidents.json`, `office_network_monitor.json`, and **`network_history_daily.json`** (90-day SLA archive). |
| **Multicore JIT Cache** | `%LocalAppData%\SVLL_IT_Workstation\JitProfile\svll_workstation.jitprofile` | Pre-records startup JIT compilation profile for rapid UI launch. |
| **Windows Background Service** | Service Name: `NeonAgent` | Protected by `LockedServiceSddl` in `src/SvllWindowsService.cs` (`SY` & `BA` full control; `IU`/`AU` query-only so standard users cannot stop/disable telemetry). |
| **Scheduled Logon Tray Task** | Task Scheduler: `SVLL-NEON-Tray` | Runs User tray companion reliably under active user session (respects Windows Startup App disabled state if toggled off by user). |
| **MeshCentral Service & Key** | `C:\Program Files\Mesh Agent\MeshAgent.exe`<br>`HKLM\SOFTWARE\Open Source\MeshAgent` | Registers NodeID (`meshagent.msh` / `.msh`) with MeshCentral `:8086` on User PCs; automatically stopped/disabled on Admin PCs. |

### 3.4 Relay HTTP API Reference

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/health` | Public | Server liveness probe & uptime JSON |
| `GET` | `/api/version` | Public | Returns latest `version`, `adminVersion`, `userVersion`, download URLs, and filenames |
| `GET` | `/u`, `/user`, `/install` | Public | Serves `install-user.ps1` to PowerShell (or redirects browser to `/download/user`) |
| `GET` | `/a`, `/admin` | Public | Serves `install-admin.ps1` to PowerShell (or redirects browser to `/download/admin`) |
| `GET` | `/download/user`, `/download/admin`, `/download/meshagent` | Public | Streams signed `.exe` installers with HTTP range support |
| `POST` | `/api/heartbeat` | `X-SVLL-Key` | Endpoint check-in every 60s; returns self-healing provisioning commands if agent is missing |
| `GET` | `/api/fleet` | `X-SVLL-Key` | Live fleet device inventory (marks devices `Offline` after 5 min without heartbeat) |
| `POST` | `/api/ticket` | `X-SVLL-Key` | Submits user helpdesk ticket + diagnostics + AI triage transcript |
| `GET` | `/api/tickets`, `/api/ticket/{id}/reply` | `X-SVLL-Key` | Admin ticket queue & user reply polling |
| `PATCH` | `/api/ticket/{cloudTicketId}` | `X-SVLL-Key` | Updates status, Admin notes, and sends reply back to user |
| `DELETE` | `/api/device/{hostname}` | `X-SVLL-Key` | Removes retired machine from Relay DB |
| `GET` | `/`, `/panel` | Admin Cookie | Protected Web Command Center Dashboard |
| `GET/POST` | `/panel/api/*` | Admin Cookie / `X-SVLL-Key` | Web Panel fleet view, ticket replies, device edits/deletes, and server security policy updates |

---

## 4. Setting Up & Deploying on Other Organizations (Multi-Org Onboarding Playbook)

To deploy this entire workstation, relay, and remote-control stack cleanly for a **new company / tenant / client organization** (isolated from Shree Vasu Logistics infrastructure), follow these 6 steps in order.

### Step 1 — Rotate All Secrets, Passwords & API Keys (Critical)
Before building binaries for another organization, generate a **new unique API key, Admin password, and Remote password** so the new org cannot authenticate to or share secrets with your existing deployment:

1. **`src/BuildConstants.cs`:**
   - Change `RelayApiKey` (e.g. `"ORG2-RELAY-KEY-2026-<RANDOM>"`).
   - Change `DefaultRemotePassword`.
2. **`backend/SvllRelayServer/Program.cs`:**
   - Set `RelayConfig.ApiKey` to the **exact same value** as `BuildConstants.RelayApiKey`.
   - Update `DeviceRecord.RemotePassword` default and `TicketRecord` default `AssignedTechnician`.
3. **Admin Unlock Credentials:**
   - Update `DefaultAdminPassword` in `src/AdminAuthService.cs` **and** `DefaultAdminPass` in `backend/SvllRelayServer/PanelAuthService.cs`.

### Step 2 — Rebrand Application Identity, GUIDs & Install Paths
Update branding so the new organization's installer creates its own Start Menu entries, install directory, Windows uninstall/upgrade identity, and code-signing certificate:

1. **`src/SVLL-IT-Workstation.csproj`:**
   - Update `<Authors>`, `<Company>`, `<Product>`, `<Description>`, and `<Copyright>`.
   - Replace `src/app.ico`, `src/svll_brand_logo.png`, `src/svll_brand_banner.png`, `src/svll_logo.jpg`, and `installer/app_logo.ico`.
2. **Inno Setup Installers (`installer/SVLL-IT-Workstation-Admin.iss` & `installer/SVLL-IT-Workstation-User.iss`):**
   - **Generate 2 brand-new `AppId` GUIDs** (never reuse `{{5E97D4B6-...}}` or `{{8B31E97C-...}}` across different organizations).
   - Update `#define MyAppName`, `#define MyAppPublisher`, `#define MyAppURL`, `DefaultDirName` (e.g. `{autopf}\<NewOrgName>\ITWorkstationAdmin`), and `OutputBaseFilename`.
3. **UI Titles & Design Tokens:**
   - Update brand strings/footer (`BuildDeveloperAttributionCard`) in `src/MainWindow.cs` and edition badges in `src/BuildConstants.cs`.
4. **Code-Signing Certificate (`scripts/make_project.ps1`):**
   - Change the certificate subject filter/creation (`CN=<NewOrgName>, O=<NewOrgName>`) or plug in your new org's commercial EV/OV Code Signing certificate so Windows SmartScreen & Endpoint AV trust all signed binaries.

### Step 3 — Provision the New Organization's Server (`SvllRelay` + `MeshCentral`)
On the new organization's always-on **Windows Server / Office NAS / Cloud VM**:

1. **Install Prerequisites:**
   - **.NET 9 SDK / Hosting Bundle + ASP.NET Core Runtime** (`https://dotnet.microsoft.com/download/dotnet/9.0`)
   - **Node.js LTS** (for MeshCentral)
2. **Deploy SVLL Relay Server (Port `5000`):**
   - Publish `backend/SvllRelayServer/SvllRelayServer.csproj` (`dotnet publish -c Release -o C:\svll-relay`) and copy to `C:\svll-relay\`.
   - Run as Administrator on the server:
     ```powershell
     New-NetFirewallRule -DisplayName "Org Relay Server (5000)" -Direction Inbound -Protocol TCP -LocalPort 5000 -Action Allow
     sc.exe create SvllRelay binpath="dotnet C:\svll-relay\SvllRelayServer.dll --urls http://0.0.0.0:5000" start=auto
     sc.exe start SvllRelay
     ```
   - Verify via browser: `http://<new-server-ip>:5000/api/health`.
3. **Deploy MeshCentral Server (Port `8086`):**
   - Initialize MeshCentral in `C:\meshcentral`, configure `C:\meshcentral\meshcentral-data\config.json` with `"cert": "<new-server-ip-or-fqdn>"`, `"port": 8086`, `"aliasPort": 8086`, `"newAccounts": false`, and your organization's `title` / `title2`.
   - Open TCP port `8086` inbound in Windows Firewall.
   - Log into `https://<new-server-ip>:8086`, create the IT Admin user, and **download that server's unique `MeshService64.exe` (Windows x64 MeshAgent)** (its embedded `.msh` mesh key is cryptographically tied to the new MeshCentral server).
   - Place the downloaded `MeshService64.exe` into BOTH `src\tools\MeshService64.exe` (before compiling installers) AND `C:\svll-relay\downloads\MeshService64.exe`.
4. *(Optional WAN Access)* **Configure Reverse Proxy / Cloudflare Tunnel:**
   - Point a Cloudflare Tunnel (`cloudflared`) or corporate HTTPS reverse proxy to `http://127.0.0.1:5000` (Relay) and `https://127.0.0.1:8086` (MeshCentral) if remote laptops need check-in outside the office LAN.

### Step 4 — Point Source & Deployment Scripts to the New Org Server
Replace hardcoded `192.168.10.222` / Cloudflare default URLs in:
1. **`src/BuildConstants.cs`:**
   - `DefaultRelayUrl = "https://<new-org-relay-url>"` *(or `"http://<new-server-ip>:5000"`)*
   - `DefaultMeshCentralUrl = "https://<new-server-ip-or-fqdn>:8086"`
2. **One-Click Deployment Scripts:**
   - Update fallback `$ServerUrl` in `install-admin.ps1`, `install-user.ps1`, `install.ps1`, and copy the updated scripts into `C:\svll-relay\`.
3. **Web Portal Snippets:**
   - Update display URLs & `MeshCentral` links in `backend/SvllRelayServer/DashboardHtml.cs` and `backend/meshcentral-theme/public/scripts/custom.js`.
4. *(Optional)* Customize `BuildPresetOfficeTargets()` in `src/MainWindow.Watchdog.cs` and pre-seed campus CCTV NVRs / branch defaults (`MainWindow.CctvNvr.cs`, `MainWindow.Provisioning.cs`).

### Step 5 — Antivirus / EDR Allowlisting (Seqrite EPS, Defender, CrowdStrike, etc.)
The installer intentionally avoids PowerShell AV-tampering scripts (which trigger false PUA/behavioral alerts). On corporate networks using **Seqrite Endpoint Security** or strict application control:
1. Push `installer\svll_cert.cer` to `LocalMachine\Root` and `LocalMachine\TrustedPublisher` via GPO (or run `1-Click_Trust_Corporate_Certificate.bat` from the USB Offline Kit).
2. Add **Folder & File Exclusions** in the organization's AV management console:
   - `C:\Program Files\<OrgFolder>\ITWorkstation\`
   - `C:\Program Files\<OrgFolder>\ITWorkstationAdmin\`
   - `C:\Program Files\Mesh Agent\` (specifically `MeshAgent.exe` if Seqrite flags `PUA.MeshAgent`)
3. Allow LAN Firewall TCP ports `5000`, `5055`, `5056`, `8086`, and `3389`.

### Step 6 — Build, Verify & Roll Out to Target Endpoints
1. **Run Automated Tests:**
   ```powershell
   dotnet test tests\SVLL-IT-Workstation.Tests\SVLL-IT-Workstation.Tests.csproj
   ```
2. **Build Dual Signed Offline Installers + USB Deployment Kit:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\make_project.ps1
   ```
3. **Deploy to Machines (3 Options):**
   - **LAN 1-Click PowerShell (Fastest):**
     - Employee/User PC (Run as Admin): `irm http://<new-server-ip>:5000/u | iex`
     - IT Admin PC (Run as Admin): `irm http://<new-server-ip>:5000/a | iex`
   - **Browser Download:** Visit `http://<new-server-ip>:5000/download/user` or `/download/admin`.
   - **GPO / Offline USB Kit:** Copy `release\SVLL-USB-Offline-Deployment-Kit` and run silently with:
     ```bat
     SVLL-IT-Workstation-User-v1.5.9-Setup.exe /SILENT /NORESTART /CLOSEAPPLICATIONS /SP-
     ```

---

## 5. CLI Automation Flags, Backup & Maintenance

### 5.1 Supported Executable CLI Flags (`src/App.cs`)
- `--service` — Runs as `NeonAgent` Windows Service (`SvllWindowsService`).
- `--install-daemon` / `--install-unattended` — Configures unattended `NeonAgent` service, SDDL service lock, firewall rules (`5055`/`5056`), and tray registration cleanly during install.
- `--daemon` — Headless background daemon mode (firewall, `FastFileShare :5056`, `CloudSyncService`, `NeonAgent`).
- `--minimized` — Launches UI minimized cleanly to taskbar.
- `--uninstall-admin` — Performs protected Admin uninstallation cleanup.
- Standalone Mini-App Launchers: `--stirling` (`--pdf`), `--prism` (`--download`), `--secret` (`--knowledge`), `--filee` (`--organizer`), `--roomy` (`--cleanup`), or `--tool <name>`.

### 5.2 Server Backup & Disaster Recovery Checklist
Back up these files daily so migrating servers takes under 5 minutes:
1. `C:\svll-relay\svll_relay.db` (all endpoints + helpdesk history)
2. `C:\svll-relay\relay_security.json` (Relay panel admin password & lockout policy)
3. `C:\meshcentral\meshcentral-data\` (MeshCentral root certificates, agent keys, device groups — losing this disconnects existing agents until reinstalled)
4. `%AppData%\SVLL_IT_Workstation\network_history_daily.json`, `cctv_nvr_devices.json`, and `watchdog_targets.json` on the primary Admin NOC PC.
