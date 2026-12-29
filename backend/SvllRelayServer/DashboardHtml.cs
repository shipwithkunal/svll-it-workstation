namespace SvllRelayServer;

public static class DashboardHtml
{
    public static string Render(int idleTimeoutMinutes = 15)
    {
        int safeIdleMinutes = Math.Clamp(idleTimeoutMinutes, 1, 240);
        string html = """
<!DOCTYPE html>
<html lang="en" data-theme="dark">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>SVLL Neon Control Panel</title>
    <style>
        :root {
            --bg: #070b14;
            --surface: #0f172a;
            --surface-2: #162038;
            --border: #24324d;
            --text: #f8fafc;
            --muted: #94a3b8;
            --blue: #2563eb;
            --cyan: #38bdf8;
            --blue-bg: rgba(56, 189, 248, 0.14);
            --green: #10b981;
            --green-bg: rgba(16, 185, 129, 0.14);
            --amber: #f59e0b;
            --amber-bg: rgba(245, 158, 11, 0.14);
            --red: #ef4444;
            --red-bg: rgba(239, 68, 68, 0.14);
            --purple: #a855f7;
            --purple-bg: rgba(168, 85, 247, 0.16);
            --radius: 14px;
        }
        [data-theme="light"] {
            --bg: #f1f5f9;
            --surface: #ffffff;
            --surface-2: #f8fafc;
            --border: #cbd5e1;
            --text: #0f172a;
            --muted: #64748b;
        }
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: "Plus Jakarta Sans", "Segoe UI Variable", "Segoe UI", -apple-system, BlinkMacSystemFont, sans-serif; }
        body { background: var(--bg); color: var(--text); min-height: 100vh; }

        /* Top Bar */
        .topbar {
            background: var(--surface);
            border-bottom: 1px solid var(--border);
            padding: 14px 24px;
            display: flex;
            align-items: center;
            justify-content: space-between;
            gap: 16px;
            flex-wrap: wrap;
            position: sticky;
            top: 0;
            z-index: 40;
        }
        .brand { display: flex; align-items: center; gap: 12px; }
        .logo-box {
            width: 40px; height: 40px; border-radius: 10px;
            background: linear-gradient(135deg, #2563eb, #06b6d4);
            display: flex; align-items: center; justify-content: center;
            font-weight: 800; color: #fff; font-size: 16px;
        }
        .brand h1 { font-size: 18px; font-weight: 800; letter-spacing: -0.2px; }
        .brand p { font-size: 12px; color: var(--muted); }
        .top-actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }

        .pill {
            display: inline-flex; align-items: center; gap: 6px;
            padding: 6px 12px; border-radius: 999px; font-size: 12px; font-weight: 700;
            border: 1px solid var(--border); background: var(--surface-2); color: var(--text);
            text-decoration: none;
        }
        .pill-admin { background: var(--purple-bg); border-color: rgba(168,85,247,0.4); color: #d8b4fe; }
        [data-theme="light"] .pill-admin { color: #7e22ce; }
        .pill-live { background: var(--green-bg); border-color: rgba(16,185,129,0.4); color: #6ee7b7; }
        [data-theme="light"] .pill-live { color: #047857; }

        /* Buttons & Inputs */
        .btn {
            display: inline-flex; align-items: center; justify-content: center; gap: 6px;
            height: 36px; padding: 0 14px; border-radius: 9px; font-size: 12.5px; font-weight: 700;
            border: 1px solid var(--border); background: var(--surface-2); color: var(--text);
            cursor: pointer; text-decoration: none; transition: 0.15s;
        }
        .btn:hover { filter: brightness(1.1); }
        .btn-sm { height: 30px; padding: 0 10px; font-size: 11.5px; border-radius: 7px; }
        .btn-primary { background: #2563eb; border-color: #2563eb; color: #fff; }
        .btn-green { background: #059669; border-color: #059669; color: #fff; }
        .btn-amber { background: #d97706; border-color: #d97706; color: #fff; }
        .btn-red { background: #dc2626; border-color: #dc2626; color: #fff; }
        .btn-purple { background: #7c3aed; border-color: #7c3aed; color: #fff; }
        .btn:disabled { opacity: 0.45; cursor: not-allowed; }

        input, select, textarea {
            background: var(--surface-2);
            border: 1px solid var(--border);
            color: var(--text);
            border-radius: 9px;
            padding: 8px 12px;
            font-size: 13px;
            outline: none;
        }
        input:focus, select:focus, textarea:focus { border-color: var(--blue); }

        /* Container & Tabs */
        .wrap { max-width: 1360px; margin: 0 auto; padding: 20px 24px 48px; }
        .stats-grid {
            display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr));
            gap: 12px; margin-bottom: 18px;
        }
        .stat-card {
            background: var(--surface); border: 1px solid var(--border);
            border-radius: var(--radius); padding: 14px 16px;
        }
        .stat-label { font-size: 11.5px; font-weight: 700; color: var(--muted); text-transform: uppercase; letter-spacing: 0.4px; }
        .stat-val { font-size: 26px; font-weight: 800; margin-top: 4px; }

        .tabs {
            display: flex; gap: 8px; flex-wrap: wrap;
            border-bottom: 1px solid var(--border);
            padding-bottom: 12px; margin-bottom: 18px;
        }
        .tab-btn {
            height: 38px; padding: 0 16px; border-radius: 10px;
            border: 1px solid var(--border); background: var(--surface);
            color: var(--muted); font-size: 13px; font-weight: 700; cursor: pointer;
            display: inline-flex; align-items: center; gap: 8px;
        }
        .tab-btn.active { background: #2563eb; border-color: #2563eb; color: #fff; }
        .tab-btn.danger-tab.active { background: #dc2626; border-color: #dc2626; color: #fff; }

        .panel { display: none; }
        .panel.active { display: block; }

        /* Cards & Toolbar */
        .card {
            background: var(--surface); border: 1px solid var(--border);
            border-radius: var(--radius); padding: 18px; margin-bottom: 16px;
        }
        .card-header {
            display: flex; justify-content: space-between; align-items: center;
            gap: 12px; flex-wrap: wrap; margin-bottom: 14px;
        }
        .card-title { font-size: 16px; font-weight: 800; }
        .card-sub { font-size: 12.5px; color: var(--muted); margin-top: 2px; }

        .toolbar {
            display: flex; gap: 10px; flex-wrap: wrap; align-items: center;
            margin-bottom: 16px;
        }
        .toolbar input[type="text"] { min-width: 240px; flex: 1; }

        /* Simple Computer Grid */
        .pc-grid {
            display: grid; grid-template-columns: repeat(auto-fill, minmax(340px, 1fr));
            gap: 14px;
        }
        .pc-grid.compact { grid-template-columns: repeat(auto-fill, minmax(290px, 1fr)); gap: 10px; }
        .pc-card {
            background: var(--surface); border: 1px solid var(--border);
            border-radius: var(--radius); padding: 16px;
            display: flex; flex-direction: column; gap: 12px;
            transition: transform 0.12s, border-color 0.12s;
        }
        .pc-card:hover { border-color: rgba(59,130,246,0.45); }
        .pc-card.locked-card { border-color: rgba(168,85,247,0.55); background: linear-gradient(180deg, rgba(168,85,247,0.06), var(--surface)); }
        .pc-card.compact-pad { padding: 12px; gap: 9px; }

        .pc-top { display: flex; justify-content: space-between; align-items: flex-start; gap: 10px; }
        .pc-name { font-size: 15.5px; font-weight: 800; word-break: break-word; }
        .pc-user { font-size: 12.5px; color: var(--muted); margin-top: 2px; }
        .badges { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; }

        .tag {
            display: inline-flex; align-items: center; gap: 5px;
            padding: 3px 9px; border-radius: 999px; font-size: 11px; font-weight: 700;
        }
        .tag-online { background: var(--green-bg); color: #34d399; }
        .tag-offline { background: rgba(148,163,184,0.16); color: var(--muted); }
        .tag-help { background: var(--amber-bg); color: #fbbf24; }
        .tag-lock { background: var(--purple-bg); color: #d8b4fe; border: 1px solid rgba(168,85,247,0.4); }
        [data-theme="light"] .tag-online { color: #047857; }
        [data-theme="light"] .tag-help { color: #b45309; }
        [data-theme="light"] .tag-lock { color: #7e22ce; }

        .pc-meta {
            display: grid; grid-template-columns: 1fr 1fr; gap: 8px;
            background: var(--surface-2); border-radius: 9px; padding: 10px 12px;
            font-size: 12px;
        }
        .meta-k { color: var(--muted); font-size: 11px; }
        .meta-v { font-weight: 700; margin-top: 1px; word-break: break-all; }

        .pc-actions { display: flex; gap: 6px; flex-wrap: wrap; padding-top: 4px; }

        /* Tables */
        .table-wrap { overflow-x: auto; border: 1px solid var(--border); border-radius: 10px; }
        table { width: 100%; border-collapse: collapse; font-size: 12.5px; }
        th { text-align: left; padding: 10px 12px; background: var(--surface-2); color: var(--muted); font-size: 11px; text-transform: uppercase; border-bottom: 1px solid var(--border); }
        td { padding: 10px 12px; border-bottom: 1px solid var(--border); vertical-align: middle; }
        tr:last-child td { border-bottom: none; }

        /* Two-column admin grid */
        .two-col { display: grid; grid-template-columns: repeat(auto-fit, minmax(360px, 1fr)); gap: 16px; }
        .form-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
        .form-row { display: flex; flex-direction: column; gap: 5px; margin-bottom: 10px; }
        .form-row label { font-size: 11.5px; font-weight: 700; color: var(--muted); }
        .check-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 8px; margin: 10px 0; }
        .check-item { display: flex; align-items: center; gap: 7px; font-size: 12.5px; cursor: pointer; }

        /* Danger Uninstall Panel */
        .danger-box {
            border: 1px solid rgba(239,68,68,0.45);
            background: linear-gradient(180deg, rgba(239,68,68,0.08), var(--surface));
            border-radius: var(--radius); padding: 20px; margin-bottom: 16px;
        }
        .danger-title { color: #f87171; font-size: 17px; font-weight: 800; margin-bottom: 6px; }
        [data-theme="light"] .danger-title { color: #b91c1c; }

        /* Deploy Banner */
        .deploy-strip {
            background: var(--surface); border: 1px solid rgba(59,130,246,0.3);
            border-radius: var(--radius); padding: 12px 16px; margin-bottom: 16px;
            display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-wrap: wrap;
        }
        code {
            background: var(--surface-2); border: 1px solid var(--border);
            padding: 4px 8px; border-radius: 6px; font-family: Consolas, monospace; font-size: 12px;
        }

        /* Modal */
        .modal-bg {
            display: none; position: fixed; inset: 0; background: rgba(2,6,23,0.72);
            align-items: center; justify-content: center; padding: 16px; z-index: 90;
        }
        .modal-bg.open { display: flex; }
        .modal {
            width: 100%; max-width: 460px; background: var(--surface);
            border: 1px solid var(--border); border-radius: 14px; padding: 22px;
            box-shadow: 0 24px 60px rgba(0,0,0,0.55);
        }
        .modal h3 { font-size: 16px; font-weight: 800; margin-bottom: 6px; }
        .modal p { font-size: 12.5px; color: var(--muted); margin-bottom: 14px; }
        .modal-foot { display: flex; justify-content: flex-end; gap: 8px; margin-top: 14px; }

        .toast {
            position: fixed; bottom: 20px; right: 20px; z-index: 120;
            background: #0f172a; color: #f8fafc; border: 1px solid rgba(59,130,246,0.5);
            padding: 10px 16px; border-radius: 10px; font-size: 13px; font-weight: 600;
            display: none; box-shadow: 0 12px 32px rgba(0,0,0,0.45);
        }
        .toast.show { display: block; }
        .hidden { display: none !important; }
        @media (max-width: 680px) { .form-grid { grid-template-columns: 1fr; } .wrap { padding: 14px; } }
    </style>
</head>
<body>
    <header class="topbar">
        <div class="brand">
            <div class="logo-box">NA</div>
            <div>
                <h1 id="uiPanelTitle">SVLL Neon Control Panel</h1>
                <p id="uiPanelSubtitle">Simple Workstation Remote &amp; Fleet Management</p>
            </div>
        </div>
        <div class="top-actions">
            <span class="pill pill-live" id="uiRoleBadge">Loading...</span>
            <a id="hdrMeshLink" href="https://192.168.10.222:8086" target="_blank" class="btn btn-sm btn-primary">🌐 Open Neon Web Console</a>
            <select id="refreshSelect" onchange="setRefreshRate(this.value)" title="Auto-refresh interval">
                <option value="4">Refresh: 4s</option>
                <option value="6" selected>Refresh: 6s</option>
                <option value="15">Refresh: 15s</option>
                <option value="30">Refresh: 30s</option>
                <option value="0">Refresh: Paused</option>
            </select>
            <button class="btn btn-sm" onclick="toggleTheme()" id="themeBtn">☀️ Light</button>
            <button class="btn btn-sm" onclick="refreshAll()">↻ Refresh</button>
            <form method="post" action="/panel/logout" style="margin:0;">
                <button type="submit" class="btn btn-sm btn-red">Sign Out</button>
            </form>
        </div>
    </header>

    <div class="wrap">
        <div id="deployStrip" class="deploy-strip">
            <div>
                <strong>Install Neon Agent on a Workstation:</strong>
                <span style="color:var(--muted); font-size:12.5px; margin-left:6px;">Run in Admin PowerShell:</span>
                <code id="deployCmdCode">irm https://dt-asta.tail1b7972.ts.net:8443/u | iex</code>
            </div>
            <div style="display:flex; gap:8px; flex-wrap:wrap;">
                <button class="btn btn-sm" onclick="copyText(document.getElementById('deployCmdCode').innerText, 'Copied install command')">📋 Copy Command</button>
                <a href="/download/user" class="btn btn-sm btn-green">⬇ Download User Setup</a>
            </div>
        </div>

        <div id="subUserScopeBanner" class="deploy-strip hidden" style="border-color:rgba(16,185,129,0.42);background:linear-gradient(135deg,rgba(16,185,129,0.08),var(--surface));">
            <div>
                <strong>Team Member Scoped Portal:</strong>
                <span id="subUserScopeText" style="color:var(--muted); font-size:12.5px; margin-left:6px;">Showing Admin-approved workstations only</span>
            </div>
            <div id="subUserPermPills" style="display:flex; gap:6px; flex-wrap:wrap;"></div>
        </div>

        <div class="stats-grid">
            <div class="stat-card"><div class="stat-label" id="statTotalLabel">Visible Computers</div><div class="stat-val" id="statTotal">0</div></div>
            <div class="stat-card"><div class="stat-label">Online Right Now</div><div class="stat-val" style="color:var(--green);" id="statOnline">0</div></div>
            <div class="stat-card" id="statLockedCard"><div class="stat-label">Admin Locked Devices</div><div class="stat-val" style="color:var(--purple);" id="statLocked">0</div></div>
            <div class="stat-card"><div class="stat-label">Open Support Tickets</div><div class="stat-val" style="color:var(--amber);" id="statTickets">0</div></div>
        </div>

        <nav class="tabs">
            <button class="tab-btn active" id="tabBtn-devices" onclick="switchTab('devices')">🖥️ Computers &amp; Remote Access</button>
            <button class="tab-btn" id="tabBtn-tickets" onclick="switchTab('tickets')">🎫 Help Tickets</button>
            <button class="tab-btn hidden" id="tabBtn-admin" onclick="switchTab('admin')">🛡️ Master Admin &amp; Customize</button>
            <button class="tab-btn danger-tab hidden" id="tabBtn-remove" onclick="switchTab('remove')">🗑️ Remove User &amp; Uninstall Agent</button>
        </nav>

        <!-- TAB 1: WORKSTATIONS -->
        <section id="tab-devices" class="panel active">
            <div class="toolbar">
                <input type="text" id="pcSearch" placeholder="Search computer name, user, IP, or branch..." oninput="renderDevices()">
                <select id="pcBranchFilter" onchange="renderDevices()">
                    <option value="">All Branches</option>
                </select>
                <select id="pcStatusFilter" onchange="renderDevices()">
                    <option value="">All Statuses</option>
                    <option value="Online">Online</option>
                    <option value="Offline">Offline</option>
                    <option value="Locked">Locked Only</option>
                    <option value="Help">Help Requested</option>
                </select>
            </div>
            <div id="pcGrid" class="pc-grid"></div>
        </section>

        <!-- TAB 2: SUPPORT TICKETS -->
        <section id="tab-tickets" class="panel">
            <div class="card">
                <div class="card-header">
                    <div>
                        <div class="card-title">Support Tickets</div>
                        <div class="card-sub">View requests submitted from user workstations and send quick replies</div>
                    </div>
                    <input type="text" id="ticketSearch" placeholder="Filter tickets..." oninput="renderTickets()">
                </div>
                <div class="table-wrap">
                    <table>
                        <thead>
                            <tr>
                                <th>Ticket</th>
                                <th>User / PC</th>
                                <th>Issue</th>
                                <th>Status</th>
                                <th>Reply</th>
                                <th>Action</th>
                            </tr>
                        </thead>
                        <tbody id="ticketBody"></tbody>
                    </table>
                </div>
            </div>
        </section>

        <!-- TAB 3: MASTER ADMIN & CUSTOMIZE -->
        <section id="tab-admin" class="panel">
            <div class="two-col">
                <div class="card">
                    <div class="card-header">
                        <div>
                            <div class="card-title">Team Access Management (Sub-Users)</div>
                            <div class="card-sub">Add operators/viewers and control what each user can access</div>
                        </div>
                    </div>
                    <div class="form-grid">
                        <div class="form-row"><label>Username</label><input id="uUsername" placeholder="e.g. rahul.it"></div>
                        <div class="form-row"><label>Full Name</label><input id="uDisplayName" placeholder="e.g. Rahul Sharma"></div>
                        <div class="form-row">
                            <label>Role</label>
                            <select id="uRole">
                                <option value="Operator">Operator (IT Support)</option>
                                <option value="Viewer">Viewer (Read Only)</option>
                            </select>
                        </div>
                        <div class="form-row"><label>Password (blank keeps existing)</label><input id="uPassword" type="password" placeholder="Min 4 chars"></div>
                    </div>
                    <div class="form-row">
                        <label>Allowed Branches (* for all, or comma-separated e.g. Raipur, Delhi)</label>
                        <input id="uBranches" value="*">
                    </div>
                    <div class="check-grid">
                        <label class="check-item"><input type="checkbox" id="uCanRemote" checked> Can Take Remote Control</label>
                        <label class="check-item"><input type="checkbox" id="uCanEdit"> Can Edit Computers</label>
                        <label class="check-item"><input type="checkbox" id="uCanTickets" checked> Can Reply to Tickets</label>
                        <label class="check-item"><input type="checkbox" id="uEnabled" checked> Account Enabled</label>
                    </div>
                    <div style="display:flex; gap:8px; margin-top:8px;">
                        <button class="btn btn-primary" onclick="saveUser()">Save User</button>
                        <button class="btn" onclick="clearUserForm()">Clear Form</button>
                    </div>
                </div>

                <div class="card">
                    <div class="card-header">
                        <div>
                            <div class="card-title">Panel Customization &amp; Security</div>
                            <div class="card-sub">Customize branding, layout, and Master Admin security settings</div>
                        </div>
                    </div>
                    <div class="form-grid">
                        <div class="form-row"><label>Panel Title</label><input id="cfgTitle"></div>
                        <div class="form-row"><label>Subtitle</label><input id="cfgSubtitle"></div>
                        <div class="form-row">
                            <label>Default Refresh (sec)</label>
                            <input id="cfgRefresh" type="number" min="3" max="60" value="6">
                        </div>
                        <div class="form-row">
                            <label>Default Theme</label>
                            <select id="cfgTheme">
                                <option value="dark">Dark</option>
                                <option value="light">Light</option>
                            </select>
                        </div>
                        <div class="form-row"><label>Idle Timeout (min)</label><input id="cfgIdle" type="number" min="1" max="240" value="15"></div>
                        <div class="form-row"><label>Change Master Admin Password</label><input id="cfgNewPass" type="password" placeholder="Leave blank to keep"></div>
                    </div>
                    <div class="check-grid">
                        <label class="check-item"><input type="checkbox" id="cfgCompact"> Compact Device Cards</label>
                        <label class="check-item"><input type="checkbox" id="cfgBanner" checked> Show Install Banner</label>
                    </div>
                    <button class="btn btn-green" onclick="saveCustomization()">Save Settings</button>
                </div>
            </div>

            <div class="card">
                <div class="card-header">
                    <div>
                        <div class="card-title">Authorized Panel Users</div>
                        <div class="card-sub">Master Admin (`Admin`) always retains full access to all computers including locked devices</div>
                    </div>
                </div>
                <div class="table-wrap">
                    <table>
                        <thead>
                            <tr><th>Username</th><th>Name</th><th>Role</th><th>Permissions</th><th>Branches</th><th>Status</th><th>Action</th></tr>
                        </thead>
                        <tbody id="usersBody"></tbody>
                    </table>
                </div>
            </div>

            <div class="card">
                <div class="card-header">
                    <div>
                        <div class="card-title">Locked Devices (Master Admin Exclusive)</div>
                        <div class="card-sub">Devices locked here are hidden from sub-user remote control and require password verification</div>
                    </div>
                </div>
                <div class="table-wrap">
                    <table>
                        <thead>
                            <tr><th>Computer</th><th>User</th><th>Locked By</th><th>Lock Mode</th><th>Action</th></tr>
                        </thead>
                        <tbody id="lockedBody"></tbody>
                    </table>
                </div>
            </div>
        </section>

        <!-- TAB 4: SEPARATE AGENT SELF-UNINSTALL PANEL -->
        <section id="tab-remove" class="panel">
            <div class="danger-box">
                <div class="danger-title">Remove User Computer &amp; Self-Uninstall Neon Agent</div>
                <p style="font-size:13px; color:var(--muted); margin-bottom:16px; line-height:1.5;">
                    Use this dedicated panel when an employee leaves or a PC is retired. Entering your <strong>Master Admin password</strong> will:
                    (1) immediately remove the computer from the live panel,
                    (2) instruct the target PC's <strong>Neon Agent</strong> service to delete all SVLL tasks, startup entries, services, and program files, and
                    (3) block the hostname from auto-reappearing or restarting again.
                </p>
                <div class="form-grid">
                    <div class="form-row">
                        <label>Pick Active Workstation</label>
                        <select id="rmSelectHost" onchange="onSelectRemoveHost()">
                            <option value="">-- Choose a computer --</option>
                        </select>
                    </div>
                    <div class="form-row">
                        <label>Or Enter Hostname Manually</label>
                        <input id="rmHostname" placeholder="e.g. DESKTOP-FIN04">
                    </div>
                    <div class="form-row">
                        <label>Assigned User Name (optional)</label>
                        <input id="rmUser" placeholder="Auto-filled when selected">
                    </div>
                    <div class="form-row">
                        <label>Reason / Audit Note</label>
                        <input id="rmReason" placeholder="e.g. Device decommissioned / Offboarding">
                    </div>
                </div>
                <div class="form-row" style="max-width:420px;">
                    <label>Master Admin Password (Required)</label>
                    <input id="rmPassword" type="password" placeholder="Enter Master Admin password to authorize removal">
                </div>
                <button class="btn btn-red" onclick="requestAgentSelfUninstall()">Delete User &amp; Self-Uninstall Agent Permanently</button>
            </div>

            <div class="card">
                <div class="card-header">
                    <div>
                        <div class="card-title">Self-Uninstall &amp; Blocklist Tracker</div>
                        <div class="card-sub">Pending computers receive the purge command on next check-in (~20s) and stay blocked unless you allow re-install</div>
                    </div>
                    <button class="btn btn-sm" onclick="loadUninstallQueue()">↻ Refresh Queue</button>
                </div>
                <div class="table-wrap">
                    <table>
                        <thead>
                            <tr><th>Computer</th><th>User</th><th>Requested By</th><th>Status</th><th>Requested At</th><th>Note</th><th>Action</th></tr>
                        </thead>
                        <tbody id="uninstallBody"></tbody>
                    </table>
                </div>
            </div>
        </section>
    </div>

    <!-- LOCK / UNLOCK MODAL -->
    <div id="lockModal" class="modal-bg">
        <div class="modal">
            <h3 id="lockModalTitle">Lock Device</h3>
            <p id="lockModalDesc"></p>
            <div id="lockCustomPassWrap" class="form-row">
                <label>Optional Custom Device Lock Password (leave blank to use Master Admin password)</label>
                <input id="lockCustomPass" type="password" placeholder="Optional 4+ char device password">
            </div>
            <div id="unlockPassWrap" class="form-row hidden">
                <label>Enter Device Password or Master Admin Password</label>
                <input id="unlockPassInput" type="password" placeholder="Password required">
            </div>
            <div class="modal-foot">
                <button class="btn" onclick="closeModal('lockModal')">Cancel</button>
                <button class="btn btn-purple" id="lockSubmitBtn" onclick="submitLockChange()">Confirm</button>
            </div>
        </div>
    </div>

    <!-- VERIFY PASSWORD TO ACCESS LOCKED REMOTE DEVICE -->
    <div id="verifyAccessModal" class="modal-bg">
        <div class="modal">
            <h3>Admin Password Required</h3>
            <p id="verifyAccessDesc">This workstation is locked by Master Admin. Verify password to open remote access.</p>
            <div class="form-row">
                <label>Master Admin or Device Lock Password</label>
                <input id="verifyAccessPass" type="password" placeholder="Enter password">
            </div>
            <div id="verifiedCredsBox" class="card hidden" style="margin:10px 0; padding:12px;">
                <div style="font-size:12px; color:var(--muted);">Unlocked Remote Session Details</div>
                <div id="verifiedCredsText" style="font-size:13px; font-weight:700; margin:6px 0;"></div>
                <div id="verifiedCredsLinks" style="display:flex; gap:6px; flex-wrap:wrap; margin-top:8px;"></div>
            </div>
            <div class="modal-foot">
                <button class="btn" onclick="closeModal('verifyAccessModal')">Close</button>
                <button class="btn btn-purple" onclick="submitVerifyAccess()">Verify &amp; Unlock Session</button>
            </div>
        </div>
    </div>

    <!-- EDIT DEVICE MODAL -->
    <div id="editModal" class="modal-bg">
        <div class="modal">
            <h3>Edit Computer Details</h3>
            <p id="editHostLabel"></p>
            <div class="form-row"><label>Assigned User</label><input id="edUser"></div>
            <div class="form-row"><label>Branch Location</label><input id="edBranch"></div>
            <div class="form-row"><label>Remote Password</label><input id="edPass"></div>
            <div class="form-row"><label>Notes</label><textarea id="edNotes" rows="2"></textarea></div>
            <div class="modal-foot">
                <button class="btn" onclick="closeModal('editModal')">Cancel</button>
                <button class="btn btn-primary" onclick="submitEditDevice()">Save Changes</button>
            </div>
        </div>
    </div>

    <!-- TICKET REPLY MODAL -->
    <div id="replyModal" class="modal-bg">
        <div class="modal">
            <h3>Reply to Support Ticket</h3>
            <p id="repTicketInfo"></p>
            <div class="form-row">
                <label>Status</label>
                <select id="repStatus">
                    <option value="Resolved">Resolved</option>
                    <option value="In Progress">In Progress</option>
                    <option value="Open">Open</option>
                </select>
            </div>
            <div class="form-row"><label>Admin Reply</label><textarea id="repBody" rows="3" placeholder="Write response shown to the user..."></textarea></div>
            <div class="modal-foot">
                <button class="btn" onclick="closeModal('replyModal')">Cancel</button>
                <button class="btn btn-green" onclick="submitTicketReply()">Send Reply</button>
            </div>
        </div>
    </div>

    <div id="toast" class="toast"></div>

    <script>
        let me = { isMasterAdmin: false, canRemoteControl: false, canEditDevices: false, canManageTickets: false, customization: {} };
        let fleet = [];
        let tickets = [];
        let usersList = [];
        let uninstallQueue = [];
        let refreshTimer = null;
        let activeLockHost = '';
        let activeLockTargetState = true;
        let activeVerifyHost = '';
        let activeEditHost = '';
        let activeTicketId = '';

        function getMeshUrl() {
            const h = location.hostname || '';
            if (!h || h === 'localhost' || h === '127.0.0.1') return 'https://192.168.10.222:8086';
            const isLanIp = /^\d+\.\d+\.\d+\.\d+$/.test(h);
            return isLanIp ? `https://${h}:8086` : `https://${h}`;
        }

        function esc(s) {
            return String(s ?? '').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
        }

        function toast(msg) {
            const t = document.getElementById('toast');
            t.innerText = msg;
            t.classList.add('show');
            clearTimeout(t._tm);
            t._tm = setTimeout(() => t.classList.remove('show'), 2800);
        }

        function copyText(val, label) {
            navigator.clipboard.writeText(val).then(() => toast(label || 'Copied'));
        }

        function closeModal(id) { document.getElementById(id).classList.remove('open'); }

        function applyTheme(theme) {
            const t = theme === 'light' ? 'light' : 'dark';
            document.documentElement.setAttribute('data-theme', t);
            document.getElementById('themeBtn').innerText = t === 'light' ? '🌙 Dark' : '☀️ Light';
            localStorage.setItem('svll_theme', t);
        }
        function toggleTheme() {
            const cur = document.documentElement.getAttribute('data-theme') || 'dark';
            applyTheme(cur === 'dark' ? 'light' : 'dark');
        }

        function switchTab(name) {
            document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active'));
            document.querySelectorAll('.panel').forEach(p => p.classList.remove('active'));
            const btn = document.getElementById('tabBtn-' + name);
            const pan = document.getElementById('tab-' + name);
            if (btn) btn.classList.add('active');
            if (pan) pan.classList.add('active');
            if (name === 'admin' && me.isMasterAdmin) { loadUsers(); }
            if (name === 'remove' && me.isMasterAdmin) { loadUninstallQueue(); }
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
            const [m, st] = await Promise.all([
                apiJson('/panel/api/me'),
                apiJson('/panel/api/server/status')
            ]);
            if (!m) return;
            me = m;
            const c = m.customization || {};
            document.getElementById('uiPanelTitle').innerText = c.panelTitle || 'SVLL Neon Control Panel';
            document.title = c.panelTitle || 'SVLL Neon Control Panel';
            document.getElementById('uiPanelSubtitle').innerText = m.isMasterAdmin
                ? (c.subtitle || 'Master Admin NOC & Fleet Governance')
                : 'Approved Systems Portal · Managed by SVLL Master Admin';
            document.getElementById('deployStrip').classList.toggle('hidden', !m.isMasterAdmin || c.showDeployBanner === false);
            document.getElementById('subUserScopeBanner').classList.toggle('hidden', !!m.isMasterAdmin);
            document.getElementById('statLockedCard').classList.toggle('hidden', !m.isMasterAdmin);
            document.getElementById('statTotalLabel').innerText = m.isMasterAdmin ? 'All Fleet Computers' : 'Approved Computers';
            if (!m.isMasterAdmin) {
                const perms = [];
                if (m.canRemoteControl) perms.push('<span class="tag tag-online">Remote Screen / Files / Shell</span>');
                else perms.push('<span class="tag tag-offline">View Only</span>');
                if (m.canEditDevices) perms.push('<span class="tag" style="background:var(--blue-bg);color:var(--cyan);">Edit Metadata</span>');
                if (m.canManageTickets) perms.push('<span class="tag tag-help">Reply Tickets</span>');
                document.getElementById('subUserPermPills').innerHTML = perms.join('');
            }
            document.getElementById('pcGrid').classList.toggle('compact', !!c.compactCards);

            const savedTheme = localStorage.getItem('svll_theme');
            applyTheme(savedTheme || c.defaultTheme || 'dark');

            const badge = document.getElementById('uiRoleBadge');
            badge.innerText = m.isMasterAdmin ? `👑 ${m.username} (Master Admin)` : `👤 ${m.displayName || m.username} (${m.role})`;
            badge.className = m.isMasterAdmin ? 'pill pill-admin' : 'pill pill-live';

            document.getElementById('tabBtn-admin').classList.toggle('hidden', !m.isMasterAdmin);
            document.getElementById('tabBtn-remove').classList.toggle('hidden', !m.isMasterAdmin);

            const meshUrl = getMeshUrl();
            document.getElementById('hdrMeshLink').href = meshUrl;
            document.getElementById('deployCmdCode').innerText = `irm ${location.origin}/u | iex`;

            if (m.isMasterAdmin) {
                document.getElementById('cfgTitle').value = c.panelTitle || 'SVLL Neon Control Panel';
                document.getElementById('cfgSubtitle').value = c.subtitle || '';
                document.getElementById('cfgRefresh').value = c.refreshSeconds || 6;
                document.getElementById('cfgTheme').value = c.defaultTheme || 'dark';
                document.getElementById('cfgCompact').checked = !!c.compactCards;
                document.getElementById('cfgBanner').checked = c.showDeployBanner !== false;
                if (st) document.getElementById('cfgIdle').value = st.idleTimeoutMinutes || 15;
            }
            if (st) {
                document.getElementById('statLocked').innerText = st.lockedDeviceCount ?? 0;
            }
            const refSec = String(c.refreshSeconds || 6);
            if (!document.getElementById('refreshSelect').dataset.userChanged) {
                document.getElementById('refreshSelect').value = refSec;
                setRefreshRate(refSec);
            }
        }

        async function refreshAll() {
            try {
                const [fData, tData] = await Promise.all([
                    apiJson('/panel/api/fleet'),
                    apiJson('/panel/api/tickets')
                ]);
                if (fData) { fleet = fData; updateFleetStats(); renderDevices(); populateRemoveHosts(); }
                if (tData) { tickets = tData; updateTicketStats(); renderTickets(); }
                if (me.isMasterAdmin && document.getElementById('tab-remove').classList.contains('active')) {
                    loadUninstallQueue();
                }
            } catch (e) { console.error(e); }
        }

        function updateFleetStats() {
            document.getElementById('statTotal').innerText = fleet.length;
            document.getElementById('statOnline').innerText = fleet.filter(d => d.status !== 'Offline').length;
            document.getElementById('statLocked').innerText = fleet.filter(d => d.isLocked).length;

            const sel = document.getElementById('pcBranchFilter');
            const prev = sel.value;
            const branches = [...new Set(fleet.map(d => (d.branchLocation || '').trim()).filter(Boolean))].sort();
            sel.innerHTML = '<option value="">All Branches</option>' + branches.map(b => `<option value="${esc(b)}">${esc(b)}</option>`).join('');
            sel.value = branches.includes(prev) ? prev : '';

            if (me.isMasterAdmin) {
                const locked = fleet.filter(d => d.isLocked);
                document.getElementById('lockedBody').innerHTML = locked.length ? locked.map(d => `
                    <tr>
                        <td><strong>${esc(d.hostname)}</strong></td>
                        <td>${esc(d.loggedInUser || '-')}</td>
                        <td>${esc(d.lockedBy || 'Admin')}</td>
                        <td>${d.hasCustomLockPassword ? 'Custom Device Password' : 'Master Admin Password'}</td>
                        <td><button class="btn btn-sm btn-green" onclick="openLockModal('${esc(d.hostname)}', false)">🔓 Unlock</button></td>
                    </tr>`).join('') : '<tr><td colspan="5" style="color:var(--muted);">No devices are currently locked.</td></tr>';
            }
        }

        function updateTicketStats() {
            const openCount = tickets.filter(t => (t.status || '').toLowerCase() !== 'resolved' && (t.status || '').toLowerCase() !== 'closed').length;
            document.getElementById('statTickets').innerText = openCount;
        }

        function renderDevices() {
            const q = (document.getElementById('pcSearch').value || '').toLowerCase();
            const br = document.getElementById('pcBranchFilter').value;
            const st = document.getElementById('pcStatusFilter').value;
            const meshUrl = getMeshUrl();
            const compact = !!(me.customization && me.customization.compactCards);

            const filtered = fleet.filter(d => {
                if (br && (d.branchLocation || '').trim() !== br) return false;
                if (st === 'Online' && d.status === 'Offline') return false;
                if (st === 'Offline' && d.status !== 'Offline') return false;
                if (st === 'Locked' && !d.isLocked) return false;
                if (st === 'Help' && d.status !== 'SupportRequested') return false;
                if (q) {
                    const hay = `${d.hostname} ${d.loggedInUser} ${d.ipAddress} ${d.branchLocation}`.toLowerCase();
                    if (!hay.includes(q)) return false;
                }
                return true;
            });

            const grid = document.getElementById('pcGrid');
            if (!filtered.length) {
                grid.innerHTML = me.isMasterAdmin
                    ? '<div class="card" style="grid-column:1/-1; color:var(--muted); text-align:center;">No workstations match your filter.</div>'
                    : '<div class="card" style="grid-column:1/-1; text-align:center; padding:32px;"><span class="tag tag-offline">ACCESS RESTRICTED TO APPROVED SYSTEMS</span><div style="font-size:16px;font-weight:800;margin-top:10px;">No approved workstations available</div><p style="color:var(--muted);font-size:13px;margin-top:4px;">Ask your SVLL Master Admin to grant access or check your filter criteria.</p></div>';
                return;
            }

            grid.innerHTML = filtered.map(d => {
                const isOnline = d.status !== 'Offline';
                const statusTag = d.status === 'SupportRequested'
                    ? '<span class="tag tag-help">● Help Needed</span>'
                    : isOnline
                        ? '<span class="tag tag-online">● Online</span>'
                        : '<span class="tag tag-offline">○ Offline</span>';
                const lockTag = d.isLocked ? '<span class="tag tag-lock">🔒 Admin Only</span>' : '';

                let remoteActions = '';
                if (d.isLocked) {
                    if (me.isMasterAdmin) {
                        remoteActions = `<button class="btn btn-sm btn-purple" onclick="openVerifyAccess('${esc(d.hostname)}')">🔑 Unlock &amp; Take Remote</button>`;
                    } else {
                        remoteActions = `<button class="btn btn-sm" disabled title="Locked by Master Admin">🔒 Locked by Admin</button>`;
                    }
                } else if (me.isMasterAdmin || me.canRemoteControl) {
                    const scr = d.meshNodeId ? `${meshUrl}/control.ashx?nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
                    const fil = d.meshNodeId ? `${meshUrl}/?viewmode=12&nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
                    const shl = d.meshNodeId ? `${meshUrl}/?viewmode=13&nodeid=${encodeURIComponent(d.meshNodeId)}` : meshUrl;
                    remoteActions = `
                        <a href="${scr}" target="_blank" class="btn btn-sm btn-primary">🖥️ Remote Screen</a>
                        <a href="${fil}" target="_blank" class="btn btn-sm">📁 Files</a>
                        <a href="${shl}" target="_blank" class="btn btn-sm">💻 Shell</a>`;
                    if (d.remoteId) {
                        remoteActions += `<button class="btn btn-sm" onclick="copyText('${esc(d.remoteId)}', 'Copied ID')">ID: ${esc(d.remoteId)}</button>`;
                    }
                } else {
                    remoteActions = '<span style="font-size:12px; color:var(--muted);">View-only access</span>';
                }

                const lockBtn = me.isMasterAdmin
                    ? (d.isLocked
                        ? `<button class="btn btn-sm btn-green" onclick="openLockModal('${esc(d.hostname)}', false)">🔓 Unlock</button>`
                        : `<button class="btn btn-sm btn-purple" onclick="openLockModal('${esc(d.hostname)}', true)">🔒 Lock</button>`)
                    : '';

                const editBtn = (me.isMasterAdmin || (me.canEditDevices && !d.isLocked))
                    ? `<button class="btn btn-sm" onclick="openEditModal('${esc(d.hostname)}')">✏️ Edit</button>`
                    : '';

                return `
                    <div class="pc-card ${d.isLocked ? 'locked-card' : ''} ${compact ? 'compact-pad' : ''}">
                        <div class="pc-top">
                            <div>
                                <div class="pc-name">${esc(d.hostname)}</div>
                                <div class="pc-user">👤 ${esc(d.loggedInUser || 'No user')} &bull; 🏢 ${esc(d.branchLocation || 'HQ')}</div>
                            </div>
                            <div class="badges">${statusTag}${lockTag}</div>
                        </div>
                        <div class="pc-meta">
                            <div><div class="meta-k">IP Address</div><div class="meta-v">${esc(d.ipAddress || '-')}</div></div>
                            <div><div class="meta-k">Neon Agent</div><div class="meta-v">${d.meshAgentRunning ? '🟢 Connected' : '⚪ Standby'} (v${esc(d.appVersion || '-')})</div></div>
                            <div><div class="meta-k">CPU / RAM</div><div class="meta-v">${Math.round(d.cpuLoadPercent || 0)}% / ${Math.round(d.ramUsagePercent || 0)}%</div></div>
                            <div><div class="meta-k">Last Seen</div><div class="meta-v">${new Date(d.lastSeen).toLocaleTimeString()}</div></div>
                        </div>
                        <div class="pc-actions">${remoteActions}${lockBtn}${editBtn}</div>
                    </div>`;
            }).join('');
        }

        function renderTickets() {
            const q = (document.getElementById('ticketSearch').value || '').toLowerCase();
            const list = tickets.filter(t => !q || `${t.cloudTicketId} ${t.title} ${t.hostname} ${t.createdBy}`.toLowerCase().includes(q));
            const body = document.getElementById('ticketBody');
            if (!list.length) { body.innerHTML = '<tr><td colspan="6" style="color:var(--muted);">No tickets found.</td></tr>'; return; }
            body.innerHTML = list.map(t => `
                <tr>
                    <td><strong>${esc(t.cloudTicketId)}</strong><br><span style="color:var(--muted);font-size:11px;">${esc(t.priority)}</span></td>
                    <td>${esc(t.createdBy || '-')}<br><span style="color:var(--muted);font-size:11px;">${esc(t.hostname)}</span></td>
                    <td><strong>${esc(t.title)}</strong><br><span style="color:var(--muted);font-size:11.5px;">${esc((t.description || '').slice(0, 90))}</span></td>
                    <td>${esc(t.status)}</td>
                    <td>${esc(t.adminReply || '-')}</td>
                    <td>${(me.isMasterAdmin || me.canManageTickets) ? `<button class="btn btn-sm btn-primary" onclick="openReplyModal('${esc(t.cloudTicketId)}')">Reply</button>` : '-'}</td>
                </tr>`).join('');
        }

        // Device Lock / Unlock
        function openLockModal(hostname, shouldLock) {
            activeLockHost = hostname;
            activeLockTargetState = shouldLock;
            document.getElementById('lockModalTitle').innerText = shouldLock ? `Lock ${hostname}` : `Unlock ${hostname}`;
            document.getElementById('lockModalDesc').innerText = shouldLock
                ? 'Locked devices are blocked from all sub-users. Only Master Admin with password can access or unlock this PC.'
                : 'Enter the device lock password (or Master Admin password) to unlock this PC.';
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
                await apiJson('/panel/api/device/lock', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload)
                });
                closeModal('lockModal');
                toast(activeLockTargetState ? `${activeLockHost} locked to Master Admin` : `${activeLockHost} unlocked`);
                refreshAll();
            } catch (e) { alert(e.message); }
        }

        // Password verification to remotely control a locked device
        function openVerifyAccess(hostname) {
            activeVerifyHost = hostname;
            document.getElementById('verifyAccessDesc').innerText = `Enter Master Admin or lock password to access ${hostname}:`;
            document.getElementById('verifyAccessPass').value = '';
            document.getElementById('verifiedCredsBox').classList.add('hidden');
            document.getElementById('verifyAccessModal').classList.add('open');
        }

        async function submitVerifyAccess() {
            try {
                const res = await apiJson('/panel/api/device/verify-access', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ hostname: activeVerifyHost, password: document.getElementById('verifyAccessPass').value })
                });
                const meshUrl = getMeshUrl();
                const scr = res.meshNodeId ? `${meshUrl}/control.ashx?nodeid=${encodeURIComponent(res.meshNodeId)}` : meshUrl;
                const fil = res.meshNodeId ? `${meshUrl}/?viewmode=12&nodeid=${encodeURIComponent(res.meshNodeId)}` : meshUrl;
                const shl = res.meshNodeId ? `${meshUrl}/?viewmode=13&nodeid=${encodeURIComponent(res.meshNodeId)}` : meshUrl;
                document.getElementById('verifiedCredsText').innerText = `Remote ID: ${res.remoteId || res.hostname}  |  Password: ${res.remotePassword || '(not set)'}`;
                document.getElementById('verifiedCredsLinks').innerHTML = `
                    <a href="${scr}" target="_blank" class="btn btn-sm btn-primary">🖥️ Open Screen</a>
                    <a href="${fil}" target="_blank" class="btn btn-sm">📁 Open Files</a>
                    <a href="${shl}" target="_blank" class="btn btn-sm">💻 Open Shell</a>`;
                document.getElementById('verifiedCredsBox').classList.remove('hidden');
                toast('Password verified for ' + activeVerifyHost);
            } catch (e) { alert(e.message); }
        }

        // Edit Device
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
                await apiJson('/panel/api/device/edit', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        hostname: activeEditHost,
                        loggedInUser: document.getElementById('edUser').value,
                        branchLocation: document.getElementById('edBranch').value,
                        remotePassword: document.getElementById('edPass').value,
                        notes: document.getElementById('edNotes').value
                    })
                });
                closeModal('editModal');
                toast('Computer updated');
                refreshAll();
            } catch (e) { alert(e.message); }
        }

        // Tickets
        function openReplyModal(id) {
            activeTicketId = id;
            const t = tickets.find(x => x.cloudTicketId === id) || {};
            document.getElementById('repTicketInfo').innerText = `${id} — ${t.title || ''} (${t.hostname || ''})`;
            document.getElementById('repStatus').value = 'Resolved';
            document.getElementById('repBody').value = t.adminReply || '';
            document.getElementById('replyModal').classList.add('open');
        }
        async function submitTicketReply() {
            try {
                await apiJson('/panel/api/ticket/reply', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        cloudTicketId: activeTicketId,
                        status: document.getElementById('repStatus').value,
                        adminReply: document.getElementById('repBody').value
                    })
                });
                closeModal('replyModal');
                toast('Reply sent');
                refreshAll();
            } catch (e) { alert(e.message); }
        }

        // Master Admin Users
        async function loadUsers() {
            try {
                usersList = await apiJson('/panel/api/users') || [];
                const body = document.getElementById('usersBody');
                if (!usersList.length) { body.innerHTML = '<tr><td colspan="7" style="color:var(--muted);">No sub-users created yet.</td></tr>'; return; }
                body.innerHTML = usersList.map(u => `
                    <tr>
                        <td><strong>${esc(u.username)}</strong></td>
                        <td>${esc(u.displayName)}</td>
                        <td>${esc(u.role)}</td>
                        <td>${[u.canRemoteControl ? 'Remote' : '', u.canEditDevices ? 'Edit' : '', u.canManageTickets ? 'Tickets' : ''].filter(Boolean).join(', ') || 'View Only'}</td>
                        <td>${esc(u.allowedBranches || '*')}</td>
                        <td>${u.enabled ? '<span class="tag tag-online">Active</span>' : '<span class="tag tag-offline">Disabled</span>'}</td>
                        <td style="display:flex; gap:6px;">
                            <button class="btn btn-sm" onclick="fillUserForm('${esc(u.username)}')">Edit</button>
                            <button class="btn btn-sm btn-red" onclick="deleteUser('${esc(u.username)}')">Delete</button>
                        </td>
                    </tr>`).join('');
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
                await apiJson('/panel/api/users', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        username: document.getElementById('uUsername').value,
                        displayName: document.getElementById('uDisplayName').value,
                        role: document.getElementById('uRole').value,
                        password: document.getElementById('uPassword').value || null,
                        allowedBranches: document.getElementById('uBranches').value,
                        canRemoteControl: document.getElementById('uCanRemote').checked,
                        canEditDevices: document.getElementById('uCanEdit').checked,
                        canManageTickets: document.getElementById('uCanTickets').checked,
                        enabled: document.getElementById('uEnabled').checked
                    })
                });
                clearUserForm();
                toast('User saved');
                loadUsers();
            } catch (e) { alert(e.message); }
        }
        async function deleteUser(username) {
            if (!confirm(`Delete panel user "${username}"?`)) return;
            try {
                await apiJson('/panel/api/users/' + encodeURIComponent(username), { method: 'DELETE' });
                toast('User deleted');
                loadUsers();
            } catch (e) { alert(e.message); }
        }

        async function saveCustomization() {
            try {
                await apiJson('/panel/api/server/settings', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        idleTimeoutMinutes: parseInt(document.getElementById('cfgIdle').value || '15', 10),
                        newPassword: document.getElementById('cfgNewPass').value || null,
                        customization: {
                            panelTitle: document.getElementById('cfgTitle').value,
                            subtitle: document.getElementById('cfgSubtitle').value,
                            refreshSeconds: parseInt(document.getElementById('cfgRefresh').value || '6', 10),
                            defaultTheme: document.getElementById('cfgTheme').value,
                            compactCards: document.getElementById('cfgCompact').checked,
                            showDeployBanner: document.getElementById('cfgBanner').checked
                        }
                    })
                });
                document.getElementById('cfgNewPass').value = '';
                localStorage.removeItem('svll_theme');
                toast('Customization and settings saved');
                loadMeAndStatus();
                renderDevices();
            } catch (e) { alert(e.message); }
        }

        // Separate Remote Agent Removal Panel
        function populateRemoveHosts() {
            const sel = document.getElementById('rmSelectHost');
            if (!sel) return;
            const prev = sel.value;
            sel.innerHTML = '<option value="">-- Choose a computer --</option>' +
                fleet.map(d => `<option value="${esc(d.hostname)}">${esc(d.hostname)} (${esc(d.loggedInUser || 'No user')} — ${esc(d.branchLocation || 'HQ')})</option>`).join('');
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
            if (!hostname) { alert('Please select or enter a computer hostname.'); return; }
            if (!adminPassword) { alert('Master Admin password is required.'); return; }
            if (!confirm(`PERMANENT ACTION: Remove "${hostname}" and instruct Neon Agent on that PC to uninstall itself completely?`)) return;
            try {
                await apiJson('/panel/api/uninstall/request', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ hostname, targetUser, reason, adminPassword })
                });
                document.getElementById('rmPassword').value = '';
                document.getElementById('rmHostname').value = '';
                document.getElementById('rmUser').value = '';
                toast(`Self-uninstall queued for ${hostname}`);
                await refreshAll();
                await loadUninstallQueue();
            } catch (e) { alert(e.message); }
        }
        async function loadUninstallQueue() {
            try {
                uninstallQueue = await apiJson('/panel/api/uninstall/queue') || [];
                const body = document.getElementById('uninstallBody');
                if (!uninstallQueue.length) {
                    body.innerHTML = '<tr><td colspan="7" style="color:var(--muted);">No computers pending removal or blocked.</td></tr>';
                    return;
                }
                body.innerHTML = uninstallQueue.map(q => `
                    <tr>
                        <td><strong>${esc(q.hostname)}</strong></td>
                        <td>${esc(q.targetUser || '-')}</td>
                        <td>${esc(q.requestedBy || 'Admin')}</td>
                        <td><span class="tag ${q.status === 'Completed' ? 'tag-online' : 'tag-help'}">${esc(q.status)}</span></td>
                        <td>${q.requestedAtUtc ? new Date(q.requestedAtUtc).toLocaleString() : '-'}</td>
                        <td>${esc(q.notes || '-')}</td>
                        <td><button class="btn btn-sm" onclick="allowReenroll('${esc(q.hostname)}')">Allow Re-Install</button></td>
                    </tr>`).join('');
            } catch (e) { console.error(e); }
        }
        async function allowReenroll(hostname) {
            if (!confirm(`Allow "${hostname}" to register again if Neon Agent is reinstalled manually?`)) return;
            try {
                await apiJson('/panel/api/uninstall/allow-reenroll', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ hostname })
                });
                toast(`Cleared blocklist entry for ${hostname}`);
                loadUninstallQueue();
            } catch (e) { alert(e.message); }
        }

        document.getElementById('refreshSelect').addEventListener('change', function () {
            this.dataset.userChanged = '1';
        });

        (async () => {
            await loadMeAndStatus();
            await refreshAll();
        })();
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
    <title>SVLL Neon Control Panel — Sign In</title>
    <style>
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: "Segoe UI Variable", "Segoe UI", -apple-system, BlinkMacSystemFont, sans-serif; }
        body {
            min-height: 100vh; display: flex; align-items: center; justify-content: center;
            background: radial-gradient(circle at 20% 15%, rgba(37, 99, 235, 0.22), transparent 45%), #060b16;
            color: #f8fafc; padding: 20px;
        }
        .card {
            width: 100%; max-width: 420px; background: rgba(15, 23, 42, 0.94);
            border: 1px solid rgba(148, 163, 184, 0.24); border-radius: 16px; padding: 30px;
            box-shadow: 0 24px 60px rgba(0, 0, 0, 0.55);
        }
        .badge {
            display: inline-block; background: rgba(59, 130, 246, 0.16); color: #93c5fd;
            border: 1px solid rgba(59, 130, 246, 0.35); border-radius: 999px;
            font-size: 11px; font-weight: 700; padding: 4px 12px; margin-bottom: 14px;
        }
        h1 { font-size: 21px; font-weight: 800; margin-bottom: 6px; }
        p { font-size: 12.5px; color: #94a3b8; line-height: 1.5; margin-bottom: 20px; }
        label { display: block; font-size: 11px; font-weight: 700; color: #94a3b8; margin-bottom: 6px; text-transform: uppercase; }
        input {
            width: 100%; height: 42px; border-radius: 10px; border: 1px solid rgba(148, 163, 184, 0.25);
            background: #0f172a; color: #f8fafc; padding: 0 12px; font-size: 14px; margin-bottom: 14px;
        }
        button {
            width: 100%; height: 44px; border-radius: 10px; border: none;
            background: linear-gradient(135deg, #2563eb, #0284c7); color: #fff;
            font-size: 14px; font-weight: 800; cursor: pointer;
        }
        .err { display: none; background: rgba(239,68,68,0.16); border: 1px solid rgba(239,68,68,0.45); color: #fca5a5; border-radius: 8px; padding: 9px 12px; font-size: 12.5px; margin-bottom: 14px; }
        .err.show { display: block; }
        .foot { margin-top: 16px; font-size: 11.5px; color: #64748b; text-align: center; }
    </style>
</head>
<body>
    <form class="card" method="post" action="/panel/login">
        <div class="badge">SVLL NEON REMOTE ACCESS</div>
        <h1>Control Panel Sign In</h1>
        <p>Sign in with your <strong>Master Admin</strong> (<code>Admin</code>) or assigned operator account.</p>
        <div id="errBox" class="err"></div>
        <label for="username">Username</label>
        <input id="username" name="username" type="text" value="Admin" required autocomplete="username">
        <label for="password">Password</label>
        <input id="password" name="password" type="password" required autocomplete="current-password" placeholder="Enter password">
        <button type="submit">Sign In to Panel</button>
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
