namespace SvllRelayServer;

public static class DashboardHtml
{
    public static string Render()
    {
        return """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>SVLL IT Fleet & MeshCentral Command Center v1.3</title>
    <style>
        :root {
            --bg-base: #080d1a;
            --bg-card: #0f172a;
            --bg-card-hover: #1e293b;
            --bg-input: #0b1120;
            --border: #1e293b;
            --border-highlight: #334155;
            --text-main: #f8fafc;
            --text-muted: #94a3b8;
            --svll-blue: #2563eb;
            --svll-blue-glow: rgba(37, 99, 235, 0.35);
            --accent-cyan: #06b6d4;
            --status-green: #10b981;
            --status-green-glow: rgba(16, 185, 129, 0.25);
            --status-red: #ef4444;
            --status-amber: #f59e0b;
            --mesh-purple: #8b5cf6;
        }
        * { box-sizing: border-box; margin: 0; padding: 0; }
        body {
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
            background-color: var(--bg-base);
            color: var(--text-main);
            min-height: 100vh;
            padding: 24px;
            overflow-x: hidden;
        }
        a { text-decoration: none; color: inherit; }

        /* Header */
        .header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            padding-bottom: 20px;
            border-bottom: 1px solid var(--border);
            margin-bottom: 20px;
            flex-wrap: wrap;
            gap: 16px;
        }
        .brand {
            display: flex;
            align-items: center;
            gap: 14px;
        }
        .brand-badge {
            background: linear-gradient(135deg, #1e3a8a, #2563eb);
            color: white;
            font-weight: 800;
            font-size: 15px;
            padding: 8px 16px;
            border-radius: 10px;
            letter-spacing: 1px;
            box-shadow: 0 4px 14px var(--svll-blue-glow);
        }
        .brand-title h1 {
            font-size: 22px;
            font-weight: 800;
            letter-spacing: -0.5px;
            display: flex;
            align-items: center;
            gap: 10px;
        }
        .brand-title p {
            font-size: 12px;
            color: var(--text-muted);
            margin-top: 2px;
        }
        .header-meta {
            display: flex;
            align-items: center;
            gap: 12px;
            flex-wrap: wrap;
        }
        .live-pill {
            display: inline-flex;
            align-items: center;
            gap: 8px;
            background: rgba(16, 185, 129, 0.12);
            color: var(--status-green);
            padding: 7px 14px;
            border-radius: 20px;
            font-size: 12px;
            font-weight: 700;
            border: 1px solid rgba(16, 185, 129, 0.3);
        }
        .mesh-pill {
            display: inline-flex;
            align-items: center;
            gap: 8px;
            background: rgba(139, 92, 246, 0.15);
            color: #c4b5fd;
            padding: 7px 14px;
            border-radius: 20px;
            font-size: 12px;
            font-weight: 700;
            border: 1px solid rgba(139, 92, 246, 0.35);
        }
        .pulse {
            width: 8px;
            height: 8px;
            background-color: var(--status-green);
            border-radius: 50%;
            animation: pulse-green 2s infinite;
        }
        .pulse-purple {
            width: 8px;
            height: 8px;
            background-color: var(--mesh-purple);
            border-radius: 50%;
            animation: pulse-purple 2s infinite;
        }
        @keyframes pulse-green {
            0% { transform: scale(0.95); box-shadow: 0 0 0 0 rgba(16, 185, 129, 0.7); }
            70% { transform: scale(1); box-shadow: 0 0 0 8px rgba(16, 185, 129, 0); }
            100% { transform: scale(0.95); box-shadow: 0 0 0 0 rgba(16, 185, 129, 0); }
        }
        @keyframes pulse-purple {
            0% { transform: scale(0.95); box-shadow: 0 0 0 0 rgba(139, 92, 246, 0.7); }
            70% { transform: scale(1); box-shadow: 0 0 0 8px rgba(139, 92, 246, 0); }
            100% { transform: scale(0.95); box-shadow: 0 0 0 0 rgba(139, 92, 246, 0); }
        }

        /* MeshCentral Hero Banner */
        .mesh-hero {
            background: linear-gradient(135deg, rgba(16, 185, 129, 0.14), rgba(6, 182, 212, 0.1), rgba(139, 92, 246, 0.14));
            border: 1px solid rgba(16, 185, 129, 0.4);
            border-radius: 14px;
            padding: 20px 24px;
            margin-bottom: 22px;
            display: flex;
            justify-content: space-between;
            align-items: center;
            flex-wrap: wrap;
            gap: 18px;
            box-shadow: 0 6px 20px rgba(0, 0, 0, 0.3);
        }
        .mesh-hero-info h3 {
            font-size: 17px;
            font-weight: 800;
            color: #34d399;
            display: flex;
            align-items: center;
            gap: 10px;
            margin-bottom: 6px;
        }
        .mesh-hero-info p {
            font-size: 13px;
            color: #cbd5e1;
            line-height: 1.5;
        }
        .mesh-hero-actions {
            display: flex;
            gap: 10px;
            align-items: center;
            flex-wrap: wrap;
        }
        .btn-mesh-primary {
            background: linear-gradient(135deg, #10b981, #059669);
            color: #022c22;
            padding: 10px 20px;
            border-radius: 8px;
            font-weight: 800;
            font-size: 13px;
            display: inline-flex;
            align-items: center;
            gap: 8px;
            box-shadow: 0 4px 14px rgba(16, 185, 129, 0.35);
            transition: all 0.2s;
        }
        .btn-mesh-primary:hover {
            transform: translateY(-1px);
            box-shadow: 0 6px 18px rgba(16, 185, 129, 0.5);
        }
        .btn-mesh-secondary {
            background: #1e293b;
            color: #38bdf8;
            border: 1px solid #334155;
            padding: 10px 16px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: 700;
            display: inline-flex;
            align-items: center;
            gap: 6px;
            transition: all 0.2s;
        }
        .btn-mesh-secondary:hover {
            background: #2563eb;
            color: white;
            border-color: #2563eb;
        }

        /* Stats Grid */
        .stats-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(210px, 1fr));
            gap: 16px;
            margin-bottom: 22px;
        }
        .stat-card {
            background: var(--bg-card);
            border: 1px solid var(--border);
            border-radius: 12px;
            padding: 16px 20px;
            display: flex;
            flex-direction: column;
            gap: 6px;
            transition: transform 0.2s, border-color 0.2s;
        }
        .stat-card:hover {
            border-color: var(--border-highlight);
            transform: translateY(-2px);
        }
        .stat-label {
            font-size: 11px;
            color: var(--text-muted);
            text-transform: uppercase;
            letter-spacing: 0.8px;
            font-weight: 700;
            display: flex;
            align-items: center;
            gap: 6px;
        }
        .stat-value {
            font-size: 30px;
            font-weight: 800;
            color: var(--text-main);
        }

        /* Quick Install Cards */
        .install-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(460px, 1fr));
            gap: 16px;
            margin-bottom: 24px;
        }
        .install-box {
            background: linear-gradient(135deg, rgba(37,99,235,0.08), rgba(6,182,212,0.06));
            border: 1px solid rgba(37,99,235,0.3);
            border-radius: 12px;
            padding: 18px 20px;
            display: flex;
            flex-direction: column;
            gap: 12px;
        }
        .install-box.admin-theme {
            background: linear-gradient(135deg, rgba(147, 51, 234, 0.08), rgba(37, 99, 235, 0.06));
            border-color: rgba(147, 51, 234, 0.35);
        }
        .install-header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            flex-wrap: wrap;
            gap: 8px;
        }
        .install-header h3 {
            font-size: 14px;
            font-weight: 700;
            color: #60a5fa;
            display: flex;
            align-items: center;
            gap: 8px;
        }
        .install-box.admin-theme .install-header h3 {
            color: #c084fc;
        }
        .install-header p {
            font-size: 12px;
            color: var(--text-muted);
            margin-top: 2px;
        }
        .code-snippet {
            display: flex;
            align-items: center;
            background: #060a14;
            border: 1px solid #1e293b;
            border-radius: 8px;
            padding: 8px 12px;
            font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
            font-size: 12.5px;
            color: #38bdf8;
            gap: 12px;
            justify-content: space-between;
            word-break: break-all;
        }
        .copy-btn {
            background: #1e293b;
            color: var(--text-main);
            border: 1px solid #334155;
            padding: 5px 12px;
            border-radius: 6px;
            cursor: pointer;
            font-size: 11px;
            font-weight: 700;
            white-space: nowrap;
            transition: all 0.2s;
        }
        .copy-btn:hover {
            background: var(--svll-blue);
            border-color: var(--svll-blue);
            color: white;
        }

        /* Filter Controls */
        .section-header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 14px;
            flex-wrap: wrap;
            gap: 12px;
        }
        .section-title {
            font-size: 17px;
            font-weight: 700;
            display: flex;
            align-items: center;
            gap: 10px;
        }
        .controls-row {
            display: flex;
            align-items: center;
            gap: 10px;
            flex-wrap: wrap;
        }
        .tab-btn {
            background: var(--bg-card);
            border: 1px solid var(--border);
            color: var(--text-muted);
            padding: 6px 14px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: 600;
            cursor: pointer;
            transition: all 0.2s;
        }
        .tab-btn.active, .tab-btn:hover {
            background: #1e293b;
            color: var(--text-main);
            border-color: #475569;
        }
        .tab-btn.active {
            border-color: var(--svll-blue);
            color: #60a5fa;
        }
        .filter-input {
            background: var(--bg-card);
            border: 1px solid var(--border);
            color: var(--text-main);
            padding: 8px 14px;
            border-radius: 8px;
            font-size: 13px;
            width: 280px;
            outline: none;
            transition: border-color 0.2s;
        }
        .filter-input:focus {
            border-color: var(--svll-blue);
            box-shadow: 0 0 0 2px var(--svll-blue-glow);
        }

        /* Table */
        .table-wrap {
            background: var(--bg-card);
            border: 1px solid var(--border);
            border-radius: 12px;
            overflow-x: auto;
            margin-bottom: 30px;
            box-shadow: 0 4px 14px rgba(0, 0, 0, 0.25);
        }
        table {
            width: 100%;
            border-collapse: collapse;
            font-size: 13px;
            text-align: left;
        }
        th {
            background: #090e1a;
            padding: 13px 16px;
            color: var(--text-muted);
            font-weight: 700;
            font-size: 11px;
            text-transform: uppercase;
            letter-spacing: 0.6px;
            border-bottom: 1px solid var(--border);
            white-space: nowrap;
        }
        td {
            padding: 14px 16px;
            border-bottom: 1px solid var(--border);
            vertical-align: middle;
        }
        tr:last-child td {
            border-bottom: none;
        }
        tr:hover td {
            background: var(--bg-card-hover);
        }

        /* Badges */
        .badge {
            display: inline-flex;
            align-items: center;
            gap: 5px;
            padding: 4px 9px;
            border-radius: 6px;
            font-size: 11px;
            font-weight: 700;
            white-space: nowrap;
        }
        .badge-online { background: rgba(16, 185, 129, 0.15); color: #34d399; border: 1px solid rgba(16,185,129,0.3); }
        .badge-offline { background: rgba(148, 163, 184, 0.1); color: #94a3b8; border: 1px solid rgba(148,163,184,0.2); }
        .badge-alert { background: rgba(245, 158, 11, 0.18); color: #fbbf24; border: 1px solid rgba(245,158,11,0.4); }
        .badge-mesh { background: rgba(139, 92, 246, 0.15); color: #c4b5fd; border: 1px solid rgba(139,92,246,0.3); }

        /* Progress Mini */
        .vitals-box {
            display: flex;
            flex-direction: column;
            gap: 4px;
            min-width: 140px;
        }
        .vital-line {
            display: flex;
            align-items: center;
            justify-content: space-between;
            font-size: 11px;
            color: var(--text-muted);
        }
        .progress-mini {
            width: 75px;
            height: 6px;
            background: #1e293b;
            border-radius: 3px;
            overflow: hidden;
            display: inline-block;
        }
        .progress-bar {
            height: 100%;
            border-radius: 3px;
        }

        /* Action Buttons in Table */
        .action-cell {
            display: flex;
            align-items: center;
            gap: 6px;
            flex-wrap: wrap;
            min-width: 260px;
        }
        .btn-act {
            padding: 5px 10px;
            border-radius: 6px;
            font-size: 11.5px;
            font-weight: 700;
            border: 1px solid transparent;
            cursor: pointer;
            display: inline-flex;
            align-items: center;
            gap: 4px;
            transition: all 0.2s;
            white-space: nowrap;
        }
        .btn-mesh-screen {
            background: rgba(16, 185, 129, 0.18);
            color: #34d399;
            border-color: rgba(16, 185, 129, 0.4);
        }
        .btn-mesh-screen:hover {
            background: #10b981;
            color: #022c22;
        }
        .btn-mesh-files {
            background: rgba(6, 182, 212, 0.15);
            color: #22d3ee;
            border-color: rgba(6, 182, 212, 0.35);
        }
        .btn-mesh-files:hover {
            background: #06b6d4;
            color: #042f2e;
        }
        .btn-mesh-term {
            background: rgba(139, 92, 246, 0.15);
            color: #c4b5fd;
            border-color: rgba(139, 92, 246, 0.35);
        }
        .btn-mesh-term:hover {
            background: #8b5cf6;
            color: white;
        }
        .btn-edit {
            background: #1e293b;
            color: #94a3b8;
            border-color: #334155;
        }
        .btn-edit:hover {
            background: #2563eb;
            color: white;
            border-color: #2563eb;
        }
        .btn-del {
            background: rgba(239, 68, 68, 0.12);
            color: #f87171;
            border-color: rgba(239, 68, 68, 0.3);
        }
        .btn-del:hover {
            background: #ef4444;
            color: white;
        }

        /* Modals */
        .modal-overlay {
            position: fixed;
            top: 0; left: 0; right: 0; bottom: 0;
            background: rgba(0, 0, 0, 0.75);
            display: none;
            justify-content: center;
            align-items: center;
            z-index: 1000;
            backdrop-filter: blur(4px);
        }
        .modal {
            background: var(--bg-card);
            border: 1px solid var(--border-highlight);
            border-radius: 14px;
            width: 520px;
            max-width: 92%;
            padding: 24px;
            box-shadow: 0 25px 50px rgba(0,0,0,0.6);
            display: flex;
            flex-direction: column;
            gap: 16px;
        }
        .modal h2 {
            font-size: 18px;
            font-weight: 700;
            display: flex;
            align-items: center;
            gap: 8px;
        }
        .form-group {
            display: flex;
            flex-direction: column;
            gap: 6px;
        }
        .form-group label {
            font-size: 12px;
            font-weight: 600;
            color: var(--text-muted);
            text-transform: uppercase;
            letter-spacing: 0.5px;
        }
        .form-group input, .form-group textarea {
            background: var(--bg-input);
            border: 1px solid var(--border);
            color: var(--text-main);
            padding: 10px 12px;
            border-radius: 8px;
            font-size: 13px;
            outline: none;
            transition: border-color 0.2s;
        }
        .form-group input:focus, .form-group textarea:focus {
            border-color: var(--svll-blue);
            box-shadow: 0 0 0 2px var(--svll-blue-glow);
        }
        .form-group textarea {
            min-height: 90px;
            resize: vertical;
        }
        .modal-actions {
            display: flex;
            justify-content: flex-end;
            gap: 10px;
            margin-top: 6px;
        }
        .btn-cancel {
            background: #1e293b;
            color: var(--text-muted);
            border: 1px solid #334155;
            padding: 9px 18px;
            border-radius: 8px;
            cursor: pointer;
            font-weight: 600;
            font-size: 13px;
        }
        .btn-submit {
            background: var(--svll-blue);
            color: white;
            border: none;
            padding: 9px 20px;
            border-radius: 8px;
            font-weight: 700;
            font-size: 13px;
            cursor: pointer;
            box-shadow: 0 4px 12px var(--svll-blue-glow);
        }
        .btn-submit-danger {
            background: var(--status-red);
            color: white;
            border: none;
            padding: 9px 20px;
            border-radius: 8px;
            font-weight: 700;
            font-size: 13px;
            cursor: pointer;
        }
    </style>
</head>
<body>
    <!-- Header -->
    <div class="header">
        <div class="brand">
            <div class="brand-badge">SVLL IT</div>
            <div class="brand-title">
                <h1>Fleet Relay &amp; MeshCentral Command Center <span style="font-size: 13px; font-weight: 600; background: #1e293b; color: #38bdf8; padding: 2px 8px; border-radius: 6px; border: 1px solid #334155;">v1.3</span></h1>
                <p>Enterprise Fleet Control, Zero-Touch Unattended Remote Desktop, Files &amp; Telemetry Relay</p>
            </div>
        </div>
        <div class="header-meta">
            <div class="live-pill">
                <div class="pulse"></div>
                <span>RELAY :5000 ONLINE</span>
            </div>
            <div class="mesh-pill">
                <div class="pulse-purple"></div>
                <span>MESHCENTRAL :8086 SSL</span>
            </div>
            <div id="clock" style="font-size: 12px; color: var(--text-muted); font-family: monospace;"></div>
        </div>
    </div>

    <!-- MeshCentral Hero Banner -->
    <div class="mesh-hero">
        <div class="mesh-hero-info">
            <h3>🌐 MeshCentral HTML5 Zero-Touch Remote Desktop &amp; Fleet Management</h3>
            <p>
                Complete in-browser remote desktop, 2-way file manager &amp; terminal under SYSTEM session with zero viewer software needed.<br>
                Web Console: <a href="https://192.168.10.222:8086" target="_blank" style="color:#38bdf8; font-weight:700;">https://192.168.10.222:8086</a> &bull; Username: <code style="background:#0f172a; padding:2px 6px; border-radius:4px; color:#f8fafc;">admin</code> &bull; Password: <code style="background:#0f172a; padding:2px 6px; border-radius:4px; color:#34d399;">SVLL@Remote2026</code>
            </p>
        </div>
        <div class="mesh-hero-actions">
            <a href="https://192.168.10.222:8086" target="_blank" class="btn-mesh-primary">
                🚀 Launch MeshCentral Web Console
            </a>
            <a href="https://192.168.10.222:8086" target="_blank" class="btn-mesh-secondary">
                📁 Fleet Files
            </a>
            <a href="https://192.168.10.222:8086" target="_blank" class="btn-mesh-secondary">
                💻 Remote Shell
            </a>
            <a href="/download/meshagent" class="btn-mesh-secondary">
                📥 Standalone MeshAgent (.exe)
            </a>
        </div>
    </div>

    <!-- Quick Deployment Strips (v1.3) -->
    <div class="install-grid">
        <!-- User Workstation Setup Card -->
        <div class="install-box">
            <div class="install-header">
                <div>
                    <h3>
                        <span style="background: #2563eb; color: #fff; padding: 2px 8px; border-radius: 4px; font-size: 11px; font-weight: 800;">USER CLIENT</span>
                        Client Workstation Setup (v1.3)
                    </h3>
                    <p>Inbuilt Mesh Agent, auto-opens Turbo LAN Share Port 5056, RDP 3389 &amp; AegisMesh 5055:</p>
                </div>
                <a href="/downloads/SVLL-IT-Workstation-User-v1.3-Setup.exe" class="btn-act" style="background: rgba(37,99,235,0.2); color: #60a5fa; border-color: rgba(37,99,235,0.4); padding: 7px 14px;">📥 Direct v1.3 .EXE Setup</a>
            </div>

            <div style="font-size: 11px; color: #94a3b8; font-weight: 700; text-transform: uppercase;">🏢 PowerShell One-Click Deployment (User v1.3):</div>
            <div class="code-snippet">
                <span id="clientLanCmd">irm http://192.168.10.222:5000/u | iex</span>
                <button class="copy-btn" onclick="copyText('clientLanCmd')">Copy</button>
            </div>

            <div style="font-size: 11px; color: #94a3b8; font-weight: 700; text-transform: uppercase; margin-top: 4px;">Direct Browser Download Link:</div>
            <div class="code-snippet">
                <span id="clientExeUrl">http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-User-v1.3-Setup.exe</span>
                <button class="copy-btn" onclick="copyText('clientExeUrl')">Copy</button>
            </div>
        </div>

        <!-- Admin NOC Setup Card -->
        <div class="install-box admin-theme">
            <div class="install-header">
                <div>
                    <h3>
                        <span style="background: #9333ea; color: #fff; padding: 2px 8px; border-radius: 4px; font-size: 11px; font-weight: 800;">ADMIN NOC</span>
                        IT Admin Command Center Setup (v1.3)
                    </h3>
                    <p>Fluent 2.0 Modern UI, Fleet Console, 60 FPS Remote, Turbo Share &amp; CCTV Wall:</p>
                </div>
                <a href="/downloads/SVLL-IT-Workstation-Admin-v1.3-Setup.exe" class="btn-act" style="background: rgba(147, 51, 234, 0.2); color: #c084fc; border-color: rgba(147, 51, 234, 0.4); padding: 7px 14px;">📥 Direct v1.3 .EXE Setup</a>
            </div>

            <div style="font-size: 11px; color: #94a3b8; font-weight: 700; text-transform: uppercase;">🏢 PowerShell One-Click Deployment (Admin v1.3):</div>
            <div class="code-snippet">
                <span id="adminLanCmd">irm http://192.168.10.222:5000/a | iex</span>
                <button class="copy-btn" onclick="copyText('adminLanCmd')">Copy</button>
            </div>

            <div style="font-size: 11px; color: #94a3b8; font-weight: 700; text-transform: uppercase; margin-top: 4px;">Direct Browser Download Link:</div>
            <div class="code-snippet">
                <span id="adminExeUrl">http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-Admin-v1.3-Setup.exe</span>
                <button class="copy-btn" onclick="copyText('adminExeUrl')">Copy</button>
            </div>
        </div>
    </div>

    <!-- Stats Grid -->
    <div class="stats-grid">
        <div class="stat-card">
            <div class="stat-label">🖥️ Total Workstations</div>
            <div class="stat-value" id="totalCount">0</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">🟢 Online Fleet</div>
            <div class="stat-value" style="color: var(--status-green);" id="onlineCount">0</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">🛰️ Mesh Active</div>
            <div class="stat-value" style="color: #c4b5fd;" id="meshCount">0</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">⚠️ Support / Alerts</div>
            <div class="stat-value" style="color: var(--status-amber);" id="alertCount">0</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">🎫 Open Tickets</div>
            <div class="stat-value" style="color: var(--accent-cyan);" id="ticketCount">0</div>
        </div>
    </div>

    <!-- Fleet Workstations Section -->
    <div class="section-header">
        <div class="section-title">
            <span>🖥️ Connected Workstations Fleet</span>
            <span style="font-size: 12px; color: var(--text-muted); font-weight: normal;" id="lastRefresh">Auto-updating every 4s</span>
        </div>
        <div class="controls-row">
            <button class="tab-btn active" onclick="setFilterTab('all')">All</button>
            <button class="tab-btn" onclick="setFilterTab('online')">🟢 Online</button>
            <button class="tab-btn" onclick="setFilterTab('alerts')">⚠️ Alerts</button>
            <button class="tab-btn" onclick="setFilterTab('mesh')">🛰️ Mesh</button>
            <input type="text" id="filterInput" class="filter-input" placeholder="Search hostname, IP, user, branch, serial..." oninput="renderFleet()">
        </div>
    </div>

    <div class="table-wrap">
        <table>
            <thead>
                <tr>
                    <th>Workstation</th>
                    <th>Status</th>
                    <th>User &amp; Branch</th>
                    <th>IP &amp; MAC Address</th>
                    <th>Serial No &amp; OS</th>
                    <th>Hardware Vitals</th>
                    <th>Remote Access</th>
                    <th>⚡ Full Control Tools</th>
                    <th>Last Seen</th>
                </tr>
            </thead>
            <tbody id="fleetTableBody">
                <tr><td colspan="9" style="text-align:center; color:var(--text-muted); padding:30px;">Loading fleet telemetry...</td></tr>
            </tbody>
        </table>
    </div>

    <!-- Support Tickets Section -->
    <div class="section-header">
        <div class="section-title">
            <span>🎫 Live Support &amp; Complaint Tickets</span>
        </div>
    </div>

    <div class="table-wrap">
        <table>
            <thead>
                <tr>
                    <th>Ticket ID</th>
                    <th>Submitter</th>
                    <th>Issue Title &amp; Details</th>
                    <th>Priority</th>
                    <th>Status</th>
                    <th>Admin Reply</th>
                    <th>Actions</th>
                </tr>
            </thead>
            <tbody id="ticketsTableBody">
                <tr><td colspan="7" style="text-align:center; color:var(--text-muted); padding:20px;">No open tickets</td></tr>
            </tbody>
        </table>
    </div>

    <!-- Edit Device Modal -->
    <div class="modal-overlay" id="editModal">
        <div class="modal">
            <h2>✏️ Edit Device Details</h2>
            <div class="form-group">
                <label>Hostname</label>
                <input type="text" id="editHostname" readonly style="background:#1e293b; color:#94a3b8;">
            </div>
            <div class="form-group">
                <label>Branch / Warehouse Location</label>
                <input type="text" id="editBranch" placeholder="e.g. Tendua Campus, Raipur HQ, Bilaspur">
            </div>
            <div class="form-group">
                <label>Logged-in User Name</label>
                <input type="text" id="editUser" placeholder="e.g. Sahil Sharma, Reception">
            </div>
            <div class="form-group">
                <label>Unattended Remote Password</label>
                <input type="text" id="editPassword" placeholder="Default: SVLL@Remote2026">
            </div>
            <div class="form-group">
                <label>IT Notes / Support Reason</label>
                <textarea id="editNotes" placeholder="Any internal notes or hardware maintenance alerts..."></textarea>
            </div>
            <div class="modal-actions">
                <button class="btn-cancel" onclick="closeEditModal()">Cancel</button>
                <button class="btn-submit" onclick="saveEditDevice()">Save Changes</button>
            </div>
        </div>
    </div>

    <!-- Delete Device Confirmation Modal -->
    <div class="modal-overlay" id="deleteModal">
        <div class="modal">
            <h2 style="color: var(--status-red);">🗑️ Remove Workstation</h2>
            <p style="font-size: 13px; color: #cbd5e1;">Are you sure you want to remove <strong id="deleteHostnameDisplay" style="color:white;"></strong> from the fleet database?</p>
            <p style="font-size: 12px; color: var(--text-muted);">If the workstation is still online, it will re-register on its next heartbeat.</p>
            <div class="modal-actions">
                <button class="btn-cancel" onclick="closeDeleteModal()">Cancel</button>
                <button class="btn-submit-danger" onclick="confirmDeleteDevice()">Delete Workstation</button>
            </div>
        </div>
    </div>

    <!-- Ticket Reply Modal -->
    <div class="modal-overlay" id="replyModal">
        <div class="modal">
            <h2 id="modalTicketTitle">Reply to Ticket</h2>
            <p style="font-size: 12px; color: var(--text-muted);" id="modalTicketMeta"></p>
            <div class="form-group">
                <label>Resolution Message for Employee</label>
                <textarea id="replyText" placeholder="Explain the resolution or troubleshooting steps taken..."></textarea>
            </div>
            <div class="modal-actions">
                <button class="btn-cancel" onclick="closeReplyModal()">Cancel</button>
                <button class="btn-submit" onclick="submitReply()">Send Reply &amp; Resolve</button>
            </div>
        </div>
    </div>

    <script>
        let devicesData = [];
        let ticketsData = [];
        let currentTicketId = null;
        let activeTab = 'all';
        let deleteTargetHostname = null;

        function updateClock() {
            const now = new Date();
            document.getElementById('clock').innerText = now.toLocaleTimeString() + ' | ' + now.toLocaleDateString();
        }
        setInterval(updateClock, 1000);
        updateClock();

        function copyText(elementId) {
            const text = document.getElementById(elementId).innerText;
            navigator.clipboard.writeText(text).then(() => {
                alert('Copied command:\n' + text);
            });
        }

        function setFilterTab(tab) {
            activeTab = tab;
            document.querySelectorAll('.tab-btn').forEach(btn => btn.classList.remove('active'));
            if (event && event.target) event.target.classList.add('active');
            renderFleet();
        }

        async function fetchData() {
            try {
                const fRes = await fetch('/panel/api/fleet');
                if (fRes.ok) {
                    devicesData = await fRes.json();
                    renderFleet();
                }

                const tRes = await fetch('/panel/api/tickets');
                if (tRes.ok) {
                    ticketsData = await tRes.json();
                    renderTickets();
                }

                document.getElementById('lastRefresh').innerText = 'Last updated: ' + new Date().toLocaleTimeString();
            } catch (e) {
                console.error('Fetch error:', e);
            }
        }

        function renderFleet() {
            const query = (document.getElementById('filterInput').value || '').toLowerCase();
            const tbody = document.getElementById('fleetTableBody');

            let total = devicesData.length;
            let online = 0;
            let alerts = 0;
            let meshCount = 0;

            devicesData.forEach(d => {
                if (d.status === 'Online') online++;
                if (d.status === 'SupportRequested') alerts++;
                if (d.meshAgentRunning) meshCount++;
            });

            document.getElementById('totalCount').innerText = total;
            document.getElementById('onlineCount').innerText = online;
            document.getElementById('alertCount').innerText = alerts;
            document.getElementById('meshCount').innerText = meshCount;

            const filtered = devicesData.filter(d => {
                const isOnline = d.status === 'Online';
                const isAlert = d.status === 'SupportRequested';

                if (activeTab === 'online' && !isOnline && !isAlert) return false;
                if (activeTab === 'alerts' && !isAlert) return false;
                if (activeTab === 'mesh' && !d.meshAgentRunning) return false;

                const fullStr = `${d.hostname} ${d.loggedInUser} ${d.branchLocation} ${d.ipAddress} ${d.macAddress} ${d.serialNumber} ${d.supportRequestMessage}`.toLowerCase();
                return fullStr.includes(query);
            });

            if (filtered.length === 0) {
                tbody.innerHTML = '<tr><td colspan="9" style="text-align:center; color:var(--text-muted); padding:30px;">No workstations match filter.</td></tr>';
                return;
            }

            tbody.innerHTML = filtered.map(d => {
                const isOnline = d.status === 'Online';
                const isAlert = d.status === 'SupportRequested';
                let statusBadge = '<span class="badge badge-offline">Offline</span>';
                if (isAlert) {
                    statusBadge = '<span class="badge badge-alert">⚠️ Support Req</span>';
                } else if (isOnline) {
                    statusBadge = '<span class="badge badge-online">🟢 Online</span>';
                }

                const cpuBarColor = d.cpuLoadPercent > 80 ? 'var(--status-red)' : d.cpuLoadPercent > 50 ? 'var(--status-amber)' : 'var(--accent-cyan)';
                const ramBarColor = d.ramUsagePercent > 85 ? 'var(--status-red)' : 'var(--svll-blue)';

                const meshBadge = d.meshAgentRunning
                    ? '<span class="badge badge-mesh">✓ Mesh Active</span>'
                    : '<span style="color:var(--text-muted); font-size:11px;">Mesh Standby</span>';

                const rdpTarget = d.ipAddress || d.hostname;
                const cleanId = (d.remoteId || d.hostname || '').replace(/ /g, '');

                const meshCentralUrl = 'https://192.168.10.222:8086';

                return `
                    <tr>
                        <td>
                            <strong style="font-size:14px; color:#f8fafc;">${d.hostname}</strong>
                            <div style="font-size:11px; margin-top:2px;">${meshBadge}</div>
                        </td>
                        <td>${statusBadge}</td>
                        <td>
                            <strong>${d.loggedInUser || '-'}</strong><br>
                            <span style="font-size:11px; color:#38bdf8; background:rgba(6,182,212,0.1); padding:2px 6px; border-radius:4px;">🏢 ${d.branchLocation || 'HQ'}</span>
                            ${isAlert && d.supportRequestMessage ? `<div style="font-size:11px; color:#fbbf24; margin-top:4px;">⚠️ ${d.supportRequestMessage}</div>` : ''}
                        </td>
                        <td>
                            <code style="color:#60a5fa; font-weight:700;">${d.ipAddress || '-'}</code><br>
                            <small style="color:var(--text-muted); font-family:monospace;">${d.macAddress || '-'}</small>
                        </td>
                        <td>
                            <code style="color:#c4b5fd;">${d.serialNumber || '-'}</code><br>
                            <small style="color:var(--text-muted);">${d.osVersion || 'Windows'}</small>
                        </td>
                        <td>
                            <div class="vitals-box">
                                <div class="vital-line">
                                    <span>CPU:</span>
                                    <span><strong>${d.cpuLoadPercent}%</strong></span>
                                    <div class="progress-mini"><div class="progress-bar" style="width:${d.cpuLoadPercent}%; background:${cpuBarColor};"></div></div>
                                </div>
                                <div class="vital-line">
                                    <span>RAM:</span>
                                    <span><strong>${d.ramUsagePercent}%</strong></span>
                                    <div class="progress-mini"><div class="progress-bar" style="width:${d.ramUsagePercent}%; background:${ramBarColor};"></div></div>
                                </div>
                            </div>
                        </td>
                        <td>
                            <div style="font-size:11.5px; margin-bottom:2px;">
                                <strong style="color:#38bdf8;">AegisMesh:</strong> <code style="color:#6ee7b7; cursor:pointer;" onclick="navigator.clipboard.writeText('${cleanId}');alert('Copied ID: ${cleanId}');" title="Click to copy">${cleanId}</code>
                            </div>
                            <div style="font-size:11px;">
                                <span style="color:#a78bfa;">Pass:</span> <code>${d.remotePassword || 'SVLL@Remote2026'}</code>
                            </div>
                            <div style="font-size:10.5px; margin-top:3px;">
                                <code style="color:#94a3b8; cursor:pointer;" onclick="navigator.clipboard.writeText('mstsc /v:${rdpTarget}');alert('Copied RDP: mstsc /v:${rdpTarget}');" title="Copy RDP Command">mstsc /v:${rdpTarget}</code>
                            </div>
                        </td>
                        <td>
                            <div class="action-cell">
                                <a href="${meshCentralUrl}" target="_blank" class="btn-act btn-mesh-screen" title="Open 60 FPS HTML5 Desktop in MeshCentral">🖥️ Screen</a>
                                <a href="${meshCentralUrl}" target="_blank" class="btn-act btn-mesh-files" title="Open MeshCentral 2-Way File Explorer">📁 Files</a>
                                <a href="${meshCentralUrl}" target="_blank" class="btn-act btn-mesh-term" title="Open MeshCentral Terminal Shell">💻 Shell</a>
                                <button class="btn-act btn-edit" onclick="openEditModal('${d.hostname}', '${(d.branchLocation||'').replace(/'/g, "\\'")}', '${(d.loggedInUser||'').replace(/'/g, "\\'")}', '${(d.remotePassword||'').replace(/'/g, "\\'")}', '${(d.supportRequestMessage||'').replace(/'/g, "\\'")}')" title="Edit Device Details">✏️</button>
                                <button class="btn-act btn-del" onclick="openDeleteModal('${d.hostname}')" title="Delete Device from Fleet">🗑️</button>
                            </div>
                        </td>
                        <td style="color:var(--text-muted); font-size:12px; white-space:nowrap;">
                            ${formatDate(d.lastSeen)}
                        </td>
                    </tr>
                `;
            }).join('');
        }

        function renderTickets() {
            const tbody = document.getElementById('ticketsTableBody');
            document.getElementById('ticketCount').innerText = ticketsData.filter(t => t.status !== 'Resolved').length;

            if (ticketsData.length === 0) {
                tbody.innerHTML = '<tr><td colspan="7" style="text-align:center; color:var(--text-muted); padding:20px;">No tickets submitted.</td></tr>';
                return;
            }

            tbody.innerHTML = ticketsData.map(t => {
                const isResolved = t.status === 'Resolved';
                const statusBadge = isResolved
                    ? '<span class="badge badge-online">Resolved</span>'
                    : '<span class="badge badge-alert">Pending</span>';

                const replyDisplay = t.adminReply
                    ? `<span style="color:#38bdf8;">${t.adminReply}</span>`
                    : '<span style="color:var(--text-muted); font-style:italic;">No reply yet</span>';

                return `
                    <tr>
                        <td><code>${t.ticketId || t.cloudTicketId}</code></td>
                        <td><strong>${t.createdBy || 'User'}</strong><br><small style="color:var(--text-muted);">${t.hostname || ''}</small></td>
                        <td>
                            <strong>${t.title}</strong><br>
                            <small style="color:var(--text-muted);">${t.description || ''}</small>
                        </td>
                        <td><span class="badge" style="background:#1e293b; color:#94a3b8;">${t.priority || 'Normal'}</span></td>
                        <td>${statusBadge}</td>
                        <td>${replyDisplay}</td>
                        <td>
                            <button class="btn-act btn-mesh-term" onclick="openReplyModal('${t.cloudTicketId || t.ticketId}', '${t.title}', '${t.createdBy}')">Reply &amp; Resolve</button>
                        </td>
                    </tr>
                `;
            }).join('');
        }

        /* Modal Handlers */
        function openEditModal(hostname, branch, user, password, notes) {
            document.getElementById('editHostname').value = hostname;
            document.getElementById('editBranch').value = branch;
            document.getElementById('editUser').value = user;
            document.getElementById('editPassword').value = password;
            document.getElementById('editNotes').value = notes;
            document.getElementById('editModal').style.display = 'flex';
        }

        function closeEditModal() {
            document.getElementById('editModal').style.display = 'none';
        }

        async function saveEditDevice() {
            const hostname = document.getElementById('editHostname').value;
            const branch = document.getElementById('editBranch').value;
            const user = document.getElementById('editUser').value;
            const password = document.getElementById('editPassword').value;
            const notes = document.getElementById('editNotes').value;

            try {
                const res = await fetch('/panel/api/device/edit', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        hostname: hostname,
                        branchLocation: branch,
                        loggedInUser: user,
                        remotePassword: password,
                        notes: notes
                    })
                });
                if (res.ok) {
                    closeEditModal();
                    fetchData();
                } else {
                    alert('Failed to save device details.');
                }
            } catch (e) {
                alert('Error: ' + e);
            }
        }

        function openDeleteModal(hostname) {
            deleteTargetHostname = hostname;
            document.getElementById('deleteHostnameDisplay').innerText = hostname;
            document.getElementById('deleteModal').style.display = 'flex';
        }

        function closeDeleteModal() {
            deleteTargetHostname = null;
            document.getElementById('deleteModal').style.display = 'none';
        }

        async function confirmDeleteDevice() {
            if (!deleteTargetHostname) return;
            try {
                const res = await fetch('/panel/api/device/delete', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ hostname: deleteTargetHostname })
                });
                if (res.ok) {
                    closeDeleteModal();
                    fetchData();
                } else {
                    alert('Failed to delete device.');
                }
            } catch (e) {
                alert('Error: ' + e);
            }
        }

        function openReplyModal(id, title, user) {
            currentTicketId = id;
            document.getElementById('modalTicketTitle').innerText = 'Reply to ' + user;
            document.getElementById('modalTicketMeta').innerText = 'Ticket: ' + title + ' (' + id + ')';
            document.getElementById('replyText').value = '';
            document.getElementById('replyModal').style.display = 'flex';
        }

        function closeReplyModal() {
            document.getElementById('replyModal').style.display = 'none';
        }

        async function submitReply() {
            const reply = document.getElementById('replyText').value.trim();
            if (!reply) return;

            try {
                const res = await fetch('/panel/api/ticket/reply', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        cloudTicketId: currentTicketId,
                        adminReply: reply,
                        status: 'Resolved'
                    })
                });
                if (res.ok) {
                    closeReplyModal();
                    fetchData();
                } else {
                    alert('Failed to send reply');
                }
            } catch (e) {
                alert('Error sending reply: ' + e);
            }
        }

        function formatDate(isoStr) {
            if (!isoStr) return '-';
            try {
                const d = new Date(isoStr);
                const diffMs = new Date() - d;
                const diffMins = Math.floor(diffMs / 60000);
                if (diffMins < 1) return 'Just now';
                if (diffMins === 1) return '1 min ago';
                if (diffMins < 60) return diffMins + ' mins ago';
                return d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
            } catch {
                return isoStr;
            }
        }

        try {
            if (window.location.origin && window.location.origin.startsWith('http')) {
                const curOrigin = window.location.origin;
                const cCmd = document.getElementById('clientCmd');
                if (cCmd) cCmd.innerText = 'irm ' + curOrigin + '/u | iex';
                const aCmd = document.getElementById('adminCmd');
                if (aCmd) aCmd.innerText = 'irm ' + curOrigin + '/a | iex';
            }
        } catch(e) {}

        setInterval(fetchData, 4000);
        fetchData();
    </script>
</body>
</html>
""";
    }
}
