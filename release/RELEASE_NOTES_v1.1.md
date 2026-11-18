# SVLL IT Support Workstation v1.1 — Release Notes

## 🚀 Overview
**SVLL IT Support Workstation v1.1** is a complete next-generation rewrite built on **.NET 9 (`net9.0-windows7.0`)**, featuring a high-performance **Inbuilt AegisMesh Remote Access & Fleet Control Suite**, strictly differentiated dual editions (**Admin Command Center** vs. **User Support Edition**), modernized UI workspaces, and 1-liner automated deployment.

---

## ⚡ Key Highlights in Version 1.1

### 1. Inbuilt AegisMesh Remote Access & Remote Control
- **Zero-Dependency Native Screen Streaming**: Custom GDI+ capture engine delivering 60 FPS desktop streaming directly over TCP port 5055 without third-party nag screens.
- **Interactive Mouse & Keyboard Injection**: Win32 `SendInput` coordinate-normalized mouse movement, clicks, scrolling, and keyboard keystrokes.
- **Interactive Remote Terminal**: Real-time PowerShell & CMD streaming console for remote fleet administration.
- **Remote Process Manager**: Inspect running processes across the fleet and terminate problematic tasks remotely with one click.
- **1-Click Remote Quick Fixes**: Remotely restart Print Spooler, flush DNS, clear temp folders, boost RAM, lock workstations, and reboot.
- **Automated Background Daemon**: User Edition automatically registers an elevated Scheduled Task (`SvllMeshAgentDaemon`) and Registry Run key for persistent connectivity.
- **Emergency Support Beacon**: Users can trigger an instant NOC alert with acoustic chimes on the Admin Command Center.

### 2. Differentiated Dual Editions
- **👑 Admin Command Center Edition**:
  - **Hub 1: Live Monitoring & Triage**: System vitals, Task Manager, 24/7 Ping Watchdog, WMS/ERP latency, Internet speed test.
  - **Hub 2: Network Operations Center**: IPConfig / Netsh suite, DNS profiles, Subnet IP scanner, Bandwidth Hog Hunter, Wi-Fi diagnostics, LAN file shares.
  - **Hub 3: System Optimization & Servicing**: RAM booster, WinUtil tweaks, Disk & temp purge, Storage TRIM, Windows features, updates.
  - **Hub 4: Fleet Diagnostics & Repairs**: Windows OS repair, S.M.A.R.T. drive health, Print spooler diagnostics, Event log analyzer, IT Support bundle.
  - **Hub 5: Command Playbook & Deployment**: 37 dual-syntax playbook, USB Depot & driver finder, WinGet software manager, App uninstaller.
  - **Hub 6: Endpoint Security & DLP**: Zero-Trust shield, CIS security hardening, USB endpoint DLP guardian, socket threat hunter, forensics collector.
  - **Hub 7: Admin Command Center**: Live fleet monitor, 1-click AegisMesh remote desktop, interactive terminal, process manager, and CCTV/NVR multiview.
  - **Hub 8: IT Service Desk & Tickets**: Enterprise helpdesk ticket tracking, AI ticket triage, and barcode asset scanner.
- **👤 User Support Edition**:
  - **Hub 1: Quick Health & Overview**: System overview dashboard, 1-click speed booster, PC health & battery specs, Asset Passport QR code.
  - **Hub 2: Remote IT Support & Helpdesk**: Inbuilt remote support agent, ticket submission with screenshot attachments, ticket history, Print Spooler fix, speed test.
  - **Hub 3: Logistics & Utilities**: Barcode & QR scanner/generator, company file shares, self-help IT guides.
  - **Hub 4: Diagnostics & About**: IT Support bundle collector, event history, quick temp cleanup, version updates.

### 3. Upgraded to .NET 9
- Built on Microsoft .NET 9 Windows Desktop SDK (`net9.0-windows7.0`).
- GDI+ rendering with `System.Drawing.Common 9.0.0` for sub-millisecond screen frame processing.

---

## 📦 Installers & Binaries
- **User Edition Setup**: `SVLL-IT-Workstation-User-v1.1-Setup.exe`
- **Admin Edition Setup**: `SVLL-IT-Workstation-Admin-v1.1-Setup.exe`
- **Checksums**: `CHECKSUMS.txt` (SHA-256)
