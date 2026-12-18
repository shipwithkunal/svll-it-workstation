# SVLL IT Support Workstation (v1.6.2)

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-blue.svg)](https://microsoft.com)
[![Framework](https://img.shields.io/badge/Framework-.NET%209.0%20WPF%20%2B%20Rust-purple.svg)](https://dotnet.microsoft.com)
[![License](https://img.shields.io/badge/License-Proprietary%20SVLL-darkred.svg)](#)
[![Release](https://img.shields.io/badge/Release-v1.6.2-success.svg)](https://github.com/shipwithkunal/svll-it-workstation/releases/tag/v1.6.2)
[![Editions](https://img.shields.io/badge/Editions-User%20%7C%20Admin-blueviolet.svg)](#)

> **Enterprise IT Operations, Fleet Telemetry, NEON Agent Remote Desktop (Rust DXGI/SIMD Accelerated) & Zero-Touch Self-Healing Platform**  
> Developed for **Shree Vasu Logistics Limited** by **Kunal Turkar** (`shipwithkunal`).

---

## What's New in v1.6.2

- **Zero Unwanted CCTV Popups (`CanStartEmbeddedVlcPlayback`)**:
  - Fixed race conditions in `LibVLCSharp.WPF` where `MediaPlayer.Play()` could execute before `VideoView` created its embedded child Win32 `Hwnd` (or while switching tabs), preventing detached `VLC (Direct3D11 output)` popup windows from flashing open and closed.
- **Reliable Agent Reflection & In-Place Upgrade Binding**:
  - Fixed `SvllWindowsService` (`NeonAgent`) to start `NeonAgentService` (TCP `5055`) + `TurboTransfer` (`5056`) + immediate telemetry sync, unlock previously tamper-protected `SvllAgent` / `Mesh Agent` ACLs on upgrade, extract each host's real unique `MeshNodeId` via `MeshAgent -nodeid`, and flush `--install-unattended` heartbeats synchronously before installer exit.
- **Zero-Allocation Remote Frame Pipeline**:
  - Eliminated per-frame ~8.3 MB LOH allocations in `MeshRemoteDesktopWindow` using a pre-allocated spare buffer swap (`_bgraSpare`) for silky-smooth high-FPS remote control.

## Highlights from v1.6.1

- **Native Rust Performance Core (`svll_core.dll`)**:
  - **DXGI Desktop Duplication + SIMD JPEG Encoding**: Hardware-composited screen capture with dirty-frame skipping and fast downscaling (`1–3 ms` capture vs. GDI).
  - **Zero-Allocation Viewer Rendering**: Rust `zune-jpeg` BGRA decoding directly into a reusable WPF `WriteableBitmap` inside the NEON Remote Desktop viewer.
  - **Parallel Native TCP Probing**: Sub-second batch NVR/RTSP reachability sweeps during CCTV diagnostic audits.
- **CCTV Surveillance Wall Speedups**:
  - Eliminated UI-thread stalls by moving all LibVLC `MediaPlayer.Stop()` / `Dispose()` operations to background tasks.
  - Added LAN vs. WAN adaptive RTSP caching (`220 ms` LAN / `550 ms` WAN) and faster multi-channel stream startup gating.
- **Unified NEON Agent Branding**:
  - Replaced legacy `Mesh` / `AegisMesh` labels across Desktop UI, Relay Web Console, Remote Viewers, and Installers with **NEON Agent**, while keeping full backward compatibility with v1.6.0 endpoints.
- **Pan-India Automatic Agent Binding (LAN + Tailscale Funnel WAN)**:
  - Automatic relay failover between Office LAN (`http://192.168.10.222:5000`) and Pan-India HTTPS Funnel (`https://dt-asta.tail1b7972.ts.net:8443`), with automatic `MeshAgent` WAN server binding (`wss://dt-asta.tail1b7972.ts.net:443/agent.ashx`).

---

## Visual Overview & Tool Details

![SVLL IT Workstation v1.6.1 — Overview & Architecture](presentation/SVLL-Page1-Overview.jpg)
![SVLL IT Workstation v1.6.1 — Complete Tool & Module Details](presentation/SVLL-Page2-Details.jpg)

---

## Overview

**SVLL IT Support Workstation v1.6.2** combines a **.NET 9 WPF (`net9.0-windows7.0`)** desktop suite with a **native Rust (`svll_core.dll`)** acceleration library, delivering zero-touch remote support (**NEON Agent**), multi-campus **CCTV/NVR surveillance**, network telemetry, security hardening, and IT helpdesk operations.

Dual-edition architecture:
- **User Workstation Edition (`SVLL-IT-Workstation-User`)**: Live system monitoring, network triage, disk/RAM optimization, OS repairs, endpoint security, IT ticketing, and background **NEON Agent** (`NeonAgent` Windows Service + port `5055` direct stream).
- **Admin Command Center Edition (`SVLL-IT-Workstation-Admin`)**: Everything in User Edition plus **Hub 7 Admin Command Center** (live fleet telemetry, 60 FPS NEON Remote Desktop, remote terminal, file manager, process manager, bulk silent upgrade push), **Hub 7 CCTV Wall** (46+ NVRs / 450+ channels), **Hub 11 Sniffnet Live Monitor**, and **Helpdesk Admin Desk**.

---

## 1-Click Deployment (PowerShell)

Run in an elevated Windows PowerShell prompt:

### User Workstation Edition (Employees & Branches)
From **any external / pan-India network** (Tailscale Funnel):
```powershell
irm https://dt-asta.tail1b7972.ts.net:8443/u | iex
```
From GitHub:
```powershell
irm https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-user.ps1 | iex
```
From the corporate LAN Relay server:
```powershell
irm http://192.168.10.222:5000/u | iex
```

### Admin Command Center Edition (IT Engineers & NOC)
From **any external / pan-India network**:
```powershell
irm https://dt-asta.tail1b7972.ts.net:8443/a | iex
```
From GitHub:
```powershell
irm https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-admin.ps1 | iex
```
From the corporate LAN Relay server:
```powershell
irm http://192.168.10.222:5000/a | iex
```

---

## Architecture & Remote Access Flow

```mermaid
flowchart TD
    subgraph UserFleet["User Workstations (Warehouses & Offices)"]
        UW["SVLL Workstation App (User v1.6.2)\n- Workstation Tools (Hubs 1-6)\n- Helpdesk Tickets & AI Copilot\n- Logistics Barcode Tools"]
        UD["Inbuilt NEON Agent Service (NeonAgent)\n- Rust svll_core.dll DXGI Capture + SIMD JPEG\n- Port 5055 Direct Stream + GDI Fallback\n- Mouse & Keyboard Input Injector\n- Remote Shell, Files & Process Manager"]
        UW <--> UD
    end

    subgraph AdminNOC["IT Admin Operations Center"]
        AC["SVLL Admin Command Center (Admin v1.6.2)\n- Rust svll_core.dll JPEG->BGRA WriteableBitmap\n- Inbuilt NEON Agent TCP Listener (Port 5055)\n- Interactive Remote Shell, Files & Task Manager\n- Multi-Campus CCTV/NVR Wall (Async LibVLC)\n- Helpdesk Resolution Desk"]
    end

    subgraph CloudRelay["Corporate Gateway & Cloud Layer"]
        GW["SVLL Relay Server (:5000)\n- Fleet Telemetry & Auto-Updater (/api/version)\n- Web Management Console & Ticket Sync"]
        CF["Cloudflare Zero-Trust Edge Relay\n(24/7 Internet Tunnel)"]
        GW <--> CF
    end

    UD == Direct LAN / Port 5055 TCP ==> AC
    UD -->|Heartbeat Telemetry| GW
    AC -->|Fleet Polling & Sync| GW
    AC == Remote Shell / Desktop / Quick Fixes ==> UD
```

---

## Building from Source

### Prerequisites
- Windows 10/11 or Windows Server (x64)
- **.NET 9.0 SDK** (`dotnet --version` >= 9.0)
- **Rust Toolchain (`rustup` + `stable-x86_64-pc-windows-gnu` or `msvc`)**
- **Inno Setup 6** (`ISCC.exe`)

### 1. Build Native Rust Core (`svll_core.dll`)
```powershell
cd native\svll_core
cargo build --release --target x86_64-pc-windows-gnu
Copy-Item target\x86_64-pc-windows-gnu\release\svll_core.dll ..\..\src\svll_core.dll -Force
```

### 2. Run Automated Tests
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
