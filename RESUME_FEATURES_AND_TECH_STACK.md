# SVLL IT Support Workstation — Resume Project Profile, Top Features & Tech Stack

> **Project Title:** SVLL IT Support Workstation (`v1.5.9`)  
> **Role:** Lead Developer & Systems Architect  
> **Organization:** Shree Vasu Logistics Limited (Enterprise IT Infrastructure)  

---

## 1. Copy-Ready Resume Project Entry (1-Page Format)

**SVLL IT Support Workstation — Enterprise Endpoint Management, Network NOC & Remote Operations Platform**  
*Tech Stack:* `.NET 9 (C# 13)`, `WPF`, `WPF-UI 4.3`, `ASP.NET Core 9`, `SQLite`, `LibVLCSharp`, `MeshCentral`, `Win32 P/Invoke`, `xUnit`, `Inno Setup 6`, `PowerShell`

- Architected a dual-edition Windows desktop & background service suite (`BUILD_ADMIN` / `BUILD_USER`) compiling separate privileged Admin NOC and employee self-service binaries from a unified `.NET 9` codebase.
- Built a **24/7 Concurrent Network Monitoring & SLA Reporting Engine** using parallel `Ping` (`Task.WhenAll`) to track real-time RTT, jitter, packet loss %, cumulative uptime/downtime, exact drop incident timestamps, 90-day daily persistence, and Day/Week/Month HTML, CSV, and JSON report exports.
- Engineered an integrated **60 FPS Remote Control & Fleet Management** stack (`NeonAgent` TCP port `5055` + `MeshCentral` HTTPS/WebRTC port `8086` + `ASP.NET Core` Cloud Relay port `5000`) with multi-monitor selection, remote PowerShell/CMD terminal, bidirectional clipboard, file browser, process manager, and SDDL-hardened Windows service persistence.
- Developed a hardware-accelerated **46-NVR CCTV Video Wall & Diagnostics Studio** (`LibVLCSharp` / Direct3D) supporting dynamic `1x1`–`5x5` camera grids, Main/Sub-stream auto-scaling, digital zoom, multi-day playback, and automated HTML/PDF health reports.
- Implemented **Zero-Trust Security, Endpoint Remediation & LAN Automation** hubs including CIS Windows hardening, USB DLP guardianship, live socket/port threat hunting, Win32 RAM working-set boost (`psapi.dll`), Print Spooler & SFC/DISM repair pipelines, and Gigabit P2P LAN file transfer (port `5056`).
- Designed a **Figma-tokenized Light/Dark Fluent 2.0 UI**, optimized runtime performance (virtualized `DataGrid` recycling, frozen WPF brushes, visibility-gated polling, `.NET` multicore JIT profiling), maintained `68` automated `xUnit` tests, and built a PowerShell + SHA-256 Authenticode code-signing + `Inno Setup` offline deployment pipeline.

---

## 2. Top Key Features (For Interviews & Portfolio Showcase)

1. **Dual-Edition Compile-Time Architecture (`BUILD_ADMIN` vs `BUILD_USER`)**
   - Prevents administrative, security, CCTV, and remote-control capabilities from existing in employee client builds (`#if BUILD_ADMIN`), enforced with salted Admin password hashing and 15-minute inactivity auto-lock.
2. **24/7 Office Network Monitor & Historical SLA Archive**
   - Concurrent multi-host probe sweeps (`1s`–`10s` interval), automatic local gateway discovery, acoustic drop alarms, 60-probe live waveform charts, **Previous Day (`Yesterday`)** comparison view, and **Day / Week / Month** executive report exports.
3. **Custom High-Performance Remote Control (`NEON v2.0`) + MeshCentral Bridge**
   - Inbuilt `.NET 9` socket engine (`:5055`) paired with `MeshCentral` (`:8086`) and a central `ASP.NET Core + SQLite` Fleet Relay (`:5000`) with a protected Web Command Center (`/panel`).
4. **Enterprise 46-NVR CCTV Wall & Automated Diagnostics**
   - Unified RTSP/ONVIF live matrix across `Hikvision`, `CP PLUS`, `Dahua`, and `Uniview` NVRs with double-click maximize and automated diagnostics.
5. **1-Click User Self-Service, Helpdesk & AI IT Copilot**
   - Live CPU/RAM/Network/Storage telemetry cards, natural-language IT complaint triage, two-way Relay ticket syncing with Windows toast replies, `WinGet` approved app store, `PDFsharp` PDF tools, and `QRCoder` hardware asset labels.
6. **Hardened Enterprise Packaging & Zero-Touch Rollout**
   - Non-tamperable `NeonAgent` Windows service via custom SDDL ACLs, 1-click PowerShell LAN deployment (`irm http://<server>:5000/u | iex`), and digitally signed `652 MB` offline USB/EXE setup kits bundling `.NET 9` Desktop Runtime.

---

## 3. Categorized Tech Stack (For Resume "Technical Skills" Matrix)

| Domain | Technologies, Frameworks & APIs |
|---|---|
| **Languages & Core Runtime** | `C# 13`, `.NET 9.0`, `PowerShell`, `HTML5`, `CSS3`, `JavaScript` |
| **Desktop UI & Graphics** | `WPF` (Windows Presentation Foundation), `WPF-UI 4.3.0` (Fluent 2.0 Light/Dark), `Figma` Design System, ClearType Display Typography, custom `Canvas` sparkline/waveform renderers |
| **Backend, Web & Database** | `ASP.NET Core 9` Minimal APIs (`SvllRelayServer`), `SQLite` (`Microsoft.Data.Sqlite 9.0.0`), `Microsoft.Extensions.Hosting.WindowsServices`, `Node.js` (`MeshCentral`) |
| **Media & Real-Time Networking** | `LibVLCSharp.WPF 3.10.2`, `VideoLAN.LibVLC.Windows 3.0.24` (Direct3D RTSP/ONVIF), `TcpListener` / `TcpClient` custom framing (ports `5055` & `5056`), `Ping`, `HttpClient`, WebRTC, WebSockets |
| **Windows Internals & Hardware** | `Win32 P/Invoke` (`kernel32.dll`, `dwmapi.dll`, `psapi.dll`, `Shell32.dll`), WMI (`System.Management 9.0.0`), `ServiceController 9.0.0`, `System.IO.Ports`, `System.Drawing.Common`, Registry (`Microsoft.Win32`), Task Scheduler, `netsh` Firewall |
| **Security & Cryptography** | `HMAC-SHA256` session cookies, salted password hashing (`RandomNumberGenerator`), IP brute-force lockout, Windows Service SDDL ACLs, SHA-256 Authenticode Code Signing |
| **Document & CLI Tooling** | `PDFsharp 6.5.0`, `QRCoder 1.8.0`, `System.Text.Json`, `WinGet` |
| **Testing & DevOps / Packaging** | `xUnit` (`68` automated unit & STA WPF tests), `Inno Setup 6` (`ISCC.exe` LZMA2 installers), `.NET ProfileOptimization` (Multicore JIT), Cloudflare Tunnel |

---

## 4. Short LinkedIn / Portfolio Summary Paragraph

> Built **SVLL IT Support Workstation (`v1.5.9`)**, a dual-edition `.NET 9` / `WPF` enterprise IT operations platform unifying a central `ASP.NET Core + SQLite` fleet relay, custom `60 FPS` remote desktop/terminal agent (`NEON v2.0` + `MeshCentral`), `46-NVR` `LibVLCSharp` CCTV surveillance wall, `24/7` concurrent office network SLA monitor (`Day/Week/Month` reporting), CIS security hardening, and zero-touch signed offline deployment into one high-performance suite.
