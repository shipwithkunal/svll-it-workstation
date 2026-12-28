# SVLL IT Support Workstation (v1.6.4)

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-blue.svg)](https://microsoft.com)
[![Framework](https://img.shields.io/badge/Framework-.NET%209.0%20WPF%20%2B%20Rust-purple.svg)](https://dotnet.microsoft.com)
[![Tests](https://img.shields.io/badge/Tests-100%2F100%20Passing-brightgreen.svg)](#running-tests)
[![Release](https://img.shields.io/badge/Release-v1.6.4-success.svg)](https://github.com/shipwithkunal/svll-it-workstation/releases/tag/v1.6.4)
[![Editions](https://img.shields.io/badge/Editions-User%20%7C%20Admin-blueviolet.svg)](#)

> **Enterprise IT Operations, Fleet Telemetry, NEON Agent Remote Desktop (Rust DXGI/SIMD Accelerated) & Zero-Touch Self-Healing Platform**  
> Developed for **Shree Vasu Logistics Limited (SVLL)** by **Kunal Turkar** (`shipwithkunal`).

---

## What's New in v1.6.4

- **Rust Native Tool Engines (`svll_core.dll`)**: Accelerated USB Depot folder scanning, `/24` & host-batch Win32 ICMP Ping (`IcmpSendEcho`), native TCP Socket Table (`GetExtendedTcpTable`), Process Threat + SHA-256 hashing (`ToolHelp` + `sha2`), Turbo Boost Working-Set trimming (`EmptyWorkingSet`), and parallel Storage Analysis & Purge inside Rust.
- **CCTV Lag & Responsiveness Fix**: Moved `LibVLC` initialization off the UI thread (`EnsureLibVlcInitializedAsync`), paginated the 46-NVR sidebar to 14 cards/page with instant search, pre-probed NVR connectivity in Rust batches, and fixed white-on-white toolbar buttons.
- **USB Depot Rewrite & Customization**: Fixed the Browse Folder double-scan race, defaulted strictly to **Selected Folder Only** (`Include Subfolders` opt-in), and added Individual File Picker, Extension Filters, Queue Reordering (`Move Up/Down`), inline switch presets, and saved JSON Queue Profiles.
- **Enterprise Figma Hub UI & Button Contrast Fix**: Upgraded 35+ line-by-line tool command rows across Hubs into interactive 2/3-column Enterprise Action Card Grids (`CreateEnterpriseActionCard`) with live reclaimable sizes and enforced readable foreground/background contrast globally in `SvllThemeEngine.cs`.
- **Lean Dual Packaging (~85% Smaller User Setup)**: Eliminated 970+ MB of redundant third-party source repos & duplicate external runtimes while preserving 100% of Hub 1–10 built-in native WPF tools (`Filee`, `Stirling-PDF`, `Prism`, `Roomy`, `Secret Knowledge Vault`).

---

## Screenshots

### Executive IT Operations Hub (Light & Dark Material 3)

| Light Mode | Obsidian Dark Mode |
| :---: | :---: |
| ![Executive Dashboard — Light Mode](docs/screenshots/01-dashboard-overview.png) | ![Executive Dashboard — Dark Mode](docs/screenshots/06-dark-mode-dashboard.png) |

### Core Built-In Modules

| Argus Task Manager & Hardware Telemetry | Sniffnet Live Traffic & 3-ISP Monitor |
| :---: | :---: |
| ![Argus Task Manager](docs/screenshots/02-argus-task-manager.png) | ![Sniffnet Live Monitor](docs/screenshots/03-sniffnet-network-monitor.png) |

### Remote Fleet & Web Operations Portals

| SVLL Fleet & NEON Agent Relay Panel (`:5000` / `:8443`) | SVLL IT Fleet Support Web Portal (`:8086` / `:443`) |
| :---: | :---: |
| ![SVLL Fleet Relay Web Console](docs/screenshots/04-relay-web-console.png) | ![SVLL IT Fleet Support Portal](docs/screenshots/05-meshcentral-portal.png) |

### Visual Overview & Architecture Deck

![SVLL IT Workstation — Overview & Architecture](presentation/SVLL-Page1-Overview.jpg)
![SVLL IT Workstation — Complete Tool & Module Details](presentation/SVLL-Page2-Details.jpg)

---

## What's New in v1.6.3

- **Full Admin Hub 1–6 Parity in User Edition (Scoped Cleanly)**:
  - Unlocked all Hub 2–6 Admin tools for User workstations: **Bandwidth Hog Hunter** (`SocketInspector` in Hub 2), **WinUtil Tweaks**, **Windows Features**, **Baseline Profiles** (Hub 3), **Argus Task Manager Pro**, **Windows Services**, **Event Log Analyzer**, **Asset Passport & QR** (Hub 4), and **New PC Setup Wizard**, **IT Command Playbook**, **USB Depot & Driver Finder**, **App Uninstaller & Force Purge**, and **Local Users & Vault** (Hub 6).
  - Kept **Sniffnet & 24/7 Selective Ping** (Hub 1) strictly Admin-only, and removed **LAN File Shares** (`LanShares`) from Hub 2.
- **Zero-Hang PowerShell Installer (`[2/3]` Fix) & Any-Network Resiliency**:
  - Eliminated the silent-upgrade hang at step `[2/3]` by stopping locked services/processes non-blockingly (`sc.exe stop` + `taskkill`), removing `/RESTARTAPPLICATIONS`, polling `$proc.HasExited` cleanly with bounded timeouts, making `--install-unattended` exit deterministically (`Environment.Exit(0)` + 25s watchdog), and running `[Run]` `--install-unattended` non-blockingly (`nowait`).
  - Added fast 1.5s/3s endpoint auto-discovery (`LAN Relay` -> `GitHub Releases v1.6.3` -> `Tailscale Funnel :8443`) so **one `irm` command works on ANY network (inside or outside corporate LAN)** without waiting on dead LAN IPs.

## What's New in v1.6.2

- **Low-Latency Rust DXGI Capture (`svll_core.dll`) & Non-Blocking NEON Pipeline**:
  - Switched steady-state DXGI capture (`svll_capture_dxgi_jpeg`) to non-blocking `AcquireNextFrame(0, ...)` and short-circuited cursor-only / unchanged frames *before* GPU-to-CPU `CopyResource`/`Map`, cutting idle checks from ~`18.4 ms` to **`0.02 ms`**.
  - Added linear cache-friendly `prepare_tight_bgra` scaling, `SamplingFactor::F_2_2`, and `last_jpeg` caching alongside a `_bgraSpare` swap in `MeshRemoteDesktopWindow` (zero per-frame LOH pixel buffer allocation).
  - Replaced `BelowNormal` worker throttling and dropped `screen_frame` requests in `NeonAgentService` with a non-dropping `_hasPendingCapture` coalescer (`CaptureAndSendPendingFrameAsync`).
- **Zero Unwanted CCTV Popups (`CanStartEmbeddedVlcPlayback`)**:
  - Gated `LibVLCSharp.WPF` `MediaPlayer.Play()` on `IsCctvLiveWallHosted`, visible `VideoView`, valid `PresentationSource`, and non-zero `mp.Hwnd`, eliminating detached `VLC (Direct3D11 output)` popup windows that flashed open and closed.
- **Reliable Agent Reflection & In-Place Upgrade Binding**:
  - Updated `SvllWindowsService` (`NeonAgent`) to start `NeonAgentService` (`:5055`), `TurboTransfer` (`:5056`), and an immediate telemetry heartbeat on startup, reset locked service/folder ACLs during upgrades, resolve each host's unique `MeshNodeId` via `MeshAgent.exe -nodeid`, and flush `--install-unattended` heartbeats before installer exit.
- **Tailscale Funnel & WebRTC P2P Web Console Tuning**:
  - Updated [apply_mesh_config.js](backend/meshcentral-theme/apply_mesh_config.js) with `settings.ignoreAgentHashCheck = true`, `settings.webrtc = true` (Cloudflare/Google STUN), `wsCompression = false`, `trustedProxy = ["127.0.0.1", "::1"]`, `allowedOrigin = true`, and dark-mode styling for `Files` (`#p13filetable`), `Registry` (`#p9`), and `Events`.

---

## Overview & Dual Editions

**SVLL IT Support Workstation v1.6.3** pairs a **.NET 9 WPF (`net9.0-windows7.0`)** desktop suite with a **native Rust (`svll_core.dll`)** capture/codec library for endpoint self-healing, fleet telemetry, multi-campus CCTV/NVR monitoring, and remote desktop support.

- **User Workstation Edition (`SVLL-IT-Workstation-User`)**:
  - Full **Hub 1–6** suite (excluding Hub 1 Sniffnet & Hub 2 SMB LAN File Shares): system health & Argus Task Manager Pro, Bandwidth Hog Hunter, WinUtil Tweaks & Baseline Profiles, Windows Services & Event Log Analyzer, Asset Passport & QR, Setup Wizard, Command Playbook, USB Depot, App Uninstaller, AI Quick Support Copilot, IT Helpdesk ticketing, and background **NEON Agent** (`NeonAgent` Windows Service + port `5055`/`5056`).
- **Admin Command Center Edition (`SVLL-IT-Workstation-Admin`)**:
  - Everything in User Edition plus **Hub 1 Sniffnet Live & 3-ISP Monitor**, **Hub 7 Security Shield**, **Hub 8 CCTV/NVR Wall** (46+ NVRs / 400+ channels), **Hub 9 Admin Command Center** (60 FPS NEON Remote Desktop, remote shell, file transfer, Repo Vault, Obscura Studio), and **Hub 10 Server Management Console**.

---

## 1-Click Deployment & Universal Remote Links (LAN + Off-LAN)

Run in an **elevated Windows PowerShell** prompt (works **both inside HQ LAN and on any external internet network** — auto-detects fastest route):

### User Workstation Edition (Employees & Branches)

- **Live Any-Network PowerShell 1-Liner (`v1.6.3`, Relay/WAN + LAN auto):**

  ```powershell
  irm https://tinyurl.com/svll-user-ps163 | iex
  ```

  *(Existing alias `irm https://tinyurl.com/fleet-user | iex` also points live to `v1.6.3`)*

- **GitHub PowerShell 1-Liner (Universal Alias):**

  ```powershell
  irm https://tinyurl.com/svll-gh-user163 | iex
  ```

- **Direct `.exe` Download (`v1.6.3`, Relay WAN/LAN):** <https://tinyurl.com/svll-user-exe163>
- **Direct `.exe` Download (`v1.6.3`, GitHub Release):** <https://tinyurl.com/svll-gh-userexe>

### Admin Command Center Edition (IT Engineers & NOC)

- **Live Any-Network PowerShell 1-Liner (`v1.6.3`, Relay/WAN + LAN auto):**

  ```powershell
  irm https://tinyurl.com/svll-admin-ps163 | iex
  ```

  *(Existing alias `irm https://tinyurl.com/fleet-admin | iex` also points live to `v1.6.3`)*

- **GitHub PowerShell 1-Liner (Universal Alias):**

  ```powershell
  irm https://tinyurl.com/svll-gh-admin163 | iex
  ```

- **Direct `.exe` Download (`v1.6.3`, Relay WAN/LAN):** <https://tinyurl.com/svll-admin-exe163>
- **Direct `.exe` Download (`v1.6.3`, GitHub Release):** <https://tinyurl.com/svll-gh-adminexe>

### Remote Access Web Portals (Works Both On-LAN & Off-LAN)

- **Remote Desktop & Fleet Portal (MeshCentral HTTPS):** <https://tinyurl.com/svll-remote-web> *(also <https://tinyurl.com/remote-fleet>)*
- **SVLL Fleet Relay & Install Panel (HTTPS):** <https://tinyurl.com/svll-relay-web>

---

## Architecture & Remote Access Flow

```mermaid
flowchart TD
    subgraph UserFleet["User Workstations (Offices & Pan-India Branches)"]
        UW["SVLL Workstation App (User v1.6.3)\n- Hub 1-6 Tools (ex. Sniffnet & Hub 2 LAN Shares)\n- Helpdesk Tickets & AI Copilot"]
        UD["NEON Agent Service (NeonAgent)\n- Rust svll_core.dll DXGI Capture + SIMD JPEG\n- Port 5055 Stream & Port 5056 Turbo Share\n- MeshAgent WAN/LAN Dual Binding"]
        UW <--> UD
    end

    subgraph AdminNOC["IT Admin Operations Center"]
        AC["SVLL Admin Command Center (Admin v1.6.3)\n- Zero-Alloc Rust JPEG->BGRA Viewer\n- Direct LAN TCP :5055 & WebRTC P2P\n- Multi-Campus CCTV/NVR Wall (LibVLC)"]
    end

    subgraph Gateway["SVLL Gateway & Tailscale Edge"]
        GW["SVLL Relay Server (:5000)\n- Fleet Telemetry & /api/version Auto-Update\n- Admin Web Panel & Ticket Sync"]
        MC["SVLL IT Fleet Portal (:8086)\n- Web Desktop, Terminal & Files"]
        TS["Tailscale Funnel Edge\n- :443 -> :8086 & :8443 -> :5000"]
        GW <--> TS
        MC <--> TS
    end

    UD == Direct LAN :5055 / WebRTC P2P ==> AC
    UD -->|Heartbeat & Auto-Update| GW
    AC -->|Fleet Sync & Commands| GW
    UD <-->|WSS Agent Tunnel| MC
```

---

## Building from Source & Running Tests

### Prerequisites

- Windows 10/11 or Windows Server (`x64`)
- **.NET 9.0 SDK** (`dotnet --version` >= 9.0)
- **Rust Toolchain** (`rustup` with `stable-x86_64-pc-windows-gnu`)
- **Inno Setup 6** (`ISCC.exe`)

### 1. Build Native Rust Core (`svll_core.dll`)

```powershell
cd native\svll_core
cargo build --release --target x86_64-pc-windows-gnu
Copy-Item target\x86_64-pc-windows-gnu\release\svll_core.dll ..\..\src\svll_core.dll -Force
```

### 2. Running Tests

```powershell
dotnet test tests\SVLL-IT-Workstation.Tests\SVLL-IT-Workstation.Tests.csproj
```

### 3. Build Dual Editions & Signed Installers

```powershell
powershell -ExecutionPolicy Bypass -File ".\scripts\make_project.ps1"
```

Outputs in `release\`:

- `SVLL-IT-Workstation-Admin-v1.6.3-Setup.exe`
- `SVLL-IT-Workstation-User-v1.6.3-Setup.exe`
- `CHECKSUMS.txt`

---

## Security & Credentials

- **Config Storage**: `C:\ProgramData\SVLL-IT-Workstation\admin_security.json`
- **Audit Logs**: `%APPDATA%\SVLL_IT_Workstation\device_action_history.log`

---

## Developer & Attribution

Developed and maintained by **Kunal Turkar** (`shipwithkunal` / `kunal.dev.stack@gmail.com`) for **Shree Vasu Logistics Limited (SVLL)**.
