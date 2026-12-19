# SVLL IT Support Workstation (v1.6.2)

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-blue.svg)](https://microsoft.com)
[![Framework](https://img.shields.io/badge/Framework-.NET%209.0%20WPF%20%2B%20Rust-purple.svg)](https://dotnet.microsoft.com)
[![Tests](https://img.shields.io/badge/Tests-99%2F99%20Passing-brightgreen.svg)](#running-tests)
[![Release](https://img.shields.io/badge/Release-v1.6.2-success.svg)](https://github.com/shipwithkunal/svll-it-workstation/releases/tag/v1.6.2)
[![Editions](https://img.shields.io/badge/Editions-User%20%7C%20Admin-blueviolet.svg)](#)

> **Enterprise IT Operations, Fleet Telemetry, NEON Agent Remote Desktop (Rust DXGI/SIMD Accelerated) & Zero-Touch Self-Healing Platform**  
> Developed for **Shree Vasu Logistics Limited (SVLL)** by **Kunal Turkar** (`shipwithkunal`).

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

**SVLL IT Support Workstation v1.6.2** pairs a **.NET 9 WPF (`net9.0-windows7.0`)** desktop suite with a **native Rust (`svll_core.dll`)** capture/codec library for endpoint self-healing, fleet telemetry, multi-campus CCTV/NVR monitoring, and remote desktop support.

- **User Workstation Edition (`SVLL-IT-Workstation-User`)**:
  - System health scoring, 1-click RAM/temp optimization, network & Wi-Fi triage, OS/printer/spooler repairs, USB DLP & security hardening, AI Quick Support Copilot, IT Helpdesk ticketing, and background **NEON Agent** (`NeonAgent` Windows Service + port `5055`/`5056`).
- **Admin Command Center Edition (`SVLL-IT-Workstation-Admin`)**:
  - Everything in User Edition plus **Hub 7 Admin Command Center** (live fleet telemetry, 60 FPS NEON Remote Desktop, remote shell, file transfer, process manager, silent bulk upgrades), **Hub 7 CCTV/NVR Wall** (46+ NVRs / 400+ channels), **Argus Task Manager**, **Sniffnet Live Packet & 3-ISP Monitor**, and **Helpdesk Admin Desk**.

---

## 1-Click Deployment (PowerShell)

Run in an **elevated Windows PowerShell** prompt:

### User Workstation Edition (Employees & Branches)
From **any pan-India / external network** (Tailscale Funnel):
```powershell
irm https://dt-asta.tail1b7972.ts.net:8443/u | iex
```
From **GitHub**:
```powershell
irm https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-user.ps1 | iex
```
From the **corporate HQ LAN Relay**:
```powershell
irm http://192.168.10.222:5000/u | iex
```

### Admin Command Center Edition (IT Engineers & NOC)
From **any pan-India / external network**:
```powershell
irm https://dt-asta.tail1b7972.ts.net:8443/a | iex
```
From **GitHub**:
```powershell
irm https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-admin.ps1 | iex
```
From the **corporate HQ LAN Relay**:
```powershell
irm http://192.168.10.222:5000/a | iex
```

---

## Architecture & Remote Access Flow

```mermaid
flowchart TD
    subgraph UserFleet["User Workstations (Offices & Pan-India Branches)"]
        UW["SVLL Workstation App (User v1.6.2)\n- Workstation Tools (Hubs 1-6)\n- Helpdesk Tickets & AI Copilot"]
        UD["NEON Agent Service (NeonAgent)\n- Rust svll_core.dll DXGI Capture + SIMD JPEG\n- Port 5055 Stream & Port 5056 Turbo Share\n- MeshAgent WAN/LAN Dual Binding"]
        UW <--> UD
    end

    subgraph AdminNOC["IT Admin Operations Center"]
        AC["SVLL Admin Command Center (Admin v1.6.2)\n- Zero-Alloc Rust JPEG->BGRA Viewer\n- Direct LAN TCP :5055 & WebRTC P2P\n- Multi-Campus CCTV/NVR Wall (LibVLC)"]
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
- `SVLL-IT-Workstation-Admin-v1.6.2-Setup.exe`
- `SVLL-IT-Workstation-User-v1.6.2-Setup.exe`
- `CHECKSUMS.txt`

---

## Security & Credentials
- **Config Storage**: `C:\ProgramData\SVLL-IT-Workstation\admin_security.json`
- **Audit Logs**: `%APPDATA%\SVLL_IT_Workstation\device_action_history.log`

---

## Developer & Attribution
Developed and maintained by **Kunal Turkar** (`shipwithkunal` / `kunal.dev.stack@gmail.com`) for **Shree Vasu Logistics Limited (SVLL)**.
