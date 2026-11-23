# SHREE VASU LOGISTICS LIMITED (SVLL)
# IT SUPPORT WORKSTATION — ENTERPRISE NOC & SUITE v1.3
## Complete Master Technical Documentation, Network Topology, Security Directory & Operational Manual

---

> [!IMPORTANT]
> **CONFIDENTIAL & PROPRIETARY — FOR AUTHORIZED IT PERSONNEL ONLY**  
> **System Release**: Version 1.3 Enterprise Suite (Admin NOC & Client Editions)  
> **Lead Architect & Engineer**: Kunal Turkar (IT Head / Lead Systems Architect)  
> **Organization**: Shree Vasu Logistics Limited (SVLL)  
> **Target Framework**: .NET 9.0 Desktop Runtime (x64) • ASP.NET Core 8.0 Minimal API  
> **Documentation Release Date**: November 2026  

---

## Table of Contents
1. [Executive Summary & System Architecture](#1-executive-summary--system-architecture)
2. [Master Credentials, Passwords & Security Keys](#2-master-credentials-passwords--security-keys)
3. [Server Topology, Network Ports & Endpoints](#3-server-topology-network-ports--endpoints)
4. [Deployment, Installation Links & Commands](#4-deployment-installation-links--commands)
5. [Complete CCTV & NVR Fleet Directory (46 Locations)](#5-complete-cctv--nvr-fleet-directory-46-locations)
6. [Subsystems Deep Dive](#6-subsystems-deep-dive)
   - 6.1 [AegisMesh Native Remote Desktop & Control](#61-aegismesh-native-remote-desktop--control)
   - 6.2 [Turbo LAN High-Speed File Transfer (P2P Gigabit)](#62-turbo-lan-high-speed-file-transfer-p2p-gigabit)
   - 6.3 [Fleet Management & Real-Time Telemetry Engine](#63-fleet-management--real-time-telemetry-engine)
   - 6.4 [CCTV / NVR Live Surveillance Center](#64-cctv--nvr-live-surveillance-center)
   - 6.5 [IT Service Desk & AI-Assisted Helpdesk Triage](#65-it-service-desk--ai-assisted-helpdesk-triage)
   - 6.6 [Diagnostic, Hardware & Network Toolkits](#66-diagnostic-hardware--network-toolkits)
7. [System Paths, Registry Keys, Tasks & Configuration Files](#7-system-paths-registry-keys-tasks--configuration-files)
8. [Troubleshooting & Maintenance Procedures](#8-troubleshooting--maintenance-procedures)

---

## 1. Executive Summary & System Architecture

The **SVLL IT Support Workstation v1.3** is an enterprise-grade endpoint management, remote operations, surveillance, and automated diagnostics platform designed specifically for nationwide supply chain infrastructure, automated distribution centers, regional transport hubs, and fleet garage facilities.

```mermaid
flowchart TD
    subgraph WAN["Internet & Remote Regional Branches"]
        Cloudflare["Cloudflare Zero-Trust Tunnel<br/>authority-encourage-def-prints.trycloudflare.com"]
        RemotePCs["Remote Workstations & Garages<br/>(Bhilai, Bilaspur, Jabalpur, Nagpur, Odisha, etc.)"]
    end

    subgraph HQ["SVLL Corporate Headquarters (192.168.10.0/24)"]
        Relay["ASP.NET Core 8 Relay Server (:5000)<br/>SvllRelayServer.exe + SQLite (svll_relay.db)"]
        MeshCentral["MeshCentral Gateway (:8086 SSL)<br/>Unattended System Remote Daemon"]
        AdminNOC["Admin NOC Command Center (DT-ASTA)<br/>192.168.10.222 (Port 5055 Hub 7 Listener)"]
        LocalFleet["HQ Local Workstations<br/>(192.168.10.52 SAHIL-IT, Accounts, Billing)"]
    end

    subgraph Cameras["Enterprise Surveillance Network"]
        Campuses["Warehouse Hubs & Depots<br/>(Tendua, Raipura, Parle, Sarona - 172.16.x / 192.168.11.x)"]
        DVRFleet["46 NVRs / DVRs<br/>(Hikvision, CP PLUS, Dahua, Uniview)"]
    end

    RemotePCs -->|TLS 1.2 / HTTPS :443| Cloudflare
    Cloudflare -->|HTTP Ingress| Relay
    LocalFleet -->|Telemetry Heartbeat :5000| Relay
    LocalFleet -->|WSS Sockets :8086| MeshCentral
    LocalFleet -->|Direct TCP Stream :5056| AdminNOC
    AdminNOC -->|AegisMesh Shell & Screen :5055| LocalFleet
    AdminNOC -->|HTML5 Console :8086| MeshCentral
    AdminNOC -->|Fleet Status Queries :5000| Relay
    AdminNOC -->|Hardware RTSP :554| DVRFleet
    DVRFleet --- Campuses
```

### Core Architecture Highlights
- **Dual-Edition Distribution**:
  - **Admin NOC Command Center**: Dedicated to IT leadership, network engineers, and system administrators. Includes AegisMesh TCP Listener, Fleet Commander, CCTV Matrix, Network Diagnostics, and Remote Shell Hub.
  - **User Support Edition**: Lightweight client installed silently on company workstations. Runs background telemetry and high-speed transfer listeners while offering employees an instant Helpdesk Request desk.
- **Independent Relay Server**: Standalone ASP.NET Core 8 daemon (`SvllRelayServer.exe`) with an embedded SQLite database (`svll_relay.db`), offering 1-click deployment URLs, REST APIs, and an interactive Web Panel (`/panel`).
- **Zero-Latency Inbuilt Mesh & File Transfer**: Custom low-level Win32 TCP socket streaming implementations bypassing cloud throttles and third-party commercial limits.

---

## 2. Master Credentials, Passwords & Security Keys

> [!CAUTION]
> The following table contains the master access passwords, shared secrets, and authentication parameters hardcoded or provisioned across the SVLL infrastructure.

| Component / Layer | Identifier / Username | Master Password / Secret Key | Scope & Operational Use |
| :--- | :--- | :--- | :--- |
| **Admin Console Master Lock** | *(Password Only)* | `SVLL@Admin2026` | Unlocks Admin NOC features, CCTV password reveals, and network actions in the WPF application. |
| **Unattended Remote Password** | `Administrator` / `User` | `SVLL@Remote2026` | Standardized remote authentication password for AegisMesh, RDP, and AnyDesk silent connections. |
| **Relay Server Shared API Key** | Header: `X-SVLL-Key` | `SVLL-RELAY-KEY-2026-KUNAL` | Authenticates workstation heartbeats, diagnostic telemetry sync, and ticket updates to `SvllRelayServer`. |
| **MeshCentral Root Administration** | `admin` | `SVLL@Remote2026` | Master administrative login for the web management portal at `https://192.168.10.222:8086`. |
| **Default NVR (Hikvision Fleet)** | `admin` / `itexe@...` | `netzen@12345` / `Squad@321` | Primary administrative RTSP and web credentials for Tendua and Raipura Hikvision systems. |
| **Default NVR (CP PLUS Fleet)** | `admin` | `admin@12345` / `admin` | Primary credentials for regional garages and campus CP PLUS DVR systems. |
| **Secondary NVR Admin Passwords** | `admin` | `admin@123`, `admin@321`, `vasu@12345` | Specific depot setups (Jockey, Reckitt, Adore). Full table in Section 5. |
| **Code Signing Certificate** | `CN=Shree Vasu Logistics Limited` | Self-Signed Enterprise (SHA256) | Authenticode digital signature applied to all `.exe` binaries to satisfy Smart App Control. |

---

## 3. Server Topology, Network Ports & Endpoints

### 3.1 Network Services & Listening Ports

| Service Name | Transport | Port | Default Host / Bind | Functional Role |
| :--- | :--- | :--- | :--- | :--- |
| **SVLL Relay Gateway** | HTTP | **`5000`** | `0.0.0.0:5000` | Telemetry REST API, Web Dashboard, and Installer File Distribution. |
| **AegisMesh Peer Listener** | TCP Raw | **`5055`** | `0.0.0.0:5055` | 60 FPS Remote Desktop, Interactive PowerShell Shell, and Process Manager. |
| **Turbo LAN File Transfer** | TCP Raw | **`5056`** | `0.0.0.0:5056` | Wire-speed P2P binary chunk file streaming (> 100 MB/s). |
| **MeshCentral Web & Agent** | HTTPS/WSS | **`8086`** | `0.0.0.0:8086` | Unattended Windows Service agent communication and Web GUI. |
| **Remote Desktop (RDP)** | TCP | **`3389`** | Client Workstations | Native Windows Remote Desktop Protocol (configured unattended). |
| **CCTV Video Streaming** | RTSP / TCP | **`554`** | NVR Subnets | H.264/H.265 video stream ingest for live multi-grid playback. |
| **NVR Web Management** | HTTP | **`80` / `94` / `96`** | NVR Subnets | Camera configuration portals and HTTP snapshot capture. |

---

### 3.2 Relay Server Endpoints (`http://192.168.10.222:5000`)

```mermaid
flowchart LR
    subgraph Clients["Workstations & Admin NOC"]
        PS["PowerShell / irm"]
        Browser["Web Browser"]
        DesktopApp["SVLL Desktop App"]
    end

    subgraph RelayServer["SvllRelayServer (:5000)"]
        direction TB
        E1["/u & /a (Installers)"]
        E2["/user.exe & /admin.exe (Binaries)"]
        E3["/panel (Web Dashboard)"]
        E4["/api/heartbeat (Telemetry)"]
        E5["/api/fleet (Live Fleet State)"]
        E6["/api/tickets (Incident Desk)"]
    end

    subgraph Storage["Persistence"]
        DB[(svll_relay.db)]
        Files["C:\\svll-relay\\downloads"]
    end

    PS -->|Fetch Script| E1
    Browser -->|Direct Download| E2
    Browser -->|Monitor Fleet| E3
    DesktopApp -->|Send Vitals| E4
    DesktopApp -->|Query Nodes| E5
    DesktopApp -->|Submit Ticket| E6

    E2 --- Files
    E4 --- DB
    E5 --- DB
    E6 --- DB
```

#### Public Client & Installer Routes
- **`GET /u`**: Dynamic User installer script (serves `install-user.ps1` to PowerShell; redirects browsers to `.exe`).
- **`GET /a`**: Dynamic Admin installer script (serves `install-admin.ps1` to PowerShell; redirects browsers to `.exe`).
- **`GET /user.exe`** or **`/download/user`**: Direct binary stream of `SVLL-IT-Workstation-User-v1.3-Setup.exe`.
- **`GET /admin.exe`** or **`/download/admin`**: Direct binary stream of `SVLL-IT-Workstation-Admin-v1.3-Setup.exe`.
- **`GET /download/meshagent`** or **`/d/m`**: Direct download of `MeshService64.exe` (unattended agent).
- **`GET /downloads/{fileName}`**: Direct file download from `C:\svll-relay\downloads\`.
- **`GET /`** or **`GET /panel`**: Full-featured Web Management Dashboard rendered in HTML5/CSS3.
- **`GET /api/health`**: JSON status check reporting uptime, version, and server timestamp.
- **`GET /api/version`**: Latest release build information.

#### Authenticated REST APIs (Requires `X-SVLL-Key: SVLL-RELAY-KEY-2026-KUNAL`)
- **`POST /api/heartbeat`**: Workstation health beacon ingesting IP, MAC, CPU, RAM, Disk, Active User, and Remote IDs.
- **`GET /api/fleet`**: Returns JSON array of all enrolled workstations with calculated online/offline status.
- **`POST /api/support-request`**: Ingests new incident ticket with attached system diagnostic JSON payload.
- **`GET /api/tickets`**: Retrieves ticket queue.
- **`POST /api/ticket/update`**: Updates ticket status, technician assignment, and resolution notes.

---

## 4. Deployment, Installation Links & Commands

### 4.1 One-Click Automated Deployment Commands (PowerShell)

> [!TIP]
> Run PowerShell as **Administrator** on the client target for instant zero-touch installation.

#### For Client / User Workstations:
```powershell
irm http://192.168.10.222:5000/u | iex
```
*WAN Alternative (Cloudflare Gateway):*
```powershell
irm https://authority-encourage-def-prints.trycloudflare.com/u | iex
```

#### For IT Administrator NOC Workstations:
```powershell
irm http://192.168.10.222:5000/a | iex
```
*WAN Alternative (Cloudflare Gateway):*
```powershell
irm https://authority-encourage-def-prints.trycloudflare.com/a | iex
```

---

### 4.2 Direct Browser Download Links

| Target Edition | Primary Local LAN Link | External Cloudflare Link |
| :--- | :--- | :--- |
| **User Edition Setup (.exe)** | [http://192.168.10.222:5000/user.exe](http://192.168.10.222:5000/user.exe) | [https://authority-encourage-def-prints.trycloudflare.com/user.exe](https://authority-encourage-def-prints.trycloudflare.com/user.exe) |
| **Admin Edition Setup (.exe)**| [http://192.168.10.222:5000/admin.exe](http://192.168.10.222:5000/admin.exe) | [https://authority-encourage-def-prints.trycloudflare.com/admin.exe](https://authority-encourage-def-prints.trycloudflare.com/admin.exe) |
| **MeshAgent Standalone (.exe)** | [http://192.168.10.222:5000/d/m](http://192.168.10.222:5000/d/m) | [https://authority-encourage-def-prints.trycloudflare.com/d/m](https://authority-encourage-def-prints.trycloudflare.com/d/m) |

---

### 4.3 Silent Command-Line Switches (Enterprise SCCM / GPO / Intune)

For automated mass rollout across active directory domains:
```powershell
SVLL-IT-Workstation-User-v1.3-Setup.exe /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-
```

---

## 5. Complete CCTV & NVR Fleet Directory (46 Locations)

The application maintains an enterprise surveillance directory stored locally in `%APPDATA%\SVLL_IT_Workstation\cctv_nvr_devices.json` (protected via Windows DPAPI). Below is the master fleet register:

| ID | Location / Depot Name | Brand | IP Address | Port | Username | Password | Ver. Code | Ch. | Contact Person | Phone |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `svll-nvr-01` | RAIPURA CAMPUS - POLYCAB | Hikvision | `192.168.10.22` | 80 | `admin` | `admin@12345` | `CBVMKF` | 2 | Prmoad Upadhay | 7000681473 |
| `svll-nvr-02` | RAIPURA CAMPUS - TTK PRESTIGE | Hikvision | `192.168.10.23` | 94 | `admin` | `admin@123` | — | 6 | Satish Sahu | 7000681485 |
| `svll-nvr-03` | RAIPURA CAMPUS - NEW HOLLAND | CP PLUS | `192.168.10.20` | 96 | `admin` | `admin` | `CP1L0419FPBQ04333` | 7 | Pitamber Sahu | 7000681460 |
| `svll-nvr-04` | PARLE CAMPUS - RAIPUR | Dahua | `192.168.10.27` | 80 | `admin` | `admin@123` | — | 16 | Mannu Singh | 7000681360 |
| `svll-nvr-05` | BILASPUR PARLE - BISCUITS | CP PLUS | `182.74.0.166` | 80 | `admin` | `netzen@12345` | `CP2L0188DPBQ01007` | 13 | Jwala | 7000681328 |
| `svll-nvr-06` | BILASPUR PARLE - AGRO | CP PLUS | `182.74.0.167` | 80 | `admin` | `admin@123` | `2302012438029720` | 8 | Rajesh | 7000681326 |
| `svll-nvr-07` | TENDUA CAMPUS - 01 | Hikvision | `172.16.1.10` | 80 | `admin` | `netzen@12345` | — | 15 | Meenakshi Kurre | 7000681381 |
| `svll-nvr-08` | TENDUA - RECKITT DEPO | Hikvision | `172.16.2.4` | 80 | `admin` | `admin@12345` | — | 25 | Shubham | 7000681478 |
| `svll-nvr-09` | TENDUA - ADORE DEPO | Hikvision | `172.16.1.3` | 80 | `admin` | `admin@321` | — | 26 | Tarendra | 7000681336 |
| `svll-nvr-10` | TENDUA - GODREJ / COLGATE | Hikvision | `172.16.1.5` | 80 | `admin` | `netzen@12345` | — | 24 | Dulesh / Sanju | 7000681433 |
| `svll-nvr-11` | TENDUA - JK TYRE / JYOTHY | CP PLUS | `172.16.1.6` | 80 | `admin` | `netzen@12345` | — | 20 | Dheeraj / Bhupendra | 7000681488 |
| `svll-nvr-12` | TENDUA - PERFETTI / MOTHER DAIRY | Hikvision | `172.16.1.7` | 80 | `admin` | `netzen@12345` | — | 8 | Akhilesh Kumar | 7000681332 |
| `svll-nvr-13` | JABALPUR GARAGE | CP PLUS | `192.168.1.13` | 80 | `admin` | `admin@12345` | `2207012437072880` | 6 | Amar Singh | 8770898250 |
| `svll-nvr-14` | BILASPUR GARAGE | CP PLUS | `192.168.1.14` | 80 | `admin` | `admin` | `CP2J009A2PBQ00592` | 2 | Umesh Dinkar | 7000197776 |
| `svll-nvr-15` | NAGPUR GARAGE | Hikvision | `192.168.1.15` | 80 | `itexe@shreevasulogistics.com` | `Squad@321` | `c36648731` | 4 | Hanshraj | 7828900341 |
| `svll-nvr-16` | AMBIKAPUR GARAGE | Hikvision | `192.168.1.16` | 80 | `itexe@shreevasulogistics.com` | `Squad@321` | `27121984` | 4 | Dipesh Sahu | 8770898245 |
| `svll-nvr-17` | ORISSA - KATABHANJI GARAGE | Dahua | `192.168.100.100` | 80 | `admin` | `admin@123` | `6GC9B178PA504566` | 4 | Ajit Digal | 6260877007 |
| `svll-nvr-18` | DABUR DEPOT | Hikvision | `172.16.1.8` | 80 | `admin` | `netzen@12345` | — | 30 | Manoj Sutar | 6370711379 |
| `svll-nvr-19` | PIDILITE DEPO | Hikvision | `172.16.1.9` | 80 | `admin` | `netzen@12345` | — | 30 | Dushyant Sahu | 7000681466 |
| `svll-nvr-20` | TENDUA - SYNGENTA 01 | Hikvision | `172.16.1.202` | 80 | `admin` | `admin@321` | — | 16 | Naveen Kalveej | 99814 32985 |
| `svll-nvr-21` | TENDUA - SYNGENTA 02 | Hikvision | `172.16.2.202` | 80 | `admin` | `admin@123` | — | 8 | Naveen Kalveej | 99814 32985 |
| `svll-nvr-22` | TENDUA - JOCKEY DEPO | Hikvision | `192.168.11.135` | 80 | `admin` | `vasu@12345` | — | 23 | Satyam Patel | 6268297031 |
| `svll-nvr-23` | TENDUA - KIMBERLY | Hikvision | `172.16.1.227` | 85 | `admin` | `netzen@12345` | — | 8 | Parash | 7000681519 |
| `svll-nvr-24` | BARGARH | Dahua | `192.168.1.24` | 80 | `it2@logisticpark.biz` | `Svll@2021` | — | 1 | Dinesh | 6370142296 |
| `svll-nvr-25` | JAGDALPUR GARAGE | CP PLUS | `192.168.1.25` | 80 | `admin` | `admin123` | `CP2J01FF6PBQ09872` | 2 | Ankur Sharma | 9407620504 |
| `svll-nvr-26` | TENDUA - JIVAGARO / PI DEPO | Hikvision | `172.16.1.26` | 80 | `admin` | `netzen@12` | — | 9 | Dinesh Sahu | 7000681496 |
| `svll-nvr-27` | TENDUA - NEW OFFICE BUILDING | Hikvision | `192.168.11.100` | 80 | `admin` | `office@123` | — | 32 | Leena Sinhasar | 7000681419 |
| `svll-nvr-28` | SARONA CAMPUS | Uniview | `192.168.11.240` | 80 | `admin` | `iview@123` | — | 13 | Satish Sahu | 7000681485 |
| `svll-nvr-29` | TENDUA - CONFERENCE HALL | Hikvision | `192.168.11.241` | 80 | `itexe@shreevasulogistics.com` | `Squad@123` | — | 1 | Leena Sinhasar | 7000681419 |
| `svll-nvr-30` | TENDUA - PANTRY | Hikvision | `192.168.11.242` | 80 | `itexe@shreevasulogistics.com` | `Squad@123` | — | 1 | Leena Sinhasar | 7000681419 |
| `svll-nvr-31` | TENDUA - ORIENT DEPO | CP PLUS | `172.16.1.31` | 80 | `admin` | `Orient@1311` | `2111010390001600` | 8 | Tilak Ram Sahu | 7000681425 |
| `svll-nvr-32` | RAIGARH GARAGE | CP PLUS | `192.168.1.32` | 80 | `admin` | `admin123` | `2310013063013120` | 3 | Kishan Jaishawal | 6266544067 |
| `svll-nvr-33` | RAJNANDGAON GARAGE | CP PLUS | `192.168.1.33` | 80 | `admin` | `admin123` | `2402013063029970` | 4 | Hemant Sonkar | 9977308310 |
| `svll-nvr-34` | JEYPORE GARAGE | CP PLUS | `192.168.1.34` | 80 | `admin` | `admin@123` | `2402013063029880` | 4 | Vineet Mishra | 9078065387 |
| `svll-nvr-35` | TENDUA - SECURITY GATE | CP PLUS | `192.168.10.28` | 80 | `admin` | `admin@123` | — | 4 | Suraj Sen | 7000681359 |
| `svll-nvr-36` | TENDUA - EICHER DEPO | Hikvision | `192.168.1.230` | 80 | `itexe@shreevasulogistics.com` | `Squad!321` | `12345678` | 9 | Tilak Sahu | 7000681425 |
| `svll-nvr-37` | RAIPUR GARAGE - PART LOADING | CP PLUS | `192.168.10.37` | 80 | `admin` | `admin@123` | — | 3 | Raju Yadav | 7000681307 |
| `svll-nvr-38` | KORBA GARAGE | Hikvision | `192.168.11.200` | 80 | `utandan428@gmail.com` | `admin@12345` | `CBVMKF` | 6 | Umesh Tondon | 7828864495 |
| `svll-nvr-39` | TENDUA - JYOTHY DEPO | Hikvision | `172.16.3.239` | 80 | `admin` | `admin@12345` | — | 3 | Bhupendra | 7000671467 |
| `svll-nvr-40` | TENDUA - OFFICE 1ST FLOOR | Hikvision | `192.168.8.6` | 80 | `admin` | `netzen@12` | — | 10 | Leena Sinhasar | 7000681419 |
| `svll-nvr-41` | KARNATAKA - VIJAYPURA | Hikvision | `192.168.1.41` | 80 | `9481671763` | `Kartik@2026` | `cctv123` | 14 | Mr. Pavvan Kongari | 9980022427 |
| `svll-nvr-42` | MAHARASHTRA - PARLE AGRO NGP | CP PLUS | `192.168.1.42` | 80 | `admin` | `Appson1@` | — | 10 | Ishwar Lilhare | 7000681503 |
| `svll-nvr-43` | MAHARASHTRA - LINK LOCK NGP | CP PLUS | `192.168.1.43` | 80 | `admin` | `Appson1@` | `0EFE4K0GBY3T3LP5` | 14 | Ashutosh | 86690 13052 |
| `svll-nvr-44` | TENDUA - CROPNXT BAYER | Hikvision | `172.16.1.44` | 80 | `7000681395` | `Shree@321` | `Bayer1234` | 8 | Virendra Sahu | 8964848326 |
| `svll-nvr-45` | TENDUA - MARICO RPR | Hikvision | `172.16.1.45` | 80 | `7000681395` | `Shree@321` | `Marico123` | 14 | Shailendra Verma | 7000681306 |
| `svll-nvr-46` | ODISHA - CUTTACK HUB | CP PLUS | `192.168.1.46` | 80 | `admin` | `admin123` | — | 4 | Odisha Team | NA |

---

## 6. Subsystems Deep Dive

### 6.1 AegisMesh Native Remote Desktop & Control

AegisMesh is an internal high-performance, low-latency remote administration protocol implemented entirely in C# / Win32.

```mermaid
sequenceDiagram
    autonumber
    participant Admin as Admin NOC (Hub 7 :5055)
    participant Client as User PC (SvllMeshAgent)
    participant Win32 as Windows OS / Display Driver

    Client->>Admin: TCP Connect (Handshake: NodeID, IP, Hostname)
    Admin-->>Client: Accept Connection & Authenticate Session
    Admin->>Client: Send Command: "STREAM_START" (Quality: Balanced/JPEG 80)
    loop 60 FPS Capture & Stream
        Client->>Win32: GDI / Desktop Duplication BitBlt Capture
        Client->>Admin: Raw JPEG Frame (Width, Height, Chunk Payload)
        Admin->>Admin: Render directly to WriteableBitmap Canvas
    end
    Admin->>Client: Input Event: MouseClick (X, Y, LeftDown)
    Client->>Win32: Win32 SendInput / mouse_event
    Admin->>Client: Send Command: "SHELL_EXEC: ipconfig /all"
    Client->>Admin: Terminal Output Stream Response
```

- **Inbuilt Screen Capture Engine (`MeshScreenCapture.cs`)**:
  - GDI / Desktop Duplication API capture running at up to 60 FPS.
  - JPEG compression profiles:
    - *Turbo Low-Bandwidth*: Quality 60 (for 2G/3G/WAN links)
    - *Balanced (Default)*: Quality 80 (optimal clarity vs throughput)
    - *Ultra HD*: Quality 95 (lossless clarity for high-DPI CAD/Text)
- **Virtual Display Driver Integration**: Bundled with `tools\usbmmidd_v2` allowing remote screen resolution changes and headless server monitoring without physical monitors attached.
- **Unattended Windows Service (`MeshService64.exe`)**:
  - Automatically installed into `C:\Program Files\Mesh Agent\`.
  - Runs with `NT AUTHORITY\SYSTEM` permissions.
  - Grants full control across Windows UAC elevation dialogs, Windows Lock Screens, and Ctrl+Alt+Del secure desktop barriers.

---

### 6.2 Turbo LAN High-Speed File Transfer (P2P Gigabit)

Designed to transfer large software installers (Office, SAP, CAD, VLC, Windows ISOs) across office subnets at physical wire-speed (> 100 MB/s).

#### Protocol Binary Frame Structure:
```
+---------------+---------------+--------------------+------------------+---------------------+
| 4 Bytes Magic | 2 Bytes Vers. | 4 Bytes NameLength | UTF-8 File Name  | 8 Bytes (Long) Size |
| "SVLL" (0x53) |  0x0001 (1)   | Int32 Big-Endian   | "AnyDesk.exe"    | Total Bytes in File |
+---------------+---------------+--------------------+------------------+---------------------+
|                              RAW BINARY STREAM PAYLOAD                              |
|                          (Buffered in 262,144 Byte Chunks)                          |
+-------------------------------------------------------------------------------------+
```

- **TCP Port**: **`5056`**
- **Inbound Firewall Rules Auto-Provisioned**:
  - `SVLL_TurboShare_5056_In`
  - `SVLL Turbo File Share (TCP-In 5056)`
- **Target Save Directory**: Automatically routed to **`C:\Users\Public\Downloads\SVLL_Transfers`**. This ensures any active or non-active user account on the machine can immediately access the downloaded file.
- **Auto-Daemon Provisioning**: Both the installer and `install-user.ps1` execute `schtasks /Run /TN "SVLL-MeshAgent-Boot"` upon setup, so **Port 5056 is active immediately without requiring a reboot**.

---

### 6.3 Fleet Management & Real-Time Telemetry Engine

- **Persistence Layer**: Embedded SQLite database located at `C:\svll-relay\svll_relay.db`.
- **Heartbeat Payload Structure**:
  - Hardware: Serial Number (BIOS WMI), CPU Utilization %, RAM Usage %, Free Disk %.
  - Network: Primary IPv4 Address, MAC Address, Hostname, Branch Location.
  - Active Session: Logged-in Username, OS Version String, Windows CurrentBuildNumber.
  - Unattended State: AnyDesk ID, RDP State, MeshNode ID.
- **Threshold Rules**:
  - *Heartbeat Interval*: 30 seconds.
  - *Offline Cutoff*: 5 minutes without beacon transitions state from `Online` to `Offline`.

---

### 6.4 CCTV / NVR Live Surveillance Center

```mermaid
flowchart TD
    subgraph UI["Surveillance Dashboard"]
        Grid["Multi-Grid View (1x1 to 6x6)"]
        Presets["Quick Shift Jump (06:00 to 00:00)"]
        Audit["Health Audit & SLA Checker"]
    end

    subgraph Core["Decoding Engine"]
        LibVLC["LibVLC Native Runtime (x64)<br/>400+ Codecs & Plugins"]
        StreamHelper["NvrStreamHelper.cs<br/>RTSP URI Builder & Transcoder"]
    end

    subgraph Cameras["Surveillance Cameras"]
        Hik["Hikvision (/Streaming/Channels/x02)"]
        CP["CP PLUS (/cam/realmonitor?channel=x&subtype=1)"]
        Dahua["Dahua (/cam/realmonitor?channel=x&subtype=1)"]
        Uniview["Uniview (/unicast/c1/s1/live)"]
    end

    Grid --> LibVLC
    Presets --> LibVLC
    Audit --> StreamHelper
    LibVLC --> Hik
    LibVLC --> CP
    LibVLC --> Dahua
    LibVLC --> Uniview
```

- **Decoders**: Bundled with full LibVLC native runtime (`libvlc\win-x64`).
- **Stream URLs Auto-Calculated**:
  - *Hikvision Sub-Stream*: `rtsp://user:pass@host:554/Streaming/Channels/{channel}02`
  - *Hikvision Main-Stream*: `rtsp://user:pass@host:554/Streaming/Channels/{channel}01`
  - *CP PLUS / Dahua Sub-Stream*: `rtsp://user:pass@host:554/cam/realmonitor?channel={channel}&subtype=1`
  - *Uniview Sub-Stream*: `rtsp://user:pass@host:554/unicast/c{channel}/s1/live`
- **Shift Quick Jump Presets**:
  - `06:00 Morning`, `09:00 Shift 1`, `12:00 Lunch`, `15:00 Shift 2`, `18:00 Dispatch`, `21:00 Night Shift`, `00:00 Midnight`.
- **Health Audit Suite**: Concurrently executes ICMP ping, HTTP port 80 check, and RTSP port 554 socket probe across all 46 devices, generating SLA compliance uptime percentages.

---

### 6.5 IT Service Desk & AI-Assisted Helpdesk Triage

- Allows employees on User Workstations to click **"Request IT Assistance"**.
- User describes the problem (e.g., *"Printer not responding in Billing Dept"*).
- The client app bundles:
  1. Running processes and CPU/RAM snapshot.
  2. Network adapter IP, Gateway, DNS state.
  3. Last 10 Windows Application and System Event Log errors.
  4. Local AnyDesk ID and AegisMesh Remote ID.
- Transmits directly to `POST /api/support-request`.
- Visible instantly in Admin NOC Console and Web Dashboard (`http://192.168.10.222:5000/panel`).
- Admins can click **"Connect Unattended"** to jump directly into the session with zero interaction needed from the user.

---

### 6.6 Diagnostic, Hardware & Network Toolkits

The Admin NOC console contains specialized diagnostic panels:
1. **Network Diagnostic Center**:
   - ARP Scanner & Subnet Sweep (discovers rogue IPs on `192.168.10.0/24`, `172.16.1.0/24`, `192.168.11.0/24`).
   - TCP Port Probe (checks 80, 443, 554, 3389, 5055, 5056).
   - TraceRoute, Reverse DNS Lookup, Bandwidth Benchmark.
2. **Windows System & Registry Repair**:
   - Flush DNS & Reset Winsock Stack (`netsh winsock reset`).
   - Clear Print Spooler (`net stop spooler`, purge `C:\Windows\System32\spool\PRINTERS`, `net start spooler`).
   - Clear Temp & Prefetch directories (`%TEMP%`, `C:\Windows\Prefetch`).
   - SFC & DISM Health Trigger (`sfc /scannow`, `DISM /Online /Cleanup-Image /RestoreHealth`).
3. **Hardware Watchdog**:
   - Real-time CPU, RAM, and Disk threshold monitoring with toast alerts.
   - Task Manager module with full process kill tree support.

---

## 7. System Paths, Registry Keys, Tasks & Configuration Files

### 7.1 Filesystem Locations

| Path | Purpose |
| :--- | :--- |
| `C:\Program Files\ShreeVasuLogistics\ITWorkstation\` | Application installation root (User / Admin binaries, LibVLC runtime). |
| `C:\ProgramData\SVLL-IT-Workstation\admin_security.json` | System-wide configuration file storing Relay URL and security salts. |
| `%APPDATA%\SVLL_IT_Workstation\cctv_nvr_devices.json` | Encrypted CCTV / NVR fleet database. |
| `C:\Users\Public\Downloads\SVLL_Transfers\` | Destination folder for all Turbo LAN file transfers. |
| `C:\svll-relay\` | Relay server hosting directory on Server Node (192.168.10.222). |
| `C:\svll-relay\downloads\` | Distribution repository for installers (`.exe`, `.ps1`, `.cer`). |
| `C:\svll-relay\svll_relay.db` | Central SQLite database tracking fleet telemetry and tickets. |
| `C:\Program Files\Mesh Agent\` | 24/7 MeshCentral Windows Service binary and configuration. |

---

### 7.2 Windows Registry Modifications

- **Enable Remote Desktop**:
  - `HKLM\System\CurrentControlSet\Control\Terminal Server` -> `fDenyTSConnections = 0 (DWORD)`
- **Disable Network Level Authentication (NLA) for Emergency Remote Access**:
  - `HKLM\System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp` -> `UserAuthentication = 0 (DWORD)`
- **Auto-Start Run Key (Interactive User Fallback)**:
  - `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` -> `SVLL-IT-Workstation-Agent = "<Path>\SVLL-IT-Workstation-User.exe" --minimized`

---

### 7.3 Scheduled Tasks Registered

1. **`SVLL-MeshAgent-Boot`**:
   - *Trigger*: `ONSTART` (At System Boot).
   - *Principal*: `NT AUTHORITY\SYSTEM` (Highest Elevation).
   - *Command*: `"C:\Program Files\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe" --daemon`
   - *Role*: Headless 24/7 background receiver for Turbo Share Port 5056 and AegisMesh listener.
2. **`SVLL-MeshAgent`**:
   - *Trigger*: `ONLOGON` (At User Login).
   - *Principal*: Interactive Logged-in User (Highest Elevation).
   - *Command*: `"C:\Program Files\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe" --minimized`

---

## 8. Troubleshooting & Maintenance Procedures

### 8.1 Client Installation Appears Successful but Tool Does Not Launch
1. Ensure the setup command is executed from an **Administrator PowerShell**:
   ```powershell
   irm http://192.168.10.222:5000/u | iex
   ```
2. Verify that `C:\Program Files\ShreeVasuLogistics\ITWorkstation\SVLL-IT-Workstation-User.exe` exists.
3. If installation was interrupted by antivirus, check Windows Defender exclusions:
   ```powershell
   Get-MpPreference | Select-Object -ExpandProperty ExclusionPath
   ```
   Add manual exclusion if required:
   ```powershell
   Add-MpPreference -ExclusionPath "C:\Program Files\ShreeVasuLogistics\ITWorkstation"
   ```

---

### 8.2 Turbo LAN Transfer Times Out (Port 5056 Error)
If the Admin console shows `Connection timed out to 192.168.10.xx:5056`:
1. Check if the listener task is running on target PC:
   ```powershell
   Get-NetTCPConnection -LocalPort 5056 -State Listen
   ```
2. If not listening, start the daemon task:
   ```powershell
   schtasks.exe /Run /TN "SVLL-MeshAgent-Boot"
   ```
3. Ensure firewall rules are applied on target PC:
   ```powershell
   netsh advfirewall firewall add rule name="SVLL_TurboShare_5056_In" dir=in action=allow protocol=TCP localport=5056 enable=yes profile=any
   ```

---

### 8.3 Restarting the Central Relay Server Daemon (192.168.10.222)
If the Relay Server needs to be restarted:
```powershell
Stop-Process -Name "SvllRelayServer" -Force -ErrorAction SilentlyContinue
Start-Process -FilePath "C:\svll-relay\SvllRelayServer.exe" -ArgumentList '--urls "http://0.0.0.0:5000"' -WindowStyle Hidden
```
To verify the server is running:
```powershell
Invoke-RestMethod -Uri "http://192.168.10.222:5000/api/health"
```

---

### 8.4 Rebuilding and Packaging New Releases
To recompile both Admin and User editions and automatically deploy them to the relay server:
```powershell
cd d:\SVLL-WORKSTATION\svll-it-workstation
.\scripts\make_project.ps1
```
This script will:
- Publish self-contained single-file `.exe` binaries with .NET 9.
- Provision code-signing certificates and sign binaries.
- Compile Inno Setup installers (`ISCC.exe`).
- Generate SHA256 hashes in `CHECKSUMS.txt`.
- Copy installers directly to `C:\svll-relay\downloads\`.
