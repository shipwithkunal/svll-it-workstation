# SVLL IT Support Workstation v1.2 — Release Notes

## 🚀 Overview
**SVLL IT Support Workstation v1.2** introduces enterprise **Inbuilt MeshCentral Unattended Remote Access**, an enhanced cyber-dark glassmorphism Admin Web Panel with full device management tools (Edit, Delete, 2-Way File Explorer, Shell, Desktop), and 1-click dual-mode deployment scripts.

---

## ⚡ Key Highlights in Version 1.2

### 1. Inbuilt MeshCentral Zero-Touch Remote Agent
- **SYSTEM-Level Low-Level Display Driver Hook**: Solves Windows Secure Desktop (UAC elevations, Lock Screen, Ctrl+Alt+Del) with zero black/blank screens.
- **Inbuilt in User Edition**: `MeshService64.exe` is bundled directly into the User installer and automatically installed as a 24/7 Windows Service (`Mesh Agent`) under `SYSTEM`.
- **Zero Client Dependencies**: Clients require no viewer downloads or manual configurations; running setup automatically activates unattended access.
- **HTML5 In-Browser Control**: Full remote desktop, 2-way file manager, and PowerShell/CMD interactive shell directly in Google Chrome / Microsoft Edge on `https://192.168.10.222:8086`.

### 2. Redesigned Cyber-Dark Glassmorphic Admin Web Panel
- **Sleek Cyber-Dark UI**: High-contrast, responsive glassmorphism interface with real-time status pulses, hardware gauges, and digital telemetry clock.
- **Full Fleet Device Management**:
  - ✏️ **Edit Device Details**: Edit branch/warehouse location, logged-in user, unattended password, and internal IT notes in real time.
  - 🗑️ **Delete Workstation**: Safely remove decommissioned or stale endpoints from the central SQLite fleet database.
  - 📁 **Fleet File Explorer**: Direct 1-click 2-way file upload and download to any endpoint.
  - 💻 **Remote Interactive Shell**: Real-time terminal access into client machines.
  - 🖥️ **HTML5 Screen**: In-browser 60 FPS remote desktop.
- **Support Tickets & AI Triage**: Review employee complaints, view attached diagnostics, send resolution replies, and mark tickets as resolved.
- **Multi-Filter Tabs**: Filter fleet by All, Online, Alerts/Assistance, and Mesh Active endpoints.

### 3. Admin Command Center (WPF App) Hub 9 Upgrades
- Direct 1-click action buttons on every workstation row card:
  - 🌐 **MeshCentral Console**
  - 📁 **Files Explorer**
  - 💻 **Terminal Shell**
  - ⚡ **Take Remote (60 FPS / HTML5)**
  - 🗑️ **Remove Device (synced with Relay DB)**
- Dedicated MeshCentral HTML5 action toolbar with quick-copy credentials.

### 4. Dual-Mode Setup & Short Installation Commands
- **Office LAN**:
  - User: `irm http://192.168.10.222:5000/u | iex`
  - Admin: `irm http://192.168.10.222:5000/a | iex`
- **Cloudflare WAN / Internet**:
  - User: `irm https://authority-encourage-def-prints.trycloudflare.com/u | iex`
  - Admin: `irm https://authority-encourage-def-prints.trycloudflare.com/a | iex`

---

## 📦 Installers & Binaries
- **User Edition Setup (v1.2)**: `SVLL-IT-Workstation-User-v1.2-Setup.exe` (includes Mesh Agent)
- **Admin Edition Setup (v1.2)**: `SVLL-IT-Workstation-Admin-v1.2-Setup.exe`
- **MeshCentral Agent**: `MeshService64.exe`
- **Checksums**: `CHECKSUMS.txt` (SHA-256)
