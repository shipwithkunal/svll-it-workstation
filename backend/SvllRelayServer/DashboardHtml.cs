namespace SvllRelayServer;

public static class DashboardHtml
{
    public static string Render(int idleTimeoutMinutes = 15)
    {
        int safeIdleMinutes = Math.Clamp(idleTimeoutMinutes, 1, 240);
        string html = """
<!DOCTYPE html>
<html lang="en" class="dark">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>NeonCentral Pro — SVLL Fleet Control</title>
    <style>
        :root {
            --bg-canvas: #09090B;
            --bg-rail: #0E1015;
            --bg-card: #13161D;
            --bg-hover: #1A1E28;
            --border-default: rgba(255, 255, 255, 0.07);
            --border-active: rgba(255, 255, 255, 0.14);
            --inset-highlight: inset 0 1px 0 rgba(255, 255, 255, 0.03);
            --txt-primary: #F4F4F5;
            --txt-secondary: #A1A1AA;
            --txt-muted: #71717A;
            --accent: #3B82F6;
            --accent-hover: #2563EB;
            --accent-rgb: 59, 130, 246;
            --accent-tint: rgba(59, 130, 246, 0.12);
            --status-online: #10B981;
            --status-warning: #F59E0B;
            --status-critical: #EF4444;
            --status-info: #38BDF8;
            --status-lock: #8B5CF6;
        }
        body.theme-cyan { --accent: #06B6D4; --accent-hover: #0891B2; --accent-rgb: 6, 182, 212; --accent-tint: rgba(6, 182, 212, 0.12); }
        body.theme-emerald { --accent: #10B981; --accent-hover: #059669; --accent-rgb: 16, 185, 129; --accent-tint: rgba(16, 185, 129, 0.12); }
        body.theme-violet { --accent: #8B5CF6; --accent-hover: #7C3AED; --accent-rgb: 139, 92, 246; --accent-tint: rgba(139, 92, 246, 0.12); }
        body[data-theme="light"] {
            --bg-canvas: #F4F4F5;
            --bg-rail: #FFFFFF;
            --bg-card: #FFFFFF;
            --bg-hover: #F1F5F9;
            --border-default: rgba(15, 23, 42, 0.1);
            --border-active: rgba(15, 23, 42, 0.22);
            --inset-highlight: none;
            --txt-primary: #09090B;
            --txt-secondary: #3F3F46;
            --txt-muted: #71717A;
        }

        * { box-sizing: border-box; margin: 0; padding: 0; }
        html, body {
            height: 100%;
            background-color: var(--bg-canvas);
            color: var(--txt-primary);
            font-family: "Inter", "Segoe UI Variable", "Segoe UI", -apple-system, BlinkMacSystemFont, sans-serif;
            -webkit-font-smoothing: antialiased;
            overflow: hidden;
        }
        .mono { font-family: "JetBrains Mono", Consolas, ui-monospace, monospace; font-variant-numeric: tabular-nums; }
        .tabular { font-variant-numeric: tabular-nums; }
        .hidden { display: none !important; }
        ::-webkit-scrollbar { width: 6px; height: 6px; }
        ::-webkit-scrollbar-track { background: transparent; }
        ::-webkit-scrollbar-thumb { background: rgba(148, 163, 184, 0.24); border-radius: 9999px; }

        /* Shell Layout */
        .app-shell { display: flex; height: 100vh; width: 100vw; overflow: hidden; }
        .rail {
            width: 248px; flex-shrink: 0; background: var(--bg-rail);
            border-right: 1px solid var(--border-default);
            display: flex; flex-direction: column;
            transition: width 0.2s cubic-bezier(0.4, 0, 0.2, 1), transform 0.2s ease;
            z-index: 40;
        }
        .rail.collapsed { width: 64px; }
        .rail.collapsed .rail-label,
        .rail.collapsed .rail-sec-title,
        .rail.collapsed .rail-badge,
        .rail.collapsed .rail-footer-detail,
        .rail.collapsed .rail-brand-text { display: none; }
        .rail.collapsed .rail-item { justify-content: center; padding: 0; }

        .rail-head {
            height: 48px; padding: 0 14px; border-bottom: 1px solid var(--border-default);
            display: flex; align-items: center; justify-content: space-between; flex-shrink: 0;
        }
        .brand-btn { display: flex; align-items: center; gap: 10px; background: none; border: none; color: inherit; cursor: pointer; text-align: left; min-width: 0; }
        .brand-ico {
            width: 28px; height: 28px; border-radius: 6px; background: var(--accent-tint);
            border: 1px solid rgba(var(--accent-rgb), 0.35); color: var(--accent);
            display: flex; align-items: center; justify-content: center; flex-shrink: 0;
        }
        .brand-title { font-size: 13px; font-weight: 600; color: var(--txt-primary); letter-spacing: -0.2px; }
        .brand-sub { font-size: 10px; color: var(--txt-muted); margin-top: 1px; }

        .rail-nav { flex: 1; overflow-y: auto; padding: 12px 10px; display: flex; flex-direction: column; gap: 16px; }
        .rail-sec-title { font-size: 10px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: var(--txt-muted); padding: 0 10px 6px; }
        .rail-item {
            width: 100%; height: 32px; padding: 0 10px; border-radius: 6px; border: 1px solid transparent;
            background: transparent; color: var(--txt-secondary); font-size: 12px; font-weight: 500;
            display: flex; align-items: center; justify-content: space-between; cursor: pointer; transition: 0.14s;
        }
        .rail-item:hover { background: var(--bg-hover); color: var(--txt-primary); }
        .rail-item.active { background: var(--accent-tint); color: var(--accent); border-color: rgba(var(--accent-rgb), 0.28); }
        .rail-item-l { display: flex; align-items: center; gap: 10px; min-width: 0; }
        .rail-label { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
        .rail-badge {
            font-size: 10px; padding: 1px 6px; border-radius: 4px;
            background: var(--bg-canvas); color: var(--txt-secondary); border: 1px solid var(--border-default);
        }
        .rail-foot { padding: 10px; border-top: 1px solid var(--border-default); flex-shrink: 0; }
        .rail-stat-box { background: var(--bg-canvas); border: 1px solid var(--border-default); border-radius: 6px; padding: 10px; }

        /* Main Workspace Column */
        .main-col { flex: 1; display: flex; flex-direction: column; min-width: 0; height: 100vh; overflow: hidden; }
        .topbar {
            height: 48px; background: var(--bg-rail); border-bottom: 1px solid var(--border-default);
            padding: 0 18px; display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-shrink: 0; z-index: 20;
        }
        .crumb { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--txt-muted); white-space: nowrap; overflow: hidden; }
        .crumb strong { color: var(--txt-primary); font-weight: 500; }

        .cmd-trigger {
            width: 320px; max-width: 36vw; height: 32px; padding: 0 10px; border-radius: 6px;
            background: var(--bg-canvas); border: 1px solid var(--border-default); color: var(--txt-muted);
            display: flex; align-items: center; justify-content: space-between; font-size: 12px; cursor: pointer;
        }
        .cmd-trigger:hover { border-color: var(--border-active); }
        .kbd {
            font-size: 10px; padding: 1px 6px; border-radius: 4px;
            background: var(--bg-hover); color: var(--txt-secondary); border: 1px solid var(--border-default);
        }

        .top-actions { display: flex; align-items: center; gap: 8px; flex-shrink: 0; }
        .icon-btn {
            height: 28px; width: 28px; border-radius: 6px; background: var(--bg-canvas);
            border: 1px solid var(--border-default); color: var(--txt-secondary);
            display: inline-flex; align-items: center; justify-content: center; cursor: pointer;
        }
        .icon-btn:hover { border-color: var(--border-active); color: var(--txt-primary); }

        .accent-strip {
            display: flex; align-items: center; gap: 5px; height: 28px; padding: 0 8px;
            border-radius: 6px; background: var(--bg-canvas); border: 1px solid var(--border-default);
        }
        .swatch-dot { width: 11px; height: 11px; border-radius: 999px; border: none; cursor: pointer; transition: transform 0.12s; }
        .swatch-dot:hover { transform: scale(1.18); }

        .viewport { flex: 1; overflow-y: auto; padding: 20px 24px 48px; }
        .container { max-width: 1560px; margin: 0 auto; display: flex; flex-direction: column; gap: 18px; }

        /* Surface & Buttons */
        .card {
            background: var(--bg-card); border: 1px solid var(--border-default);
            box-shadow: var(--inset-highlight); border-radius: 8px;
        }
        .card-p { padding: 16px; }
        .card-head {
            padding: 12px 16px; border-bottom: 1px solid var(--border-default);
            display: flex; align-items: center; justify-content: space-between; gap: 10px; flex-wrap: wrap;
        }
        .btn {
            height: 30px; padding: 0 11px; border-radius: 6px; font-size: 12px; font-weight: 500;
            border: 1px solid var(--border-default); background: var(--bg-hover); color: var(--txt-primary);
            display: inline-flex; align-items: center; justify-content: center; gap: 6px;
            cursor: pointer; text-decoration: none; transition: background-color 0.06s, border-color 0.06s; white-space: nowrap;
            touch-action: manipulation; user-select: none;
        }
        .rail-item, .tab-pill { touch-action: manipulation; user-select: none; }
        .btn:hover { border-color: var(--border-active); filter: brightness(1.08); }
        .btn:disabled { opacity: 0.45; cursor: not-allowed; }
        .btn-primary {
            background: var(--accent); border-color: rgba(255,255,255,0.14); color: #fff;
            box-shadow: inset 0 1px 0 rgba(255,255,255,0.18);
        }
        .btn-primary:hover { background: var(--accent-hover); box-shadow: 0 0 16px rgba(var(--accent-rgb), 0.3); }
        .btn-green { background: #059669; border-color: rgba(255,255,255,0.12); color: #fff; }
        .btn-amber { background: #D97706; border-color: rgba(255,255,255,0.12); color: #fff; }
        .btn-red { background: rgba(239, 68, 68, 0.16); border-color: rgba(239, 68, 68, 0.36); color: #FCA5A5; }
        .btn-purple { background: rgba(139, 92, 246, 0.18); border-color: rgba(139, 92, 246, 0.4); color: #DDD6FE; }
        .btn-sm { height: 26px; padding: 0 9px; font-size: 11px; border-radius: 5px; }

        input[type="text"], input[type="password"], input[type="number"], select, textarea {
            background: var(--bg-canvas); border: 1px solid var(--border-default); color: var(--txt-primary);
            border-radius: 6px; padding: 6px 10px; font-size: 12px; outline: none; transition: 0.14s;
        }
        input:focus, select:focus, textarea:focus {
            border-color: var(--accent); box-shadow: 0 0 0 2px rgba(var(--accent-rgb), 0.22);
        }

        /* Grids, Pills & Tables */
        .page-header { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 12px; }
        .page-title { font-size: 18px; font-weight: 600; letter-spacing: -0.3px; }
        .page-sub { font-size: 12px; color: var(--txt-secondary); margin-top: 2px; }

        .kpi-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 14px; }
        .two-col { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; }
        .three-col { display: grid; grid-template-columns: 2fr 1fr; gap: 16px; }
        .cards-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(310px, 1fr)); gap: 14px; }
        @media (max-width: 1100px) { .kpi-grid { grid-template-columns: repeat(2, 1fr); } .three-col, .two-col { grid-template-columns: 1fr; } }
        @media (max-width: 680px) { .kpi-grid { grid-template-columns: 1fr; } .cmd-trigger { display: none; } }

        .pill {
            display: inline-flex; align-items: center; gap: 5px; padding: 2px 8px; border-radius: 4px;
            font-size: 10.5px; font-weight: 600; border: 1px solid var(--border-default);
        }
        .pill-online { background: rgba(16, 185, 129, 0.12); color: #34D399; border-color: rgba(16, 185, 129, 0.26); }
        .pill-offline { background: rgba(113, 113, 122, 0.14); color: var(--txt-muted); }
        .pill-warn { background: rgba(245, 158, 11, 0.12); color: #FBBF24; border-color: rgba(245, 158, 11, 0.28); }
        .pill-lock { background: rgba(139, 92, 246, 0.14); color: #C4B5FD; border-color: rgba(139, 92, 246, 0.34); }
        .pill-accent { background: var(--accent-tint); color: var(--accent); border-color: rgba(var(--accent-rgb), 0.3); }

        .dot { width: 7px; height: 7px; border-radius: 999px; display: inline-block; flex-shrink: 0; }
        .dot-on { background: #10B981; box-shadow: 0 0 6px rgba(16, 185, 129, 0.7); }
        .dot-warn { background: #F59E0B; box-shadow: 0 0 6px rgba(245, 158, 11, 0.7); }
        .dot-off { background: #EF4444; box-shadow: 0 0 6px rgba(239, 68, 68, 0.55); }

        .seg { display: inline-flex; background: var(--bg-canvas); border: 1px solid var(--border-default); border-radius: 6px; padding: 2px; gap: 2px; }
        .seg button {
            height: 24px; padding: 0 9px; border-radius: 4px; border: none; background: transparent;
            color: var(--txt-muted); font-size: 11px; font-weight: 500; cursor: pointer;
        }
        .seg button.active { background: var(--accent-tint); color: var(--accent); }

        .table-wrap { overflow-x: auto; }
        table { width: 100%; border-collapse: collapse; text-align: left; font-size: 12px; }
        th {
            height: 34px; padding: 0 12px; background: var(--bg-rail); border-bottom: 1px solid var(--border-default);
            font-size: 10px; font-weight: 600; text-transform: uppercase; letter-spacing: 0.06em; color: var(--txt-muted);
        }
        td { padding: 10px 12px; border-bottom: 1px solid var(--border-default); vertical-align: middle; }
        tr:last-child td { border-bottom: none; }
        tbody tr:hover { background: var(--bg-hover); }

        .form-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
        .form-row { display: flex; flex-direction: column; gap: 5px; margin-bottom: 10px; }
        .form-row label { font-size: 11px; font-weight: 600; color: var(--txt-secondary); }
        .check-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 8px; margin: 10px 0; }
        .check-item { display: flex; align-items: center; gap: 7px; font-size: 12px; color: var(--txt-secondary); cursor: pointer; }

        .danger-box {
            border: 1px solid rgba(239, 68, 68, 0.35);
            background: linear-gradient(180deg, rgba(239, 68, 68, 0.07), var(--bg-card));
            border-radius: 8px; padding: 20px;
        }
        .panel { display: none; }
        .panel.active { display: flex; flex-direction: column; gap: 16px; }

        /* Modals & Toast */
        .modal-bg {
            display: none; position: fixed; inset: 0; background: rgba(0, 0, 0, 0.72);
            backdrop-filter: blur(4px); align-items: center; justify-content: center; padding: 16px; z-index: 90;
        }
        .modal-bg.open { display: flex; }
        .modal {
            width: 100%; max-width: 480px; background: var(--bg-card); border: 1px solid var(--border-active);
            border-radius: 8px; padding: 20px; box-shadow: 0 24px 64px rgba(0, 0, 0, 0.65);
        }
        .modal h3 { font-size: 15px; font-weight: 600; margin-bottom: 4px; }
        .modal p { font-size: 12px; color: var(--txt-secondary); margin-bottom: 14px; }
        .modal-foot { display: flex; justify-content: flex-end; gap: 8px; margin-top: 14px; }

        .toast {
            position: fixed; bottom: 18px; right: 18px; z-index: 120;
            background: var(--bg-card); color: var(--txt-primary); border: 1px solid var(--accent);
            padding: 9px 14px; border-radius: 6px; font-size: 12px; font-weight: 500;
            display: none; box-shadow: 0 12px 32px rgba(0, 0, 0, 0.55);
        }
        .toast.show { display: block; }
        code { background: var(--bg-canvas); border: 1px solid var(--border-default); padding: 2px 6px; border-radius: 4px; font-size: 11px; }
    </style>
</head>
<body>
<div class="app-shell">
    <!-- 1. COLLAPSIBLE LEFT NAVIGATION RAIL -->
    <aside id="leftRail" class="rail">
        <div class="rail-head">
            <button class="brand-btn" onclick="switchTab('overview')">
                <div class="brand-ico">
                    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <polygon points="12 2 21 7 21 17 12 22 3 17 3 7 12 2"></polygon>
                        <line x1="12" y1="22" x2="12" y2="12"></line>
                        <polyline points="21 7 12 12 3 7"></polyline>
                    </svg>
                </div>
                <div class="rail-brand-text">
                    <div class="brand-title" id="uiBrandTitle">NeonCentral <span style="color:var(--accent)">Pro</span></div>
                    <div class="brand-sub mono">Relay Control :5000</div>
                </div>
            </button>
            <button class="icon-btn" onclick="toggleRail()" title="Collapse Sidebar">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><rect x="3" y="3" width="18" height="18" rx="2"/><line x1="9" y1="3" x2="9" y2="21"/></svg>
            </button>
        </div>

        <nav class="rail-nav">
            <div>
                <div class="rail-sec-title">Operations</div>
                <button class="rail-item active" id="nav-overview" onclick="switchTab('overview')">
                    <span class="rail-item-l"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><rect x="3" y="3" width="7" height="9" rx="1"/><rect x="14" y="3" width="7" height="5" rx="1"/><rect x="14" y="12" width="7" height="9" rx="1"/><rect x="3" y="16" width="7" height="5" rx="1"/></svg><span class="rail-label">Overview</span></span>
                </button>
                <button class="rail-item" id="nav-devices" onclick="switchTab('devices')">
                    <span class="rail-item-l"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><rect x="2" y="3" width="20" height="14" rx="2"/><line x1="8" y1="21" x2="16" y2="21"/><line x1="12" y1="17" x2="12" y2="21"/></svg><span class="rail-label">Devices</span></span>
                    <span class="rail-badge mono" id="railCountDevices">0</span>
                </button>
                <button class="rail-item" id="nav-tickets" onclick="switchTab('tickets')">
                    <span class="rail-item-l"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/></svg><span class="rail-label">Help Tickets</span></span>
                    <span class="rail-badge mono" id="railCountTickets">0</span>
                </button>
            </div>

            <div id="railAdminSection" class="hidden">
                <div class="rail-sec-title">Governance</div>
                <button class="rail-item" id="nav-admin" onclick="switchTab('admin')">
                    <span class="rail-item-l"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg><span class="rail-label">Users &amp; Customize</span></span>
                </button>
                <button class="rail-item" id="nav-remove" onclick="switchTab('remove')">
                    <span class="rail-item-l"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><polyline points="3 6 5 6 21 6"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg><span class="rail-label" style="color:#FCA5A5;">Agent Purge</span></span>
                </button>
            </div>
        </nav>

        <div class="rail-foot">
            <div class="rail-stat-box">
                <div style="display:flex;align-items:center;justify-content:space-between;">
                    <span style="display:flex;align-items:center;gap:7px;">
                        <span class="dot dot-on"></span>
                        <span class="rail-footer-detail" style="font-size:11px;font-weight:500;">Relay Active</span>
                    </span>
                    <span class="rail-footer-detail mono" style="font-size:10px;color:#34D399;" id="railOnlineFrac">0/0</span>
                </div>
                <div class="rail-footer-detail" style="margin-top:8px;">
                    <div style="display:flex;justify-content:space-between;font-size:10px;color:var(--txt-muted);margin-bottom:3px;">
                        <span>Fleet Online</span><span class="mono" id="railPct">0%</span>
                    </div>
                    <div style="height:4px;background:var(--bg-hover);border-radius:999px;overflow:hidden;">
                        <div id="railBar" style="height:100%;background:var(--accent);width:0%;transition:0.4s;"></div>
                    </div>
                </div>
            </div>
        </div>
    </aside>

    <!-- MAIN COLUMN -->
    <div class="main-col">
        <!-- 2. STICKY TOP UTILITY BAR -->
        <header class="topbar">
            <div class="crumb" id="topCrumb">
                <span>NeonCentral</span><span>/</span><strong>Overview</strong>
            </div>

            <button class="cmd-trigger" onclick="openCmdPalette()">
                <span>Search computers, IPs, commands...</span>
                <span class="kbd mono">Ctrl+K</span>
            </button>

            <div class="top-actions">
                <a id="hdrMeshLink" href="https://192.168.10.222:8086" target="_blank" class="btn btn-primary btn-sm">Web Console (:8086)</a>
                <select id="refreshSelect" onchange="setRefreshRate(this.value)" style="height:28px;font-size:11px;padding:0 8px;">
                    <option value="4">4s</option>
                    <option value="6" selected>6s</option>
                    <option value="15">15s</option>
                    <option value="30">30s</option>
                    <option value="0">Pause</option>
                </select>
                <div class="accent-strip" title="Accent Theme">
                    <button class="swatch-dot" style="background:#3B82F6;" onclick="setAccent('cobalt')" title="Cobalt"></button>
                    <button class="swatch-dot" style="background:#06B6D4;" onclick="setAccent('cyan')" title="Cyan"></button>
                    <button class="swatch-dot" style="background:#10B981;" onclick="setAccent('emerald')" title="Emerald"></button>
                    <button class="swatch-dot" style="background:#8B5CF6;" onclick="setAccent('violet')" title="Violet"></button>
                </div>
                <button class="icon-btn" onclick="toggleTheme()" id="themeBtn" title="Toggle Dark/Light">☀</button>
                <button class="icon-btn" onclick="refreshAll()" title="Refresh">↻</button>
                <span class="pill pill-accent" id="uiRoleBadge">Loading...</span>
                <form method="post" action="/panel/logout" style="margin:0;">
                    <button type="submit" class="btn btn-sm btn-red">Sign Out</button>
                </form>
            </div>
        </header>

        <!-- VIEWPORT -->
        <main class="viewport">
            <div class="container">
                <!-- TAB 1: OPERATIONS OVERVIEW -->
                <section id="tab-overview" class="panel active">
                    <div class="page-header">
                        <div>
                            <h1 class="page-title" id="uiPanelTitle">Operations Overview</h1>
                            <p class="page-sub" id="uiPanelSubtitle">Real-time fleet availability, active locks, and remote workstation controls.</p>
                        </div>
                        <div style="display:flex;gap:8px;flex-wrap:wrap;">
                            <button class="btn" onclick="switchTab('devices')">Explore Fleet</button>
                            <button id="ovDeployBtn" class="btn btn-primary" onclick="openDeployModal()">+ Deploy Agent</button>
                        </div>
                    </div>

                    <div id="subUserScopeBanner" class="card card-p hidden" style="border-color:rgba(16,185,129,0.36);display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px;">
                        <div>
                            <strong style="font-size:13px;">Team Member Scoped Portal</strong>
                            <span style="font-size:12px;color:var(--txt-secondary);margin-left:8px;">Showing Admin-approved workstations only</span>
                        </div>
                        <div id="subUserPermPills" style="display:flex;gap:6px;flex-wrap:wrap;"></div>
                    </div>

                    <div class="kpi-grid">
                        <div class="card card-p">
                            <div style="font-size:11px;color:var(--txt-secondary);text-transform:uppercase;letter-spacing:0.06em;">Fleet Availability</div>
                            <div class="mono" style="font-size:24px;font-weight:600;margin-top:6px;" id="ovAvail">0<span style="font-size:13px;color:var(--txt-muted);">/0</span></div>
                            <div style="font-size:11px;color:var(--txt-muted);margin-top:4px;" id="ovAvailSub">0% online</div>
                        </div>
                        <div class="card card-p">
                            <div style="font-size:11px;color:var(--txt-secondary);text-transform:uppercase;letter-spacing:0.06em;">Neon Agents Live</div>
                            <div class="mono" style="font-size:24px;font-weight:600;margin-top:6px;color:#10B981;" id="ovAgents">0</div>
                            <div style="font-size:11px;color:var(--txt-muted);margin-top:4px;">Active WSS / LAN agents</div>
                        </div>
                        <div class="card card-p" id="ovLockedCard">
                            <div style="font-size:11px;color:var(--txt-secondary);text-transform:uppercase;letter-spacing:0.06em;">Admin Locked PCs</div>
                            <div class="mono" style="font-size:24px;font-weight:600;margin-top:6px;color:#A78BFA;" id="statLocked">0</div>
                            <div style="font-size:11px;color:var(--txt-muted);margin-top:4px;">Password protected</div>
                        </div>
                        <div class="card card-p">
                            <div style="font-size:11px;color:var(--txt-secondary);text-transform:uppercase;letter-spacing:0.06em;">Open Tickets</div>
                            <div class="mono" style="font-size:24px;font-weight:600;margin-top:6px;color:#FBBF24;" id="statTickets">0</div>
                            <div style="font-size:11px;color:var(--txt-muted);margin-top:4px;">Support requests</div>
                        </div>
                    </div>

                    <div id="deployStrip" class="card card-p" style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:12px;">
                        <div>
                            <strong style="font-size:12.5px;">One-Line Workstation Agent Installer</strong>
                            <div style="font-size:11.5px;color:var(--txt-secondary);margin-top:3px;">Run in Admin PowerShell: <code class="mono" id="deployCmdCode">irm https://dt-asta.tail1b7972.ts.net:8443/u | iex</code></div>
                        </div>
                        <div style="display:flex;gap:8px;flex-wrap:wrap;">
                            <button class="btn btn-sm" onclick="copyText(document.getElementById('deployCmdCode').innerText,'Copied install command')">Copy Command</button>
                            <a href="/download/user" class="btn btn-sm btn-green">Download Setup EXE</a>
                        </div>
                    </div>

                    <div class="two-col">
                        <div class="card">
                            <div class="card-head">
                                <span style="font-size:12px;font-weight:600;text-transform:uppercase;letter-spacing:0.06em;color:var(--txt-secondary);">Recent Online Workstations</span>
                                <button class="btn btn-sm" onclick="switchTab('devices')">View All</button>
                            </div>
                            <div class="table-wrap">
                                <table>
                                    <tbody id="ovRecentDevices"></tbody>
                                </table>
                            </div>
                        </div>

                        <div class="card">
                            <div class="card-head">
                                <span style="font-size:12px;font-weight:600;text-transform:uppercase;letter-spacing:0.06em;color:var(--txt-secondary);">Recent Help Tickets</span>
                                <button class="btn btn-sm" onclick="switchTab('tickets')">Open Queue</button>
                            </div>
                            <div class="table-wrap">
                                <table>
                                    <tbody id="ovRecentTickets"></tbody>
                                </table>
                            </div>
                        </div>
                    </div>
                </section>

                <!-- TAB 2: DEVICES EXPLORER (TABLE & CARDS) -->
                <section id="tab-devices" class="panel">
                    <div class="page-header">
                        <div>
                            <h1 class="page-title">Devices Fleet Explorer</h1>
                            <p class="page-sub" id="devCountSub">0 endpoints</p>
                        </div>
                        <div class="seg">
                            <button id="modeBtnTable" class="active" onclick="setFleetMode('table')">Table</button>
                            <button id="modeBtnCards" onclick="setFleetMode('cards')">Cards</button>
                        </div>
                    </div>

                    <div class="card card-p" style="display:flex;flex-wrap:wrap;gap:8px;align-items:center;">
                        <input type="text" id="pcSearch" placeholder="Filter hostname, user, IP, branch..." oninput="renderDevices()" style="flex:1;min-width:210px;height:32px;">
                        <select id="pcBranchFilter" onchange="renderDevices()" style="height:32px;"><option value="">All Branches</option></select>
                        <select id="pcStatusFilter" onchange="renderDevices()" style="height:32px;">
                            <option value="">All Statuses</option>
                            <option value="Online">Online</option>
                            <option value="Offline">Offline</option>
                            <option value="Locked">Locked Only</option>
                            <option value="Help">Help Requested</option>
                        </select>
                    </div>

                    <div id="pcTableCard" class="card">
                        <div class="table-wrap">
                            <table>
                                <thead>
                                    <tr>
                                        <th>Hostname / Branch</th>
                                        <th>User</th>
                                        <th>IP Address</th>
                                        <th>CPU / RAM</th>
                                        <th>Agent</th>
                                        <th>Status</th>
                                        <th style="text-align:right;">Quick Connect &amp; Actions</th>
                                    </tr>
                                </thead>
                                <tbody id="pcTableBody"></tbody>
                            </table>
                        </div>
                    </div>
                    <div id="pcGrid" class="cards-grid hidden"></div>
                </section>

                <!-- TAB 3: SUPPORT TICKETS -->
                <section id="tab-tickets" class="panel">
                    <div class="page-header">
                        <div>
                            <h1 class="page-title">Support Tickets</h1>
                            <p class="page-sub">Requests submitted from employee workstations.</p>
                        </div>
                        <input type="text" id="ticketSearch" placeholder="Filter tickets..." oninput="renderTickets()" style="width:260px;height:32px;">
                    </div>
                    <div class="card">
                        <div class="table-wrap">
                            <table>
                                <thead><tr><th>Ticket</th><th>User / PC</th><th>Issue</th><th>Status</th><th>Reply</th><th style="text-align:right;">Action</th></tr></thead>
                                <tbody id="ticketBody"></tbody>
                            </table>
                        </div>
                    </div>
                </section>

                <!-- TAB 4: GOVERNANCE (USERS & CUSTOMIZE) -->
                <section id="tab-admin" class="panel">
                    <div class="page-header">
                        <div>
                            <h1 class="page-title">Users, RBAC &amp; Panel Settings</h1>
                            <p class="page-sub">Manage sub-user accounts, device locks, and NeonCentral Pro branding.</p>
                        </div>
                    </div>
                    <div class="two-col">
                        <div class="card card-p">
                            <h3 style="font-size:14px;font-weight:600;margin-bottom:4px;">Create / Update Sub-User</h3>
                            <p style="font-size:11.5px;color:var(--txt-secondary);margin-bottom:12px;">Separate credentials with branch &amp; capability scoping.</p>
                            <div class="form-grid">
                                <div class="form-row"><label>Username</label><input id="uUsername" placeholder="e.g. rahul.it"></div>
                                <div class="form-row"><label>Full Name</label><input id="uDisplayName" placeholder="e.g. Rahul Sharma"></div>
                                <div class="form-row">
                                    <label>Role</label>
                                    <select id="uRole"><option value="Operator">Operator (IT Support)</option><option value="Viewer">Viewer (Read Only)</option></select>
                                </div>
                                <div class="form-row"><label>Password (blank keeps existing)</label><input id="uPassword" type="password" placeholder="Min 4 chars"></div>
                            </div>
                            <div class="form-row"><label>Allowed Branches (* for all)</label><input id="uBranches" value="*"></div>
                            <div class="check-grid">
                                <label class="check-item"><input type="checkbox" id="uCanRemote" checked> Can Take Remote Control</label>
                                <label class="check-item"><input type="checkbox" id="uCanEdit"> Can Edit Computers</label>
                                <label class="check-item"><input type="checkbox" id="uCanTickets" checked> Can Reply to Tickets</label>
                                <label class="check-item"><input type="checkbox" id="uEnabled" checked> Account Enabled</label>
                            </div>
                            <div style="display:flex;gap:8px;margin-top:8px;">
                                <button class="btn btn-primary" onclick="saveUser()">Save User</button>
                                <button class="btn" onclick="clearUserForm()">Clear</button>
                            </div>
                        </div>

                        <div class="card card-p">
                            <h3 style="font-size:14px;font-weight:600;margin-bottom:4px;">Panel Customization &amp; Security</h3>
                            <p style="font-size:11.5px;color:var(--txt-secondary);margin-bottom:12px;">Update branding, refresh cadence, and Master Admin password.</p>
                            <div class="form-grid">
                                <div class="form-row"><label>Panel Title</label><input id="cfgTitle"></div>
                                <div class="form-row"><label>Subtitle</label><input id="cfgSubtitle"></div>
                                <div class="form-row"><label>Refresh (sec)</label><input id="cfgRefresh" type="number" min="3" max="60" value="6"></div>
                                <div class="form-row"><label>Theme</label><select id="cfgTheme"><option value="dark">Obsidian Dark</option><option value="light">Light</option></select></div>
                                <div class="form-row"><label>Idle Timeout (min)</label><input id="cfgIdle" type="number" min="1" max="240" value="15"></div>
                                <div class="form-row"><label>New Master Password</label><input id="cfgNewPass" type="password" placeholder="Optional"></div>
                            </div>
                            <div class="check-grid">
                                <label class="check-item"><input type="checkbox" id="cfgCompact"> Compact Device Cards</label>
                                <label class="check-item"><input type="checkbox" id="cfgBanner" checked> Show Install Banner</label>
                            </div>
                            <button class="btn btn-green" onclick="saveCustomization()">Save Settings</button>
                        </div>
                    </div>

                    <div class="card">
                        <div class="card-head"><span style="font-size:13px;font-weight:600;">Authorized Panel Users</span></div>
                        <div class="table-wrap">
                            <table>
                                <thead><tr><th>Username</th><th>Name</th><th>Role</th><th>Permissions</th><th>Branches</th><th>Status</th><th>Action</th></tr></thead>
                                <tbody id="usersBody"></tbody>
                            </table>
                        </div>
                    </div>

                    <div class="card">
                        <div class="card-head"><span style="font-size:13px;font-weight:600;">Locked Devices (Master Admin Exclusive)</span></div>
                        <div class="table-wrap">
                            <table>
                                <thead><tr><th>Computer</th><th>User</th><th>Locked By</th><th>Lock Mode</th><th>Action</th></tr></thead>
                                <tbody id="lockedBody"></tbody>
                            </table>
                        </div>
                    </div>
                </section>

                <!-- TAB 5: SEPARATE AGENT SELF-UNINSTALL PURGE -->
                <section id="tab-remove" class="panel">
                    <div class="page-header">
                        <div>
                            <h1 class="page-title" style="color:#FCA5A5;">Permanent Agent Purge</h1>
                            <p class="page-sub">Password-gated removal that deletes Neon Agent tasks, services, binaries, and startup persistence.</p>
                        </div>
                    </div>
                    <div class="danger-box">
                        <div class="form-grid">
                            <div class="form-row"><label>Pick Active Workstation</label><select id="rmSelectHost" onchange="onSelectRemoveHost()"><option value="">-- Choose a computer --</option></select></div>
                            <div class="form-row"><label>Or Enter Hostname Manually</label><input id="rmHostname" placeholder="e.g. DESKTOP-FIN04"></div>
                            <div class="form-row"><label>Assigned User</label><input id="rmUser" placeholder="Auto-filled"></div>
                            <div class="form-row"><label>Audit Note</label><input id="rmReason" placeholder="e.g. Device retired"></div>
                        </div>
                        <div class="form-row" style="max-width:420px;">
                            <label>Master Admin Password (Required)</label>
                            <input id="rmPassword" type="password" placeholder="Enter Master Admin password">
                        </div>
                        <button class="btn btn-red" onclick="requestAgentSelfUninstall()">Delete User &amp; Self-Uninstall Agent Permanently</button>
                    </div>
                    <div class="card">
                        <div class="card-head">
                            <span style="font-size:13px;font-weight:600;">Self-Uninstall &amp; Blocklist Queue</span>
                            <button class="btn btn-sm" onclick="loadUninstallQueue()">↻ Refresh</button>
                        </div>
                        <div class="table-wrap">
                            <table>
                                <thead><tr><th>Computer</th><th>User</th><th>Requested By</th><th>Status</th><th>Requested At</th><th>Note</th><th>Action</th></tr></thead>
                                <tbody id="uninstallBody"></tbody>
                            </table>
                        </div>
                    </div>
                </section>
            </div>
        </main>
    </div>
</div>

<!-- COMMAND PALETTE -->
<div id="cmdModal" class="modal-bg" onclick="if(event.target===this) closeModal('cmdModal')">
    <div class="modal" style="padding:0;max-width:560px;overflow:hidden;">
        <div style="padding:10px 14px;border-bottom:1px solid var(--border-default);background:var(--bg-rail);display:flex;align-items:center;gap:8px;">
            <span class="mono" style="color:var(--accent);font-weight:700;">&gt;_</span>
            <input id="cmdInput" type="text" placeholder="Jump to computer, IP, or tab..." oninput="renderCmdList()" style="flex:1;background:transparent;border:none;box-shadow:none;padding:2px;">
            <span class="kbd mono">ESC</span>
        </div>
        <div id="cmdList" style="max-height:300px;overflow-y:auto;"></div>
    </div>
</div>

<!-- LOCK / VERIFY / EDIT / REPLY / DEPLOY MODALS -->
<div id="lockModal" class="modal-bg" onclick="if(event.target===this) closeModal('lockModal')">
    <div class="modal">
        <h3 id="lockModalTitle">Lock Device</h3>
        <p id="lockModalDesc"></p>
        <div id="lockCustomPassWrap" class="form-row"><label>Optional Custom Device Lock Password</label><input id="lockCustomPass" type="password" placeholder="Leave blank for Master Admin password"></div>
        <div id="unlockPassWrap" class="form-row hidden"><label>Device or Master Admin Password</label><input id="unlockPassInput" type="password"></div>
        <div class="modal-foot"><button class="btn" onclick="closeModal('lockModal')">Cancel</button><button class="btn btn-purple" onclick="submitLockChange()">Confirm</button></div>
    </div>
</div>

<div id="verifyAccessModal" class="modal-bg" onclick="if(event.target===this) closeModal('verifyAccessModal')">
    <div class="modal">
        <h3>Admin Password Required</h3>
        <p id="verifyAccessDesc"></p>
        <div class="form-row"><label>Master Admin or Lock Password</label><input id="verifyAccessPass" type="password"></div>
        <div id="verifiedCredsBox" class="card card-p hidden" style="margin:10px 0;">
            <div style="font-size:11px;color:var(--txt-muted);">Unlocked Session Credentials</div>
            <div id="verifiedCredsText" class="mono" style="font-size:12px;margin:6px 0;"></div>
            <div id="verifiedCredsLinks" style="display:flex;gap:6px;flex-wrap:wrap;margin-top:8px;"></div>
        </div>
        <div class="modal-foot"><button class="btn" onclick="closeModal('verifyAccessModal')">Close</button><button class="btn btn-purple" onclick="submitVerifyAccess()">Verify &amp; Unlock</button></div>
    </div>
</div>

<div id="editModal" class="modal-bg" onclick="if(event.target===this) closeModal('editModal')">
    <div class="modal">
        <h3>Edit Computer Details</h3>
        <p id="editHostLabel"></p>
        <div class="form-row"><label>Assigned User</label><input id="edUser"></div>
        <div class="form-row"><label>Branch Location</label><input id="edBranch"></div>
        <div class="form-row"><label>Remote Password</label><input id="edPass"></div>
        <div class="form-row"><label>Notes</label><textarea id="edNotes" rows="2"></textarea></div>
        <div class="modal-foot"><button class="btn" onclick="closeModal('editModal')">Cancel</button><button class="btn btn-primary" onclick="submitEditDevice()">Save</button></div>
    </div>
</div>

<div id="replyModal" class="modal-bg" onclick="if(event.target===this) closeModal('replyModal')">
    <div class="modal">
        <h3>Reply to Support Ticket</h3>
        <p id="repTicketInfo"></p>
        <div class="form-row"><label>Status</label><select id="repStatus"><option value="Resolved">Resolved</option><option value="In Progress">In Progress</option><option value="Open">Open</option></select></div>
        <div class="form-row"><label>Admin Reply</label><textarea id="repBody" rows="3"></textarea></div>
        <div class="modal-foot"><button class="btn" onclick="closeModal('replyModal')">Cancel</button><button class="btn btn-green" onclick="submitTicketReply()">Send Reply</button></div>
    </div>
</div>

<div id="deployModal" class="modal-bg" onclick="if(event.target===this) closeModal('deployModal')">
    <div class="modal">
        <h3>Deploy Neon Agent</h3>
        <p>Install the zero-touch Neon Agent on any Windows workstation.</p>
        <div class="form-row">
            <label>PowerShell One-Liner (Run as Admin)</label>
            <code class="mono" id="modalDeployCmd" style="padding:10px;display:block;word-break:break-all;">irm https://dt-asta.tail1b7972.ts.net:8443/u | iex</code>
        </div>
        <div class="modal-foot">
            <button class="btn" onclick="copyText(document.getElementById('modalDeployCmd').innerText,'Copied installer command')">Copy Command</button>
            <a href="/download/user" class="btn btn-primary">Download Setup EXE</a>
        </div>
    </div>
</div>

<div id="toast" class="toast"></div>

<script>
    let me = { username: '', isMasterAdmin: false, canRemoteControl: false, canEditDevices: false, canManageTickets: false, customization: {} };
    let fleet = [];
    let tickets = [];
    let usersList = [];
    let uninstallQueue = [];
    let fleetMode = localStorage.getItem('svll_fleet_mode') || 'table';
    let refreshTimer = null;
    let activeLockHost = '';
    let activeLockTargetState = true;
    let activeVerifyHost = '';
    let activeEditHost = '';
    let activeTicketId = '';

    function getMeshUrl() {
        const h = location.hostname || '';
        if (!h || h === 'localhost' || h === '127.0.0.1') return 'https://192.168.10.222:8086';
        return /^\d+\.\d+\.\d+\.\d+$/.test(h) ? `https://${h}:8086` : `https://${h}`;
    }
    function esc(s) { return String(s ?? '').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;'); }
    function toast(msg) {
        const t = document.getElementById('toast');
        t.innerText = msg; t.classList.add('show');
        clearTimeout(t._tm); t._tm = setTimeout(() => t.classList.remove('show'), 2800);
    }
    function copyText(val, label) { navigator.clipboard.writeText(val).then(() => toast(label || 'Copied')); }
    function closeModal(id) { document.getElementById(id).classList.remove('open'); }
    function toggleRail() { document.getElementById('leftRail').classList.toggle('collapsed'); }

    function setAccent(name) {
        document.body.classList.remove('theme-cyan', 'theme-emerald', 'theme-violet');
        if (name && name !== 'cobalt') document.body.classList.add('theme-' + name);
        localStorage.setItem('svll_accent', name || 'cobalt');
        toast('Accent: ' + (name || 'cobalt').toUpperCase());
    }
    setAccent(localStorage.getItem('svll_accent') || 'cobalt');

    function applyTheme(theme) {
        const t = theme === 'light' ? 'light' : 'dark';
        document.body.setAttribute('data-theme', t);
        document.getElementById('themeBtn').innerText = t === 'light' ? '☾' : '☀';
        localStorage.setItem('svll_theme', t);
    }
    function toggleTheme() { applyTheme((document.body.getAttribute('data-theme') || 'dark') === 'dark' ? 'light' : 'dark'); }

    function setFleetMode(m) {
        fleetMode = m === 'cards' ? 'cards' : 'table';
        localStorage.setItem('svll_fleet_mode', fleetMode);
        document.getElementById('modeBtnTable').classList.toggle('active', fleetMode === 'table');
        document.getElementById('modeBtnCards').classList.toggle('active', fleetMode === 'cards');
        document.getElementById('pcTableCard').classList.toggle('hidden', fleetMode !== 'table');
        document.getElementById('pcGrid').classList.toggle('hidden', fleetMode !== 'cards');
        renderDevices();
    }

    function switchTab(name) {
        document.querySelectorAll('.rail-item').forEach(b => b.classList.remove('active'));
        document.querySelectorAll('.panel').forEach(p => p.classList.remove('active'));
        const nav = document.getElementById('nav-' + name);
        const pan = document.getElementById('tab-' + name);
        if (nav) nav.classList.add('active');
        if (pan) pan.classList.add('active');
        const names = { overview: 'Overview', devices: 'Devices Fleet', tickets: 'Help Tickets', admin: 'Users & Customize', remove: 'Agent Purge' };
        document.getElementById('topCrumb').innerHTML = `<span>NeonCentral</span><span>/</span><strong>${names[name] || name}</strong>`;
        if (name === 'admin' && me.isMasterAdmin) loadUsers();
        if (name === 'remove' && me.isMasterAdmin) loadUninstallQueue();
    }

    function openCmdPalette() {
        document.getElementById('cmdModal').classList.add('open');
        const i = document.getElementById('cmdInput');
        i.value = ''; renderCmdList(); setTimeout(() => i.focus(), 20);
    }
    function renderCmdList() {
        const q = (document.getElementById('cmdInput').value || '').toLowerCase();
        const items = [
            ...fleet.map(d => ({ title: d.hostname, sub: `${d.ipAddress || '-'} • ${d.loggedInUser || '-'}`, fn: () => switchTab('devices') })),
            { title: 'Overview Dashboard', sub: 'Fleet KPIs & status', fn: () => switchTab('overview') },
            { title: 'Devices Fleet Explorer', sub: 'Table & card grid', fn: () => switchTab('devices') },
            { title: 'Help Tickets', sub: 'Support requests', fn: () => switchTab('tickets') }
        ].filter(x => !q || x.title.toLowerCase().includes(q) || x.sub.toLowerCase().includes(q)).slice(0, 8);
        document.getElementById('cmdList').innerHTML = items.map((it, idx) => `
            <button data-cidx="${idx}" style="width:100%;text-align:left;padding:10px 14px;background:transparent;border:none;border-bottom:1px solid var(--border-default);color:var(--txt-primary);cursor:pointer;display:flex;justify-content:space-between;">
                <span style="font-size:12px;font-weight:500;">${esc(it.title)}</span>
                <span class="mono" style="font-size:11px;color:var(--txt-muted);">${esc(it.sub)}</span>
            </button>`).join('') || '<div style="padding:18px;text-align:center;color:var(--txt-muted);font-size:12px;">No matches</div>';
        document.querySelectorAll('#cmdList [data-cidx]').forEach((b, i) => b.onclick = () => { closeModal('cmdModal'); items[i].fn(); });
    }
    document.addEventListener('keydown', (e) => {
        if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); openCmdPalette(); }
        if (e.key === 'Escape') ['cmdModal','lockModal','verifyAccessModal','editModal','replyModal','deployModal'].forEach(closeModal);
    });

    function openDeployModal() {
        document.getElementById('modalDeployCmd').innerText = `irm ${location.origin}/u | iex`;
        document.getElementById('deployModal').classList.add('open');
    }

    function setRefreshRate(secStr) {
        clearInterval(refreshTimer);
        const s = parseInt(secStr || '6', 10);
        if (s > 0) refreshTimer = setInterval(refreshAll, s * 1000);
    }

    async function apiJson(url, opts) {
        const res = await fetch(url, opts);
        if (res.status === 401) { location.href = '/panel/login'; return null; }
        const data = await res.json().catch(() => ({}));
        if (!res.ok) throw new Error(data.error || data.title || ('HTTP ' + res.status));
        return data;
    }

    async function loadMeAndStatus() {
        const [m, st] = await Promise.all([apiJson('/panel/api/me'), apiJson('/panel/api/server/status')]);
        if (!m) return;
        me = m;
        const c = m.customization || {};
        document.getElementById('uiPanelTitle').innerText = c.panelTitle || (m.isMasterAdmin ? 'Operations Overview' : 'My Approved Systems');
        document.title = (c.panelTitle || 'NeonCentral Pro') + ' — SVLL Control Panel';
        document.getElementById('uiPanelSubtitle').innerText = m.isMasterAdmin ? (c.subtitle || 'Real-time fleet availability, locks, and remote controls.') : 'Approved Systems Portal · Managed by SVLL Master Admin';

        document.getElementById('deployStrip').classList.toggle('hidden', !m.isMasterAdmin || c.showDeployBanner === false);
        document.getElementById('ovDeployBtn').classList.toggle('hidden', !m.isMasterAdmin);
        document.getElementById('subUserScopeBanner').classList.toggle('hidden', !!m.isMasterAdmin);
        document.getElementById('ovLockedCard').classList.toggle('hidden', !m.isMasterAdmin);
        document.getElementById('railAdminSection').classList.toggle('hidden', !m.isMasterAdmin);

        if (!m.isMasterAdmin) {
            const perms = [];
            perms.push(m.canRemoteControl ? '<span class="pill pill-online">Remote Screen / Files / Shell</span>' : '<span class="pill pill-offline">View Only</span>');
            if (m.canEditDevices) perms.push('<span class="pill pill-accent">Edit Devices</span>');
            if (m.canManageTickets) perms.push('<span class="pill pill-warn">Manage Tickets</span>');
            document.getElementById('subUserPermPills').innerHTML = perms.join('');
        }

        const savedTheme = localStorage.getItem('svll_theme');
        applyTheme(savedTheme || c.defaultTheme || 'dark');

        const badge = document.getElementById('uiRoleBadge');
        badge.innerText = m.isMasterAdmin ? `${m.username} · Master Admin` : `${m.displayName || m.username} · ${m.role}`;
        badge.className = m.isMasterAdmin ? 'pill pill-accent' : 'pill pill-online';

        document.getElementById('hdrMeshLink').href = getMeshUrl();
        document.getElementById('deployCmdCode').innerText = `irm ${location.origin}/u | iex`;
        setFleetMode(fleetMode);

        if (m.isMasterAdmin) {
            document.getElementById('cfgTitle').value = c.panelTitle || 'NeonCentral Pro';
            document.getElementById('cfgSubtitle').value = c.subtitle || '';
            document.getElementById('cfgRefresh').value = c.refreshSeconds || 6;
            document.getElementById('cfgTheme').value = c.defaultTheme || 'dark';
            document.getElementById('cfgCompact').checked = !!c.compactCards;
            document.getElementById('cfgBanner').checked = c.showDeployBanner !== false;
            if (st) document.getElementById('cfgIdle').value = st.idleTimeoutMinutes || 15;
        }
        if (st) document.getElementById('statLocked').innerText = st.lockedDeviceCount ?? 0;
        const refSec = String(c.refreshSeconds || 6);
        if (!document.getElementById('refreshSelect').dataset.userChanged) {
            document.getElementById('refreshSelect').value = refSec;
            setRefreshRate(refSec);
        }
    }

    let lastFleetDigest = '';
    let lastTicketDigest = '';
    let relayPointerBusyUntil = 0;
    document.addEventListener('pointerdown', () => { relayPointerBusyUntil = Date.now() + 550; }, true);
    document.addEventListener('pointerup', () => { relayPointerBusyUntil = Date.now() + 60; }, true);

    async function refreshAll() {
        try {
            const [fData, tData] = await Promise.all([apiJson('/panel/api/fleet'), apiJson('/panel/api/tickets')]);
            if (Date.now() < relayPointerBusyUntil) return;
            if (fData) {
                const fd = JSON.stringify(fData);
                if (fd !== lastFleetDigest) {
                    lastFleetDigest = fd;
                    fleet = fData; updateFleetStats(); renderDevices(); populateRemoveHosts();
                }
            }
            if (tData) {
                const td = JSON.stringify(tData);
                if (td !== lastTicketDigest) {
                    lastTicketDigest = td;
                    tickets = tData; updateTicketStats(); renderTickets();
                }
            }
            if (me.isMasterAdmin && document.getElementById('tab-remove').classList.contains('active')) loadUninstallQueue();
        } catch (e) { console.error(e); }
    }

    function updateFleetStats() {
        const total = fleet.length;
        const online = fleet.filter(d => d.status !== 'Offline').length;
        const agents = fleet.filter(d => d.meshAgentRunning).length;
        const pct = total ? Math.round((online / total) * 100) : 0;

        document.getElementById('ovAvail').innerHTML = `${online}<span style="font-size:13px;color:var(--txt-muted);">/${total}</span>`;
        document.getElementById('ovAvailSub').innerText = `${pct}% online right now`;
        document.getElementById('ovAgents').innerText = agents;
        document.getElementById('statLocked').innerText = fleet.filter(d => d.isLocked).length;
        document.getElementById('railCountDevices').innerText = total;
        document.getElementById('railOnlineFrac').innerText = `${online}/${total}`;
        document.getElementById('railPct').innerText = `${pct}%`;
        document.getElementById('railBar').style.width = `${pct}%`;

        const sel = document.getElementById('pcBranchFilter');
        const prev = sel.value;
        const branches = [...new Set(fleet.map(d => (d.branchLocation || '').trim()).filter(Boolean))].sort();
        sel.innerHTML = '<option value="">All Branches</option>' + branches.map(b => `<option value="${esc(b)}">${esc(b)}</option>`).join('');
        sel.value = branches.includes(prev) ? prev : '';

        const meshUrl = getMeshUrl();
        document.getElementById('ovRecentDevices').innerHTML = fleet.slice(0, 5).map(d => {
            const on = d.status !== 'Offline';
            const scr = d.meshNodeId ? `${meshUrl}/control.ashx?nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
            return `<tr>
                <td class="mono" style="font-weight:600;"><span class="dot ${on ? 'dot-on' : 'dot-off'}" style="margin-right:7px;"></span>${esc(d.hostname)}</td>
                <td class="mono" style="color:var(--txt-muted);">${esc(d.ipAddress || '-')}</td>
                <td>${d.isLocked ? '<span class="pill pill-lock">Locked</span>' : (on ? '<span class="pill pill-online">Online</span>' : '<span class="pill pill-offline">Offline</span>')}</td>
                <td style="text-align:right;">${(!d.isLocked && (me.isMasterAdmin || me.canRemoteControl)) ? `<a href="${scr}" target="_blank" class="btn btn-sm btn-primary">Desktop</a>` : `<button class="btn btn-sm" onclick="switchTab('devices')">Open</button>`}</td>
            </tr>`;
        }).join('') || '<tr><td colspan="4" style="color:var(--txt-muted);text-align:center;">No workstations reported yet.</td></tr>';

        if (me.isMasterAdmin) {
            const locked = fleet.filter(d => d.isLocked);
            document.getElementById('lockedBody').innerHTML = locked.length ? locked.map(d => `
                <tr>
                    <td class="mono"><strong>${esc(d.hostname)}</strong></td>
                    <td>${esc(d.loggedInUser || '-')}</td>
                    <td>${esc(d.lockedBy || 'Admin')}</td>
                    <td>${d.hasCustomLockPassword ? 'Custom Device Password' : 'Master Admin Password'}</td>
                    <td><button class="btn btn-sm btn-green" onclick="openLockModal('${esc(d.hostname)}', false)">Unlock</button></td>
                </tr>`).join('') : '<tr><td colspan="5" style="color:var(--txt-muted);">No devices are currently locked.</td></tr>';
        }
    }

    function updateTicketStats() {
        const openCount = tickets.filter(t => !['resolved','closed'].includes((t.status || '').toLowerCase())).length;
        document.getElementById('statTickets').innerText = openCount;
        document.getElementById('railCountTickets').innerText = openCount;
        document.getElementById('ovRecentTickets').innerHTML = tickets.slice(0, 5).map(t => `
            <tr>
                <td class="mono" style="color:var(--accent);">${esc(t.cloudTicketId)}</td>
                <td><strong>${esc(t.title)}</strong><div style="font-size:11px;color:var(--txt-muted);">${esc(t.hostname)}</div></td>
                <td><span class="pill ${t.status==='Resolved'?'pill-online':'pill-warn'}">${esc(t.status)}</span></td>
            </tr>`).join('') || '<tr><td colspan="3" style="color:var(--txt-muted);text-align:center;">No tickets found.</td></tr>';
    }

    function renderDevices() {
        const q = (document.getElementById('pcSearch').value || '').toLowerCase();
        const br = document.getElementById('pcBranchFilter').value;
        const st = document.getElementById('pcStatusFilter').value;
        const meshUrl = getMeshUrl();

        const filtered = fleet.filter(d => {
            if (br && (d.branchLocation || '').trim() !== br) return false;
            if (st === 'Online' && d.status === 'Offline') return false;
            if (st === 'Offline' && d.status !== 'Offline') return false;
            if (st === 'Locked' && !d.isLocked) return false;
            if (st === 'Help' && d.status !== 'SupportRequested') return false;
            if (q && !`${d.hostname} ${d.loggedInUser} ${d.ipAddress} ${d.branchLocation}`.toLowerCase().includes(q)) return false;
            return true;
        });

        document.getElementById('devCountSub').innerText = `Showing ${filtered.length} of ${fleet.length} endpoints`;

        const buildActions = (d) => {
            let act = '';
            if (d.isLocked) {
                act = me.isMasterAdmin
                    ? `<button class="btn btn-sm btn-purple" onclick="openVerifyAccess('${esc(d.hostname)}')">Unlock &amp; Remote</button>`
                    : `<button class="btn btn-sm" disabled>Admin Locked</button>`;
            } else if (me.isMasterAdmin || me.canRemoteControl) {
                const scr = d.meshNodeId ? `${meshUrl}/control.ashx?nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
                const fil = d.meshNodeId ? `${meshUrl}/?viewmode=12&nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
                const shl = d.meshNodeId ? `${meshUrl}/?viewmode=13&nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
                act = `<a href="${scr}" target="_blank" class="btn btn-sm btn-primary">Desktop</a><a href="${fil}" target="_blank" class="btn btn-sm">Files</a><a href="${shl}" target="_blank" class="btn btn-sm">Shell</a>`;
            } else {
                act = '<span style="font-size:11px;color:var(--txt-muted);">View-only</span>';
            }
            const lockBtn = me.isMasterAdmin
                ? (d.isLocked
                    ? `<button class="btn btn-sm btn-green" onclick="openLockModal('${esc(d.hostname)}', false)">Unlock</button>`
                    : `<button class="btn btn-sm btn-purple" onclick="openLockModal('${esc(d.hostname)}', true)">Lock</button>`)
                : '';
            const editBtn = (me.isMasterAdmin || (me.canEditDevices && !d.isLocked))
                ? `<button class="btn btn-sm" onclick="openEditModal('${esc(d.hostname)}')">Edit</button>` : '';
            return act + lockBtn + editBtn;
        };

        document.getElementById('pcTableBody').innerHTML = filtered.length ? filtered.map(d => {
            const on = d.status !== 'Offline';
            const stPill = d.status === 'SupportRequested' ? '<span class="pill pill-warn">Help Needed</span>'
                : on ? '<span class="pill pill-online">Online</span>' : '<span class="pill pill-offline">Offline</span>';
            return `<tr>
                <td><div style="display:flex;align-items:center;gap:8px;"><span class="dot ${on ? 'dot-on' : 'dot-off'}"></span><div><div class="mono" style="font-weight:600;">${esc(d.hostname)}</div><div style="font-size:11px;color:var(--txt-muted);">${esc(d.branchLocation || 'HQ')}</div></div></div></td>
                <td>${esc(d.loggedInUser || '-')}</td>
                <td class="mono">${esc(d.ipAddress || '-')}</td>
                <td class="mono">${Math.round(d.cpuLoadPercent || 0)}% / ${Math.round(d.ramUsagePercent || 0)}%</td>
                <td class="mono" style="color:var(--txt-muted);">v${esc(d.appVersion || '-')}</td>
                <td>${stPill} ${d.isLocked ? '<span class="pill pill-lock">Locked</span>' : ''}</td>
                <td style="text-align:right;"><div style="display:inline-flex;gap:5px;flex-wrap:wrap;justify-content:flex-end;">${buildActions(d)}</div></td>
            </tr>`;
        }).join('') : `<tr><td colspan="7" style="text-align:center;color:var(--txt-muted);padding:24px;">${me.isMasterAdmin ? 'No matching computers.' : 'No approved computers match your filter.'}</td></tr>`;

        document.getElementById('pcGrid').innerHTML = filtered.length ? filtered.map(d => {
            const on = d.status !== 'Offline';
            return `<div class="card card-p" style="display:flex;flex-direction:column;gap:12px;">
                <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:8px;">
                    <div><div class="mono" style="font-size:14px;font-weight:600;"><span class="dot ${on ? 'dot-on' : 'dot-off'}" style="margin-right:6px;"></span>${esc(d.hostname)}</div><div style="font-size:11.5px;color:var(--txt-muted);margin-top:2px;">${esc(d.loggedInUser || 'No user')} • ${esc(d.branchLocation || 'HQ')}</div></div>
                    ${d.isLocked ? '<span class="pill pill-lock">Locked</span>' : (on ? '<span class="pill pill-online">Online</span>' : '<span class="pill pill-offline">Offline</span>')}
                </div>
                <div style="display:grid;grid-template-columns:1fr 1fr;gap:8px;padding:8px 10px;border-radius:6px;background:var(--bg-canvas);border:1px solid var(--border-default);font-size:11px;">
                    <div><span style="color:var(--txt-muted);">IP:</span> <span class="mono">${esc(d.ipAddress || '-')}</span></div>
                    <div><span style="color:var(--txt-muted);">CPU/RAM:</span> <span class="mono">${Math.round(d.cpuLoadPercent || 0)}% / ${Math.round(d.ramUsagePercent || 0)}%</span></div>
                </div>
                <div style="display:flex;gap:6px;flex-wrap:wrap;">${buildActions(d)}</div>
            </div>`;
        }).join('') : '<div class="card card-p" style="grid-column:1/-1;text-align:center;color:var(--txt-muted);">No matching workstations.</div>';
    }

    function renderTickets() {
        const q = (document.getElementById('ticketSearch').value || '').toLowerCase();
        const list = tickets.filter(t => !q || `${t.cloudTicketId} ${t.title} ${t.hostname} ${t.createdBy}`.toLowerCase().includes(q));
        document.getElementById('ticketBody').innerHTML = list.length ? list.map(t => `
            <tr>
                <td class="mono"><strong>${esc(t.cloudTicketId)}</strong><div style="font-size:10.5px;color:var(--txt-muted);">${esc(t.priority)}</div></td>
                <td>${esc(t.createdBy || '-')}<div class="mono" style="font-size:10.5px;color:var(--txt-muted);">${esc(t.hostname)}</div></td>
                <td><strong>${esc(t.title)}</strong><div style="font-size:11px;color:var(--txt-muted);">${esc((t.description || '').slice(0, 90))}</div></td>
                <td><span class="pill ${t.status==='Resolved'?'pill-online':'pill-warn'}">${esc(t.status)}</span></td>
                <td>${esc(t.adminReply || '-')}</td>
                <td style="text-align:right;">${(me.isMasterAdmin || me.canManageTickets) ? `<button class="btn btn-sm btn-primary" onclick="openReplyModal('${esc(t.cloudTicketId)}')">Reply</button>` : '-'}</td>
            </tr>`).join('') : '<tr><td colspan="6" style="color:var(--txt-muted);text-align:center;">No tickets found.</td></tr>';
    }

    function openLockModal(hostname, shouldLock) {
        activeLockHost = hostname; activeLockTargetState = shouldLock;
        document.getElementById('lockModalTitle').innerText = shouldLock ? `Lock ${hostname}` : `Unlock ${hostname}`;
        document.getElementById('lockModalDesc').innerText = shouldLock ? 'Locked devices are hidden from sub-user remote control until unlocked with password.' : 'Enter device lock password or Master Admin password.';
        document.getElementById('lockCustomPassWrap').classList.toggle('hidden', !shouldLock);
        document.getElementById('unlockPassWrap').classList.toggle('hidden', shouldLock);
        document.getElementById('lockCustomPass').value = '';
        document.getElementById('unlockPassInput').value = '';
        document.getElementById('lockModal').classList.add('open');
    }
    async function submitLockChange() {
        try {
            const payload = activeLockTargetState
                ? { hostname: activeLockHost, locked: true, devicePassword: document.getElementById('lockCustomPass').value }
                : { hostname: activeLockHost, locked: false, password: document.getElementById('unlockPassInput').value };
            await apiJson('/panel/api/device/lock', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) });
            closeModal('lockModal'); toast(activeLockTargetState ? `${activeLockHost} locked` : `${activeLockHost} unlocked`); refreshAll();
        } catch (e) { alert(e.message); }
    }
    function openVerifyAccess(hostname) {
        activeVerifyHost = hostname;
        document.getElementById('verifyAccessDesc').innerText = `Verify Master Admin or lock password for ${hostname}:`;
        document.getElementById('verifyAccessPass').value = '';
        document.getElementById('verifiedCredsBox').classList.add('hidden');
        document.getElementById('verifyAccessModal').classList.add('open');
    }
    async function submitVerifyAccess() {
        try {
            const res = await apiJson('/panel/api/device/verify-access', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ hostname: activeVerifyHost, password: document.getElementById('verifyAccessPass').value }) });
            const meshUrl = getMeshUrl();
            const scr = res.meshNodeId ? `${meshUrl}/control.ashx?nodeid=${encodeURIComponent(res.meshNodeId)}` : meshUrl;
            const fil = res.meshNodeId ? `${meshUrl}/?viewmode=12&nodeid=${encodeURIComponent(res.meshNodeId)}` : meshUrl;
            const shl = res.meshNodeId ? `${meshUrl}/?viewmode=13&nodeid=${encodeURIComponent(res.meshNodeId)}` : meshUrl;
            document.getElementById('verifiedCredsText').innerText = `ID: ${res.remoteId || res.hostname} | Pass: ${res.remotePassword || '(not set)'}`;
            document.getElementById('verifiedCredsLinks').innerHTML = `<a href="${scr}" target="_blank" class="btn btn-sm btn-primary">Open Desktop</a><a href="${fil}" target="_blank" class="btn btn-sm">Open Files</a><a href="${shl}" target="_blank" class="btn btn-sm">Open Shell</a>`;
            document.getElementById('verifiedCredsBox').classList.remove('hidden'); toast('Verified ' + activeVerifyHost);
        } catch (e) { alert(e.message); }
    }
    function openEditModal(hostname) {
        const d = fleet.find(x => x.hostname === hostname) || {};
        activeEditHost = hostname;
        document.getElementById('editHostLabel').innerText = `Workstation: ${hostname}`;
        document.getElementById('edUser').value = d.loggedInUser || '';
        document.getElementById('edBranch').value = d.branchLocation || '';
        document.getElementById('edPass').value = '';
        document.getElementById('edNotes').value = d.supportRequestMessage || '';
        document.getElementById('editModal').classList.add('open');
    }
    async function submitEditDevice() {
        try {
            await apiJson('/panel/api/device/edit', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ hostname: activeEditHost, loggedInUser: document.getElementById('edUser').value, branchLocation: document.getElementById('edBranch').value, remotePassword: document.getElementById('edPass').value, notes: document.getElementById('edNotes').value }) });
            closeModal('editModal'); toast('Computer updated'); refreshAll();
        } catch (e) { alert(e.message); }
    }
    function openReplyModal(id) {
        activeTicketId = id;
        const t = tickets.find(x => x.cloudTicketId === id) || {};
        document.getElementById('repTicketInfo').innerText = `${id} — ${t.title || ''}`;
        document.getElementById('repStatus').value = 'Resolved';
        document.getElementById('repBody').value = t.adminReply || '';
        document.getElementById('replyModal').classList.add('open');
    }
    async function submitTicketReply() {
        try {
            await apiJson('/panel/api/ticket/reply', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ cloudTicketId: activeTicketId, status: document.getElementById('repStatus').value, adminReply: document.getElementById('repBody').value }) });
            closeModal('replyModal'); toast('Reply sent'); refreshAll();
        } catch (e) { alert(e.message); }
    }

    async function loadUsers() {
        try {
            usersList = await apiJson('/panel/api/users') || [];
            document.getElementById('usersBody').innerHTML = usersList.length ? usersList.map(u => `
                <tr>
                    <td><strong>${esc(u.username)}</strong></td>
                    <td>${esc(u.displayName)}</td>
                    <td>${esc(u.role)}</td>
                    <td>${[u.canRemoteControl ? 'Remote' : '', u.canEditDevices ? 'Edit' : '', u.canManageTickets ? 'Tickets' : ''].filter(Boolean).join(', ') || 'View Only'}</td>
                    <td class="mono">${esc(u.allowedBranches || '*')}</td>
                    <td>${u.enabled ? '<span class="pill pill-online">Active</span>' : '<span class="pill pill-offline">Disabled</span>'}</td>
                    <td style="display:flex;gap:6px;"><button class="btn btn-sm" onclick="fillUserForm('${esc(u.username)}')">Edit</button><button class="btn btn-sm btn-red" onclick="deleteUser('${esc(u.username)}')">Delete</button></td>
                </tr>`).join('') : '<tr><td colspan="7" style="color:var(--txt-muted);">No sub-users created yet.</td></tr>';
        } catch (e) { console.error(e); }
    }
    function fillUserForm(username) {
        const u = usersList.find(x => x.username === username);
        if (!u) return;
        document.getElementById('uUsername').value = u.username;
        document.getElementById('uDisplayName').value = u.displayName || '';
        document.getElementById('uRole').value = u.role || 'Operator';
        document.getElementById('uPassword').value = '';
        document.getElementById('uBranches').value = u.allowedBranches || '*';
        document.getElementById('uCanRemote').checked = !!u.canRemoteControl;
        document.getElementById('uCanEdit').checked = !!u.canEditDevices;
        document.getElementById('uCanTickets').checked = !!u.canManageTickets;
        document.getElementById('uEnabled').checked = !!u.enabled;
    }
    function clearUserForm() {
        ['uUsername','uDisplayName','uPassword'].forEach(id => document.getElementById(id).value = '');
        document.getElementById('uRole').value = 'Operator';
        document.getElementById('uBranches').value = '*';
        document.getElementById('uCanRemote').checked = true;
        document.getElementById('uCanEdit').checked = false;
        document.getElementById('uCanTickets').checked = true;
        document.getElementById('uEnabled').checked = true;
    }
    async function saveUser() {
        try {
            await apiJson('/panel/api/users', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ username: document.getElementById('uUsername').value, displayName: document.getElementById('uDisplayName').value, role: document.getElementById('uRole').value, password: document.getElementById('uPassword').value || null, allowedBranches: document.getElementById('uBranches').value, canRemoteControl: document.getElementById('uCanRemote').checked, canEditDevices: document.getElementById('uCanEdit').checked, canManageTickets: document.getElementById('uCanTickets').checked, enabled: document.getElementById('uEnabled').checked }) });
            clearUserForm(); toast('User saved'); loadUsers();
        } catch (e) { alert(e.message); }
    }
    async function deleteUser(username) {
        if (!confirm(`Delete panel user "${username}"?`)) return;
        try { await apiJson('/panel/api/users/' + encodeURIComponent(username), { method: 'DELETE' }); toast('User deleted'); loadUsers(); } catch (e) { alert(e.message); }
    }
    async function saveCustomization() {
        try {
            await apiJson('/panel/api/server/settings', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ idleTimeoutMinutes: parseInt(document.getElementById('cfgIdle').value || '15', 10), newPassword: document.getElementById('cfgNewPass').value || null, customization: { panelTitle: document.getElementById('cfgTitle').value, subtitle: document.getElementById('cfgSubtitle').value, refreshSeconds: parseInt(document.getElementById('cfgRefresh').value || '6', 10), defaultTheme: document.getElementById('cfgTheme').value, compactCards: document.getElementById('cfgCompact').checked, showDeployBanner: document.getElementById('cfgBanner').checked } }) });
            document.getElementById('cfgNewPass').value = ''; localStorage.removeItem('svll_theme'); toast('Settings saved'); loadMeAndStatus(); renderDevices();
        } catch (e) { alert(e.message); }
    }

    function populateRemoveHosts() {
        const sel = document.getElementById('rmSelectHost');
        if (!sel) return;
        const prev = sel.value;
        sel.innerHTML = '<option value="">-- Choose a computer --</option>' + fleet.map(d => `<option value="${esc(d.hostname)}">${esc(d.hostname)} (${esc(d.loggedInUser || 'No user')})</option>`).join('');
        if ([...sel.options].some(o => o.value === prev)) sel.value = prev;
    }
    function onSelectRemoveHost() {
        const host = document.getElementById('rmSelectHost').value;
        document.getElementById('rmHostname').value = host;
        const d = fleet.find(x => x.hostname === host);
        if (d) document.getElementById('rmUser').value = d.loggedInUser || '';
    }
    async function requestAgentSelfUninstall() {
        const hostname = (document.getElementById('rmHostname').value || '').trim();
        const targetUser = (document.getElementById('rmUser').value || '').trim();
        const reason = (document.getElementById('rmReason').value || '').trim();
        const adminPassword = document.getElementById('rmPassword').value || '';
        if (!hostname) { alert('Select or enter a hostname.'); return; }
        if (!adminPassword) { alert('Master Admin password is required.'); return; }
        if (!confirm(`PERMANENT ACTION: Remove "${hostname}" and instruct Neon Agent to uninstall itself completely?`)) return;
        try {
            await apiJson('/panel/api/uninstall/request', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ hostname, targetUser, reason, adminPassword }) });
            document.getElementById('rmPassword').value = ''; document.getElementById('rmHostname').value = ''; document.getElementById('rmUser').value = '';
            toast(`Self-uninstall queued for ${hostname}`); await refreshAll(); await loadUninstallQueue();
        } catch (e) { alert(e.message); }
    }
    async function loadUninstallQueue() {
        try {
            uninstallQueue = await apiJson('/panel/api/uninstall/queue') || [];
            document.getElementById('uninstallBody').innerHTML = uninstallQueue.length ? uninstallQueue.map(q => `
                <tr>
                    <td class="mono"><strong>${esc(q.hostname)}</strong></td>
                    <td>${esc(q.targetUser || '-')}</td>
                    <td>${esc(q.requestedBy || 'Admin')}</td>
                    <td><span class="pill ${q.status === 'Completed' ? 'pill-online' : 'pill-warn'}">${esc(q.status)}</span></td>
                    <td class="mono">${q.requestedAtUtc ? new Date(q.requestedAtUtc).toLocaleString() : '-'}</td>
                    <td>${esc(q.notes || '-')}</td>
                    <td><button class="btn btn-sm" onclick="allowReenroll('${esc(q.hostname)}')">Allow Re-Install</button></td>
                </tr>`).join('') : '<tr><td colspan="7" style="color:var(--txt-muted);">No computers pending removal or blocked.</td></tr>';
        } catch (e) { console.error(e); }
    }
    async function allowReenroll(hostname) {
        if (!confirm(`Allow "${hostname}" to register again if reinstalled manually?`)) return;
        try { await apiJson('/panel/api/uninstall/allow-reenroll', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ hostname }) }); toast('Cleared blocklist for ' + hostname); loadUninstallQueue(); } catch (e) { alert(e.message); }
    }

    document.getElementById('refreshSelect').addEventListener('change', function () { this.dataset.userChanged = '1'; });
    (async () => { await loadMeAndStatus(); await refreshAll(); })();
</script>
</body>
</html>
""";
        return html.Replace("{IDLE_MINUTES}", safeIdleMinutes.ToString());
    }

    public static string RenderLoginPage(int idleTimeoutMinutes = 15)
    {
        int safeIdleMinutes = Math.Clamp(idleTimeoutMinutes, 1, 240);
        string html = """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>NeonCentral Pro — Sign In</title>
    <style>
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: "Inter", "Segoe UI Variable", "Segoe UI", sans-serif; }
        body {
            min-height: 100vh; display: flex; align-items: center; justify-content: center;
            background: radial-gradient(circle at 20% 18%, rgba(59, 130, 246, 0.16), transparent 44%), #09090B;
            color: #F4F4F5; padding: 20px;
        }
        .card {
            width: 100%; max-width: 410px; background: #13161D;
            border: 1px solid rgba(255, 255, 255, 0.08); box-shadow: 0 24px 60px rgba(0, 0, 0, 0.65), inset 0 1px 0 rgba(255,255,255,0.03);
            border-radius: 10px; padding: 28px;
        }
        .badge {
            display: inline-block; background: rgba(59, 130, 246, 0.12); color: #3B82F6;
            border: 1px solid rgba(59, 130, 246, 0.3); border-radius: 4px;
            font-size: 10.5px; font-weight: 600; letter-spacing: 0.06em; padding: 3px 9px; margin-bottom: 14px;
        }
        h1 { font-size: 20px; font-weight: 600; margin-bottom: 6px; letter-spacing: -0.3px; }
        p { font-size: 12px; color: #A1A1AA; line-height: 1.5; margin-bottom: 20px; }
        label { display: block; font-size: 11px; font-weight: 600; color: #A1A1AA; margin-bottom: 5px; }
        input {
            width: 100%; height: 38px; border-radius: 6px; border: 1px solid rgba(255, 255, 255, 0.08);
            background: #09090B; color: #F4F4F5; padding: 0 12px; font-size: 13px; margin-bottom: 14px; outline: none;
        }
        input:focus { border-color: #3B82F6; box-shadow: 0 0 0 2px rgba(59, 130, 246, 0.22); }
        button {
            width: 100%; height: 38px; border-radius: 6px; border: 1px solid rgba(255,255,255,0.12);
            background: #3B82F6; color: #fff; font-size: 13px; font-weight: 600; cursor: pointer;
        }
        button:hover { background: #2563EB; }
        .err { display: none; background: rgba(239,68,68,0.14); border: 1px solid rgba(239,68,68,0.35); color: #FCA5A5; border-radius: 6px; padding: 8px 10px; font-size: 12px; margin-bottom: 14px; }
        .err.show { display: block; }
        .foot { margin-top: 16px; font-size: 11px; color: #71717A; text-align: center; }
    </style>
</head>
<body>
    <form class="card" method="post" action="/panel/login">
        <div class="badge">NEONCENTRAL PRO · CONTROL PANEL</div>
        <h1>Sign in to workspace</h1>
        <p>Authenticate with <strong>Admin</strong> or your assigned Team User credentials.</p>
        <div id="errBox" class="err"></div>
        <label for="username">Username</label>
        <input id="username" name="username" type="text" value="Admin" required autocomplete="username">
        <label for="password">Password</label>
        <input id="password" name="password" type="password" required autocomplete="current-password" placeholder="Enter password">
        <button type="submit">Sign In</button>
        <div class="foot">Session auto-locks after {IDLE_MINUTES} min of inactivity</div>
    </form>
    <script>
        const params = new URLSearchParams(location.search);
        const errBox = document.getElementById('errBox');
        if (params.get('err') === 'locked') {
            errBox.innerText = 'Too many failed attempts. Please wait a moment and try again.';
            errBox.classList.add('show');
        } else if (params.get('err') === '1') {
            errBox.innerText = 'Invalid username or password, or account disabled.';
            errBox.classList.add('show');
        }
    </script>
</body>
</html>
""";
        return html.Replace("{IDLE_MINUTES}", safeIdleMinutes.ToString());
    }
}
