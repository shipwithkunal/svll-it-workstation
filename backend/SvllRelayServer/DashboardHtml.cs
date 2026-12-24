namespace SvllRelayServer;

public static class DashboardHtml
{
    public static string Render(int idleTimeoutMinutes = 15)
    {
        int safeIdleMinutes = Math.Clamp(idleTimeoutMinutes, 1, 240);
        string html = """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>SVLL IT Fleet &amp; MeshCentral Command Center</title>
    <style>
        :root {
            --bg-base: #060b16;
            --bg-header: #0b1326;
            --bg-card: #0f172a;
            --bg-card-hover: #16223b;
            --bg-input: #080f1d;
            --border: rgba(148, 163, 184, 0.16);
            --border-highlight: rgba(96, 165, 250, 0.42);
            --text-main: #f8fafc;
            --text-muted: #94a3b8;
            --svll-blue: #2563eb;
            --svll-blue-glow: rgba(37, 99, 235, 0.35);
            --accent-cyan: #38bdf8;
            --status-green: #10b981;
            --status-green-glow: rgba(16, 185, 129, 0.25);
            --status-red: #ef4444;
            --status-amber: #f59e0b;
            --mesh-purple: #8b5cf6;
        }
        * { box-sizing: border-box; margin: 0; padding: 0; }
        body {
            font-family: "Segoe UI Variable", "Segoe UI", -apple-system, BlinkMacSystemFont, Roboto, Helvetica, Arial, sans-serif;
            background: radial-gradient(circle at 18% 0%, rgba(37, 99, 235, 0.12), transparent 42%), var(--bg-base);
            color: var(--text-main);
            min-height: 100vh;
            padding: 24px;
            overflow-x: hidden;
            -webkit-font-smoothing: antialiased;
        }
        a { text-decoration: none; color: inherit; }
        ::-webkit-scrollbar { width: 8px; height: 8px; }
        ::-webkit-scrollbar-track { background: transparent; }
        ::-webkit-scrollbar-thumb { background: rgba(148, 163, 184, 0.3); border-radius: 999px; }
        ::-webkit-scrollbar-thumb:hover { background: rgba(148, 163, 184, 0.5); }

        .page-wrap {
            max-width: 1580px;
            margin: 0 auto;
        }

        /* Header */
        .header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            padding-bottom: 18px;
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
            background: linear-gradient(135deg, #2563eb, #0284c7);
            color: white;
            font-weight: 800;
            font-size: 14px;
            padding: 9px 16px;
            border-radius: 12px;
            letter-spacing: 0.8px;
            box-shadow: 0 6px 18px var(--svll-blue-glow);
        }
        .brand-title h1 {
            font-size: 21px;
            font-weight: 800;
            letter-spacing: -0.4px;
            display: flex;
            align-items: center;
            gap: 10px;
            flex-wrap: wrap;
        }
        .ver-pill {
            font-size: 12px;
            font-weight: 700;
            background: rgba(56, 189, 248, 0.12);
            color: #38bdf8;
            padding: 3px 10px;
            border-radius: 999px;
            border: 1px solid rgba(56, 189, 248, 0.32);
        }
        .brand-title p {
            font-size: 12.5px;
            color: var(--text-muted);
            margin-top: 3px;
        }
        .header-meta {
            display: flex;
            align-items: center;
            gap: 10px;
            flex-wrap: wrap;
        }
        .live-pill {
            display: inline-flex;
            align-items: center;
            gap: 8px;
            background: rgba(16, 185, 129, 0.12);
            color: #34d399;
            padding: 6px 13px;
            border-radius: 999px;
            font-size: 12px;
            font-weight: 700;
            border: 1px solid rgba(16, 185, 129, 0.3);
        }
        .mesh-pill {
            display: inline-flex;
            align-items: center;
            gap: 8px;
            background: rgba(139, 92, 246, 0.14);
            color: #c4b5fd;
            padding: 6px 13px;
            border-radius: 999px;
            font-size: 12px;
            font-weight: 700;
            border: 1px solid rgba(139, 92, 246, 0.35);
            transition: background 0.15s ease;
        }
        .mesh-pill:hover {
            background: rgba(139, 92, 246, 0.25);
        }
        .btn-lock {
            background: rgba(239, 68, 68, 0.14);
            color: #fca5a5;
            border: 1px solid rgba(239, 68, 68, 0.35);
            border-radius: 999px;
            padding: 6px 14px;
            font-size: 12px;
            font-weight: 700;
            cursor: pointer;
            transition: all 0.15s ease;
        }
        .btn-lock:hover {
            background: rgba(239, 68, 68, 0.26);
            color: #ffffff;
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
            background: linear-gradient(135deg, rgba(16, 185, 129, 0.12), rgba(6, 182, 212, 0.09), rgba(139, 92, 246, 0.13));
            border: 1px solid rgba(16, 185, 129, 0.36);
            border-radius: 16px;
            padding: 20px 24px;
            margin-bottom: 20px;
            display: flex;
            justify-content: space-between;
            align-items: center;
            flex-wrap: wrap;
            gap: 18px;
            box-shadow: 0 8px 28px rgba(0, 0, 0, 0.32);
            backdrop-filter: blur(8px);
        }
        .mesh-hero-info h3 {
            font-size: 16px;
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
            line-height: 1.55;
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
            padding: 10px 18px;
            border-radius: 10px;
            font-weight: 800;
            font-size: 13px;
            display: inline-flex;
            align-items: center;
            gap: 8px;
            box-shadow: 0 6px 18px rgba(16, 185, 129, 0.32);
            transition: all 0.18s ease;
        }
        .btn-mesh-primary:hover {
            transform: translateY(-1px);
            box-shadow: 0 8px 22px rgba(16, 185, 129, 0.48);
        }
        .btn-mesh-secondary {
            background: rgba(15, 23, 42, 0.85);
            color: #38bdf8;
            border: 1px solid rgba(148, 163, 184, 0.25);
            padding: 10px 15px;
            border-radius: 10px;
            font-size: 12.5px;
            font-weight: 700;
            display: inline-flex;
            align-items: center;
            gap: 6px;
            transition: all 0.18s ease;
        }
        .btn-mesh-secondary:hover {
            background: var(--svll-blue);
            color: white;
            border-color: var(--svll-blue);
        }

        /* Quick Install Cards */
        .install-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(420px, 1fr));
            gap: 16px;
            margin-bottom: 22px;
        }
        .install-box {
            background: linear-gradient(135deg, rgba(37, 99, 235, 0.1), rgba(15, 23, 42, 0.92));
            border: 1px solid rgba(59, 130, 246, 0.32);
            border-radius: 16px;
            padding: 18px 20px;
            display: flex;
            flex-direction: column;
            gap: 12px;
            box-shadow: 0 6px 20px rgba(0, 0, 0, 0.25);
        }
        .install-box.admin-theme {
            background: linear-gradient(135deg, rgba(139, 92, 246, 0.11), rgba(15, 23, 42, 0.92));
            border-color: rgba(139, 92, 246, 0.36);
        }
        .install-header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            flex-wrap: wrap;
            gap: 10px;
        }
        .install-header h3 {
            font-size: 14.5px;
            font-weight: 700;
            color: #60a5fa;
            display: flex;
            align-items: center;
            gap: 8px;
            flex-wrap: wrap;
        }
        .install-box.admin-theme .install-header h3 {
            color: #c4b5fd;
        }
        .install-header p {
            font-size: 12px;
            color: var(--text-muted);
            margin-top: 3px;
        }
        .snippet-label {
            font-size: 11px;
            color: var(--text-muted);
            font-weight: 700;
            text-transform: uppercase;
            letter-spacing: 0.4px;
        }
        .code-snippet {
            display: flex;
            align-items: center;
            background: var(--bg-input);
            border: 1px solid var(--border);
            border-radius: 10px;
            padding: 9px 12px;
            font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
            font-size: 12.5px;
            color: #38bdf8;
            gap: 12px;
            justify-content: space-between;
            word-break: break-all;
        }
        .copy-btn {
            background: #16223b;
            color: var(--text-main);
            border: 1px solid rgba(148, 163, 184, 0.25);
            padding: 5px 12px;
            border-radius: 7px;
            cursor: pointer;
            font-size: 11.5px;
            font-weight: 700;
            white-space: nowrap;
            transition: all 0.15s ease;
        }
        .copy-btn:hover {
            background: var(--svll-blue);
            border-color: var(--svll-blue);
            color: white;
        }

        /* Stats Grid */
        .stats-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
            gap: 14px;
            margin-bottom: 24px;
        }
        .stat-card {
            background: var(--bg-card);
            border: 1px solid var(--border);
            border-radius: 14px;
            padding: 16px 20px;
            display: flex;
            flex-direction: column;
            gap: 6px;
            transition: transform 0.18s ease, border-color 0.18s ease, box-shadow 0.18s ease;
        }
        .stat-card:hover {
            border-color: var(--border-highlight);
            transform: translateY(-2px);
            box-shadow: 0 8px 22px rgba(0, 0, 0, 0.28);
        }
        .stat-label {
            font-size: 11.5px;
            color: var(--text-muted);
            text-transform: uppercase;
            letter-spacing: 0.7px;
            font-weight: 700;
            display: flex;
            align-items: center;
            gap: 6px;
        }
        .stat-value {
            font-size: 28px;
            font-weight: 800;
            color: var(--text-main);
            font-variant-numeric: tabular-nums;
        }

        /* Filter Controls */
        .section-header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 12px;
            flex-wrap: wrap;
            gap: 12px;
        }
        .section-title {
            font-size: 17px;
            font-weight: 800;
            display: flex;
            align-items: center;
            gap: 10px;
            flex-wrap: wrap;
        }
        .controls-row {
            display: flex;
            align-items: center;
            gap: 8px;
            flex-wrap: wrap;
        }
        .tab-btn {
            background: var(--bg-card);
            border: 1px solid var(--border);
            color: var(--text-muted);
            padding: 7px 14px;
            border-radius: 10px;
            font-size: 12.5px;
            font-weight: 600;
            cursor: pointer;
            transition: all 0.15s ease;
        }
        .tab-btn:hover {
            background: var(--bg-card-hover);
            color: var(--text-main);
            border-color: rgba(148, 163, 184, 0.35);
        }
        .tab-btn.active {
            background: rgba(37, 99, 235, 0.18);
            border-color: var(--svll-blue);
            color: #93c5fd;
        }
        .filter-input {
            background: var(--bg-input);
            border: 1px solid var(--border);
            color: var(--text-main);
            padding: 8px 14px;
            border-radius: 10px;
            font-size: 13px;
            width: 280px;
            max-width: 100%;
            outline: none;
            transition: border-color 0.15s ease, box-shadow 0.15s ease;
        }
        .filter-input:focus {
            border-color: var(--svll-blue);
            box-shadow: 0 0 0 3px var(--svll-blue-glow);
        }

        /* Table */
        .table-wrap {
            background: var(--bg-card);
            border: 1px solid var(--border);
            border-radius: 16px;
            overflow-x: auto;
            margin-bottom: 28px;
            box-shadow: 0 8px 24px rgba(0, 0, 0, 0.28);
        }
        table {
            width: 100%;
            border-collapse: collapse;
            font-size: 13px;
            text-align: left;
        }
        th {
            background: var(--bg-header);
            padding: 13px 16px;
            color: var(--text-muted);
            font-weight: 700;
            font-size: 11px;
            text-transform: uppercase;
            letter-spacing: 0.65px;
            border-bottom: 1px solid var(--border);
            white-space: nowrap;
        }
        td {
            padding: 13px 16px;
            border-bottom: 1px solid var(--border);
            vertical-align: middle;
        }
        tr:last-child td { border-bottom: none; }
        tbody tr:hover td { background: var(--bg-card-hover); }

        /* Badges */
        .badge {
            display: inline-flex;
            align-items: center;
            gap: 5px;
            padding: 4px 10px;
            border-radius: 999px;
            font-size: 11.5px;
            font-weight: 700;
            white-space: nowrap;
        }
        .badge-online { background: rgba(16, 185, 129, 0.15); color: #34d399; border: 1px solid rgba(16, 185, 129, 0.32); }
        .badge-offline { background: rgba(148, 163, 184, 0.12); color: #94a3b8; border: 1px solid rgba(148, 163, 184, 0.25); }
        .badge-alert { background: rgba(245, 158, 11, 0.16); color: #fbbf24; border: 1px solid rgba(245, 158, 11, 0.38); }
        .badge-mesh { background: rgba(139, 92, 246, 0.15); color: #c4b5fd; border: 1px solid rgba(139, 92, 246, 0.32); }

        /* Progress Mini */
        .vitals-box {
            display: flex;
            flex-direction: column;
            gap: 5px;
            min-width: 145px;
        }
        .vital-line {
            display: flex;
            align-items: center;
            justify-content: space-between;
            gap: 6px;
            font-size: 11.5px;
            color: var(--text-muted);
            font-variant-numeric: tabular-nums;
        }
        .progress-mini {
            width: 72px;
            height: 6px;
            background: rgba(148, 163, 184, 0.16);
            border-radius: 999px;
            overflow: hidden;
            display: inline-block;
        }
        .progress-bar {
            height: 100%;
            border-radius: 999px;
        }

        /* Action Buttons */
        .action-cell {
            display: flex;
            align-items: center;
            gap: 6px;
            flex-wrap: wrap;
            min-width: 260px;
        }
        .btn-act {
            padding: 6px 11px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: 700;
            border: 1px solid transparent;
            cursor: pointer;
            display: inline-flex;
            align-items: center;
            gap: 4px;
            transition: all 0.15s ease;
            white-space: nowrap;
        }
        .btn-mesh-screen {
            background: rgba(16, 185, 129, 0.16);
            color: #34d399;
            border-color: rgba(16, 185, 129, 0.36);
        }
        .btn-mesh-screen:hover {
            background: #10b981;
            color: #022c22;
        }
        .btn-mesh-files {
            background: rgba(6, 182, 212, 0.14);
            color: #38bdf8;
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
            background: rgba(30, 41, 59, 0.9);
            color: #cbd5e1;
            border-color: rgba(148, 163, 184, 0.25);
        }
        .btn-edit:hover {
            background: #2563eb;
            color: white;
            border-color: #2563eb;
        }
        .btn-del {
            background: rgba(239, 68, 68, 0.12);
            color: #fca5a5;
            border-color: rgba(239, 68, 68, 0.32);
        }
        .btn-del:hover {
            background: #ef4444;
            color: white;
        }

        /* Modals */
        .modal-overlay {
            position: fixed;
            inset: 0;
            background: rgba(3, 7, 18, 0.78);
            display: none;
            justify-content: center;
            align-items: center;
            z-index: 1000;
            backdrop-filter: blur(6px);
        }
        .modal {
            background: var(--bg-card);
            border: 1px solid var(--border-highlight);
            border-radius: 16px;
            width: 520px;
            max-width: 92%;
            padding: 24px;
            box-shadow: 0 28px 60px rgba(0, 0, 0, 0.65);
            display: flex;
            flex-direction: column;
            gap: 15px;
        }
        .modal h2 {
            font-size: 18px;
            font-weight: 800;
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
            font-size: 11.5px;
            font-weight: 700;
            color: var(--text-muted);
            text-transform: uppercase;
            letter-spacing: 0.5px;
        }
        .form-group input, .form-group textarea {
            background: var(--bg-input);
            border: 1px solid var(--border);
            color: var(--text-main);
            padding: 10px 12px;
            border-radius: 10px;
            font-size: 13px;
            outline: none;
            transition: border-color 0.15s ease, box-shadow 0.15s ease;
        }
        .form-group input:focus, .form-group textarea:focus {
            border-color: var(--svll-blue);
            box-shadow: 0 0 0 3px var(--svll-blue-glow);
        }
        .form-group textarea {
            min-height: 92px;
            resize: vertical;
        }
        .modal-actions {
            display: flex;
            justify-content: flex-end;
            gap: 10px;
            margin-top: 6px;
        }
        .btn-cancel {
            background: #16223b;
            color: var(--text-muted);
            border: 1px solid rgba(148, 163, 184, 0.25);
            padding: 9px 18px;
            border-radius: 10px;
            cursor: pointer;
            font-weight: 600;
            font-size: 13px;
        }
        .btn-submit {
            background: linear-gradient(135deg, #2563eb, #1d4ed8);
            color: white;
            border: none;
            padding: 9px 20px;
            border-radius: 10px;
            font-weight: 700;
            font-size: 13px;
            cursor: pointer;
            box-shadow: 0 4px 14px var(--svll-blue-glow);
        }
        .btn-submit-danger {
            background: var(--status-red);
            color: white;
            border: none;
            padding: 9px 20px;
            border-radius: 10px;
            font-weight: 700;
            font-size: 13px;
            cursor: pointer;
        }

        /* Non-blocking Toast */
        .toast {
            position: fixed;
            bottom: 24px;
            right: 24px;
            z-index: 2000;
            background: #10b981;
            color: #022c22;
            font-weight: 800;
            font-size: 12.5px;
            padding: 10px 18px;
            border-radius: 12px;
            box-shadow: 0 14px 30px rgba(0, 0, 0, 0.45);
            opacity: 0;
            transform: translateY(8px);
            pointer-events: none;
            transition: opacity 0.2s ease, transform 0.2s ease;
        }
        .toast.show {
            opacity: 1;
            transform: translateY(0);
        }

        .btn-theme {
            background: rgba(15, 23, 42, 0.85);
            color: var(--text-main);
            border: 1px solid var(--border);
            border-radius: 999px;
            padding: 6px 13px;
            font-size: 12px;
            font-weight: 700;
            cursor: pointer;
            transition: all 0.15s ease;
        }
        .btn-theme:hover {
            border-color: var(--svll-blue);
        }

        /* Clean Light Mode Theme */
        body.light-theme {
            --bg-base: #f1f5f9;
            --bg-header: #e2e8f0;
            --bg-card: #ffffff;
            --bg-card-hover: #f8fafc;
            --bg-input: #f8fafc;
            --border: rgba(15, 23, 42, 0.12);
            --border-highlight: rgba(37, 99, 235, 0.4);
            --text-main: #0f172a;
            --text-muted: #475569;
            background: #f1f5f9;
        }
        body.light-theme .btn-theme,
        body.light-theme .btn-mesh-secondary,
        body.light-theme .btn-edit,
        body.light-theme .btn-cancel,
        body.light-theme .copy-btn {
            background: #ffffff;
            color: #0f172a;
            border-color: rgba(15, 23, 42, 0.16);
        }
        body.light-theme .btn-mesh-secondary:hover,
        body.light-theme .btn-edit:hover,
        body.light-theme .copy-btn:hover {
            background: #2563eb;
            color: #ffffff;
            border-color: #2563eb;
        }
        body.light-theme .install-box {
            background: linear-gradient(135deg, rgba(37, 99, 235, 0.06), #ffffff);
        }
        body.light-theme .install-box.admin-theme {
            background: linear-gradient(135deg, rgba(139, 92, 246, 0.07), #ffffff);
        }
        body.light-theme .mesh-hero {
            background: linear-gradient(135deg, rgba(16, 185, 129, 0.1), rgba(6, 182, 212, 0.08), #ffffff);
        }
        body.light-theme .mesh-hero-info p {
            color: #334155;
        }
        body.light-theme .code-snippet {
            color: #0369a1;
        }
        body.light-theme #fleetTableBody strong {
            color: #0f172a !important;
        }
        body.light-theme .badge-online,
        body.light-theme .live-pill,
        body.light-theme .btn-mesh-screen { color: #047857; }
        body.light-theme .badge-mesh,
        body.light-theme .mesh-pill,
        body.light-theme .btn-mesh-term { color: #6d28d9; }
        body.light-theme .badge-alert { color: #b45309; }
        body.light-theme .ver-pill,
        body.light-theme .btn-mesh-files { color: #0369a1; }
        body.light-theme .btn-lock { color: #dc2626; }
        body.light-theme #editHostname { background: #e2e8f0 !important; color: #334155 !important; }

        @media (max-width: 640px) {
            body { padding: 14px; }
            .install-grid { grid-template-columns: 1fr; }
        }
    </style>
</head>
<body>
<div class="page-wrap">
    <!-- Header -->
    <div class="header">
        <div class="brand">
            <div class="brand-badge">SVLL IT</div>
            <div class="brand-title">
                <h1>
                    Fleet Relay &amp; NEON Agent Command Center
                    <span id="relayVerBadge" class="ver-pill">v1.6.3</span>
                </h1>
                <p>Enterprise Fleet Control, Zero-Touch Unattended Remote Desktop, Files &amp; Telemetry Relay</p>
            </div>
        </div>
        <div class="header-meta">
            <div class="live-pill">
                <div class="pulse"></div>
                <span id="relayLiveText">RELAY :5000 ONLINE</span>
            </div>
            <a id="hdrMeshLink" href="https://192.168.10.222:8086" target="_blank" class="mesh-pill">
                <div class="pulse-purple"></div>
                <span id="hdrMeshLabel">MESHCENTRAL :8086 SSL</span>
            </a>
            <div id="clock" style="font-size: 12px; color: var(--text-muted); font-family: ui-monospace, monospace;"></div>
            <button id="btnAutoRefresh" onclick="toggleAutoRefresh()" class="btn-theme" title="Pause or resume 4s auto-refresh">⏸️ Live 4s</button>
            <button id="btnRelayTheme" onclick="toggleRelayTheme()" class="btn-theme" title="Switch Dark or Light theme">☀️ Light</button>
            <button onclick="lockDashboard()" class="btn-lock">🔒 Lock Panel</button>
        </div>
    </div>

    <!-- MeshCentral Hero Banner -->
    <div class="mesh-hero">
        <div class="mesh-hero-info">
            <h3>🌐 MeshCentral HTML5 Zero-Touch Remote Desktop &amp; Fleet Management</h3>
            <p>
                Complete in-browser remote desktop, 2-way file manager &amp; terminal under SYSTEM session with zero viewer software needed.<br>
                Web Console: <a id="heroMeshTextLink" href="https://192.168.10.222:8086" target="_blank" style="color:#38bdf8; font-weight:700;">https://192.168.10.222:8086</a> &bull; Protected by IT Administrator Login (Public signup disabled)
            </p>
        </div>
        <div class="mesh-hero-actions">
            <a id="heroMeshPrimaryBtn" href="https://192.168.10.222:8086" target="_blank" class="btn-mesh-primary">
                🚀 Launch MeshCentral Web Console
            </a>
            <a id="heroMeshFilesBtn" href="https://192.168.10.222:8086" target="_blank" class="btn-mesh-secondary">
                📁 Fleet Files
            </a>
            <a id="heroMeshShellBtn" href="https://192.168.10.222:8086" target="_blank" class="btn-mesh-secondary">
                💻 Remote Shell
            </a>
            <a href="/download/meshagent" class="btn-mesh-secondary">
                📥 Standalone MeshAgent (.exe)
            </a>
        </div>
    </div>

    <!-- Quick Deployment Strips -->
    <div class="install-grid">
        <!-- User Workstation Setup Card -->
        <div class="install-box">
            <div class="install-header">
                <div>
                    <h3>
                        <span style="background: #2563eb; color: #fff; padding: 2px 8px; border-radius: 6px; font-size: 11px; font-weight: 800;">USER CLIENT</span>
                        <span>Client Workstation Setup (<span class="dyn-ver">v1.6.3</span>)</span>
                    </h3>
                    <p>Inbuilt NEON Agent v2.0 + Rust Core, auto-opens Turbo LAN Share Port 5056, RDP 3389 &amp; NEON 5055</p>
                </div>
                <a id="userDownloadLink" href="/download/user" download="SVLL-IT-Workstation-User-v1.6.3-Setup.exe" class="btn-act" style="background: rgba(37,99,235,0.2); color: #93c5fd; border-color: rgba(59,130,246,0.45); padding: 7px 14px;">📥 Direct <span class="dyn-ver">v1.6.3</span> .EXE</a>
            </div>

            <div class="snippet-label">🌐 PowerShell 1-Click Install — Any Network (LAN or Internet, User <span class="dyn-ver">v1.6.3</span>):</div>
            <div class="code-snippet">
                <span id="clientWanCmd">irm https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-user.ps1 | iex</span>
                <button class="copy-btn" onclick="copyText('clientWanCmd')">Copy</button>
            </div>

            <div class="snippet-label">🏢 PowerShell 1-Click Install — Relay Server (<span class="dyn-ver">v1.6.3</span>):</div>
            <div class="code-snippet">
                <span id="clientLanCmd">irm https://dt-asta.tail1b7972.ts.net:8443/u | iex</span>
                <button class="copy-btn" onclick="copyText('clientLanCmd')">Copy</button>
            </div>

            <div class="snippet-label" style="margin-top: 2px;">Direct Browser Download Link (Any Network):</div>
            <div class="code-snippet">
                <span id="clientExeUrl">https://github.com/shipwithkunal/svll-it-workstation/releases/latest/download/SVLL-IT-Workstation-User-Setup.exe</span>
                <button class="copy-btn" onclick="copyText('clientExeUrl')">Copy</button>
            </div>
        </div>

        <!-- Admin NOC Setup Card -->
        <div class="install-box admin-theme">
            <div class="install-header">
                <div>
                    <h3>
                        <span style="background: #8b5cf6; color: #fff; padding: 2px 8px; border-radius: 6px; font-size: 11px; font-weight: 800;">ADMIN NOC</span>
                        <span>IT Admin Command Center Setup (<span class="dyn-admin-ver">v1.6.3</span>)</span>
                    </h3>
                    <p>Fluent 2.0 Modern UI, Rust Core + DXGI/SIMD Turbo, Hub 1 Sniffnet &amp; 3-ISP Monitor, NEON Agent Viewer &amp; CCTV Wall</p>
                </div>
                <a id="adminDownloadLink" href="/download/admin" download="SVLL-IT-Workstation-Admin-v1.6.3-Setup.exe" class="btn-act" style="background: rgba(139,92,246,0.2); color: #ddd6fe; border-color: rgba(139,92,246,0.45); padding: 7px 14px;">📥 Direct <span class="dyn-admin-ver">v1.6.3</span> .EXE</a>
            </div>

            <div class="snippet-label">🌐 PowerShell 1-Click Install — Any Network (LAN or Internet, Admin <span class="dyn-admin-ver">v1.6.3</span>):</div>
            <div class="code-snippet">
                <span id="adminWanCmd">irm https://raw.githubusercontent.com/shipwithkunal/svll-it-workstation/main/install-admin.ps1 | iex</span>
                <button class="copy-btn" onclick="copyText('adminWanCmd')">Copy</button>
            </div>

            <div class="snippet-label">🏢 PowerShell 1-Click Install — Relay Server (<span class="dyn-admin-ver">v1.6.3</span>):</div>
            <div class="code-snippet">
                <span id="adminLanCmd">irm https://dt-asta.tail1b7972.ts.net:8443/a | iex</span>
                <button class="copy-btn" onclick="copyText('adminLanCmd')">Copy</button>
            </div>

            <div class="snippet-label" style="margin-top: 2px;">Direct Browser Download Link (Any Network):</div>
            <div class="code-snippet">
                <span id="adminExeUrl">https://github.com/shipwithkunal/svll-it-workstation/releases/latest/download/SVLL-IT-Workstation-Admin-Setup.exe</span>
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
            <div class="stat-value" style="color: #34d399;" id="onlineCount">0</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">⚡ NEON Agent Active</div>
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
            <span style="font-size: 12px; color: var(--text-muted); font-weight: 500;" id="lastRefresh">Auto-updating every 4s</span>
        </div>
        <div class="controls-row">
            <button class="tab-btn active" onclick="setFilterTab('all', this)">All</button>
            <button class="tab-btn" onclick="setFilterTab('online', this)">🟢 Online</button>
            <button class="tab-btn" onclick="setFilterTab('alerts', this)">⚠️ Alerts</button>
            <button class="tab-btn" onclick="setFilterTab('neon', this)">⚡ NEON v2</button>
            <button class="tab-btn" onclick="setFilterTab('mesh', this)">🛰️ NEON Agent</button>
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
</div>

    <!-- Edit Device Modal -->
    <div class="modal-overlay" id="editModal" onclick="if (event.target === this) closeEditModal()">
        <div class="modal">
            <h2>✏️ Edit Device Details</h2>
            <div class="form-group">
                <label>Hostname</label>
                <input type="text" id="editHostname" readonly style="background:#16223b; color:#94a3b8;">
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
                <input type="password" id="editPassword" placeholder="Enter new unattended password (leave blank to keep)">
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
    <div class="modal-overlay" id="deleteModal" onclick="if (event.target === this) closeDeleteModal()">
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
    <div class="modal-overlay" id="replyModal" onclick="if (event.target === this) closeReplyModal()">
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

    <!-- Toast Notification -->
    <div id="toastBox" class="toast"></div>

    <script>
        let devicesData = [];
        let ticketsData = [];
        let lastFleetRaw = '';
        let lastTicketsRaw = '';
        let currentTicketId = null;
        let activeTab = 'all';
        let deleteTargetHostname = null;
        let toastTimer = null;

        function escHtml(v) {
            return String(v ?? '')
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;')
                .replace(/'/g, '&#39;');
        }

        function showToast(msg) {
            const box = document.getElementById('toastBox');
            box.innerText = msg;
            box.classList.add('show');
            if (toastTimer) clearTimeout(toastTimer);
            toastTimer = setTimeout(() => box.classList.remove('show'), 2200);
        }

        function updateClock() {
            const now = new Date();
            document.getElementById('clock').innerText = now.toLocaleTimeString() + ' | ' + now.toLocaleDateString();
        }
        setInterval(updateClock, 1000);
        updateClock();

        function copyTextValue(text, label) {
            if (navigator.clipboard && navigator.clipboard.writeText) {
                navigator.clipboard.writeText(text).then(() => showToast(label || ('Copied: ' + text)));
            } else {
                const ta = document.createElement('textarea');
                ta.value = text;
                document.body.appendChild(ta);
                ta.select();
                document.execCommand('copy');
                document.body.removeChild(ta);
                showToast(label || ('Copied: ' + text));
            }
        }

        function copyText(elementId) {
            const el = document.getElementById(elementId);
            if (!el) return;
            copyTextValue(el.innerText, 'Copied: ' + el.innerText);
        }

        function setFilterTab(tab, btnEl) {
            activeTab = tab;
            document.querySelectorAll('.tab-btn').forEach(btn => btn.classList.remove('active'));
            const targetBtn = btnEl || (window.event && window.event.target);
            if (targetBtn) targetBtn.classList.add('active');
            renderFleet();
        }

        async function fetchServerVersion() {
            try {
                const sRes = await fetch('/panel/api/server/status');
                if (!sRes.ok) return;
                const info = await sRes.json();
                if (info.relayVersion) {
                    const vStr = 'v' + String(info.relayVersion).replace(/^v/i, '');
                    const badge = document.getElementById('relayVerBadge');
                    if (badge) badge.innerText = vStr;
                    document.querySelectorAll('.dyn-ver').forEach(el => { el.innerText = vStr; });
                    const uLink = document.getElementById('userDownloadLink');
                    if (uLink) uLink.setAttribute('download', `SVLL-IT-Workstation-User-${vStr}-Setup.exe`);
                    const aLink = document.getElementById('adminDownloadLink');
                    if (aLink) aLink.setAttribute('download', `SVLL-IT-Workstation-Admin-${vStr}-Setup.exe`);
                }
            } catch {}
        }

        async function fetchData() {
            try {
                const fRes = await fetch('/panel/api/fleet');
                if (fRes.status === 401) { window.location.reload(); return; }
                if (fRes.ok) {
                    const rawFleet = await fRes.text();
                    if (rawFleet !== lastFleetRaw) {
                        lastFleetRaw = rawFleet;
                        devicesData = JSON.parse(rawFleet);
                        renderFleet();
                    }
                }

                const tRes = await fetch('/panel/api/tickets');
                if (tRes.status === 401) { window.location.reload(); return; }
                if (tRes.ok) {
                    const rawTickets = await tRes.text();
                    if (rawTickets !== lastTicketsRaw) {
                        lastTicketsRaw = rawTickets;
                        ticketsData = JSON.parse(rawTickets);
                        renderTickets();
                    }
                }

                document.getElementById('lastRefresh').innerText = 'Last updated: ' + new Date().toLocaleTimeString();
            } catch (e) {
                console.error('Fetch error:', e);
            }
        }

        function formatUptime(sec) {
            const s = Number(sec || 0);
            if (s <= 0) return '-';
            const d = Math.floor(s / 86400);
            const h = Math.floor((s % 86400) / 3600);
            const m = Math.floor((s % 3600) / 60);
            return d > 0 ? `${d}d ${h}h` : h > 0 ? `${h}h ${m}m` : `${m}m`;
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
                if (d.meshAgentRunning || (d.agentEngine && String(d.agentEngine).indexOf('NEON') >= 0)) meshCount++;
            });

            document.getElementById('totalCount').innerText = total;
            document.getElementById('onlineCount').innerText = online;
            document.getElementById('alertCount').innerText = alerts;
            document.getElementById('meshCount').innerText = meshCount;

            const filtered = devicesData.filter(d => {
                const isOnline = d.status === 'Online';
                const isAlert = d.status === 'SupportRequested';
                const hasNeon = Boolean(d.agentEngine && String(d.agentEngine).indexOf('NEON') >= 0);

                if (activeTab === 'online' && !isOnline && !isAlert) return false;
                if (activeTab === 'alerts' && !isAlert) return false;
                if (activeTab === 'neon' && !hasNeon) return false;
                if (activeTab === 'mesh' && !d.meshAgentRunning && !hasNeon) return false;

                const fullStr = `${d.hostname} ${d.loggedInUser} ${d.branchLocation} ${d.ipAddress} ${d.macAddress} ${d.serialNumber} ${d.supportRequestMessage} ${d.agentEngine || ''} ${d.appVersion || ''}`.toLowerCase();
                return fullStr.includes(query);
            });

            if (filtered.length === 0) {
                tbody.innerHTML = '<tr><td colspan="9" style="text-align:center; color:var(--text-muted); padding:30px;">No workstations match filter.</td></tr>';
                return;
            }

            const meshCentralUrl = resolveMeshCentralBaseUrl();

            tbody.innerHTML = filtered.map((d, idx) => {
                const isOnline = d.status === 'Online';
                const isAlert = d.status === 'SupportRequested';
                let statusBadge = '<span class="badge badge-offline">Offline</span>';
                if (isAlert) {
                    statusBadge = '<span class="badge badge-alert">⚠️ Support Req</span>';
                } else if (isOnline) {
                    statusBadge = '<span class="badge badge-online">🟢 Online</span>';
                }

                const cpuVal = Math.max(0, Math.min(100, Number(d.cpuLoadPercent || 0)));
                const ramVal = Math.max(0, Math.min(100, Number(d.ramUsagePercent || 0)));
                const cpuBarColor = cpuVal > 80 ? 'var(--status-red)' : cpuVal > 50 ? 'var(--status-amber)' : 'var(--accent-cyan)';
                const ramBarColor = ramVal > 85 ? 'var(--status-red)' : 'var(--svll-blue)';

                const hasNeon = Boolean(d.agentEngine && String(d.agentEngine).indexOf('NEON') >= 0);
                const neonBadge = hasNeon
                    ? `<span class="badge badge-online" style="font-size:10px; padding:1px 6px;">⚡ ${escHtml(d.agentEngine)}</span>`
                    : '';
                const meshBadge = d.meshAgentRunning
                    ? '<span class="badge badge-mesh">✓ NEON Agent Active</span>'
                    : '<span style="color:var(--text-muted); font-size:11px;">NEON Standby</span>';
                const dispInfo = hasNeon ? `<span style="font-size:10.5px; color:#94a3b8; margin-left:4px;">🖥️ ${Number(d.monitorCount || 1)} Disp &bull; ⏱️ ${formatUptime(d.uptimeSeconds)}</span>` : '';
                const verInfo = d.appVersion ? `<span style="font-size:10px; color:#60a5fa; margin-left:4px;">v${escHtml(d.appVersion)}</span>` : '';

                const rdpTarget = escHtml(d.ipAddress || d.hostname || '');
                const cleanId = escHtml((d.remoteId || d.hostname || '').replace(/ /g, ''));

                return `
                    <tr>
                        <td>
                            <strong style="font-size:14px; color:#f8fafc;">${escHtml(d.hostname)}</strong>${verInfo}
                            <div style="font-size:11px; margin-top:4px; display:flex; flex-wrap:wrap; gap:4px; align-items:center;">${neonBadge}${meshBadge}${dispInfo}</div>
                        </td>
                        <td>${statusBadge}</td>
                        <td>
                            <strong>${escHtml(d.loggedInUser || '-')}</strong><br>
                            <span style="font-size:11px; color:#38bdf8; background:rgba(56,189,248,0.1); border:1px solid rgba(56,189,248,0.22); padding:2px 7px; border-radius:6px; display:inline-block; margin-top:3px;">🏢 ${escHtml(d.branchLocation || 'HQ')}</span>
                            ${isAlert && d.supportRequestMessage ? `<div style="font-size:11px; color:#fbbf24; margin-top:4px;">⚠️ ${escHtml(d.supportRequestMessage)}</div>` : ''}
                        </td>
                        <td>
                            <code style="color:#60a5fa; font-weight:700;">${escHtml(d.ipAddress || '-')}</code><br>
                            <small style="color:var(--text-muted); font-family:monospace;">${escHtml(d.macAddress || '-')}</small>
                        </td>
                        <td>
                            <code style="color:#c4b5fd;">${escHtml(d.serialNumber || '-')}</code><br>
                            <small style="color:var(--text-muted);">${escHtml(d.osVersion || 'Windows')}</small>
                        </td>
                        <td>
                            <div class="vitals-box">
                                <div class="vital-line">
                                    <span>CPU</span>
                                    <span><strong>${cpuVal}%</strong></span>
                                    <div class="progress-mini"><div class="progress-bar" style="width:${cpuVal}%; background:${cpuBarColor};"></div></div>
                                </div>
                                <div class="vital-line">
                                    <span>RAM</span>
                                    <span><strong>${ramVal}%</strong></span>
                                    <div class="progress-mini"><div class="progress-bar" style="width:${ramVal}%; background:${ramBarColor};"></div></div>
                                </div>
                            </div>
                        </td>
                        <td>
                            <div style="font-size:11.5px; margin-bottom:3px;">
                                <strong style="color:#38bdf8;">NEON / Remote:</strong>
                                <code style="color:#6ee7b7; cursor:pointer;" data-copy="${cleanId}" onclick="copyTextValue(this.dataset.copy, 'Copied ID: ' + this.dataset.copy)" title="Click to copy">${cleanId}</code>
                            </div>
                            <div style="font-size:11px;">
                                <span style="color:#a78bfa;">Pass:</span> <code>••••••••</code>
                                ${d.remotePassword ? `<button class="copy-btn" style="padding:2px 7px; font-size:10.5px; margin-left:4px;" data-pass="${encodeURIComponent(d.remotePassword)}" onclick="copyTextValue(decodeURIComponent(this.dataset.pass), 'Copied Remote Password')">📋 Copy</button>` : '<span style="color:#64748b;">(not set)</span>'}
                            </div>
                            <div style="font-size:11px; margin-top:3px;">
                                <code style="color:#94a3b8; cursor:pointer;" data-rdp="mstsc /v:${rdpTarget}" onclick="copyTextValue(this.dataset.rdp, 'Copied: ' + this.dataset.rdp)" title="Copy RDP Command">mstsc /v:${rdpTarget}</code>
                            </div>
                        </td>
                        <td>
                            <div class="action-cell">
                                <a href="${d.meshNodeId ? `${meshCentralUrl}/control.ashx?nodeid=${encodeURIComponent(d.meshNodeId)}` : meshCentralUrl}" target="_blank" class="btn-act btn-mesh-screen" title="${d.meshNodeId ? 'Open Direct 60 FPS HTML5 Desktop' : 'Open MeshCentral Console'}">🖥️ Screen</a>
                                <a href="${d.meshNodeId ? `${meshCentralUrl}/?viewmode=12&nodeid=${encodeURIComponent(d.meshNodeId)}` : meshCentralUrl}" target="_blank" class="btn-act btn-mesh-files" title="Open 2-Way File Explorer">📁 Files</a>
                                <a href="${d.meshNodeId ? `${meshCentralUrl}/?viewmode=13&nodeid=${encodeURIComponent(d.meshNodeId)}` : meshCentralUrl}" target="_blank" class="btn-act btn-mesh-term" title="Open Remote Terminal Shell">💻 Shell</a>
                                <button class="btn-act btn-edit"
                                    data-host="${escHtml(d.hostname || '')}"
                                    data-branch="${escHtml(d.branchLocation || '')}"
                                    data-user="${escHtml(d.loggedInUser || '')}"
                                    data-pass="${escHtml(d.remotePassword || '')}"
                                    data-notes="${escHtml(d.supportRequestMessage || '')}"
                                    onclick="openEditFromDataset(this)" title="Edit Device Details">✏️</button>
                                <button class="btn-act btn-del" data-host="${escHtml(d.hostname || '')}" onclick="openDeleteModal(this.dataset.host)" title="Delete Device from Fleet">🗑️</button>
                            </div>
                        </td>
                        <td style="color:var(--text-muted); font-size:12px; white-space:nowrap;">
                            ${escHtml(formatDate(d.lastSeen))}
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
                    ? `<span style="color:#38bdf8;">${escHtml(t.adminReply)}</span>`
                    : '<span style="color:var(--text-muted); font-style:italic;">No reply yet</span>';

                const tid = escHtml(t.cloudTicketId || t.ticketId || '');
                const tTitle = escHtml(t.title || '');
                const tUser = escHtml(t.createdBy || 'User');

                return `
                    <tr>
                        <td><code>${escHtml(t.ticketId || t.cloudTicketId)}</code></td>
                        <td><strong>${tUser}</strong><br><small style="color:var(--text-muted);">${escHtml(t.hostname || '')}</small></td>
                        <td>
                            <strong>${tTitle}</strong><br>
                            <small style="color:var(--text-muted);">${escHtml(t.description || '')}</small>
                        </td>
                        <td><span class="badge" style="background:#16223b; color:#cbd5e1; border:1px solid var(--border);">${escHtml(t.priority || 'Normal')}</span></td>
                        <td>${statusBadge}</td>
                        <td>${replyDisplay}</td>
                        <td>
                            <button class="btn-act btn-mesh-term"
                                data-id="${tid}"
                                data-title="${tTitle}"
                                data-user="${tUser}"
                                onclick="openReplyModal(this.dataset.id, this.dataset.title, this.dataset.user)">Reply &amp; Resolve</button>
                        </td>
                    </tr>
                `;
            }).join('');
        }

        /* Modal Handlers */
        function openEditFromDataset(btn) {
            openEditModal(btn.dataset.host, btn.dataset.branch, btn.dataset.user, btn.dataset.pass, btn.dataset.notes);
        }

        function openEditModal(hostname, branch, user, password, notes) {
            document.getElementById('editHostname').value = hostname || '';
            document.getElementById('editBranch').value = branch || '';
            document.getElementById('editUser').value = user || '';
            document.getElementById('editPassword').value = password || '';
            document.getElementById('editNotes').value = notes || '';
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
                    showToast('Saved details for ' + hostname);
                    fetchData();
                } else {
                    showToast('Failed to save device details');
                }
            } catch (e) {
                showToast('Error: ' + e);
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
                    const removed = deleteTargetHostname;
                    closeDeleteModal();
                    showToast('Removed ' + removed);
                    fetchData();
                } else {
                    showToast('Failed to delete device');
                }
            } catch (e) {
                showToast('Error: ' + e);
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
                    showToast('Ticket reply sent & resolved');
                    fetchData();
                } else {
                    showToast('Failed to send reply');
                }
            } catch (e) {
                showToast('Error sending reply: ' + e);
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

        function resolveMeshCentralBaseUrl() {
            const h = (window.location.hostname || '').toLowerCase();
            if (!h || h === 'localhost' || h === '127.0.0.1') {
                return 'https://192.168.10.222:8086';
            }
            const isLanIp = /^(192\.168\.|10\.|172\.(1[6-9]|2\d|3[01])\.)/.test(h);
            return isLanIp ? `https://${h}:8086` : `https://${h}`;
        }

        try {
            const meshUrl = resolveMeshCentralBaseUrl();
            ['hdrMeshLink', 'heroMeshTextLink', 'heroMeshPrimaryBtn', 'heroMeshFilesBtn', 'heroMeshShellBtn'].forEach(id => {
                const el = document.getElementById(id);
                if (el) el.setAttribute('href', meshUrl);
            });
            const heroTxt = document.getElementById('heroMeshTextLink');
            if (heroTxt) heroTxt.innerText = meshUrl;
            const hdrLbl = document.getElementById('hdrMeshLabel');
            if (hdrLbl && !meshUrl.includes(':8086')) hdrLbl.innerText = 'REMOTE PANEL SSL';

            if (window.location.origin && window.location.origin.startsWith('http')) {
                const curOrigin = window.location.origin;
                const cCmd = document.getElementById('clientLanCmd');
                if (cCmd) cCmd.innerText = 'irm ' + curOrigin + '/u | iex';
                const aCmd = document.getElementById('adminLanCmd');
                if (aCmd) aCmd.innerText = 'irm ' + curOrigin + '/a | iex';
            }
        } catch(e) {}

        document.addEventListener('keydown', (e) => {
            if (e.key === 'Escape') {
                closeEditModal();
                closeDeleteModal();
                closeReplyModal();
            }
        });

        async function lockDashboard() {
            try { await fetch('/panel/logout', { method: 'POST' }); } catch {}
            window.location.reload();
        }

        let _idleTimer = null;
        function resetIdleLock() {
            if (_idleTimer) clearTimeout(_idleTimer);
            _idleTimer = setTimeout(lockDashboard, __IDLE_MINUTES__ * 60 * 1000);
        }
        ['mousemove', 'keydown', 'click', 'scroll'].forEach(evt => document.addEventListener(evt, resetIdleLock, { passive: true }));
        resetIdleLock();

        let _autoRefreshOn = true;
        function applyRelayTheme(mode) {
            const isLight = mode === 'light';
            document.body.classList.toggle('light-theme', isLight);
            const btn = document.getElementById('btnRelayTheme');
            if (btn) btn.innerText = isLight ? '🌙 Dark' : '☀️ Light';
        }
        function toggleRelayTheme() {
            const next = document.body.classList.contains('light-theme') ? 'dark' : 'light';
            try { localStorage.setItem('svll_relay_theme', next); } catch {}
            applyRelayTheme(next);
            showToast('Theme switched to ' + (next === 'light' ? 'Light Mode' : 'Obsidian Dark'));
        }
        function toggleAutoRefresh() {
            _autoRefreshOn = !_autoRefreshOn;
            const btn = document.getElementById('btnAutoRefresh');
            if (btn) btn.innerText = _autoRefreshOn ? '⏸️ Live 4s' : '▶️ Paused';
            showToast(_autoRefreshOn ? 'Live auto-refresh resumed' : 'Auto-refresh paused');
        }
        try {
            const savedTheme = localStorage.getItem('svll_relay_theme') || 'dark';
            applyRelayTheme(savedTheme);
        } catch {}

        setInterval(() => { if (_autoRefreshOn && !document.hidden) fetchData(); }, 4000);
        fetchServerVersion();
        fetchData();
    </script>
</body>
</html>
""";
        return html.Replace("__IDLE_MINUTES__", safeIdleMinutes.ToString());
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
    <title>SVLL IT Command Center — Administrator Login</title>
    <style>
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: "Segoe UI Variable", "Segoe UI", -apple-system, BlinkMacSystemFont, sans-serif; }
        body {
            min-height: 100vh;
            display: flex;
            align-items: center;
            justify-content: center;
            background:
                radial-gradient(circle at 20% 15%, rgba(37, 99, 235, 0.2), transparent 45%),
                radial-gradient(circle at 80% 85%, rgba(16, 185, 129, 0.14), transparent 45%),
                #060b16;
            color: #f8fafc;
            padding: 20px;
        }
        .card {
            width: 100%;
            max-width: 430px;
            background: rgba(15, 23, 42, 0.92);
            border: 1px solid rgba(148, 163, 184, 0.24);
            border-radius: 18px;
            padding: 32px;
            box-shadow: 0 28px 64px rgba(0, 0, 0, 0.6);
            backdrop-filter: blur(12px);
        }
        .badge {
            display: inline-block;
            background: rgba(59, 130, 246, 0.16);
            color: #93c5fd;
            border: 1px solid rgba(59, 130, 246, 0.35);
            border-radius: 999px;
            font-size: 11px;
            font-weight: 700;
            padding: 4px 12px;
            margin-bottom: 14px;
            letter-spacing: 0.4px;
        }
        h1 { font-size: 21px; font-weight: 800; margin-bottom: 6px; letter-spacing: -0.3px; }
        p { font-size: 12.5px; color: #94a3b8; line-height: 1.55; margin-bottom: 22px; }
        label { display: block; font-size: 11px; font-weight: 700; color: #94a3b8; letter-spacing: 0.5px; margin-bottom: 6px; text-transform: uppercase; }
        .pass-wrap { position: relative; margin-bottom: 16px; }
        input {
            width: 100%;
            height: 42px;
            border-radius: 10px;
            border: 1px solid rgba(148, 163, 184, 0.24);
            background: #080f1d;
            color: #f8fafc;
            padding: 0 13px;
            font-size: 14px;
            margin-bottom: 14px;
            outline: none;
            transition: border-color 0.15s ease, box-shadow 0.15s ease;
        }
        .pass-wrap input { margin-bottom: 0; padding-right: 62px; }
        input:focus {
            border-color: #3b82f6;
            box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.28);
        }
        .toggle-btn {
            position: absolute;
            right: 8px;
            top: 7px;
            height: 28px;
            width: auto;
            padding: 0 10px;
            border-radius: 7px;
            background: #16223b;
            border: 1px solid rgba(148, 163, 184, 0.25);
            color: #cbd5e1;
            font-size: 11.5px;
            font-weight: 600;
            cursor: pointer;
        }
        .submit-btn {
            width: 100%;
            height: 43px;
            border: none;
            border-radius: 10px;
            background: linear-gradient(135deg, #2563eb, #1d4ed8);
            color: #fff;
            font-size: 14px;
            font-weight: 700;
            cursor: pointer;
            box-shadow: 0 8px 22px rgba(37, 99, 235, 0.35);
            transition: opacity 0.15s ease;
        }
        .submit-btn:hover { opacity: 0.94; }
        .err {
            display: none;
            background: rgba(239, 68, 68, 0.14);
            border: 1px solid rgba(239, 68, 68, 0.4);
            color: #fca5a5;
            font-size: 12.5px;
            padding: 10px 12px;
            border-radius: 10px;
            margin-bottom: 14px;
        }
        .foot { margin-top: 18px; padding-top: 14px; border-top: 1px solid rgba(148, 163, 184, 0.15); text-align: center; font-size: 11.5px; color: #64748b; }
    </style>
</head>
<body>
    <div class="card">
        <div class="badge">🔒 PROTECTED IT INFRASTRUCTURE</div>
        <h1>SVLL Fleet &amp; NEON Agent Panel</h1>
        <p>Access to fleet workstations, remote control links, and helpdesk tickets requires IT Administrator authentication.</p>
        <div id="errBox" class="err"></div>
        <form id="loginForm">
            <label for="username">Administrator ID</label>
            <input id="username" name="username" type="text" value="Admin" autocomplete="username" required>
            <label for="password">Administrator Password</label>
            <div class="pass-wrap">
                <input id="password" name="password" type="password" placeholder="Enter password" autocomplete="current-password" required autofocus>
                <button type="button" id="btnTogglePass" class="toggle-btn" onclick="togglePassVisibility()">Show</button>
            </div>
            <button type="submit" id="btnSubmit" class="submit-btn">Unlock Fleet Dashboard</button>
        </form>
        <div class="foot">Shree Vasu Logistics Limited &bull; Session auto-locks after __IDLE_MINUTES__ minutes of inactivity</div>
    </div>
    <script>
        function togglePassVisibility() {
            const inp = document.getElementById('password');
            const btn = document.getElementById('btnTogglePass');
            const show = inp.type === 'password';
            inp.type = show ? 'text' : 'password';
            btn.innerText = show ? 'Hide' : 'Show';
        }
        document.getElementById('loginForm').addEventListener('submit', async (e) => {
            e.preventDefault();
            const btn = document.getElementById('btnSubmit');
            const err = document.getElementById('errBox');
            err.style.display = 'none';
            btn.disabled = true;
            btn.innerText = 'Authenticating...';
            try {
                const res = await fetch('/panel/login', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        username: document.getElementById('username').value,
                        password: document.getElementById('password').value
                    })
                });
                if (res.ok) {
                    window.location.reload();
                    return;
                }
                const data = await res.json().catch(() => ({}));
                err.innerText = data.error || 'Invalid Administrator ID or Password.';
                err.style.display = 'block';
            } catch (ex) {
                err.innerText = 'Connection error: ' + ex;
                err.style.display = 'block';
            } finally {
                btn.disabled = false;
                btn.innerText = 'Unlock Fleet Dashboard';
            }
        });
    </script>
</body>
</html>
""";
        return html.Replace("__IDLE_MINUTES__", safeIdleMinutes.ToString());
    }
}
