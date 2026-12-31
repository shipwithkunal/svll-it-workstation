/* ============================================================================
   NeonCentral (:8086) — Redesigned UI + Team Groups & Approved Access Center
   Upgrade-safe extension loaded via public/scripts/custom.js on both Login &
   Main Console pages without modifying core MeshCentral source files.
   ============================================================================ */
(function () {
    'use strict';

    // Immediate per-tab security guard: prevents copy-pasting console URL into another tab
    // from silently bypassing the login page using shared browser cookies.
    var TAB_AUTH_KEY = 'nc_tab_authed_v1';
    function isPopupFromActiveTab() {
        try {
            return !!(window.opener && window.opener !== window && document.referrer && document.referrer.indexOf(window.location.origin) === 0);
        } catch (e) {
            return false;
        }
    }
    function hasActiveTabAuth() {
        try {
            if (typeof sessionStorage === 'undefined') return true;
            if (sessionStorage.getItem(TAB_AUTH_KEY) === '1') return true;
            if (isPopupFromActiveTab()) {
                sessionStorage.setItem(TAB_AUTH_KEY, '1');
                return true;
            }
            return false;
        } catch (e) {
            return false;
        }
    }
    function markTabAuthorized() {
        try {
            if (typeof sessionStorage !== 'undefined') sessionStorage.setItem(TAB_AUTH_KEY, '1');
        } catch (e) { }
    }
    function clearTabAuthorized() {
        try {
            if (typeof sessionStorage !== 'undefined') sessionStorage.removeItem(TAB_AUTH_KEY);
        } catch (e) { }
    }

    try {
        var curPath = (window.location && window.location.pathname) ? window.location.pathname.toLowerCase() : '';
        if (curPath !== '/logout' && !hasActiveTabAuth() && document.documentElement) {
            document.documentElement.style.visibility = 'hidden';
            setTimeout(function () {
                if (document.documentElement) document.documentElement.style.visibility = '';
            }, 3000);
        }
    } catch (e) { }

    // Default fresh browsers to Obsidian Dark while keeping Dark/Light switching unlocked.
    try {
        if (typeof localStorage !== 'undefined' && localStorage.getItem('nightMode') === null) {
            localStorage.setItem('nightMode', '1');
        }
    } catch (e) { }

    // Valid native #d7framelimiter options: 20 (Very fast = 50fps), 50 (Fast), 100 (Medium)
    // Valid native #d7encoding options: 1 (JPEG fast low-CPU), 4 (WebP)
    var DESKTOP_PROFILES = {
        turbo: { agentencoding: 1, quality: 40, scaling: 896, framerate: 20, label: 'Turbo Low-CPU (JPEG 87.5% · 50fps)' },
        balanced: { agentencoding: 1, quality: 50, scaling: 1024, framerate: 20, label: 'Balanced Sharp (JPEG 100% · 50fps)' },
        ultralow: { agentencoding: 1, quality: 30, scaling: 768, framerate: 50, label: 'Ultra Light (JPEG 75% · Low BW)' },
        webp: { agentencoding: 4, quality: 40, scaling: 1024, framerate: 50, label: 'WebP Legacy' }
    };

    function syncDesktopPerfGlobals() {
        try {
            var key = (typeof localStorage !== 'undefined' && localStorage.getItem('svll_perf_profile_v2')) || 'turbo';
            var prof = DESKTOP_PROFILES[key] || DESKTOP_PROFILES.turbo;
            if (typeof desktopsettings !== 'undefined' && desktopsettings) {
                if (String(desktopsettings.framerate) === '35' || !desktopsettings.framerate) desktopsettings.framerate = prof.framerate;
                if (key === 'turbo' && (String(desktopsettings.agentencoding) === '4' || String(desktopsettings.framerate) !== String(prof.framerate))) {
                    desktopsettings.agentencoding = prof.agentencoding;
                    desktopsettings.quality = prof.quality;
                    desktopsettings.scaling = prof.scaling;
                    desktopsettings.framerate = prof.framerate;
                }
                if (typeof applyDesktopSettings === 'function') applyDesktopSettings();
            }
        } catch (e) { }
    }

    (function seedLowLatencyDesktopDefaults() {
        if (typeof localStorage === 'undefined') return;
        try {
            var perfVer = localStorage.getItem('svll_perf_profile_v2');
            var raw = localStorage.getItem('desktopsettings');
            if (raw === null) {
                localStorage.setItem('desktopsettings', JSON.stringify({
                    encoding: 2, showfocus: false, showmouse: true, showcad: true,
                    quality: 40, scaling: 896, framerate: 20,
                    localkeymap: false, swapmouse: false, remotekeymap: false,
                    autoclipboard: false, autolock: false, agentencoding: 1
                }));
                localStorage.setItem('svll_perf_profile_v2', 'turbo');
            } else if (perfVer === null) {
                var ds = JSON.parse(raw);
                if (ds && (String(ds.agentencoding) === '4' || !ds.agentencoding || String(ds.framerate) === '35' || String(ds.framerate) === '50')) {
                    ds.agentencoding = 1;
                    ds.quality = 40;
                    ds.scaling = 896;
                    ds.framerate = 20;
                    localStorage.setItem('desktopsettings', JSON.stringify(ds));
                }
                localStorage.setItem('svll_perf_profile_v2', localStorage.getItem('svll_perf_profile_v1') || 'turbo');
            }
            if (localStorage.getItem('multidesktopsettings') === null) {
                localStorage.setItem('multidesktopsettings', JSON.stringify({
                    quality: 30, scaling: 256, framerate: 400, agentencoding: 1
                }));
            }
        } catch (e) { }
    })();

    function esc(v) {
        return String(v == null ? '' : v)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function byId(id) {
        return document.getElementById(id);
    }

    function getBrandTitle() {
        try {
            return (localStorage.getItem('nc_brand_title') || '').trim() || 'NeonCentral';
        } catch (e) {
            return 'NeonCentral';
        }
    }

    function applyNeonCentralBranding() {
        var brand = getBrandTitle();
        try {
            if (document.title && /MeshCentral|SVLL IT Fleet/i.test(document.title)) {
                document.title = document.title
                    .replace(/SVLL IT Fleet Support\s*\(MeshCentral\)/gi, brand)
                    .replace(/SVLL IT Fleet Support/gi, brand)
                    .replace(/MeshCentral/gi, brand);
            } else if (document.body && !document.body.classList.contains('login')) {
                document.title = brand + ' — Team Remote Console';
            }
        } catch (e) { }

        var titleEl = document.querySelector('#masthead .title');
        if (titleEl && (/MeshCentral|SVLL IT Fleet Support/i.test(titleEl.textContent || '') || titleEl.dataset.ncApplied)) {
            titleEl.textContent = brand;
            titleEl.dataset.ncApplied = '1';
        }

        if (document.body && document.body.classList.contains('login')) {
            clearTabAuthorized();
            if (document.documentElement) document.documentElement.style.visibility = '';

            var hookLoginSubmit = function () {
                markTabAuthorized();
            };
            var lForm = byId('loginpanelform');
            if (lForm) lForm.addEventListener('submit', hookLoginSubmit, true);
            var lBtn = byId('loginButton');
            if (lBtn) lBtn.addEventListener('click', hookLoginSubmit, true);
            var tForm = byId('tokenpanelform');
            if (tForm) tForm.addEventListener('submit', hookLoginSubmit, true);
            var tBtn = byId('tokenButton');
            if (tBtn) tBtn.addEventListener('click', hookLoginSubmit, true);
            if (typeof window.submitButtonClicked === 'function' && !window.submitButtonClicked._ncWrapped) {
                var origSubmitClicked = window.submitButtonClicked;
                window.submitButtonClicked = function (v) {
                    if (v === 'loginpanelform' || v === 'tokenpanelform') markTabAuthorized();
                    return origSubmitClicked.apply(this, arguments);
                };
                window.submitButtonClicked._ncWrapped = true;
            }

            var wt = byId('welcomeText');
            if (wt && /MeshCentral/i.test(wt.textContent || '')) {
                wt.innerHTML = 'Connect securely to your approved office or branch workstations through <strong>' + esc(brand) + '</strong>. Team members sign in with their assigned User ID and password to access admin-approved computers.';
            }
            var lp = byId('loginpanel');
            if (lp && !byId('ncLoginBadge')) {
                var badge = document.createElement('div');
                badge.id = 'ncLoginBadge';
                badge.className = 'nc-badge-brand';
                badge.textContent = brand.toUpperCase() + ' · TEAM REMOTE ACCESS';
                lp.insertBefore(badge, lp.firstChild);
            }
            var footerEl = byId('flink');
            if (footerEl && /MeshCentral/i.test(footerEl.innerHTML || '')) {
                footerEl.innerHTML = footerEl.innerHTML.replace(/MeshCentral/gi, esc(brand));
            }
        }
    }

    function isMasterAdminUser() {
        try {
            if (typeof userinfo === 'undefined' || !userinfo) return false;
            return (userinfo.siteadmin === -1 || userinfo.siteadmin === 0xFFFFFFFF || (userinfo.siteadmin & 2) !== 0);
        } catch (e) {
            return false;
        }
    }

    function getUserAssignedGroupNames() {
        var names = [];
        try {
            var uMap = (typeof userinfo !== 'undefined' && userinfo && userinfo.links) ? userinfo.links : {};
            var gMap = (typeof usergroups !== 'undefined' && usergroups) ? usergroups : {};
            Object.keys(uMap).forEach(function (k) {
                if (k.indexOf('ugrp/') === 0) {
                    var nm = (gMap[k] && gMap[k].name) ? gMap[k].name : k.split('/').pop();
                    if (nm && names.indexOf(nm) < 0) names.push(nm);
                }
            });
            Object.keys(gMap).forEach(function (gid) {
                var g = gMap[gid];
                if (g && g.links && typeof userinfo !== 'undefined' && userinfo && g.links[userinfo._id] && names.indexOf(g.name) < 0) {
                    names.push(g.name);
                }
            });
        } catch (e) { }
        return names;
    }

    function getEffectiveNodeRights(node) {
        if (!node) return 0;
        if (isMasterAdminUser()) return 0xFFFFFFFF;
        try {
            if (typeof GetNodeRights === 'function') return GetNodeRights(node);
        } catch (e) { }
        var r = 0;
        try {
            var uid = (typeof userinfo !== 'undefined' && userinfo) ? userinfo._id : '';
            var mObj = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
            var gObj = (typeof usergroups !== 'undefined' && usergroups) ? usergroups : {};
            var uLinks = (typeof userinfo !== 'undefined' && userinfo && userinfo.links) ? userinfo.links : {};
            var m = mObj[node.meshid];
            if (m && m.links) {
                if (uid && m.links[uid] != null) r |= m.links[uid].rights;
                Object.keys(m.links).forEach(function (k) {
                    if (k.indexOf('ugrp/') === 0 && (uLinks[k] || (gObj[k] && gObj[k].links && uid && gObj[k].links[uid]))) {
                        r |= m.links[k].rights;
                    }
                });
            }
            if (node.links) {
                if (uid && node.links[uid] != null) r |= node.links[uid].rights;
                Object.keys(node.links).forEach(function (k) {
                    if (k.indexOf('ugrp/') === 0 && (uLinks[k] || (gObj[k] && gObj[k].links && uid && gObj[k].links[uid]))) {
                        r |= node.links[k].rights;
                    }
                });
            }
        } catch (e) { }
        return r;
    }

    function isCardsModeEnabled() {
        try {
            return localStorage.getItem('nc_device_view_mode') === 'cards';
        } catch (e) {
            return false;
        }
    }

    var SVG_PATHS = {
        server: '<rect x="2" y="2" width="20" height="8" rx="2"/><rect x="2" y="14" width="20" height="8" rx="2"/><line x1="6" y1="6" x2="6.01" y2="6"/><line x1="6" y1="18" x2="6.01" y2="18"/>',
        layout: '<rect x="3" y="3" width="7" height="9" rx="1"/><rect x="14" y="3" width="7" height="5" rx="1"/><rect x="14" y="12" width="7" height="9" rx="1"/><rect x="3" y="16" width="7" height="5" rx="1"/>',
        monitor: '<rect x="2" y="3" width="20" height="14" rx="2"/><line x1="8" y1="21" x2="16" y2="21"/><line x1="12" y1="17" x2="12" y2="21"/>',
        layers: '<polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/>',
        grid: '<rect x="3" y="3" width="7" height="7" rx="1"/><rect x="14" y="3" width="7" height="7" rx="1"/><rect x="14" y="14" width="7" height="7" rx="1"/><rect x="3" y="14" width="7" height="7" rx="1"/>',
        activity: '<polyline points="22 12 18 12 15 21 9 3 6 12 2 12"/>',
        users: '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>',
        shield: '<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>',
        sliders: '<line x1="4" y1="21" x2="4" y2="14"/><line x1="4" y1="10" x2="4" y2="3"/><line x1="12" y1="21" x2="12" y2="12"/><line x1="12" y1="8" x2="12" y2="3"/><line x1="20" y1="21" x2="20" y2="16"/><line x1="20" y1="12" x2="20" y2="3"/><line x1="1" y1="14" x2="7" y2="14"/><line x1="9" y1="8" x2="15" y2="8"/><line x1="17" y1="16" x2="23" y2="16"/>',
        folder: '<path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/>',
        settings: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>',
        user: '<path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
        search: '<circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/>',
        sun: '<circle cx="12" cy="12" r="5"/><line x1="12" y1="1" x2="12" y2="3"/><line x1="12" y1="21" x2="12" y2="23"/><line x1="4.22" y1="4.22" x2="5.64" y2="5.64"/><line x1="18.36" y1="18.36" x2="19.78" y2="19.78"/><line x1="1" y1="12" x2="3" y2="12"/><line x1="21" y1="12" x2="23" y2="12"/><line x1="4.22" y1="19.78" x2="5.64" y2="18.36"/><line x1="18.36" y1="5.64" x2="19.78" y2="4.22"/>',
        moon: '<path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/>',
        bell: '<path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.73 21a2 2 0 0 1-3.46 0"/>',
        terminal: '<polyline points="4 17 10 11 4 5"/><line x1="12" y1="19" x2="20" y2="19"/>',
        cast: '<path d="M2 16.1A5 5 0 0 1 5.9 20M2 12.05A9 9 0 0 1 9.95 20M2 8V6a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-6"/><line x1="2" y1="20" x2="2.01" y2="20"/>',
        chevL: '<polyline points="15 18 9 12 15 6"/>',
        chevR: '<polyline points="9 18 15 12 9 6"/>',
        close: '<line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>',
        refresh: '<polyline points="23 4 23 10 17 10"/><path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>',
        ext: '<path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/>',
        logout: '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><polyline points="16 17 21 12 16 7"/><line x1="21" y1="12" x2="9" y2="12"/>'
    };

    function svgIcon(name, size) {
        var s = size || 15;
        return '<svg viewBox="0 0 24 24" width="' + s + '" height="' + s + '" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" style="flex-shrink:0;pointer-events:none;">' + (SVG_PATHS[name] || '') + '</svg>';
    }

    var proState = {
        route: 'overview',
        lastPrimary: 'overview',
        deviceSearch: '',
        deviceStatus: 'all',
        deviceGroup: '',
        deviceViewMode: (function () { try { return localStorage.getItem('nc_device_view_mode') === 'cards' ? 'cards' : 'table'; } catch (e) { return 'table'; } })(),
        railCollapsed: (function () { try { return localStorage.getItem('nc_rail_collapsed') === '1'; } catch (e) { return false; } })(),
        accent: (function () { try { return localStorage.getItem('nc_accent') || 'cobalt'; } catch (e) { return 'cobalt'; } })(),
        bulkNodes: {},
        cmdOpen: false,
        cmdQuery: '',
        cmdIdx: 0,
        notifOpen: false,
        origGo: null
    };

    function applyProAccent(accent) {
        var valid = { cobalt: 1, cyan: 1, emerald: 1, violet: 1 };
        proState.accent = valid[accent] ? accent : 'cobalt';
        try { localStorage.setItem('nc_accent', proState.accent); } catch (e) { }
        if (document.body) {
            document.body.classList.remove('nc-accent-cyan', 'nc-accent-emerald', 'nc-accent-violet');
            if (proState.accent !== 'cobalt') document.body.classList.add('nc-accent-' + proState.accent);
        }
    }

    function detectOsFamily(n) {
        var d = String((n && (n.osdesc || n.ostype)) || '').toLowerCase();
        if (d.indexOf('win') >= 0 || (n && n.agent && n.agent.id === 4)) return 'Windows';
        if (d.indexOf('mac') >= 0 || d.indexOf('darwin') >= 0 || d.indexOf('os x') >= 0) return 'macOS';
        if (d.indexOf('linux') >= 0 || d.indexOf('ubuntu') >= 0 || d.indexOf('debian') >= 0 || d.indexOf('centos') >= 0) return 'Linux';
        return 'Other';
    }

    function getNavSections(admin, nodeCount, meshCount) {
        if (admin) {
            return [
                {
                    title: 'Operations',
                    items: [
                        { id: 'overview', label: 'Overview', icon: 'layout' },
                        { id: 'devices', label: 'Devices', icon: 'monitor', badge: String(nodeCount) },
                        { id: 'groups', label: 'Device Groups', icon: 'layers', badge: String(meshCount) }
                    ]
                },
                {
                    title: 'Remote Ops',
                    items: [
                        { id: 'multi', label: 'Multi-Desktop', icon: 'grid' },
                        { id: 'events', label: 'Live Events', icon: 'activity' }
                    ]
                },
                {
                    title: 'Governance',
                    items: [
                        { id: 'p70:users', label: 'Team Users & Access', icon: 'users' },
                        { id: 'p70:groups', label: 'Team Groups', icon: 'layers' },
                        { id: 'p70:access', label: 'Approved Systems', icon: 'shield' },
                        { id: 'server', label: 'Server & Files', icon: 'settings' },
                        { id: 'relay', label: 'Relay Console (:5000)', icon: 'ext' }
                    ]
                },
                {
                    title: 'Preferences',
                    items: [
                        { id: 'p70:ui', label: 'Appearance & Speed', icon: 'sliders' },
                        { id: 'account', label: 'My Account', icon: 'user' }
                    ]
                }
            ];
        }
        return [
            {
                title: 'My Workspace',
                items: [
                    { id: 'overview', label: 'Overview', icon: 'layout' },
                    { id: 'devices', label: 'Approved Devices', icon: 'monitor', badge: String(nodeCount) }
                ]
            },
            {
                title: 'Preferences',
                items: [
                    { id: 'p70:ui', label: 'Display & Speed', icon: 'sliders' },
                    { id: 'account', label: 'My Account', icon: 'user' }
                ]
            }
        ];
    }

    function getActiveNavId() {
        var xv = (typeof window.xxcurrentView !== 'undefined') ? Number(window.xxcurrentView) : 1;
        if (xv === 70) return 'p70:' + (activeSubTab || 'users');
        if (xv === 2) return 'account';
        if (xv === 3) return 'events';
        if (xv === 5 || xv === 6) return 'server';
        if (xv >= 9 && xv <= 19) return 'devices';
        if (xv === 1 && proState.route === 'multi') return 'multi';
        return proState.route || 'overview';
    }

    function updateNativeVsProContainers() {
        var proView = byId('ncProView');
        var nativeHost = byId('ncNativeHost');
        var scrollEl = byId('ncProScroll');
        var bulkDock = byId('ncBulkDock');
        if (!proView || !nativeHost) return;

        var xv = (typeof window.xxcurrentView !== 'undefined') ? Number(window.xxcurrentView) : 1;
        var isProCanvas = (xv === 1 && proState.route !== 'multi');

        proView.style.display = isProCanvas ? 'flex' : 'none';
        nativeHost.classList.toggle('active', !isProCanvas);

        var desktopLock = (!isProCanvas && (xv === 11 || xv === 12));
        if (scrollEl) {
            var wasLocked = scrollEl.classList.contains('nc-native-desktop-mode');
            scrollEl.classList.toggle('nc-native-desktop-mode', desktopLock);
            if (desktopLock && !wasLocked && xv === 11 && typeof window.deskAdjust === 'function') {
                setTimeout(function () { try { window.deskAdjust(); } catch (e) { } }, 40);
            }
        }

        var selKeys = Object.keys(proState.bulkNodes).filter(function (k) { return !!proState.bulkNodes[k]; });
        if (bulkDock) {
            if (isProCanvas && proState.route === 'devices' && selKeys.length > 0) {
                bulkDock.style.display = 'flex';
                bulkDock.innerHTML =
                    '<span class="nc-chip nc-chip-blue nc-mono">' + selKeys.length + ' selected</span>' +
                    '<button type="button" class="nc-btn nc-btn-primary nc-btn-sm" data-pro-act="bulk-multi">' + svgIcon('grid', 13) + ' Multi-Desktop</button>' +
                    '<button type="button" class="nc-btn nc-btn-sm" data-pro-act="bulk-classic">Classic Toolbar</button>' +
                    '<button type="button" class="nc-btn nc-btn-sm" data-pro-act="bulk-clear">Clear</button>';
            } else {
                bulkDock.style.display = 'none';
            }
        }
    }

    function proNavigate(routeId) {
        proState.notifOpen = false;
        var notifEl = byId('ncNotifDrawer');
        if (notifEl) notifEl.classList.remove('open');

        if (routeId === 'relay') {
            if (window.svllAdv && window.svllAdv.openRelayPortal) window.svllAdv.openRelayPortal();
            return;
        }
        if (routeId.indexOf('p70:') === 0) {
            var sub = routeId.split(':')[1] || 'users';
            if (!isMasterAdminUser() && sub !== 'ui') sub = 'ui';
            activeSubTab = sub;
            window.go(70);
            if (window.svllAdv && window.svllAdv.switchSubTab) window.svllAdv.switchSubTab(sub);
            renderProShell(true);
            return;
        }
        if (routeId === 'events') { if (!isMasterAdminUser()) return proNavigate('overview'); window.go(3); renderProShell(true); return; }
        if (routeId === 'server') { if (!isMasterAdminUser()) return proNavigate('overview'); window.go(6); renderProShell(true); return; }
        if (routeId === 'account') { window.go(2); renderProShell(true); return; }
        if (routeId === 'multi') {
            if (!isMasterAdminUser()) return proNavigate('devices');
            proState.route = 'multi';
            window.go(1);
            try { if (typeof window.onDeviceViewChange === 'function') window.onDeviceViewChange(3); } catch (e) { }
            renderProShell(true);
            return;
        }
        if (routeId === 'groups' && !isMasterAdminUser()) routeId = 'devices';
        proState.route = routeId;
        if (routeId === 'overview' || routeId === 'devices' || routeId === 'groups') {
            proState.lastPrimary = routeId;
        }
        stopP70AutoRefresh();
        var p70El = byId('p70');
        if (p70El) p70El.style.display = 'none';
        try {
            if ((typeof window.xxcurrentView === 'undefined' || Number(window.xxcurrentView) !== 1) && typeof window.go === 'function') {
                window.go(1);
            }
        } catch (e) { }
        try { window.xxcurrentView = 1; } catch (e) { }
        renderProShell(true);
    }

    function renderInspectorBar() {
        var bar = byId('ncInspectorBar');
        if (!bar) return;
        var xv = (typeof window.xxcurrentView !== 'undefined') ? Number(window.xxcurrentView) : 1;
        var isProCanvas = (xv === 1 && proState.route !== 'multi');
        if (isProCanvas || xv === 70) {
            bar.style.display = 'none';
            return;
        }

        if (xv >= 9 && xv <= 19 && typeof currentNode !== 'undefined' && currentNode && currentNode._id) {
            var cn = currentNode;
            var isOn = !!(cn.conn && (cn.conn & 1) !== 0);
            var r = getEffectiveNodeRights(cn);
            var admin = isMasterAdminUser();
            var isFull = admin || ((r >>> 0) === 0xFFFFFFFF);
            var canDesk = isFull || (((r & 65536) === 0) && ((r & 8) !== 0 || (r & 256) !== 0));
            var canShell = isFull || ((r & 8) !== 0 && (r & 512) === 0);
            var canFiles = isFull || ((r & 8) !== 0 && (r & 1024) === 0);
            var canConsole = isFull || ((r & 16) !== 0 && (r & 8) !== 0);
            var canApps = isFull || ((r & 8) !== 0 && (r & 8388608) === 0);
            var isKvmRunning = (xv === 11 && ((typeof desktop !== 'undefined' && desktop && desktop.State > 0) || (typeof deskState !== 'undefined' && deskState > 0)));

            var tabs = [
                { v: 10, lbl: 'Overview', show: true },
                { v: 11, lbl: 'KVM Desktop', show: canDesk },
                { v: 12, lbl: 'Terminal', show: canShell },
                { v: 13, lbl: 'File Manager', show: canFiles },
                { v: 9, lbl: 'Registry', show: admin || canShell },
                { v: 18, lbl: 'Software', show: canApps },
                { v: 15, lbl: 'Console', show: canConsole },
                { v: 16, lbl: 'Events', show: admin },
                { v: 17, lbl: 'Details', show: true }
            ];

            bar.style.display = 'flex';
            bar.innerHTML =
                '<div class="nc-inspector-top">' +
                '<div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap;min-width:0;">' +
                '<button type="button" class="nc-btn nc-btn-sm" data-pro-nav="devices">' + svgIcon('chevL', 13) + ' Devices</button>' +
                '<span class="nc-dot ' + (isOn ? 'nc-dot-on' : 'nc-dot-off') + '"></span>' +
                '<strong style="font-size:14px;">' + esc(cn.name) + '</strong>' +
                '<span class="nc-chip ' + (isOn ? 'nc-chip-green' : 'nc-chip-muted') + '">' + (isOn ? 'Online' : 'Offline') + '</span>' +
                '<span class="nc-chip nc-chip-blue">' + esc(isFull ? 'Full Control' : describeRights(r)) + '</span>' +
                (cn.ip ? '<span class="nc-mono" style="font-size:11px;color:var(--txt-muted);">' + esc(cn.ip) + '</span>' : '') +
                '</div>' +
                '<div style="display:flex;align-items:center;gap:8px;">' +
                (canDesk ? ('<button type="button" class="nc-btn nc-btn-primary nc-btn-sm" data-pro-act="inspector-kvm"' + (!isOn ? ' disabled' : '') + '>' + svgIcon('cast', 13) + ' ' + (isKvmRunning ? 'Disconnect KVM' : 'Launch KVM') + '</button>') : '') +
                '</div>' +
                '</div>' +
                '<div class="nc-inspector-tabs">' +
                tabs.filter(function (t) { return t.show; }).map(function (t) {
                    return '<button type="button" class="nc-itab ' + (xv === t.v ? 'active' : '') + '" data-pro-node="' + esc(cn._id) + '" data-pro-view="' + t.v + '"' + (t.v === 11 ? ' data-pro-autoconn="1"' : '') + '>' + esc(t.lbl) + '</button>';
                }).join('') +
                '</div>';
            return;
        }

        var titleMap = { 1: 'Multi-Desktop Wall', 2: 'My Account Settings', 3: 'Live Fleet Events', 5: 'Server File Storage', 6: 'MeshCentral Server Settings' };
        bar.style.display = 'flex';
        bar.innerHTML =
            '<div class="nc-inspector-top">' +
            '<div style="display:flex;align-items:center;gap:10px;">' +
            '<button type="button" class="nc-btn nc-btn-sm" data-pro-nav="devices">' + svgIcon('chevL', 13) + ' Back to Devices</button>' +
            '<strong style="font-size:14px;">' + esc(titleMap[xv] || 'Workspace') + '</strong>' +
            '</div>' +
            (xv === 1 ? '<span class="nc-chip nc-chip-blue">Live Multi-Screen View</span>' : '') +
            '</div>';
    }

    function filterDevicesList(nList, mObj) {
        var q = (proState.deviceSearch || '').toLowerCase().trim();
        var sf = proState.deviceStatus || 'all';
        var gf = proState.deviceGroup || '';
        var out = [];
        nList.forEach(function (n) {
            var isOn = !!(n.conn && (n.conn & 1) !== 0);
            if (gf && n.meshid !== gf) return;
            if (sf === 'online' && !isOn) return;
            if (sf === 'offline' && isOn) return;
            var mName = (mObj[n.meshid] && mObj[n.meshid].name) ? mObj[n.meshid].name : 'Default Group';
            var uTxt = (n.users && n.users.length) ? n.users.join(', ') : '';
            if (q) {
                var hay = (String(n.name || '') + ' ' + uTxt + ' ' + String(n.ip || '') + ' ' + mName + ' ' + String(n.osdesc || '')).toLowerCase();
                if (hay.indexOf(q) < 0) return;
            }
            out.push({ n: n, isOn: isOn, mName: mName, uTxt: uTxt });
        });
        return out;
    }

    function buildDeviceActionButtons(n, isOn, compact) {
        var admin = isMasterAdminUser();
        var r = getEffectiveNodeRights(n);
        var isFull = admin || ((r >>> 0) === 0xFFFFFFFF);
        var canDesk = isFull || (((r & 65536) === 0) && ((r & 8) !== 0 || (r & 256) !== 0));
        var canShell = isFull || ((r & 8) !== 0 && (r & 512) === 0);
        var canFiles = isFull || ((r & 8) !== 0 && (r & 1024) === 0);
        var canApps = isFull || ((r & 8) !== 0 && (r & 8388608) === 0);

        var deskBtn = '<button type="button" class="nc-btn nc-btn-primary nc-btn-sm" data-pro-node="' + esc(n._id) + '" data-pro-view="11" data-pro-autoconn="1"' + ((!isOn || !canDesk) ? ' disabled' : '') + '>' + svgIcon('cast', 12) + ' Desktop</button>';
        var shellBtn = canShell ? '<button type="button" class="nc-btn nc-btn-sm" data-pro-node="' + esc(n._id) + '" data-pro-view="12"' + (!isOn ? ' disabled' : '') + '>' + svgIcon('terminal', 12) + (compact ? '' : ' Shell') + '</button>' : '';
        var filesBtn = canFiles ? '<button type="button" class="nc-btn nc-btn-sm" data-pro-node="' + esc(n._id) + '" data-pro-view="13"' + (!isOn ? ' disabled' : '') + '>' + svgIcon('folder', 12) + (compact ? '' : ' Files') + '</button>' : '';
        var appsBtn = (!compact && canApps) ? '<button type="button" class="nc-btn nc-btn-sm" data-pro-node="' + esc(n._id) + '" data-pro-view="18">Apps</button>' : '';
        var inspBtn = '<button type="button" class="nc-btn nc-btn-sm" data-pro-node="' + esc(n._id) + '" data-pro-view="10">' + (compact ? 'Inspect' : 'All Tools') + '</button>';
        return deskBtn + shellBtn + filesBtn + appsBtn + inspBtn;
    }

    function renderOverviewView(nList, mList, mObj) {
        var admin = isMasterAdminUser();
        var onList = nList.filter(function (n) { return !!(n.conn && (n.conn & 1) !== 0); });
        var pct = nList.length ? Math.round((onList.length * 1000) / nList.length) / 10 : 0;
        var uMap = (typeof users !== 'undefined' && users) ? users : {};
        var gMap = (typeof usergroups !== 'undefined' && usergroups) ? usergroups : {};
        var prof = DESKTOP_PROFILES[detectDesktopProfile()] || DESKTOP_PROFILES.turbo;
        var myGroups = admin ? [] : getUserAssignedGroupNames();

        var osCounts = { Windows: 0, Linux: 0, macOS: 0, Other: 0 };
        nList.forEach(function (n) { osCounts[detectOsFamily(n)]++; });
        var totOs = Math.max(nList.length, 1);
        var osColors = { Windows: '#3B82F6', Linux: '#10B981', macOS: '#A855F7', Other: '#71717A' };

        var osTrack = Object.keys(osCounts).filter(function (k) { return osCounts[k] > 0; }).map(function (k) {
            var w = Math.max(3, Math.round((osCounts[k] * 100) / totOs));
            return '<div class="nc-os-seg" style="width:' + w + '%;background:' + osColors[k] + ';" title="' + k + ': ' + osCounts[k] + '"></div>';
        }).join('') || '<div class="nc-os-seg" style="width:100%;background:var(--border-default);"></div>';

        var osLegend = Object.keys(osCounts).map(function (k) {
            return '<span class="nc-os-leg-item"><span class="nc-dot" style="background:' + osColors[k] + ';"></span><span>' + k + '</span><strong class="nc-mono">' + osCounts[k] + '</strong></span>';
        }).join('');

        var topOnline = nList.slice(0, 8);
        var recentRows = topOnline.map(function (n) {
            var isOn = !!(n.conn && (n.conn & 1) !== 0);
            var mName = (mObj[n.meshid] && mObj[n.meshid].name) ? mObj[n.meshid].name : 'Default';
            var uTxt = (n.users && n.users.length) ? n.users.join(', ') : '-';
            return '<tr>' +
                '<td><div style="display:flex;align-items:center;gap:8px;"><span class="nc-dot ' + (isOn ? 'nc-dot-on' : 'nc-dot-off') + '"></span><div><strong style="cursor:pointer;" data-pro-node="' + esc(n._id) + '" data-pro-view="10">' + esc(n.name) + '</strong><div style="font-size:11px;color:var(--txt-muted);">' + esc(mName) + '</div></div></div></td>' +
                '<td class="nc-mono" style="font-size:11.5px;color:var(--txt-secondary);">' + esc(n.ip || 'Cloud WAN') + '</td>' +
                '<td style="font-size:11.5px;color:var(--txt-secondary);">' + esc(uTxt) + '</td>' +
                '<td style="text-align:right;white-space:nowrap;"><div style="display:inline-flex;gap:5px;">' + buildDeviceActionButtons(n, isOn, true) + '</div></td>' +
                '</tr>';
        }).join('');

        var kpi3 = admin
            ? ('<div class="nc-kpi-card"><div class="nc-kpi-lbl"><span>Team Governance</span>' + svgIcon('users', 14) + '</div><div class="nc-kpi-val">' + Object.keys(uMap).length + '</div><div class="nc-kpi-sub"><span class="nc-chip nc-chip-blue">' + Object.keys(gMap).length + ' Team Groups</span><span style="cursor:pointer;color:var(--accent);" data-pro-nav="p70:users">Manage &rarr;</span></div></div>')
            : ('<div class="nc-kpi-card"><div class="nc-kpi-lbl"><span>My Team Groups</span>' + svgIcon('users', 14) + '</div><div class="nc-kpi-val">' + myGroups.length + '</div><div class="nc-kpi-sub">' + (myGroups.length ? myGroups.map(function (g) { return '<span class="nc-chip nc-chip-blue">' + esc(g) + '</span>'; }).join('') : '<span class="nc-chip nc-chip-muted">Direct PC Grants</span>') + '</div></div>');

        return '<div class="nc-page-head">' +
            '<div><h1 class="nc-page-title">' + (admin ? 'Operations Overview' : 'My Approved Workspace') + '</h1>' +
            '<p class="nc-page-sub">' + (admin ? 'Live NeonCentral fleet telemetry, agent availability & instant remote access.' : 'Showing only Admin-approved computers for your User ID & Team Groups.') + '</p></div>' +
            '<div style="display:flex;gap:8px;flex-wrap:wrap;">' +
            '<button type="button" class="nc-btn" data-pro-act="sync-nodes">' + svgIcon('refresh', 13) + ' Sync Fleet</button>' +
            (admin ? '<button type="button" class="nc-btn" data-pro-nav="multi">' + svgIcon('grid', 13) + ' Multi-Desktop</button>' : '') +
            '<button type="button" class="nc-btn nc-btn-primary" data-pro-nav="devices">' + svgIcon('monitor', 13) + ' View All Devices</button>' +
            '</div></div>' +

            '<div class="nc-kpi-grid">' +
            '<div class="nc-kpi-card"><div class="nc-kpi-lbl"><span>' + (admin ? 'Managed Fleet' : 'Approved PCs') + '</span>' + svgIcon('monitor', 14) + '</div><div class="nc-kpi-val">' + nList.length + '</div><div class="nc-kpi-sub"><span class="nc-chip nc-chip-green">' + pct + '% online</span><span>' + mList.length + ' device groups</span></div></div>' +
            '<div class="nc-kpi-card"><div class="nc-kpi-lbl"><span>Online Agents</span>' + svgIcon('activity', 14) + '</div><div class="nc-kpi-val" style="color:var(--status-online);">' + onList.length + '</div><div class="nc-kpi-sub"><span class="nc-dot nc-dot-on"></span><span>Ready for 1-click KVM</span></div></div>' +
            kpi3 +
            '<div class="nc-kpi-card"><div class="nc-kpi-lbl"><span>Remote Profile</span>' + svgIcon('sliders', 14) + '</div><div class="nc-kpi-val" style="font-size:17px;">' + esc(prof.label) + '</div><div class="nc-kpi-sub"><span style="cursor:pointer;color:var(--accent);" data-pro-nav="p70:ui">Tune quality &amp; theme &rarr;</span></div></div>' +
            '</div>' +

            '<div class="nc-three-col">' +
            '<div class="nc-card nc-card-p">' +
            '<div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:12px;"><div><strong style="font-size:13.5px;">Workstation Quick Connect</strong><div style="font-size:11.5px;color:var(--txt-muted);">Top ' + topOnline.length + ' endpoints sorted by live availability</div></div><button type="button" class="nc-btn nc-btn-sm" data-pro-nav="devices">All ' + nList.length + ' &rarr;</button></div>' +
            (topOnline.length ? ('<div class="nc-table-wrap"><table class="nc-table"><thead><tr><th>Workstation</th><th>IP</th><th>Active User</th><th style="text-align:right;">Connect</th></tr></thead><tbody>' + recentRows + '</tbody></table></div>') : '<div class="nc-empty-state"><h3>No computers available</h3><p>' + (admin ? 'Enroll a Neon Agent workstation or click Sync Fleet.' : 'Ask your Master Admin to approve workstations for your account.') + '</p></div>') +
            '</div>' +

            '<div style="display:flex;flex-direction:column;gap:14px;">' +
            '<div class="nc-card nc-card-p">' +
            '<strong style="font-size:13.5px;display:block;margin-bottom:4px;">OS Distribution</strong>' +
            '<div style="font-size:11.5px;color:var(--txt-muted);margin-bottom:12px;">' + nList.length + ' total agent endpoints</div>' +
            '<div class="nc-os-track">' + osTrack + '</div>' +
            '<div class="nc-os-legend">' + osLegend + '</div>' +
            '</div>' +
            '<div class="nc-card nc-card-p">' +
            '<strong style="font-size:13.5px;display:block;margin-bottom:8px;">Quick Workspace Jump</strong>' +
            '<div style="display:flex;flex-direction:column;gap:7px;">' +
            (admin
                ? ('<button type="button" class="nc-btn" style="justify-content:flex-start;" data-pro-nav="p70:users">' + svgIcon('users', 13) + ' Create User ID &amp; Manage Team</button>' +
                   '<button type="button" class="nc-btn" style="justify-content:flex-start;" data-pro-nav="p70:access">' + svgIcon('shield', 13) + ' Approve Computers per User / Group</button>' +
                   '<button type="button" class="nc-btn" style="justify-content:flex-start;" data-pro-nav="relay">' + svgIcon('ext', 13) + ' Open SVLL Relay Panel (:5000)</button>')
                : ('<button type="button" class="nc-btn" style="justify-content:flex-start;" data-pro-nav="devices">' + svgIcon('monitor', 13) + ' Open My Approved Devices</button>' +
                   '<button type="button" class="nc-btn" style="justify-content:flex-start;" data-pro-nav="p70:ui">' + svgIcon('sliders', 13) + ' Display Theme &amp; Speed Presets</button>')) +
            '</div></div></div></div>';
    }

    function renderDevicesDataHtml(nList, mObj) {
        var admin = isMasterAdminUser();
        var filtered = filterDevicesList(nList, mObj);

        if (!admin && nList.length === 0) {
            return '<div class="nc-empty-state">' +
                '<span class="nc-chip nc-chip-muted">ACCESS RESTRICTED TO APPROVED DEVICES</span>' +
                '<h3>No computers approved for your account yet</h3>' +
                '<p>Contact your SVLL Master Admin to approve workstations for your User ID or add you to a Team Group (such as IT_TEAM).</p>' +
                '<button type="button" class="nc-btn nc-btn-primary" data-pro-act="sync-nodes">' + svgIcon('refresh', 13) + ' Refresh Approved Systems</button>' +
                '</div>';
        }
        if (!filtered.length) {
            return '<div class="nc-empty-state"><h3>No matching workstations</h3><p>Clear your search query or status filter above to see all ' + nList.length + ' computers.</p></div>';
        }

        if (proState.deviceViewMode === 'cards') {
            return '<div class="nc-cards-grid">' + filtered.map(function (item) {
                var n = item.n;
                var isOn = item.isOn;
                var r = getEffectiveNodeRights(n);
                var isFull = admin || ((r >>> 0) === 0xFFFFFFFF);
                var isSel = !!proState.bulkNodes[n._id];
                return '<div class="nc-dev-card ' + (isOn ? 'online' : '') + '">' +
                    '<div class="nc-dev-top">' +
                    '<div style="display:flex;align-items:flex-start;gap:9px;min-width:0;flex:1;">' +
                    '<input type="checkbox" data-pro-chk="' + esc(n._id) + '"' + (isSel ? ' checked' : '') + ' style="margin-top:3px;cursor:pointer;">' +
                    '<div style="min-width:0;">' +
                    '<div class="nc-dev-name" data-pro-node="' + esc(n._id) + '" data-pro-view="10">' + esc(n.name) + '</div>' +
                    '<div class="nc-dev-sub">' + esc(item.mName) + (item.uTxt ? ' &middot; ' + esc(item.uTxt) : '') + '</div>' +
                    '</div></div>' +
                    '<span class="nc-chip ' + (isOn ? 'nc-chip-green' : 'nc-chip-muted') + '"><span class="nc-dot ' + (isOn ? 'nc-dot-on' : 'nc-dot-off') + '"></span>' + (isOn ? 'Online' : 'Offline') + '</span>' +
                    '</div>' +
                    '<div class="nc-dev-meta">' +
                    '<div><div class="nc-dev-meta-k">IP Address</div><div class="nc-dev-meta-v">' + esc(n.ip || 'Cloud WAN') + '</div></div>' +
                    '<div><div class="nc-dev-meta-k">OS / Rights</div><div class="nc-dev-meta-v">' + esc(n.osdesc || (isFull ? 'Full Control' : describeRights(r))) + '</div></div>' +
                    '</div>' +
                    '<div class="nc-dev-actions">' + buildDeviceActionButtons(n, isOn, false) + '</div>' +
                    '</div>';
            }).join('') + '</div>';
        }

        var rows = filtered.map(function (item) {
            var n = item.n;
            var isOn = item.isOn;
            var r = getEffectiveNodeRights(n);
            var isFull = admin || ((r >>> 0) === 0xFFFFFFFF);
            var isSel = !!proState.bulkNodes[n._id];
            return '<tr>' +
                '<td style="width:32px;"><input type="checkbox" data-pro-chk="' + esc(n._id) + '"' + (isSel ? ' checked' : '') + ' style="cursor:pointer;"></td>' +
                '<td><div style="display:flex;align-items:center;gap:9px;"><span class="nc-dot ' + (isOn ? 'nc-dot-on' : 'nc-dot-off') + '"></span><div><strong style="cursor:pointer;" data-pro-node="' + esc(n._id) + '" data-pro-view="10">' + esc(n.name) + '</strong><div style="font-size:11px;color:var(--txt-muted);">' + esc(item.mName) + '</div></div></div></td>' +
                '<td><div>' + esc(item.uTxt || 'No local user') + '</div><div style="font-size:11px;color:var(--txt-muted);">' + esc(n.osdesc || 'Neon Agent') + '</div></td>' +
                '<td class="nc-mono" style="font-size:11.5px;">' + esc(n.ip || 'Cloud WAN') + '</td>' +
                '<td><span class="nc-chip nc-chip-blue">' + esc(isFull ? 'Full Control' : describeRights(r)) + '</span></td>' +
                '<td style="text-align:right;white-space:nowrap;"><div style="display:inline-flex;gap:5px;">' + buildDeviceActionButtons(n, isOn, true) + '</div></td>' +
                '</tr>';
        }).join('');

        return '<div class="nc-card"><div class="nc-table-wrap"><table class="nc-table">' +
            '<thead><tr><th style="width:32px;"><input type="checkbox" id="ncProDevAllChk" style="cursor:pointer;" title="Select all shown"></th><th>Workstation / Group</th><th>Logged User / OS</th><th>Endpoint IP</th><th>Access Rights</th><th style="text-align:right;">Quick Actions</th></tr></thead>' +
            '<tbody>' + rows + '</tbody></table></div></div>';
    }

    function renderDevicesView(nList, mList, mObj) {
        var admin = isMasterAdminUser();
        var onCount = nList.filter(function (n) { return !!(n.conn && (n.conn & 1) !== 0); }).length;
        var grpOpts = '<option value="">All Device Groups (' + mList.length + ')</option>' +
            mList.map(function (m) {
                return '<option value="' + esc(m._id) + '"' + (proState.deviceGroup === m._id ? ' selected' : '') + '>' + esc(m.name) + '</option>';
            }).join('');

        return '<div class="nc-page-head">' +
            '<div><h1 class="nc-page-title">' + (admin ? 'Workstation Fleet Directory' : 'My Approved Devices') + '</h1>' +
            '<p class="nc-page-sub">' + nList.length + ' workstations (' + onCount + ' online, ' + (nList.length - onCount) + ' offline) &middot; Instant 1-click KVM, Shell &amp; Files</p></div>' +
            '<div style="display:flex;gap:8px;flex-wrap:wrap;">' +
            (admin ? '<button type="button" class="nc-btn" data-pro-nav="multi">' + svgIcon('grid', 13) + ' Multi-Desktop</button>' : '') +
            '<button type="button" class="nc-btn" data-pro-act="sync-nodes">' + svgIcon('refresh', 13) + ' Sync</button>' +
            '</div></div>' +

            '<div class="nc-toolbar">' +
            '<div class="nc-toolbar-l">' +
            '<input id="ncProDevSearch" class="nc-input" type="text" placeholder="Search computer, IP, logged user, OS..." value="' + esc(proState.deviceSearch) + '" style="min-width:230px;flex:1;max-width:340px;">' +
            '<div class="nc-seg">' +
            '<button type="button" class="' + (proState.deviceStatus === 'all' ? 'active' : '') + '" data-pro-status="all">All (' + nList.length + ')</button>' +
            '<button type="button" class="' + (proState.deviceStatus === 'online' ? 'active' : '') + '" data-pro-status="online">Online (' + onCount + ')</button>' +
            '<button type="button" class="' + (proState.deviceStatus === 'offline' ? 'active' : '') + '" data-pro-status="offline">Offline (' + (nList.length - onCount) + ')</button>' +
            '</div>' +
            (mList.length > 0 ? '<select id="ncProDevGroupSel" class="nc-input">' + grpOpts + '</select>' : '') +
            '</div>' +
            '<div class="nc-toolbar-r">' +
            '<div class="nc-seg">' +
            '<button type="button" class="' + (proState.deviceViewMode === 'table' ? 'active' : '') + '" data-pro-viewmode="table">Table</button>' +
            '<button type="button" class="' + (proState.deviceViewMode === 'cards' ? 'active' : '') + '" data-pro-viewmode="cards">Cards</button>' +
            '</div>' +
            '</div></div>' +

            '<div id="ncDevDataSlot">' + renderDevicesDataHtml(nList, mObj) + '</div>';
    }

    function renderGroupsView(nList, mList) {
        var cards = mList.map(function (m) {
            var members = nList.filter(function (n) { return n.meshid === m._id; });
            var onC = members.filter(function (n) { return !!(n.conn && (n.conn & 1) !== 0); }).length;
            return '<div class="nc-card nc-card-p" style="display:flex;flex-direction:column;gap:12px;">' +
                '<div style="display:flex;justify-content:space-between;align-items:flex-start;gap:10px;">' +
                '<div><strong style="font-size:14px;">' + esc(m.name) + '</strong><div style="font-size:11.5px;color:var(--txt-muted);margin-top:2px;">' + esc(m.desc || 'Agent Device Group') + '</div></div>' +
                '<span class="nc-chip ' + (onC > 0 ? 'nc-chip-green' : 'nc-chip-muted') + '">' + onC + ' / ' + members.length + ' online</span>' +
                '</div>' +
                '<div style="display:flex;gap:8px;flex-wrap:wrap;padding-top:6px;border-top:1px solid var(--border-default);">' +
                '<button type="button" class="nc-btn nc-btn-primary nc-btn-sm" data-pro-filtergrp="' + esc(m._id) + '">Filter in Devices (' + members.length + ')</button>' +
                '<button type="button" class="nc-btn nc-btn-sm" data-pro-nav="p70:access">Manage Permissions</button>' +
                '</div></div>';
        }).join('');

        return '<div class="nc-page-head">' +
            '<div><h1 class="nc-page-title">Device Groups</h1><p class="nc-page-sub">' + mList.length + ' MeshCentral agent groups across your fleet</p></div>' +
            '<button type="button" class="nc-btn" data-pro-act="sync-nodes">' + svgIcon('refresh', 13) + ' Sync Groups</button>' +
            '</div>' +
            '<div class="nc-cards-grid">' + (cards || '<div class="nc-empty-state"><h3>No device groups found</h3></div>') + '</div>';
    }

    function renderCmdPaletteList() {
        var listEl = byId('ncCmdList');
        if (!listEl) return;
        var admin = isMasterAdminUser();
        var q = (proState.cmdQuery || '').toLowerCase().trim();
        var entries = [
            { kind: 'view', id: 'overview', label: 'Overview Dashboard', sub: 'Navigation', show: true },
            { kind: 'view', id: 'devices', label: admin ? 'Workstation Fleet Directory' : 'My Approved Devices', sub: 'Navigation', show: true },
            { kind: 'view', id: 'groups', label: 'Device Groups', sub: 'Navigation', show: admin },
            { kind: 'view', id: 'multi', label: 'Multi-Desktop Wall', sub: 'Remote Ops', show: admin },
            { kind: 'view', id: 'p70:users', label: 'Team Users & Access', sub: 'Governance', show: admin },
            { kind: 'view', id: 'p70:groups', label: 'Team Groups', sub: 'Governance', show: admin },
            { kind: 'view', id: 'p70:access', label: 'Approved Systems Matrix', sub: 'Governance', show: admin },
            { kind: 'view', id: 'p70:ui', label: 'Appearance & Remote Speed', sub: 'Preferences', show: true },
            { kind: 'view', id: 'account', label: 'My Account', sub: 'Preferences', show: true }
        ].filter(function (e) { return e.show; });

        getAllNodesList().forEach(function (n) {
            var isOn = !!(n.conn && (n.conn & 1) !== 0);
            entries.push({
                kind: 'node',
                id: n._id,
                label: n.name,
                sub: (isOn ? 'Online' : 'Offline') + ' &middot; ' + (n.ip || 'Cloud WAN') + ' (Launch KVM)',
                online: isOn
            });
        });

        var matches = entries.filter(function (e) {
            if (!q) return true;
            return (e.label + ' ' + e.sub).toLowerCase().indexOf(q) >= 0;
        }).slice(0, 14);

        if (proState.cmdIdx >= matches.length) proState.cmdIdx = 0;
        window._ncCmdMatches = matches;

        listEl.innerHTML = matches.map(function (m, idx) {
            var tag = m.kind === 'node'
                ? '<span class="nc-chip ' + (m.online ? 'nc-chip-green' : 'nc-chip-muted') + '">' + (m.online ? 'KVM Ready' : 'Inspect') + '</span>'
                : '<span class="nc-chip nc-chip-blue">' + esc(m.sub) + '</span>';
            return '<button type="button" class="nc-cmd-item ' + (idx === proState.cmdIdx ? 'sel' : '') + '" data-cmd-idx="' + idx + '">' +
                '<span style="display:flex;align-items:center;gap:8px;min-width:0;">' + svgIcon(m.kind === 'node' ? 'monitor' : 'layout', 14) + '<strong style="color:var(--txt-primary);">' + esc(m.label) + '</strong></span>' +
                tag + '</button>';
        }).join('') || '<div style="padding:18px;text-align:center;font-size:12px;color:var(--txt-muted);">No matching views or devices.</div>';
    }

    function openCmdPalette() {
        var modal = byId('ncCmdModal');
        if (!modal) return;
        proState.cmdOpen = true;
        proState.cmdQuery = '';
        proState.cmdIdx = 0;
        modal.classList.add('open');
        var inp = byId('ncCmdInput');
        if (inp) { inp.value = ''; setTimeout(function () { inp.focus(); }, 20); }
        renderCmdPaletteList();
    }

    function closeCmdPalette() {
        proState.cmdOpen = false;
        var modal = byId('ncCmdModal');
        if (modal) modal.classList.remove('open');
    }

    function execCmdIdx(idx) {
        var matches = window._ncCmdMatches || [];
        var item = matches[idx];
        if (!item) return;
        closeCmdPalette();
        if (item.kind === 'node') {
            var n = getAllNodesList().filter(function (x) { return x._id === item.id; })[0];
            var isOn = !!(n && n.conn && (n.conn & 1) !== 0);
            window.svllAdv.openNodeTab(item.id, isOn ? 11 : 10, isOn);
        } else {
            proNavigate(item.id);
        }
    }

    function onListItems(nList) {
        return nList.filter(function (n) { return !!(n.conn && (n.conn & 1) !== 0); }).slice(0, 8).map(function (n) {
            return '<div class="nc-notif-item" data-pro-node="' + esc(n._id) + '" data-pro-view="11" data-pro-autoconn="1">' +
                '<div><strong>' + esc(n.name) + '</strong><div style="font-size:11px;color:var(--txt-muted);">' + esc(n.ip || 'Cloud WAN') + '</div></div>' +
                '<span class="nc-chip nc-chip-green">Connect</span></div>';
        }).join('');
    }

    var lastProShellSig = '';
    var lastProCanvasSig = '';
    var ncPointerLockUntil = 0;
    var ncRenderLock = false;

    function isUiPointerBusy() {
        return Date.now() < ncPointerLockUntil;
    }

    function renderProShell(force) {
        if (!document.body || document.body.classList.contains('login')) return;
        var hasUser = (typeof userinfo !== 'undefined' && userinfo && userinfo.name);
        if (!hasUser) return;
        if (ncRenderLock) return;
        if (!force && isUiPointerBusy()) return;

        var admin = isMasterAdminUser();
        var nList = getAllNodesList();
        var mList = getAllMeshesList();
        var mObj = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
        var onCount = nList.filter(function (n) { return !!(n.conn && (n.conn & 1) !== 0); }).length;
        var activeId = getActiveNavId();
        var xv = (typeof window.xxcurrentView !== 'undefined') ? Number(window.xxcurrentView) : 1;
        var isDark = document.body.classList.contains('night');

        // During live KVM Desktop / Terminal, keep background main-thread pauses minimal
        if (!force && (xv === 11 || xv === 12)) {
            var kvmSig = [
                xv,
                (typeof currentNode !== 'undefined' && currentNode) ? currentNode._id + ':' + (currentNode.conn || 0) : '',
                (typeof deskState !== 'undefined' ? deskState : 0)
            ].join('|');
            if (kvmSig === window._ncLastKvmSig) return;
            window._ncLastKvmSig = kvmSig;
        }

        var railEl = byId('ncProRail');
        var topEl = byId('ncProTopbar');
        var roleKey = admin ? 'A' : 'S';

        // 1. Build Left Rail skeleton ONCE per role so buttons are NEVER destroyed while hovering/clicking
        if (railEl) {
            railEl.classList.toggle('collapsed', !!proState.railCollapsed);
            if (railEl.dataset.ncRole !== roleKey) {
                railEl.dataset.ncRole = roleKey;
                var secs = getNavSections(admin, nList.length, mList.length);
                var navHtml = secs.map(function (sec) {
                    return '<div><div class="nc-rail-sec nc-rail-hide">' + esc(sec.title) + '</div>' +
                        sec.items.map(function (it) {
                            var badgeId = it.id === 'devices' ? ' id="ncBadgeDevices"' : (it.id === 'groups' ? ' id="ncBadgeGroups"' : '');
                            return '<button type="button" class="nc-rail-item" data-pro-nav="' + esc(it.id) + '" title="' + esc(it.label) + '">' +
                                '<span class="nc-rail-item-l">' + svgIcon(it.icon, 15) + '<span class="nc-rail-lbl nc-rail-hide">' + esc(it.label) + '</span></span>' +
                                (it.badge != null ? '<span class="nc-rail-badge nc-rail-hide"' + badgeId + '>' + esc(it.badge) + '</span>' : '') +
                                '</button>';
                        }).join('') + '</div>';
                }).join('');

                railEl.innerHTML =
                    '<div class="nc-rail-head">' +
                    '<button type="button" class="nc-brand-btn" data-pro-nav="overview">' +
                    '<span class="nc-brand-ico">' + svgIcon('server', 15) + '</span>' +
                    '<span class="nc-rail-hide"><span id="ncRailBrand" class="nc-brand-title" style="display:block;"></span><span class="nc-brand-sub" style="display:block;">SVLL Fleet Pro</span></span>' +
                    '</button>' +
                    '<button type="button" id="ncRailColBtn" class="nc-icon-btn" data-pro-act="toggle-rail" title="Collapse sidebar"></button>' +
                    '</div>' +
                    '<nav class="nc-rail-nav">' + navHtml + '</nav>' +
                    '<div class="nc-rail-foot nc-rail-hide">' +
                    '<div class="nc-rail-stat">' +
                    '<div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:4px;"><span style="font-size:10px;text-transform:uppercase;letter-spacing:0.06em;color:var(--txt-muted);">Fleet Status</span><span id="ncFootDot" class="nc-dot nc-dot-off"></span></div>' +
                    '<div id="ncFootTxt" class="nc-mono" style="font-size:12px;font-weight:600;"></div>' +
                    '</div></div>';
            }

            // In-place property updates only (zero button DOM destruction)
            if (byId('ncRailBrand') && byId('ncRailBrand').textContent !== getBrandTitle()) {
                byId('ncRailBrand').textContent = getBrandTitle();
            }
            if (byId('ncBadgeDevices')) byId('ncBadgeDevices').textContent = String(nList.length);
            if (byId('ncBadgeGroups')) byId('ncBadgeGroups').textContent = String(mList.length);
            if (byId('ncFootDot')) byId('ncFootDot').className = 'nc-dot ' + (onCount > 0 ? 'nc-dot-on' : 'nc-dot-off');
            if (byId('ncFootTxt')) byId('ncFootTxt').textContent = onCount + ' / ' + nList.length + ' Agents Online';
            var colBtn = byId('ncRailColBtn');
            if (colBtn && colBtn.dataset.c !== (proState.railCollapsed ? '1' : '0')) {
                colBtn.dataset.c = proState.railCollapsed ? '1' : '0';
                colBtn.innerHTML = svgIcon(proState.railCollapsed ? 'chevR' : 'chevL', 14);
            }
            Array.prototype.forEach.call(railEl.querySelectorAll('.nc-rail-item[data-pro-nav]'), function (btn) {
                btn.classList.toggle('active', btn.getAttribute('data-pro-nav') === activeId);
            });
        }

        // 2. Build Topbar skeleton ONCE per role and update only text/badge in-place
        if (topEl) {
            if (topEl.dataset.ncRole !== roleKey) {
                topEl.dataset.ncRole = roleKey;
                var swatchColors = [
                    { id: 'cobalt', hex: '#3B82F6', name: 'Cobalt' },
                    { id: 'cyan', hex: '#06B6D4', name: 'Cyan' },
                    { id: 'emerald', hex: '#10B981', name: 'Emerald' },
                    { id: 'violet', hex: '#8B5CF6', name: 'Violet' }
                ];
                var swatches = swatchColors.map(function (c) {
                    return '<button type="button" class="nc-swatch-dot" data-pro-accent="' + c.id + '" title="' + c.name + '" style="background:' + c.hex + ';"></button>';
                }).join('');

                topEl.innerHTML =
                    '<div class="nc-crumb"><span id="ncTopBrand"></span><span>/</span><span id="ncTopCrumb">Overview</span></div>' +
                    '<button type="button" class="nc-cmd-trigger" data-pro-act="open-cmd">' +
                    '<span style="display:flex;align-items:center;gap:7px;">' + svgIcon('search', 13) + '<span>Search devices &amp; jump...</span></span>' +
                    '<span class="nc-mono" style="font-size:10px;padding:1px 5px;border-radius:4px;background:var(--bg-rail);border:1px solid var(--border-default);">Ctrl+K</span>' +
                    '</button>' +
                    '<div class="nc-top-actions">' +
                    '<div class="nc-accent-strip" title="Accent theme">' + swatches + '</div>' +
                    '<button type="button" id="ncThemeBtn" class="nc-icon-btn" data-pro-act="toggle-theme" title="Toggle Dark / Daylight"></button>' +
                    '<button type="button" id="ncNotifBtn" class="nc-icon-btn" data-pro-act="toggle-notif">' + svgIcon('bell', 14) + '</button>' +
                    (admin ? '<button type="button" class="nc-btn nc-btn-sm" data-pro-nav="relay">' + svgIcon('ext', 12) + ' Relay</button>' : '') +
                    '<span id="ncTopRoleChip" class="nc-chip ' + (admin ? 'nc-chip-blue' : 'nc-chip-muted') + '"></span>' +
                    '<a class="nc-btn nc-btn-sm" href="/logout" title="Sign Out">' + svgIcon('logout', 12) + ' Sign Out</a>' +
                    '</div>';
            }

            var crumbLbl = activeId === 'overview' ? 'Overview'
                : activeId === 'devices' ? (xv >= 9 && xv <= 19 && typeof currentNode !== 'undefined' && currentNode ? ('Devices / <strong>' + esc(currentNode.name) + '</strong>') : 'Devices')
                : activeId === 'groups' ? 'Device Groups'
                : activeId === 'multi' ? 'Multi-Desktop'
                : activeId === 'events' ? 'Live Events'
                : activeId === 'server' ? 'Server & Files'
                : activeId === 'account' ? 'My Account'
                : activeId === 'p70:users' ? 'Governance / Team Users'
                : activeId === 'p70:groups' ? 'Governance / Team Groups'
                : activeId === 'p70:access' ? 'Governance / Approved Systems'
                : activeId === 'p70:ui' ? 'Preferences / Display & Speed'
                : 'Overview';

            if (byId('ncTopBrand') && byId('ncTopBrand').textContent !== getBrandTitle()) byId('ncTopBrand').textContent = getBrandTitle();
            if (byId('ncTopCrumb') && byId('ncTopCrumb').innerHTML !== crumbLbl) byId('ncTopCrumb').innerHTML = crumbLbl;
            if (byId('ncTopRoleChip')) byId('ncTopRoleChip').textContent = (admin ? 'Admin · ' : 'User · ') + userinfo.name;
            if (byId('ncNotifBtn')) byId('ncNotifBtn').title = 'Online Agents (' + onCount + ')';
            var thBtn = byId('ncThemeBtn');
            if (thBtn && thBtn.dataset.d !== (isDark ? '1' : '0')) {
                thBtn.dataset.d = isDark ? '1' : '0';
                thBtn.innerHTML = svgIcon(isDark ? 'sun' : 'moon', 14);
            }
            Array.prototype.forEach.call(topEl.querySelectorAll('.nc-swatch-dot'), function (sw) {
                var actSw = sw.getAttribute('data-pro-accent') === proState.accent;
                sw.style.outline = actSw ? '2px solid var(--txt-primary)' : 'none';
                sw.style.outlineOffset = actSw ? '1px' : '0';
            });
        }

        var shellSig = [
            activeId, xv,
            (typeof currentNode !== 'undefined' && currentNode) ? currentNode._id + ':' + (currentNode.conn || 0) : '',
            (typeof desktop !== 'undefined' && desktop) ? desktop.State : 0
        ].join('|');

        if (force || shellSig !== lastProShellSig) {
            lastProShellSig = shellSig;
            renderInspectorBar();
        }

        var notifEl = byId('ncNotifDrawer');
        if (notifEl && proState.notifOpen) {
            var nItems = onListItems(nList);
            notifEl.innerHTML =
                '<div class="nc-card-head"><strong>Online Workstations (' + onCount + ')</strong><button type="button" class="nc-icon-btn" data-pro-act="toggle-notif">' + svgIcon('close', 13) + '</button></div>' +
                (nItems || '<div style="padding:16px;font-size:12px;color:var(--txt-muted);">No agents currently online.</div>');
        }

        updateNativeVsProContainers();
        var proView = byId('ncProView');
        if (proView && xv === 1 && proState.route !== 'multi') {
            var canvasSig = [
                admin ? 'A' : 'S', proState.route, proState.deviceSearch, proState.deviceStatus,
                proState.deviceGroup, proState.deviceViewMode,
                nList.map(function (n) { return n._id + ':' + (n.conn || 0) + ':' + (n.ip || '') + ':' + (n.users ? n.users.join(',') : ''); }).join('|'),
                mList.map(function (m) { return m._id + ':' + m.name; }).join('|'),
                Object.keys(proState.bulkNodes).filter(function (k) { return !!proState.bulkNodes[k]; }).join(','),
                detectDesktopProfile()
            ].join('::');

            if (force || canvasSig !== lastProCanvasSig) {
                lastProCanvasSig = canvasSig;
                var focusedId = (document.activeElement && document.activeElement.id) ? document.activeElement.id : '';
                if (focusedId === 'ncProDevSearch' && proState.route === 'devices' && byId('ncDevDataSlot')) {
                    byId('ncDevDataSlot').innerHTML = renderDevicesDataHtml(nList, mObj);
                } else if (proState.route === 'devices') {
                    proView.innerHTML = renderDevicesView(nList, mList, mObj);
                } else if (proState.route === 'groups') {
                    proView.innerHTML = renderGroupsView(nList, mList);
                } else {
                    proView.innerHTML = renderOverviewView(nList, mList, mObj);
                }
            }
        }
    }

    function renderFleetCards(force) { renderProShell(!!force); }
    function syncP10QuickBar() { renderInspectorBar(); }

    var kvmMouseState = {
        installed: false,
        lastMoveTs: 0,
        pendingEvent: null,
        moveTimer: null,
        downButtons: 0
    };

    function installKvmMouseGuardOnce() {
        if (kvmMouseState.installed) return;
        kvmMouseState.installed = true;

        var cloneMouseEvt = function (e) {
            return {
                pageX: e.pageX, pageY: e.pageY, clientX: e.clientX, clientY: e.clientY,
                offsetX: e.offsetX || 0, offsetY: e.offsetY || 0,
                which: e.which, button: e.button, buttons: e.buttons,
                addx: e.addx || 0, addy: e.addy || 0,
                target: e.target,
                preventDefault: function () {},
                stopPropagation: function () {}
            };
        };

        var flushPendingMove = function (origMove) {
            if (!kvmMouseState.pendingEvent) return;
            var pe = kvmMouseState.pendingEvent;
            kvmMouseState.pendingEvent = null;
            if (kvmMouseState.moveTimer) { clearTimeout(kvmMouseState.moveTimer); kvmMouseState.moveTimer = null; }
            kvmMouseState.lastMoveTs = Date.now();
            if (typeof origMove === 'function') origMove.call(window, pe);
        };

        try {
            if (typeof window.dmousemove === 'function' && !window.dmousemove._ncGuarded) {
                var origMove = window.dmousemove;
                var origDown = window.dmousedown;
                var origUp = window.dmouseup;

                window.dmousemove = function (e) {
                    var deskEl = byId('Desk');
                    var savedCursor = deskEl ? deskEl.style.cursor : '';
                    var restoreCursor = function () {
                        if (deskEl && savedCursor && savedCursor !== 'not-allowed' && deskEl.style.cursor === '') {
                            deskEl.style.cursor = savedCursor;
                        }
                    };
                    if (typeof desktop === 'undefined' || !desktop || desktop.State !== 3) {
                        var r0 = origMove.call(this, e);
                        restoreCursor();
                        return r0;
                    }
                    var now = Date.now();
                    if ((now - kvmMouseState.lastMoveTs) >= 16) {
                        kvmMouseState.pendingEvent = null;
                        if (kvmMouseState.moveTimer) { clearTimeout(kvmMouseState.moveTimer); kvmMouseState.moveTimer = null; }
                        kvmMouseState.lastMoveTs = now;
                        var r1 = origMove.call(this, e);
                        restoreCursor();
                        return r1;
                    }
                    kvmMouseState.pendingEvent = cloneMouseEvt(e);
                    if (!kvmMouseState.moveTimer) {
                        kvmMouseState.moveTimer = setTimeout(function () {
                            flushPendingMove(origMove);
                            restoreCursor();
                        }, 16 - (now - kvmMouseState.lastMoveTs));
                    }
                };
                window.dmousemove._ncGuarded = true;

                if (typeof origDown === 'function') {
                    window.dmousedown = function (e) {
                        flushPendingMove(origMove);
                        kvmMouseState.downButtons = e.buttons || (e.which === 1 ? 1 : (e.which === 3 ? 4 : 2));
                        return origDown.call(this, e);
                    };
                    window.dmousedown._ncGuarded = true;
                }

                if (typeof origUp === 'function') {
                    window.dmouseup = function (e) {
                        flushPendingMove(origMove);
                        kvmMouseState.downButtons = 0;
                        return origUp.call(this, e);
                    };
                    window.dmouseup._ncGuarded = true;
                }

                // Prevent stuck mouse button if user drags off canvas and releases outside #Desk
                window.addEventListener('mouseup', function (ev) {
                    if (!kvmMouseState.downButtons) return;
                    var tgt = ev.target;
                    if (tgt && (tgt.id === 'Desk' || tgt.id === 'DeskFocus')) return;
                    kvmMouseState.downButtons = 0;
                    kvmMouseState.pendingEvent = null;
                    try {
                        if (typeof desktop !== 'undefined' && desktop && desktop.State === 3 && desktop.m && typeof desktop.m.mouseup === 'function') {
                            desktop.m.mouseup(ev);
                        }
                    } catch (e) { }
                }, true);

                // Prevent stuck keys or buttons when switching browser tabs / losing focus
                window.addEventListener('blur', function () {
                    kvmMouseState.downButtons = 0;
                    kvmMouseState.pendingEvent = null;
                    try {
                        if (typeof desktop !== 'undefined' && desktop && desktop.State === 3 && desktop.m) {
                            if (typeof desktop.m.handleReleaseKeys === 'function') desktop.m.handleReleaseKeys();
                        }
                    } catch (e) { }
                });
            }

            if (typeof window.onDesktopStateChange === 'function' && !window.onDesktopStateChange._ncWrapped) {
                var origOsc = window.onDesktopStateChange;
                window.onDesktopStateChange = function () {
                    var r = origOsc.apply(this, arguments);
                    renderInspectorBar();
                    if (typeof window.deskAdjust === 'function') setTimeout(window.deskAdjust, 40);
                    return r;
                };
                window.onDesktopStateChange._ncWrapped = true;
            }

            // Re-fit remote desktop canvas automatically whenever #deskarea3x container resizes (preserves bottom taskbar)
            var dArea = byId('deskarea3x');
            if (dArea && !dArea._ncResizeObserved && typeof ResizeObserver !== 'undefined') {
                dArea._ncResizeObserved = true;
                var dRaf = 0;
                var ro = new ResizeObserver(function () {
                    if (dRaf) cancelAnimationFrame(dRaf);
                    dRaf = requestAnimationFrame(function () {
                        dRaf = 0;
                        try { if (typeof window.deskAdjust === 'function' && Number(window.xxcurrentView) === 11) window.deskAdjust(); } catch (e) { }
                    });
                });
                ro.observe(dArea);
            }

            if (typeof window.connectDesktop === 'function' && !window.connectDesktop._ncPerfWrapped) {
                var origCd = window.connectDesktop;
                window.connectDesktop = function () {
                    syncDesktopPerfGlobals();
                    return origCd.apply(this, arguments);
                };
                window.connectDesktop._ncPerfWrapped = true;
            }
        } catch (e) { }
    }

    function hookDeviceViewSelectorOnce() {
        try {
            if (typeof window.onDeviceViewChange === 'function' && !window.onDeviceViewChange._ncWrapped) {
                var origDvc = window.onDeviceViewChange;
                window.onDeviceViewChange = function (viewIdx) {
                    var r = origDvc.apply(this, arguments);
                    renderProShell(true);
                    return r;
                };
                window.onDeviceViewChange._ncWrapped = true;
            }
            if (typeof window.gotoDevice === 'function' && !window.gotoDevice._ncWrapped) {
                var origGd = window.gotoDevice;
                window.gotoDevice = function () {
                    ncRenderLock = true;
                    var r;
                    try { r = origGd.apply(this, arguments); } finally { ncRenderLock = false; }
                    renderProShell(true);
                    return r;
                };
                window.gotoDevice._ncWrapped = true;
            }
        } catch (e) { }
    }

    var kvmPerfAppliedOnce = false;
    function syncRoleExperience() {
        if (!document.body || document.body.classList.contains('login')) return;
        if (!kvmPerfAppliedOnce) { kvmPerfAppliedOnce = true; syncDesktopPerfGlobals(); }
        installKvmMouseGuardOnce();
        hookDeviceViewSelectorOnce();
        var hasUser = (typeof userinfo !== 'undefined' && userinfo && userinfo.name);
        if (!hasUser) return;

        var admin = isMasterAdminUser();
        document.body.classList.toggle('nc-role-admin', admin);
        document.body.classList.toggle('nc-role-subuser', !admin);

        var pHead = byId('ncPanelHeading');
        if (pHead) {
            pHead.textContent = admin
                ? (getBrandTitle() + ' — Team Access & Governance')
                : (getBrandTitle() + ' — Display & Remote Speed');
        }
        var statsWrap = document.querySelector('#p70 .svll-adv-stats');
        if (statsWrap) statsWrap.style.display = admin ? '' : 'none';
        var syncTopBtn = document.querySelector('#p70 .svll-adv-header button');
        if (syncTopBtn) syncTopBtn.style.display = admin ? '' : 'none';

        renderProShell(false);
    }

    function sendWs(payload) {
        try {
            if (typeof meshserver !== 'undefined' && meshserver && typeof meshserver.send === 'function') {
                meshserver.send(payload);
                return true;
            }
        } catch (e) { }
        return false;
    }

    function getAllNodesList() {
        var nObj = (typeof nodes !== 'undefined' && nodes) ? nodes : [];
        var list = [];
        if (Array.isArray(nObj)) {
            for (var i = 0; i < nObj.length; i++) {
                if (nObj[i] && nObj[i]._id) list.push(nObj[i]);
            }
        } else {
            Object.keys(nObj).forEach(function (k) {
                if (nObj[k] && nObj[k]._id) list.push(nObj[k]);
            });
        }
        list.sort(function (a, b) {
            var onA = (a.conn && (a.conn & 1) !== 0) ? 0 : 1;
            var onB = (b.conn && (b.conn & 1) !== 0) ? 0 : 1;
            if (onA !== onB) return onA - onB;
            return String(a.name || '').localeCompare(String(b.name || ''));
        });
        return list;
    }

    function getAllMeshesList() {
        var mObj = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
        var list = [];
        Object.keys(mObj).forEach(function (k) {
            if (mObj[k] && mObj[k]._id) list.push(mObj[k]);
        });
        list.sort(function (a, b) { return String(a.name || '').localeCompare(String(b.name || '')); });
        return list;
    }

    function describeRights(r) {
        if (r == null) return 'No Access';
        var ur = r >>> 0;
        if (ur === 0xFFFFFFFF) return 'Full Admin';
        if ((r & 8) === 0) return 'Limited Info';
        var parts = [];
        if ((r & 65536) === 0) parts.push((r & 256) !== 0 ? 'View Only' : 'Desktop');
        if ((r & 512) === 0) parts.push('Shell');
        if ((r & 1024) === 0) parts.push('Files');
        if ((r & 262144) !== 0 || (r & 64) !== 0) parts.push('Power');
        return parts.length ? parts.join(' + ') : 'Remote';
    }

    var activeSubTab = 'users';
    var selectedTargetId = '';
    var selectedGroupId = '';
    var ncCheckedNodes = {};   // Persistent selection map: never wiped on background refresh
    var ncCheckedMeshes = {};  // Persistent mesh selection map
    var lastDataSignature = '';
    var p70RefreshTimer = null;

    function mountProShellDom() {
        var container = byId('container');
        var col = byId('column_l');
        if (!container || !col || byId('ncProShell')) return;

        document.body.classList.add('nc-pro-active');
        applyProAccent(proState.accent);

        var shell = document.createElement('div');
        shell.id = 'ncProShell';
        shell.className = 'nc-pro-shell';
        shell.innerHTML =
            '<aside id="ncProRail" class="nc-pro-rail"></aside>' +
            '<div class="nc-pro-main-col">' +
            '<header id="ncProTopbar" class="nc-pro-topbar"></header>' +
            '<main id="ncProScroll" class="nc-pro-scroll">' +
            '<div id="ncProView" class="nc-pro-container"><div class="nc-empty-state"><h3>Connecting to NeonCentral...</h3><p>Loading workstation telemetry and team permissions.</p></div></div>' +
            '<div id="ncNativeHost">' +
            '<div id="ncInspectorBar" class="nc-inspector-head" style="display:none;"></div>' +
            '</div>' +
            '</main>' +
            '</div>' +
            '<div id="ncBulkDock" class="nc-bulk-dock" style="display:none;"></div>' +
            '<div id="ncNotifDrawer" class="nc-notif-pop"></div>';

        container.insertBefore(shell, container.firstChild);
        var host = byId('ncNativeHost');
        if (host && col.parentNode !== host) host.appendChild(col);

        if (!byId('ncCmdModal')) {
            var cmd = document.createElement('div');
            cmd.id = 'ncCmdModal';
            cmd.className = 'nc-modal-bg';
            cmd.innerHTML =
                '<div class="nc-cmd-box">' +
                '<div class="nc-cmd-head">' + svgIcon('search', 15) +
                '<input id="ncCmdInput" type="text" placeholder="Type a workstation name or view (Desktop, Governance, Groups)...">' +
                '<button type="button" class="nc-icon-btn" data-pro-act="close-cmd">' + svgIcon('close', 13) + '</button>' +
                '</div>' +
                '<div id="ncCmdList" class="nc-cmd-list"></div>' +
                '</div>';
            document.body.appendChild(cmd);
            cmd.addEventListener('click', function (ev) { if (ev.target === cmd) closeCmdPalette(); });
        }

        // Freeze background DOM replacement during user pointer down -> tap
        document.addEventListener('pointerdown', function () {
            ncPointerLockUntil = Date.now() + 550;
        }, true);
        document.addEventListener('pointerup', function () {
            ncPointerLockUntil = Date.now() + 60;
        }, true);
        document.addEventListener('pointercancel', function () {
            ncPointerLockUntil = 0;
        }, true);

        document.addEventListener('click', function (ev) {
            var tgt = ev.target && ev.target.nodeType === 3 ? ev.target.parentElement : ev.target;
            if (!tgt || !tgt.closest) return;

            if (tgt.closest('#p70 .nc-tab-btn')) {
                setTimeout(function () { renderProShell(true); }, 30);
            }

            var cmdItem = tgt.closest('[data-cmd-idx]');
            if (cmdItem) { execCmdIdx(parseInt(cmdItem.getAttribute('data-cmd-idx') || '0', 10)); return; }

            var navBtn = tgt.closest('[data-pro-nav]');
            if (navBtn) { ev.preventDefault(); proNavigate(navBtn.getAttribute('data-pro-nav')); return; }

            var nodeBtn = tgt.closest('[data-pro-node]');
            if (nodeBtn) {
                ev.preventDefault();
                var nid = nodeBtn.getAttribute('data-pro-node');
                var vw = parseInt(nodeBtn.getAttribute('data-pro-view') || '10', 10);
                var ac = nodeBtn.getAttribute('data-pro-autoconn') === '1';
                if (window.svllAdv && window.svllAdv.openNodeTab) window.svllAdv.openNodeTab(nid, vw, ac);
                return;
            }

            var grpBtn = tgt.closest('[data-pro-filtergrp]');
            if (grpBtn) {
                proState.deviceGroup = grpBtn.getAttribute('data-pro-filtergrp') || '';
                proNavigate('devices');
                return;
            }

            var stBtn = tgt.closest('[data-pro-status]');
            if (stBtn) { proState.deviceStatus = stBtn.getAttribute('data-pro-status') || 'all'; renderProShell(true); return; }

            var vmBtn = tgt.closest('[data-pro-viewmode]');
            if (vmBtn) {
                proState.deviceViewMode = vmBtn.getAttribute('data-pro-viewmode') === 'cards' ? 'cards' : 'table';
                try { localStorage.setItem('nc_device_view_mode', proState.deviceViewMode); } catch (e) { }
                renderProShell(true);
                return;
            }

            var acSwatch = tgt.closest('[data-pro-accent]');
            if (acSwatch) { applyProAccent(acSwatch.getAttribute('data-pro-accent')); renderProShell(true); return; }

            var actBtn = tgt.closest('[data-pro-act]');
            if (actBtn) {
                var act = actBtn.getAttribute('data-pro-act');
                if (act === 'toggle-rail') {
                    proState.railCollapsed = !proState.railCollapsed;
                    try { localStorage.setItem('nc_rail_collapsed', proState.railCollapsed ? '1' : '0'); } catch (e) { }
                    renderProShell(true);
                } else if (act === 'toggle-theme') {
                    var nextNight = document.body.classList.contains('night') ? '2' : '1';
                    if (window.svllAdv && window.svllAdv.setTheme) window.svllAdv.setTheme(nextNight);
                    renderProShell(true);
                } else if (act === 'toggle-notif') {
                    proState.notifOpen = !proState.notifOpen;
                    var nd = byId('ncNotifDrawer');
                    if (nd) nd.classList.toggle('open', proState.notifOpen);
                    renderProShell(true);
                } else if (act === 'open-cmd') {
                    openCmdPalette();
                } else if (act === 'close-cmd') {
                    closeCmdPalette();
                } else if (act === 'sync-nodes') {
                    sendWs({ action: 'meshes' });
                    sendWs({ action: 'nodes', id: '', filter: '', skip: 0 });
                    flashMsg('Fleet synced');
                    setTimeout(function () { renderProShell(true); }, 350);
                } else if (act === 'inspector-kvm') {
                    var cb = byId('connectbutton1');
                    if (cb && typeof connectDesktop === 'function') {
                        var isConnectedNow = (typeof desktop !== 'undefined' && desktop && desktop.State > 0) || (typeof deskState !== 'undefined' && deskState > 0);
                        if (isConnectedNow) connectDesktop(null, 0);
                        else connectDesktop(null, 3);
                        setTimeout(function () { renderInspectorBar(); }, 150);
                    } else if (typeof currentNode !== 'undefined' && currentNode && window.svllAdv) {
                        window.svllAdv.openNodeTab(currentNode._id, 11, true);
                    }
                } else if (act === 'bulk-clear') {
                    proState.bulkNodes = {};
                    renderProShell(true);
                } else if (act === 'bulk-classic') {
                    proNavigate('multi');
                } else if (act === 'bulk-multi') {
                    var checkedIds = Object.keys(proState.bulkNodes).filter(function (k) { return !!proState.bulkNodes[k]; });
                    if (checkedIds.length === 1) {
                        window.svllAdv.openNodeTab(checkedIds[0], 11, true);
                    } else {
                        proNavigate('multi');
                    }
                }
            }
        });

        document.addEventListener('input', function (ev) {
            if (!ev.target) return;
            if (ev.target.id === 'ncProDevSearch') {
                proState.deviceSearch = ev.target.value || '';
                var slot = byId('ncDevDataSlot');
                if (slot) slot.innerHTML = renderDevicesDataHtml(getAllNodesList(), (typeof meshes !== 'undefined' && meshes) ? meshes : {});
            } else if (ev.target.id === 'ncCmdInput') {
                proState.cmdQuery = ev.target.value || '';
                proState.cmdIdx = 0;
                renderCmdPaletteList();
            }
        });

        document.addEventListener('change', function (ev) {
            if (!ev.target) return;
            if (ev.target.id === 'ncProDevGroupSel') {
                proState.deviceGroup = ev.target.value || '';
                renderProShell(true);
            } else if (ev.target.id === 'ncProDevAllChk') {
                var chkOn = !!ev.target.checked;
                var mObj = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
                filterDevicesList(getAllNodesList(), mObj).forEach(function (it) {
                    if (chkOn) proState.bulkNodes[it.n._id] = true;
                    else delete proState.bulkNodes[it.n._id];
                });
                renderProShell(true);
            } else if (ev.target.hasAttribute('data-pro-chk')) {
                var id = ev.target.getAttribute('data-pro-chk');
                if (ev.target.checked) proState.bulkNodes[id] = true;
                else delete proState.bulkNodes[id];
                updateNativeVsProContainers();
            }
        });

        document.addEventListener('keydown', function (ev) {
            if ((ev.ctrlKey || ev.metaKey) && String(ev.key || '').toLowerCase() === 'k') {
                ev.preventDefault();
                if (proState.cmdOpen) closeCmdPalette();
                else openCmdPalette();
                return;
            }
            if (!proState.cmdOpen) return;
            var matches = window._ncCmdMatches || [];
            if (ev.key === 'Escape') { closeCmdPalette(); }
            else if (ev.key === 'ArrowDown' && matches.length) { ev.preventDefault(); proState.cmdIdx = (proState.cmdIdx + 1) % matches.length; renderCmdPaletteList(); }
            else if (ev.key === 'ArrowUp' && matches.length) { ev.preventDefault(); proState.cmdIdx = (proState.cmdIdx - 1 + matches.length) % matches.length; renderCmdPaletteList(); }
            else if (ev.key === 'Enter' && matches.length) { ev.preventDefault(); execCmdIdx(proState.cmdIdx); }
        });
    }

    function initSeventhCategory() {
        var isLoginScreen = !!(document.body && document.body.classList.contains('login'));
        var pName = (window.location && window.location.pathname) ? window.location.pathname.toLowerCase() : '';
        if (!isLoginScreen && pName !== '/logout') {
            if (!hasActiveTabAuth()) {
                clearTabAuthorized();
                window.location.replace('/logout');
                return;
            }
            markTabAuthorized();
            if (pName === '/login' && window.history && window.history.replaceState) {
                try {
                    window.history.replaceState({}, document.title, '/' + (window.location.search || ''));
                } catch (e) { }
            }
        }
        if (document.documentElement) document.documentElement.style.visibility = '';

        document.addEventListener('click', function (ev) {
            var a = ev.target && ev.target.closest ? ev.target.closest('a') : null;
            if (a && a.getAttribute('href') && a.getAttribute('href').toLowerCase().indexOf('logout') >= 0) {
                clearTabAuthorized();
            }
        }, true);

        applyNeonCentralBranding();

        var leftbar = byId('page_leftbar');
        var col = byId('column_l');
        var mainMenuTable = byId('MainMenuSpan');
        if (!leftbar || !col || typeof window.go !== 'function') {
            return;
        }

        if (byId('LeftMenuSvllAdvanced')) return;

        var lbBtn = document.createElement('div');
        lbBtn.id = 'LeftMenuSvllAdvanced';
        lbBtn.tabIndex = 0;
        lbBtn.className = 'lbbutton';
        lbBtn.onmouseup = function (e) { window.go(70, e); };
        leftbar.appendChild(lbBtn);

        if (mainMenuTable && mainMenuTable.rows && mainMenuTable.rows[0]) {
            var row = mainMenuTable.rows[0];
            var endCell = row.querySelector('.topbar_td_end');
            var td = document.createElement('td');
            td.id = 'MainMenuSvllAdvanced';
            td.tabIndex = 0;
            td.className = 'topbar_td style3x';
            td.innerText = 'Neon Access';
            td.onmouseup = function (e) { window.go(70, e); };
            if (endCell) row.insertBefore(td, endCell);
            else row.appendChild(td);
        }

        var p70 = document.createElement('div');
        p70.id = 'p70';
        p70.style.display = 'none';
        p70.innerHTML = buildPanelHtml();
        col.appendChild(p70);
        ensureBodyModals();
        mountProShellDom();

        document.addEventListener('click', function (ev) {
            if (!ev || ev._ncHandled) return;
            var tgt = ev.target && ev.target.nodeType === 3 ? ev.target.parentElement : ev.target;
            var btn = tgt && tgt.closest ? tgt.closest('[data-nc-act]') : null;
            if (!btn) return;
            var p70El = byId('p70');
            if (!p70El || !p70El.contains(btn)) return;
            ev._ncHandled = true;
            ev.preventDefault();
            ev.stopPropagation();
            handleNcActionButton(btn);
        }, true);

        var origGo = window.go;
        proState.origGo = origGo;
        window.go = function (x, event) {
            if (event && ((event.which === 3) || (event.button === 2))) return;

            var p70El = byId('p70');
            var lb7 = byId('LeftMenuSvllAdvanced');
            var mm7 = byId('MainMenuSvllAdvanced');

            if (x === 70) {
                try { if (typeof setSessionActivity === 'function') setSessionActivity(); } catch (e) { }
                try { if (typeof xxdialogMode !== 'undefined' && xxdialogMode) return; } catch (e) { }
                try { if (typeof QV === 'function') QV('uiMenu', false); } catch (e) { }
                try { if (typeof fullscreen !== 'undefined' && fullscreen && typeof deskToggleFull === 'function') deskToggleFull(); } catch (e) { }

                for (var i = 0; i < 61; i++) {
                    var pel = byId('p' + i);
                    if (pel) pel.style.display = 'none';
                }
                if (p70El) p70El.style.display = '';
                try { window.xxcurrentView = 70; } catch (e) { }
                if (lb7) { lb7.classList.remove('lbbuttonsel'); lb7.classList.add('lbbuttonsel2'); }
                if (mm7) { mm7.classList.add('fullselect'); }

                try {
                    if (window.location && window.history && window.history.replaceState) {
                        window.history.replaceState({}, document.title, '/?viewmode=70');
                    }
                } catch (e) { }

                window.svllAdv.syncDirectory(true);
                refreshPanelState(true);
                startP70AutoRefresh();
                renderProShell(true);
                return;
            }

            stopP70AutoRefresh();
            if (p70El) p70El.style.display = 'none';
            if (lb7) { lb7.classList.remove('lbbuttonsel'); lb7.classList.remove('lbbuttonsel2'); }
            if (mm7) { mm7.classList.remove('fullselect'); mm7.classList.remove('semiselect'); }

            var res = origGo.apply(this, arguments);
            if (x === 1 && proState.route === 'multi') {
                // Keep multi-desktop native host
            } else if (x === 1) {
                proState.route = proState.lastPrimary || 'overview';
            }
            renderProShell(true);
            return res;
        };

        try {
            if (window.location.search && window.location.search.indexOf('viewmode=70') >= 0) {
                setTimeout(function () { window.go(70); }, 300);
            }
        } catch (e) { }

        syncRoleExperience();
        setTimeout(syncRoleExperience, 150);
        setTimeout(syncRoleExperience, 450);
        setTimeout(syncRoleExperience, 900);
        setInterval(syncRoleExperience, 1500);
    }

    function computeStateSignature() {
        var nList = getAllNodesList();
        var mList = getAllMeshesList();
        var uMap = (typeof users !== 'undefined' && users) ? users : {};
        var gMap = (typeof usergroups !== 'undefined' && usergroups) ? usergroups : {};
        var linksDigest = nList.map(function (n) {
            return n._id + ':' + (n.conn || 0) + ':' + (n.links ? Object.keys(n.links).sort().map(function (k) { return k + '=' + (n.links[k].rights >>> 0); }).join(',') : '');
        }).join('|');
        var meshesDigest = mList.map(function (m) {
            return m._id + ':' + (m.links ? Object.keys(m.links).sort().map(function (k) { return k + '=' + (m.links[k].rights >>> 0); }).join(',') : '');
        }).join('|');
        var usersDigest = Object.keys(uMap).sort().map(function (k) { return k + ':' + (uMap[k].siteadmin || 0); }).join('|');
        var groupsDigest = Object.keys(gMap).sort().map(function (k) {
            return k + ':' + (gMap[k].links ? Object.keys(gMap[k].links).sort().join(',') : '');
        }).join('|');
        return activeSubTab + '::' + selectedTargetId + '::' + linksDigest + '::' + meshesDigest + '::' + usersDigest + '::' + groupsDigest;
    }

    function startP70AutoRefresh() {
        stopP70AutoRefresh();
        p70RefreshTimer = setInterval(function () {
            if (isUiPointerBusy()) return;
            var p70El = byId('p70');
            if (p70El && p70El.style.display !== 'none') {
                var actEl = document.activeElement;
                if (actEl && p70El.contains(actEl) && (actEl.tagName === 'BUTTON' || actEl.tagName === 'INPUT' || actEl.tagName === 'SELECT')) return;
                var sig = computeStateSignature();
                if (sig !== lastDataSignature) {
                    refreshDynamicTables(false);
                }
            }
        }, 1200);
    }

    function stopP70AutoRefresh() {
        if (p70RefreshTimer) {
            clearInterval(p70RefreshTimer);
            p70RefreshTimer = null;
        }
    }

    function buildPanelHtml() {
        return (
            '<div class="svll-adv-wrap">' +
            '<div class="svll-adv-header">' +
            '<div>' +
            '<h1 id="ncPanelHeading">NeonCentral — Team Access &amp; System Control</h1>' +
            '<p>Manage team groups, create user IDs &amp; passwords, approve specific computers, and customize appearance</p>' +
            '</div>' +
            '<div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap;">' +
            '<span id="svllAdvStatusPill" class="svll-adv-pill">Obsidian Dark Active</span>' +
            '<button type="button" onclick="window.svllAdv.syncDirectory(true)">↻ Sync All Systems</button>' +
            '<span id="svllAdvToast" class="svll-adv-toast"></span>' +
            '</div>' +
            '</div>' +

            '<div class="svll-adv-stats" style="margin-bottom:14px;">' +
            '<div class="svll-stat"><span class="svll-stat-k">Signed-In Account</span><strong id="svllStatUser">-</strong></div>' +
            '<div class="svll-stat"><span class="svll-stat-k">All Computers</span><strong id="svllStatNodes">0</strong></div>' +
            '<div class="svll-stat"><span class="svll-stat-k">Online Right Now</span><strong id="svllStatOnline" style="color:#34d399">0</strong></div>' +
            '<div class="svll-stat"><span class="svll-stat-k">Team Members</span><strong id="svllStatUsers">0</strong></div>' +
            '<div class="svll-stat"><span class="svll-stat-k">Team Groups</span><strong id="svllStatUGroups">0</strong></div>' +
            '</div>' +

            '<div class="nc-tabs" id="ncSubTabs">' +
            '<button type="button" class="nc-tab-btn active" data-nctab="users" onclick="window.svllAdv.switchSubTab(\'users\')">👤 Team User IDs &amp; Passwords</button>' +
            '<button type="button" class="nc-tab-btn" data-nctab="groups" onclick="window.svllAdv.switchSubTab(\'groups\')">👥 Team Groups</button>' +
            '<button type="button" class="nc-tab-btn" data-nctab="access" onclick="window.svllAdv.switchSubTab(\'access\')">🖥️ Approved Systems &amp; Permissions</button>' +
            '<button type="button" class="nc-tab-btn" data-nctab="ui" onclick="window.svllAdv.switchSubTab(\'ui\')">🎨 Appearance &amp; Speed</button>' +
            '</div>' +

            /* SUB-PANEL 1: TEAM USER IDS & PASSWORDS (ADMIN ONLY) */
            '<div id="ncSub-users" class="nc-subpanel active">' +
            '<div class="svll-adv-grid">' +
            '<div class="svll-adv-card">' +
            '<div class="svll-adv-card-head"><h3>Create / Update Team Member Account</h3><span class="svll-adv-sub">Separate User ID &amp; Password (Sees Approved PCs Only)</span></div>' +
            '<div class="nc-form-grid">' +
            '<div class="nc-field"><label>User ID / Username</label><input id="ncNewUserId" placeholder="e.g. rahul.it" autocomplete="off"></div>' +
            '<div class="nc-field"><label>Password (min 4 chars)</label><input id="ncNewUserPass" type="password" placeholder="Enter password" autocomplete="new-password"></div>' +
            '<div class="nc-field"><label>Account Role</label><select id="ncNewUserRole"><option value="standard">Team User (Approved PCs Only)</option><option value="admin">Master Admin (Full Access)</option></select></div>' +
            '<div class="nc-field"><label>Email (Optional)</label><input id="ncNewUserEmail" placeholder="optional@svll.in"></div>' +
            '</div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" class="svll-btn-primary" onclick="window.svllAdv.createUser()">+ Create Team User</button>' +
            '<button type="button" onclick="window.svllAdv.resetSelectedUserPassword()">Update Password for User ID</button>' +
            '</div>' +
            '</div>' +

            '<div class="svll-adv-card svll-adv-wide">' +
            '<div class="svll-adv-card-head"><h3>Team Members</h3><button type="button" onclick="window.svllAdv.syncDirectory(true)">↻ Sync List</button></div>' +
            '<div class="nc-table-wrap"><table class="nc-table">' +
            '<thead><tr><th>User ID</th><th>Role</th><th>Approved Computers</th><th>Status</th><th>Quick Actions</th></tr></thead>' +
            '<tbody id="ncUsersBody"></tbody>' +
            '</table></div>' +
            '</div>' +
            '</div>' +
            '</div>' +

            /* SUB-PANEL 2: TEAM GROUPS (ADMIN ONLY) */
            '<div id="ncSub-groups" class="nc-subpanel">' +
            '<div class="svll-adv-grid">' +
            '<div class="svll-adv-card">' +
            '<div class="svll-adv-card-head"><h3>Create Team Group</h3><span class="svll-adv-sub">Group users to grant shared system permissions at once</span></div>' +
            '<div class="nc-form-grid">' +
            '<div class="nc-field"><label>Team Group Name</label><input id="ncGroupName" placeholder="e.g. Raipur Branch IT"></div>' +
            '<div class="nc-field"><label>Description</label><input id="ncGroupDesc" placeholder="e.g. Branch desktop support team"></div>' +
            '</div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" class="svll-btn-primary" onclick="window.svllAdv.createTeamGroup()">+ Create Team Group</button>' +
            '</div>' +
            '</div>' +

            '<div class="svll-adv-card">' +
            '<div class="svll-adv-card-head"><h3>Assign Members to Team Group</h3><span class="svll-adv-sub">Users inherit every computer approved for the group</span></div>' +
            '<div class="nc-form-grid">' +
            '<div class="nc-field"><label>Select Team Group</label><select id="ncGroupSelect" onchange="window.svllAdv.onSelectGroupChange()"></select></div>' +
            '<div class="nc-field"><label>Add Team User</label><select id="ncGroupAddUserSelect"></select></div>' +
            '</div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" class="nc-btn-green" onclick="window.svllAdv.addMemberToGroup()">+ Add User to Team Group</button>' +
            '<button type="button" onclick="window.svllAdv.openAccessForGroup()">Set Approved Systems for Group →</button>' +
            '</div>' +
            '</div>' +

            '<div class="svll-adv-card svll-adv-wide">' +
            '<div class="svll-adv-card-head"><h3>Existing Team Groups &amp; Members</h3><button type="button" onclick="window.svllAdv.syncDirectory(true)">↻ Refresh</button></div>' +
            '<div class="nc-table-wrap"><table class="nc-table">' +
            '<thead><tr><th>Team Group</th><th>Members</th><th>Approved Systems / Groups</th><th>Action</th></tr></thead>' +
            '<tbody id="ncGroupsBody"></tbody>' +
            '</table></div>' +
            '</div>' +
            '</div>' +
            '</div>' +

            /* SUB-PANEL 3: APPROVED SYSTEMS & PERMISSIONS (ADMIN ONLY) */
            '<div id="ncSub-access" class="nc-subpanel">' +
            '<div class="svll-adv-card">' +
            '<div class="svll-adv-card-head">' +
            '<div><h3>Approve Which Systems a User or Team Group Can Access</h3><span class="svll-adv-sub">Select a target, choose permissions, check computers below, and click Approve Selected</span></div>' +
            '<button type="button" onclick="window.svllAdv.syncDirectory(true)">↻ Load All Systems</button>' +
            '</div>' +
            '<div class="nc-form-grid">' +
            '<div class="nc-field"><label>Target Team User or Team Group</label><select id="ncAccessTarget" onchange="window.svllAdv.onAccessTargetChange()"></select></div>' +
            '<div class="nc-field"><label>Permission Preset</label><select id="ncPermPreset" onchange="window.svllAdv.applyPermPreset()">' +
            '<option value="support">Support Standard (Screen + Shell + Files)</option>' +
            '<option value="desktop">Remote Screen Only (Mouse/Keyboard, No Files/Shell)</option>' +
            '<option value="view">View Screen Only (Read-Only, No Input)</option>' +
            '<option value="full">Full Device Admin</option>' +
            '</select></div>' +
            '<div class="nc-field"><label>Filter by Device Group</label><select id="ncSysGroupFilter" onchange="window.svllAdv.renderSystemChecklist(true)"><option value="">All Device Groups</option></select></div>' +
            '<div class="nc-field"><label>Filter by Status</label><select id="ncSysStatusFilter" onchange="window.svllAdv.renderSystemChecklist(true)">' +
            '<option value="all">All Computers</option>' +
            '<option value="online">Online Only</option>' +
            '<option value="offline">Offline Only</option>' +
            '<option value="approved">Approved Only</option>' +
            '<option value="unapproved">Not Approved Only</option>' +
            '</select></div>' +
            '<div class="nc-field"><label>Search Computer / IP</label><input id="ncSysSearch" placeholder="Type PC name..." oninput="window.svllAdv.renderSystemChecklist(true)"></div>' +
            '</div>' +

            '<div class="nc-check-grid">' +
            '<label><input type="checkbox" id="ncPermDesktop" checked> Remote Screen</label>' +
            '<label><input type="checkbox" id="ncPermViewOnly"> View Only (No Input)</label>' +
            '<label><input type="checkbox" id="ncPermTerminal" checked> Terminal Shell</label>' +
            '<label><input type="checkbox" id="ncPermFiles" checked> File Transfer</label>' +
            '<label><input type="checkbox" id="ncPermPower" checked> Power / Wake</label>' +
            '<label><input type="checkbox" id="ncPermFull"> Full Control</label>' +
            '</div>' +

            '<div id="ncGroupLeakWarn" style="display:none;padding:11px 14px;border-radius:10px;border:1px solid rgba(239,68,68,0.5);background:rgba(239,68,68,0.1);margin-bottom:10px;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px;">' +
            '<div style="font-size:12.5px;"><strong style="color:#ef4444;">⚠ Entire Device Group Access Active:</strong> <span id="ncGroupLeakText">This account currently inherits access to ALL computers inside a device group even if individual computers are unchecked.</span></div>' +
            '<button type="button" class="nc-btn-danger" onclick="window.svllAdv.revokeAllMeshAccess()">🔒 Remove Device Group Access</button>' +
            '</div>' +

            '<div class="nc-sys-toolbar">' +
            '<div class="svll-btn-row">' +
            '<button type="button" onclick="window.svllAdv.selectAllVisibleSystems()">☑ Select All Devices</button>' +
            '<button type="button" onclick="window.svllAdv.clearSelectedSystems()">☐ Uncheck All</button>' +
            '<span class="nc-sel-pill" id="ncSelectedCountPill">0 Selected</span>' +
            '</div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" class="nc-btn-green" onclick="window.svllAdv.applySelectedSystems(true)">✓ Approve Selected Systems</button>' +
            '<button type="button" class="nc-btn-danger" onclick="window.svllAdv.applySelectedSystems(false)">✕ Revoke Selected Systems</button>' +
            '<button type="button" class="nc-btn-danger" onclick="window.svllAdv.revokeAllTargetAccess()" title="Remove all approved PCs and device group grants for this target">Reset Target to 0 PCs</button>' +
            '</div>' +
            '</div>' +

            '<div class="nc-section-head"><strong>Individual Computers</strong><span id="ncNodeSummary" class="svll-adv-sub">0 shown</span></div>' +
            '<div id="ncNodeChecklist" class="nc-sys-grid"></div>' +

            '<div class="nc-section-head"><strong>Entire Device Groups (Grants every computer inside the group)</strong><span id="ncMeshSummary" class="svll-adv-sub">0 groups</span></div>' +
            '<div id="ncMeshChecklist" class="nc-sys-grid"></div>' +
            '</div>' +
            '</div>' +

            /* SUB-PANEL 4: APPEARANCE, BRANDING & SPEED (ALL USERS) */
            '<div id="ncSub-ui" class="nc-subpanel">' +
            '<div class="svll-adv-grid">' +
            '<div class="svll-adv-card">' +
            '<div class="svll-adv-card-head"><h3>NeonCentral Appearance &amp; Branding</h3><span class="svll-adv-sub">Easy instant UI customization</span></div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Custom Console Brand Name</strong><div class="svll-adv-hint">Updates title bar &amp; header immediately</div></div>' +
            '<div class="svll-btn-row">' +
            '<input id="ncCustomBrandInput" style="width:170px;" value="NeonCentral">' +
            '<button type="button" class="svll-btn-primary" onclick="window.svllAdv.saveBrandTitle()">Apply</button>' +
            '</div>' +
            '</div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Color Theme Mode</strong><div class="svll-adv-hint">Obsidian Dark, Clean Daylight, or Auto</div></div>' +
            '<div class="svll-seg" id="svllThemeSeg">' +
            '<button type="button" data-theme="1" onclick="window.svllAdv.setTheme(\'1\')">Dark Mode</button>' +
            '<button type="button" data-theme="2" onclick="window.svllAdv.setTheme(\'2\')">Light Mode</button>' +
            '<button type="button" data-theme="0" onclick="window.svllAdv.setTheme(\'0\')">Auto</button>' +
            '</div>' +
            '</div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Navigation Layout</strong><div class="svll-adv-hint">Left icon rail, top bar tabs, or centered</div></div>' +
            '<div class="svll-seg" id="svllLayoutSeg">' +
            '<button type="button" data-ui="1" onclick="window.svllAdv.setLayout(1)">Left Bar</button>' +
            '<button type="button" data-ui="2" onclick="window.svllAdv.setLayout(2)">Top Bar</button>' +
            '<button type="button" data-ui="3" onclick="window.svllAdv.setLayout(3)">Centered</button>' +
            '</div>' +
            '</div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Bottom Footer &amp; OS Labels</strong><div class="svll-adv-hint">Toggle footer bar &amp; OS captions on tiles</div></div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" id="svllToggleFooter" class="svll-switch" onclick="window.svllAdv.toggleFooter()">ON</button>' +
            '<button type="button" id="svllToggleOsName" class="svll-switch" onclick="window.svllAdv.toggleOsNames()">OFF</button>' +
            '</div>' +
            '</div>' +
            '</div>' +

            '<div class="svll-adv-card">' +
            '<div class="svll-adv-card-head"><h3>Remote Speed &amp; Quick Tools</h3><span class="svll-adv-sub">Performance profiles &amp; relay portal</span></div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Remote Desktop Speed Profile</strong><div class="svll-adv-hint">Low-CPU JPEG streaming eliminates remote lag</div></div>' +
            '<div class="svll-seg" id="svllDeskProfileSeg">' +
            '<button type="button" data-prof="turbo" onclick="window.svllAdv.setDesktopProfile(\'turbo\')">Turbo Low-CPU</button>' +
            '<button type="button" data-prof="balanced" onclick="window.svllAdv.setDesktopProfile(\'balanced\')">Balanced 100%</button>' +
            '<button type="button" data-prof="ultralow" onclick="window.svllAdv.setDesktopProfile(\'ultralow\')">Ultra Light</button>' +
            '<button type="button" data-prof="webp" onclick="window.svllAdv.setDesktopProfile(\'webp\')">WebP Legacy</button>' +
            '</div>' +
            '</div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Device List View Mode</strong><div class="svll-adv-hint">Switch My Devices layout</div></div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" onclick="window.svllAdv.openDevicesView(1)">Grid Cards</button>' +
            '<button type="button" onclick="window.svllAdv.openDevicesView(2)">Table List</button>' +
            '<button type="button" onclick="window.svllAdv.openDevicesView(3)">Multi-Desktop</button>' +
            '</div>' +
            '</div>' +
            '<div class="svll-adv-row">' +
            '<div><strong>Relay Panel (:5000) &amp; Agent Removal</strong><div class="svll-adv-hint">Open password-gated Agent Removal &amp; Ticket Console</div></div>' +
            '<div class="svll-btn-row">' +
            '<button type="button" class="svll-btn-primary" onclick="window.svllAdv.openRelayPortal()">Open SVLL Control Panel (:5000)</button>' +
            '<button type="button" onclick="window.svllAdv.resetUiDefaults()">Reset Defaults</button>' +
            '</div>' +
            '</div>' +
            '</div>' +
            '</div>' +
            '</div>' +

            '</div>'
        );
    }

    function handleNcActionButton(btn) {
        if (!btn) return;
        var act = btn.getAttribute('data-nc-act');
        var uid = btn.getAttribute('data-nc-uid') || '';
        var uname = btn.getAttribute('data-nc-uname') || '';
        var gid = btn.getAttribute('data-nc-gid') || '';
        if (act === 'access') {
            window.svllAdv.manageUserAccess(uid);
        } else if (act === 'password') {
            window.svllAdv.openPasswordModal(uid, uname);
        } else if (act === 'lock') {
            window.svllAdv.toggleLockUser(uid);
        } else if (act === 'delete-user') {
            window.svllAdv.openConfirmModal('user', uid, uname);
        } else if (act === 'delete-group') {
            window.svllAdv.openConfirmModal('group', uid, uname);
        } else if (act === 'remove-member') {
            window.svllAdv.removeMemberFromGroup(gid, uid);
        }
    }

    function bindNcActionButtons(rootEl) {
        if (!rootEl) return;
        Array.prototype.forEach.call(rootEl.querySelectorAll('[data-nc-act]'), function (btn) {
            btn.onclick = function (ev) {
                if (ev) {
                    if (ev._ncHandled) return false;
                    ev._ncHandled = true;
                    ev.preventDefault();
                    ev.stopPropagation();
                }
                handleNcActionButton(btn);
                return false;
            };
        });
    }

    function ensureBodyModals() {
        if (!document.body) return;
        var toast = byId('svllAdvToast');
        if (toast && toast.parentElement !== document.body) {
            document.body.appendChild(toast);
        }
        if (!byId('ncPassModal')) {
            var passBg = document.createElement('div');
            passBg.id = 'ncPassModal';
            passBg.className = 'nc-modal-bg';
            passBg.innerHTML =
                '<div class="nc-modal">' +
                '<h3>Reset Team User Password</h3>' +
                '<p id="ncPassModalDesc"></p>' +
                '<div class="nc-field"><label>New Password (min 4 characters)</label><input id="ncPassModalInput" type="password" placeholder="Enter new password" autocomplete="new-password"></div>' +
                '<div class="nc-modal-foot">' +
                '<button type="button" id="ncPassModalCancel">Cancel</button>' +
                '<button type="button" id="ncPassModalSave" class="svll-btn-primary">Save Password</button>' +
                '</div>' +
                '</div>';
            document.body.appendChild(passBg);
            passBg.addEventListener('click', function (ev) {
                if (ev.target === passBg) window.svllAdv.closeModal('ncPassModal');
            });
            byId('ncPassModalCancel').addEventListener('click', function () { window.svllAdv.closeModal('ncPassModal'); });
            byId('ncPassModalSave').addEventListener('click', function () { window.svllAdv.submitPasswordModal(); });
            byId('ncPassModalInput').addEventListener('keydown', function (ev) {
                if (ev.key === 'Enter') window.svllAdv.submitPasswordModal();
                else if (ev.key === 'Escape') window.svllAdv.closeModal('ncPassModal');
            });
        }
        if (!byId('ncConfirmModal')) {
            var confBg = document.createElement('div');
            confBg.id = 'ncConfirmModal';
            confBg.className = 'nc-modal-bg';
            confBg.innerHTML =
                '<div class="nc-modal">' +
                '<h3 id="ncConfirmTitle">Confirm Removal</h3>' +
                '<p id="ncConfirmDesc"></p>' +
                '<div class="nc-modal-foot">' +
                '<button type="button" id="ncConfirmModalCancel">Cancel</button>' +
                '<button type="button" id="ncConfirmModalOk" class="nc-btn-danger">Delete Permanently</button>' +
                '</div>' +
                '</div>';
            document.body.appendChild(confBg);
            confBg.addEventListener('click', function (ev) {
                if (ev.target === confBg) window.svllAdv.closeModal('ncConfirmModal');
            });
            byId('ncConfirmModalCancel').addEventListener('click', function () { window.svllAdv.closeModal('ncConfirmModal'); });
            byId('ncConfirmModalOk').addEventListener('click', function () { window.svllAdv.submitConfirmModal(); });
        }
    }

    function flashMsg(txt) {
        var el = byId('svllAdvToast');
        if (!el) return;
        el.innerText = txt;
        el.style.opacity = '1';
        clearTimeout(el._t);
        el._t = setTimeout(function () { el.style.opacity = '0'; }, 3000);
    }

    function updateSelectedCountUi() {
        var cnt = 0;
        Object.keys(ncCheckedNodes).forEach(function (k) { if (ncCheckedNodes[k]) cnt++; });
        Object.keys(ncCheckedMeshes).forEach(function (k) { if (ncCheckedMeshes[k]) cnt++; });
        var pill = byId('ncSelectedCountPill');
        if (pill) pill.innerText = cnt + ' Selected';
    }

    function buildRightsMask() {
        var full = byId('ncPermFull') && byId('ncPermFull').checked;
        if (full) return 0xFFFFFFFF;
        var desktop = byId('ncPermDesktop') && byId('ncPermDesktop').checked;
        var viewOnly = byId('ncPermViewOnly') && byId('ncPermViewOnly').checked;
        var terminal = byId('ncPermTerminal') && byId('ncPermTerminal').checked;
        var files = byId('ncPermFiles') && byId('ncPermFiles').checked;
        var power = byId('ncPermPower') && byId('ncPermPower').checked;

        var r = 8 | 16 | 128 | 16384 | 131072 | 1048576;
        if (!desktop && !viewOnly) r |= 65536;
        if (viewOnly) r |= 256;
        if (!terminal) r |= 512;
        if (!files) r |= 1024;
        if (power) r |= (64 | 262144);
        r |= (2048 | 4194304 | 8388608);
        return r;
    }

    function countApprovedDevicesForTarget(targetId) {
        var nList = getAllNodesList();
        var mList = getAllMeshesList();
        var cnt = 0;
        for (var i = 0; i < nList.length; i++) {
            if (nList[i].links && nList[i].links[targetId] != null) cnt++;
        }
        var meshCnt = 0;
        for (var j = 0; j < mList.length; j++) {
            if (mList[j].links && mList[j].links[targetId] != null) meshCnt++;
        }
        return { nodes: cnt, meshes: meshCnt };
    }

    function refreshDynamicTables(forceRender) {
        var sig = computeStateSignature();
        if (!forceRender && sig === lastDataSignature) {
            return;
        }
        lastDataSignature = sig;

        var admin = isMasterAdminUser();
        var nList = getAllNodesList();
        var mList = getAllMeshesList();
        var uMap = (typeof users !== 'undefined' && users) ? users : {};
        var gMap = (typeof usergroups !== 'undefined' && usergroups) ? usergroups : {};

        var onlineCount = 0;
        for (var i = 0; i < nList.length; i++) {
            if (nList[i].conn && (nList[i].conn & 1) !== 0) onlineCount++;
        }
        var allUsers = Object.keys(uMap);
        var allGroups = Object.keys(gMap);

        if (byId('svllStatUser')) byId('svllStatUser').innerText = (typeof userinfo !== 'undefined' && userinfo && userinfo.name) ? userinfo.name : 'admin';
        if (byId('svllStatNodes')) byId('svllStatNodes').innerText = String(nList.length);
        if (byId('svllStatOnline')) byId('svllStatOnline').innerText = String(onlineCount);
        if (byId('svllStatUsers')) byId('svllStatUsers').innerText = String(allUsers.length);
        if (byId('svllStatUGroups')) byId('svllStatUGroups').innerText = String(allGroups.length);

        var tabsWrap = byId('ncSubTabs');
        if (tabsWrap) {
            Array.prototype.forEach.call(tabsWrap.querySelectorAll('button'), function (btn) {
                var t = btn.getAttribute('data-nctab');
                if (t !== 'ui') btn.style.display = admin ? '' : 'none';
            });
        }
        if (!admin && activeSubTab !== 'ui') {
            window.svllAdv.switchSubTab('ui');
            return;
        }
        if (!admin) return;

        // Render Team Members Table
        var uBody = byId('ncUsersBody');
        if (uBody) {
            if (!allUsers.length) {
                uBody.innerHTML = '<tr><td colspan="5">No team members found yet. Click Sync List or create one above.</td></tr>';
            } else {
                uBody.innerHTML = allUsers.sort().map(function (uid) {
                    var u = uMap[uid];
                    var sa = u.siteadmin || 0;
                    var isFullAdmin = (sa === -1 || (sa >>> 0) === 0xFFFFFFFF);
                    var isAdm = isFullAdmin || ((sa & 2) !== 0);
                    var isSelf = !!(typeof userinfo !== 'undefined' && userinfo && u._id === userinfo._id);
                    var isLocked = (!isFullAdmin && (sa & 32) !== 0);
                    var counts = countApprovedDevicesForTarget(u._id);
                    var accessTxt = isAdm ? '<span class="nc-chip nc-chip-blue">All Systems (Admin)</span>'
                        : (counts.meshes > 0
                            ? '<span class="nc-chip nc-chip-red">ALL PCs (' + counts.meshes + ' Device Group) · ' + counts.nodes + ' PCs</span>'
                            : '<span class="nc-chip nc-chip-green">' + counts.nodes + ' Approved PCs</span>');

                    var actionsHtml = '<button type="button" data-nc-act="access" data-nc-uid="' + esc(u._id) + '" data-nc-uname="' + esc(u.name) + '">Approved PCs</button>' +
                        '<button type="button" data-nc-act="password" data-nc-uid="' + esc(u._id) + '" data-nc-uname="' + esc(u.name) + '">Password</button>';
                    if (!isFullAdmin && !isSelf) {
                        actionsHtml += '<button type="button" data-nc-act="lock" data-nc-uid="' + esc(u._id) + '" data-nc-uname="' + esc(u.name) + '">' + (isLocked ? 'Unlock' : 'Lock') + '</button>';
                        actionsHtml += '<button type="button" class="nc-btn-danger" data-nc-act="delete-user" data-nc-uid="' + esc(u._id) + '" data-nc-uname="' + esc(u.name) + '">Delete</button>';
                    }

                    return '<tr>' +
                        '<td><strong>' + esc(u.name) + '</strong>' + (u.email ? '<br><span style="opacity:0.7;font-size:11px;">' + esc(u.email) + '</span>' : '') + '</td>' +
                        '<td>' + (isAdm ? '<span class="nc-chip nc-chip-blue">Master Admin</span>' : '<span class="nc-chip nc-chip-muted">Team User</span>') + '</td>' +
                        '<td>' + accessTxt + '</td>' +
                        '<td>' + (isLocked ? '<span class="nc-chip nc-chip-red">Locked</span>' : '<span class="nc-chip nc-chip-green">Active</span>') + '</td>' +
                        '<td><div class="svll-btn-row">' + actionsHtml + '</div></td></tr>';
                }).join('');
            }
            bindNcActionButtons(uBody);
        }

        // Populate Group & User Selects
        var gSel = byId('ncGroupSelect');
        if (gSel) {
            var curG = selectedGroupId || gSel.value;
            gSel.innerHTML = allGroups.length
                ? allGroups.map(function (gid) { return '<option value="' + esc(gid) + '">' + esc(gMap[gid].name) + '</option>'; }).join('')
                : '<option value="">-- No Team Groups --</option>';
            if (curG && gMap[curG]) gSel.value = curG;
            selectedGroupId = gSel.value;
        }
        var gUserSel = byId('ncGroupAddUserSelect');
        if (gUserSel) {
            var prevGU = gUserSel.value;
            gUserSel.innerHTML = allUsers.sort().map(function (uid) {
                return '<option value="' + esc(uMap[uid].name) + '">' + esc(uMap[uid].name) + '</option>';
            }).join('');
            if (prevGU) gUserSel.value = prevGU;
        }

        // Populate Device Group Filter
        var dgFilter = byId('ncSysGroupFilter');
        if (dgFilter) {
            var prevDg = dgFilter.value;
            dgFilter.innerHTML = '<option value="">All Device Groups (' + mList.length + ')</option>' +
                mList.map(function (m) { return '<option value="' + esc(m._id) + '">' + esc(m.name) + '</option>'; }).join('');
            if (prevDg && ((typeof meshes !== 'undefined' && meshes[prevDg]) || prevDg === '')) dgFilter.value = prevDg;
        }

        // Render Team Groups Table
        var gBody = byId('ncGroupsBody');
        if (gBody) {
            if (!allGroups.length) {
                gBody.innerHTML = '<tr><td colspan="4">No team groups created yet. Create one on the left card.</td></tr>';
            } else {
                gBody.innerHTML = allGroups.map(function (gid) {
                    var g = gMap[gid];
                    var members = [];
                    if (g.links) {
                        Object.keys(g.links).forEach(function (lid) {
                            if (lid.indexOf('user/') === 0) {
                                var uname = (g.links[lid] && g.links[lid].name) || lid.split('/')[2] || lid;
                                members.push({ id: lid, name: uname });
                            }
                        });
                    }
                    var counts = countApprovedDevicesForTarget(g._id);
                    var memberHtml = members.length
                        ? members.map(function (m) {
                            return '<span class="nc-chip nc-chip-blue" style="margin:2px;">' + esc(m.name) +
                                '<button type="button" class="nc-chip-x" data-nc-act="remove-member" data-nc-gid="' + esc(g._id) + '" data-nc-uid="' + esc(m.id) + '" title="Remove ' + esc(m.name) + ' from ' + esc(g.name) + '">×</button></span>';
                        }).join('')
                        : '<span style="opacity:0.7;">No members yet</span>';
                    return '<tr>' +
                        '<td><strong>' + esc(g.name) + '</strong>' + (g.desc ? '<br><span style="opacity:0.7;font-size:11px;">' + esc(g.desc) + '</span>' : '') + '</td>' +
                        '<td>' + memberHtml + '</td>' +
                        '<td><span class="nc-chip nc-chip-green">' + counts.nodes + ' PCs, ' + counts.meshes + ' Groups</span></td>' +
                        '<td><div class="svll-btn-row">' +
                        '<button type="button" class="svll-btn-primary" data-nc-act="access" data-nc-uid="' + esc(g._id) + '" data-nc-uname="' + esc(g.name) + '">Approve PCs</button>' +
                        '<button type="button" class="nc-btn-danger" data-nc-act="delete-group" data-nc-uid="' + esc(g._id) + '" data-nc-uname="' + esc(g.name) + '">Delete</button>' +
                        '</div></td></tr>';
                }).join('');
            }
            bindNcActionButtons(gBody);
        }

        // Populate Approved Systems Target Select
        var accSel = byId('ncAccessTarget');
        if (accSel) {
            var curT = selectedTargetId || accSel.value;
            var opts = [];
            if (allGroups.length) {
                opts.push('<optgroup label="Team Groups">');
                allGroups.forEach(function (gid) {
                    opts.push('<option value="' + esc(gMap[gid]._id) + '">👥 Team Group: ' + esc(gMap[gid].name) + '</option>');
                });
                opts.push('</optgroup>');
            }
            if (allUsers.length) {
                opts.push('<optgroup label="Individual Team Users">');
                allUsers.sort().forEach(function (uid) {
                    var u = uMap[uid];
                    opts.push('<option value="' + esc(u._id) + '">👤 User: ' + esc(u.name) + '</option>');
                });
                opts.push('</optgroup>');
            }
            accSel.innerHTML = opts.join('') || '<option value="">No users or groups</option>';
            if (curT && (uMap[curT] || gMap[curT])) accSel.value = curT;
            selectedTargetId = accSel.value;
        }

        window.svllAdv.renderSystemChecklist();
    }

    function refreshPanelState(forceRender) {
        if (!forceRender && isUiPointerBusy()) return;
        applyNeonCentralBranding();

        var curTheme = '1';
        try { curTheme = typeof getstore === 'function' ? String(getstore('nightMode', '1')) : (localStorage.getItem('nightMode') || '1'); } catch (e) { }
        var isDark = document.body.classList.contains('night');

        var pill = byId('svllAdvStatusPill');
        if (pill) pill.innerText = isDark ? 'Obsidian Dark Active' : 'Clean Daylight Active';

        var brandIn = byId('ncCustomBrandInput');
        if (brandIn && document.activeElement !== brandIn) brandIn.value = getBrandTitle();

        var segTheme = byId('svllThemeSeg');
        if (segTheme) {
            Array.prototype.forEach.call(segTheme.querySelectorAll('button'), function (b) {
                b.classList.toggle('active', b.getAttribute('data-theme') === curTheme);
            });
        }

        var curUi = '1';
        try { curUi = typeof getstore === 'function' ? String(getstore('uiMode', '1')) : '1'; } catch (e) { }
        var segUi = byId('svllLayoutSeg');
        if (segUi) {
            Array.prototype.forEach.call(segUi.querySelectorAll('button'), function (b) {
                b.classList.toggle('active', b.getAttribute('data-ui') === curUi);
            });
        }

        var fBtn = byId('svllToggleFooter');
        if (fBtn) {
            var fbOn = (typeof footerBar !== 'undefined') ? !!footerBar : (localStorage.getItem('footerBar') !== '0');
            fBtn.innerText = fbOn ? 'ON' : 'OFF';
            fBtn.classList.toggle('on', fbOn);
        }

        var osBtn = byId('svllToggleOsName');
        var realChk = byId('RealNameCheckBox');
        if (osBtn && realChk) {
            osBtn.innerText = realChk.checked ? 'ON' : 'OFF';
            osBtn.classList.toggle('on', realChk.checked);
        }

        var profSeg = byId('svllDeskProfileSeg');
        if (profSeg) {
            var activeProf = detectDesktopProfile();
            Array.prototype.forEach.call(profSeg.querySelectorAll('button'), function (b) {
                b.classList.toggle('active', b.getAttribute('data-prof') === activeProf);
            });
        }

        refreshDynamicTables(forceRender !== false);
    }

    window.svllAdv = {
        switchSubTab: function (tab) {
            activeSubTab = tab;
            var tabsWrap = byId('ncSubTabs');
            if (tabsWrap) {
                Array.prototype.forEach.call(tabsWrap.querySelectorAll('button'), function (b) {
                    b.classList.toggle('active', b.getAttribute('data-nctab') === tab);
                });
            }
            ['users', 'groups', 'access', 'ui'].forEach(function (k) {
                var p = byId('ncSub-' + k);
                if (p) p.classList.toggle('active', k === tab);
            });
            if (tab === 'access' && isMasterAdminUser()) {
                sendWs({ action: 'meshes' });
                sendWs({ action: 'nodes', id: '', filter: '', skip: 0 });
            }
            refreshPanelState(true);
        },
        syncDirectory: function (fetchAllNodes) {
            if (isMasterAdminUser()) {
                sendWs({ action: 'users' });
                sendWs({ action: 'usergroups' });
                sendWs({ action: 'meshes' });
                if (fetchAllNodes) {
                    sendWs({ action: 'nodes', id: '', filter: '', skip: 0 });
                }
            }
            setTimeout(function () { refreshDynamicTables(true); }, 450);
            flashMsg('All systems & team directory synced');
        },
        createUser: function () {
            var uname = (byId('ncNewUserId').value || '').trim();
            var pass = byId('ncNewUserPass').value || '';
            var role = byId('ncNewUserRole').value;
            var email = (byId('ncNewUserEmail').value || '').trim();
            if (!uname) { alert('Enter a User ID.'); return; }
            if (pass.length < 4) { alert('Password must be at least 4 characters.'); return; }

            sendWs({
                action: 'adduser',
                username: uname,
                email: email,
                pass: pass,
                resetNextLogin: false,
                randomPassword: false,
                removeEvents: false
            });
            flashMsg('Creating user "' + uname + '"...');
            byId('ncNewUserPass').value = '';

            setTimeout(function () {
                sendWs({ action: 'users' });
                setTimeout(function () {
                    var uMap = (typeof users !== 'undefined' && users) ? users : {};
                    var found = Object.keys(uMap).find(function (k) { return (uMap[k].name || '').toLowerCase() === uname.toLowerCase(); });
                    if (found && role === 'admin') {
                        sendWs({ action: 'edituser', id: uMap[found]._id, siteadmin: 0xFFFFFFFF });
                    }
                    if (found) selectedTargetId = uMap[found]._id;
                    refreshDynamicTables(true);
                    flashMsg('Team user "' + uname + '" ready! Approve computers in Approved Systems tab.');
                }, 600);
            }, 600);
        },
        closeModal: function (id) {
            var el = byId(id);
            if (el) el.classList.remove('open');
        },
        openPasswordModal: function (uid, uname) {
            ensureBodyModals();
            window._ncPassTargetUid = uid;
            window._ncPassTargetName = uname;
            if (byId('ncPassModalDesc')) byId('ncPassModalDesc').innerText = 'Set a new login password for "' + uname + '":';
            if (byId('ncPassModalInput')) byId('ncPassModalInput').value = '';
            if (byId('ncPassModal')) byId('ncPassModal').classList.add('open');
            setTimeout(function () { if (byId('ncPassModalInput')) byId('ncPassModalInput').focus(); }, 50);
        },
        submitPasswordModal: function () {
            var uid = window._ncPassTargetUid || '';
            var uname = window._ncPassTargetName || uid;
            var pass = byId('ncPassModalInput') ? byId('ncPassModalInput').value : '';
            if (pass.length < 4) { alert('Password must be at least 4 characters.'); return; }
            sendWs({ action: 'changeuserpass', userid: uid, pass: pass, removeMultiFactor: false, resetNextLogin: false });
            window.svllAdv.closeModal('ncPassModal');
            flashMsg('Password updated for "' + uname + '"');
        },
        openConfirmModal: function (kind, uid, uname) {
            ensureBodyModals();
            window._ncConfirmKind = kind;
            window._ncConfirmUid = uid;
            window._ncConfirmName = uname;
            if (byId('ncConfirmTitle')) byId('ncConfirmTitle').innerText = kind === 'group' ? 'Delete Team Group' : 'Delete Team User';
            if (byId('ncConfirmDesc')) byId('ncConfirmDesc').innerText = 'Permanently delete "' + uname + '"? Their access to approved systems will end immediately.';
            if (byId('ncConfirmModal')) byId('ncConfirmModal').classList.add('open');
        },
        submitConfirmModal: function () {
            var kind = window._ncConfirmKind;
            var uid = window._ncConfirmUid;
            var uname = window._ncConfirmName;
            window.svllAdv.closeModal('ncConfirmModal');
            if (kind === 'group') {
                sendWs({ action: 'deleteusergroup', ugrpid: uid });
                try {
                    if (typeof usergroups !== 'undefined' && usergroups) delete usergroups[uid];
                    if (typeof users !== 'undefined' && users) {
                        Object.keys(users).forEach(function (k) {
                            if (users[k] && users[k].links) delete users[k].links[uid];
                        });
                    }
                    getAllNodesList().forEach(function (n) { if (n.links) delete n.links[uid]; });
                    getAllMeshesList().forEach(function (m) { if (m.links) delete m.links[uid]; });
                } catch (e) { }
                if (selectedTargetId === uid) selectedTargetId = '';
                if (selectedGroupId === uid) selectedGroupId = '';
                flashMsg('Deleted Team Group "' + uname + '"');
                refreshDynamicTables(true);
                setTimeout(function () {
                    sendWs({ action: 'usergroups' });
                    sendWs({ action: 'users' });
                    setTimeout(function () { refreshDynamicTables(true); }, 450);
                }, 350);
            } else {
                sendWs({ action: 'deleteuser', userid: uid, username: uname });
                try {
                    if (typeof users !== 'undefined' && users) delete users[uid];
                    if (typeof usergroups !== 'undefined' && usergroups) {
                        Object.keys(usergroups).forEach(function (k) {
                            if (usergroups[k] && usergroups[k].links) delete usergroups[k].links[uid];
                        });
                    }
                } catch (e) { }
                if (selectedTargetId === uid) selectedTargetId = '';
                flashMsg('Deleted team user "' + uname + '"');
                refreshDynamicTables(true);
                setTimeout(function () {
                    sendWs({ action: 'users' });
                    sendWs({ action: 'usergroups' });
                    setTimeout(function () { refreshDynamicTables(true); }, 450);
                }, 350);
            }
        },
        prefillUserPassword: function (username) {
            var uMap = (typeof users !== 'undefined' && users) ? users : {};
            var key = Object.keys(uMap).find(function (k) { return (uMap[k].name || '').toLowerCase() === String(username || '').toLowerCase(); });
            if (key) window.svllAdv.openPasswordModal(uMap[key]._id, uMap[key].name);
        },
        resetSelectedUserPassword: function () {
            var uname = (byId('ncNewUserId').value || '').trim();
            var pass = byId('ncNewUserPass').value || '';
            if (!uname || pass.length < 4) { alert('Enter User ID and new password (min 4 chars).'); return; }
            var uMap = (typeof users !== 'undefined' && users) ? users : {};
            var key = Object.keys(uMap).find(function (k) { return (uMap[k].name || '').toLowerCase() === uname.toLowerCase(); });
            if (!key) { alert('User "' + uname + '" not found.'); return; }
            sendWs({ action: 'changeuserpass', userid: uMap[key]._id, pass: pass, removeMultiFactor: false, resetNextLogin: false });
            byId('ncNewUserPass').value = '';
            flashMsg('Password updated for "' + uname + '"');
        },
        toggleLockUser: function (uid) {
            var uMap = (typeof users !== 'undefined' && users) ? users : {};
            var u = uMap[uid];
            if (!u) return;
            var sa = u.siteadmin || 0;
            if (sa === -1 || (sa >>> 0) === 0xFFFFFFFF) return;
            if ((sa & 32) === 0) sa += 32;
            else sa -= 32;
            u.siteadmin = sa;
            sendWs({ action: 'edituser', id: uid, userid: uid, siteadmin: sa });
            refreshDynamicTables(true);
            flashMsg(((sa & 32) !== 0 ? 'Locked ' : 'Unlocked ') + u.name);
            setTimeout(function () { sendWs({ action: 'users' }); setTimeout(function () { refreshDynamicTables(true); }, 500); }, 500);
        },
        deleteUser: function (uid, uname) {
            window.svllAdv.openConfirmModal('user', uid, uname);
        },
        createTeamGroup: function () {
            var name = (byId('ncGroupName').value || '').trim();
            var desc = (byId('ncGroupDesc').value || '').trim();
            if (!name) { alert('Enter a Team Group name.'); return; }
            sendWs({ action: 'createusergroup', name: name, desc: desc });
            byId('ncGroupName').value = '';
            byId('ncGroupDesc').value = '';
            flashMsg('Created Team Group "' + name + '"');
            setTimeout(function () { sendWs({ action: 'usergroups' }); setTimeout(function () { refreshDynamicTables(true); }, 500); }, 500);
        },
        deleteTeamGroup: function (ugrpid, gname) {
            window.svllAdv.openConfirmModal('group', ugrpid, gname);
        },
        onSelectGroupChange: function () {
            selectedGroupId = byId('ncGroupSelect').value;
        },
        addMemberToGroup: function () {
            var ugrpid = byId('ncGroupSelect').value;
            var uname = byId('ncGroupAddUserSelect').value;
            if (!ugrpid || !uname) { alert('Select both a Team Group and a User.'); return; }
            sendWs({ action: 'addusertousergroup', ugrpid: ugrpid, usernames: [uname] });
            flashMsg('Added "' + uname + '" to Team Group');
            setTimeout(function () { sendWs({ action: 'usergroups' }); setTimeout(function () { refreshDynamicTables(true); }, 450); }, 450);
        },
        removeMemberFromGroup: function (ugrpid, userid) {
            sendWs({ action: 'removeuserfromusergroup', ugrpid: ugrpid, userid: userid });
            try {
                if (typeof usergroups !== 'undefined' && usergroups && usergroups[ugrpid] && usergroups[ugrpid].links) {
                    delete usergroups[ugrpid].links[userid];
                }
                if (typeof users !== 'undefined' && users && users[userid] && users[userid].links) {
                    delete users[userid].links[ugrpid];
                }
            } catch (e) { }
            refreshDynamicTables(true);
            flashMsg('Removed member from Team Group');
            setTimeout(function () {
                sendWs({ action: 'usergroups' });
                sendWs({ action: 'users' });
                setTimeout(function () { refreshDynamicTables(true); }, 450);
            }, 350);
        },
        openAccessForGroup: function () {
            var ugrpid = byId('ncGroupSelect').value;
            if (ugrpid) window.svllAdv.manageUserAccess(ugrpid);
            else window.svllAdv.switchSubTab('access');
        },
        manageUserAccess: function (targetId) {
            selectedTargetId = targetId;
            ncCheckedNodes = {};
            ncCheckedMeshes = {};
            window.svllAdv.switchSubTab('access');
            var accSel = byId('ncAccessTarget');
            if (accSel && targetId) accSel.value = targetId;
            window.svllAdv.renderSystemChecklist();
            if (byId('p70')) byId('p70').scrollTop = 0;
            if (byId('column_l')) byId('column_l').scrollTop = 0;
            flashMsg('Managing approved systems for selected target');
        },
        onAccessTargetChange: function () {
            selectedTargetId = byId('ncAccessTarget').value;
            ncCheckedNodes = {};
            ncCheckedMeshes = {};
            window.svllAdv.renderSystemChecklist();
        },
        applyPermPreset: function () {
            var p = byId('ncPermPreset').value;
            byId('ncPermFull').checked = (p === 'full');
            byId('ncPermDesktop').checked = (p !== 'none');
            byId('ncPermViewOnly').checked = (p === 'view');
            byId('ncPermTerminal').checked = (p === 'support' || p === 'full');
            byId('ncPermFiles').checked = (p === 'support' || p === 'full');
            byId('ncPermPower').checked = (p === 'support' || p === 'full');
        },
        onNodeCheckChange: function (cb) {
            ncCheckedNodes[cb.value] = !!cb.checked;
            var card = cb.closest('.nc-sys-item');
            if (card) card.classList.toggle('selected', !!cb.checked);
            updateSelectedCountUi();
        },
        onMeshCheckChange: function (cb) {
            ncCheckedMeshes[cb.value] = !!cb.checked;
            var card = cb.closest('.nc-sys-item');
            if (card) card.classList.toggle('selected', !!cb.checked);
            updateSelectedCountUi();
        },
        selectAllVisibleSystems: function () {
            // Select individual computers only — NEVER auto-check Entire Device Group boxes
            Array.prototype.forEach.call(document.querySelectorAll('.nc-node-chk'), function (c) {
                c.checked = true;
                ncCheckedNodes[c.value] = true;
                var card = c.closest('.nc-sys-item');
                if (card) card.classList.add('selected');
            });
            updateSelectedCountUi();
        },
        revokeAllMeshAccess: function () {
            var targetId = selectedTargetId || (byId('ncAccessTarget') ? byId('ncAccessTarget').value : '');
            if (!targetId) return;
            var mList = getAllMeshesList();
            var removed = 0;
            mList.forEach(function (m) {
                if (m.links && m.links[targetId] != null) {
                    sendWs({ action: 'removemeshuser', meshid: m._id, userid: targetId });
                    delete m.links[targetId];
                    removed++;
                }
            });
            ncCheckedMeshes = {};
            refreshDynamicTables(true);
            flashMsg('Removed ' + removed + ' Entire Device Group grant(s)');
            setTimeout(function () { sendWs({ action: 'meshes' }); sendWs({ action: 'nodes', id: '', filter: '', skip: 0 }); sendWs({ action: 'users' }); setTimeout(function () { refreshDynamicTables(true); }, 600); }, 500);
        },
        revokeAllTargetAccess: function () {
            var targetId = selectedTargetId || (byId('ncAccessTarget') ? byId('ncAccessTarget').value : '');
            if (!targetId) return;
            var mList = getAllMeshesList();
            var nList = getAllNodesList();
            var removed = 0;
            mList.forEach(function (m) {
                if (m.links && m.links[targetId] != null) {
                    sendWs({ action: 'removemeshuser', meshid: m._id, userid: targetId });
                    delete m.links[targetId];
                    removed++;
                }
            });
            nList.forEach(function (n) {
                if (n.links && n.links[targetId] != null) {
                    sendWs({ action: 'adddeviceuser', nodeid: n._id, nodename: n.name, userids: [targetId], rights: 0, remove: true });
                    delete n.links[targetId];
                    removed++;
                }
            });
            ncCheckedNodes = {};
            ncCheckedMeshes = {};
            refreshDynamicTables(true);
            flashMsg('Reset target access (removed ' + removed + ' grant(s))');
            setTimeout(function () { sendWs({ action: 'meshes' }); sendWs({ action: 'nodes', id: '', filter: '', skip: 0 }); sendWs({ action: 'users' }); setTimeout(function () { refreshDynamicTables(true); }, 700); }, 500);
        },
        clearSelectedSystems: function () {
            ncCheckedNodes = {};
            ncCheckedMeshes = {};
            Array.prototype.forEach.call(document.querySelectorAll('.nc-node-chk, .nc-mesh-chk'), function (c) {
                c.checked = false;
                var card = c.closest('.nc-sys-item');
                if (card) card.classList.remove('selected');
            });
            updateSelectedCountUi();
        },
        renderSystemChecklist: function () {
            var nEl = byId('ncNodeChecklist');
            var mEl = byId('ncMeshChecklist');
            if (!nEl || !mEl) return;

            var targetId = selectedTargetId || (byId('ncAccessTarget') ? byId('ncAccessTarget').value : '');
            var q = (byId('ncSysSearch') ? byId('ncSysSearch').value : '').toLowerCase().trim();
            var groupFilter = byId('ncSysGroupFilter') ? byId('ncSysGroupFilter').value : '';
            var statusFilter = byId('ncSysStatusFilter') ? byId('ncSysStatusFilter').value : 'all';

            var nList = getAllNodesList();
            var mList = getAllMeshesList();
            var mObj = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
            var gObj = (typeof usergroups !== 'undefined' && usergroups) ? usergroups : {};

            // Collect Team Groups this user belongs to so inherited access is never hidden
            var inheritedGroupIds = [];
            if (targetId && targetId.indexOf('user/') === 0) {
                Object.keys(gObj).forEach(function (gid) {
                    var g = gObj[gid];
                    if (g && g.links && g.links[targetId] != null) inheritedGroupIds.push(g._id);
                });
            }

            // Detect direct or inherited Entire Device Group grants (explains seeing unselected PCs)
            var activeMeshGrants = [];
            mList.forEach(function (m) {
                if (m.links && targetId && m.links[targetId] != null) {
                    activeMeshGrants.push(m.name);
                } else if (m.links) {
                    for (var i = 0; i < inheritedGroupIds.length; i++) {
                        if (m.links[inheritedGroupIds[i]] != null) {
                            activeMeshGrants.push(m.name + ' (via Team Group)');
                            break;
                        }
                    }
                }
            });
            var warnEl = byId('ncGroupLeakWarn');
            if (warnEl) {
                warnEl.style.display = activeMeshGrants.length ? 'flex' : 'none';
                if (byId('ncGroupLeakText') && activeMeshGrants.length) {
                    byId('ncGroupLeakText').innerText = 'Currently granted Entire Device Group access to "' + activeMeshGrants.join(', ') + '" — this allows access to ALL computers inside it even when unchecked below.';
                }
            }

            var nHtml = [];
            var onlineTotal = 0;
            nList.forEach(function (n) {
                var isOnline = !!(n.conn && (n.conn & 1) !== 0);
                if (isOnline) onlineTotal++;

                var directLink = (n.links && targetId && n.links[targetId] != null) ? n.links[targetId] : null;
                var viaMesh = !!(mObj[n.meshid] && mObj[n.meshid].links && targetId && mObj[n.meshid].links[targetId] != null);
                var viaTeamGroup = false;
                if (!directLink && targetId && targetId.indexOf('user/') === 0) {
                    for (var gi = 0; gi < inheritedGroupIds.length; gi++) {
                        if ((n.links && n.links[inheritedGroupIds[gi]] != null) ||
                            (mObj[n.meshid] && mObj[n.meshid].links && mObj[n.meshid].links[inheritedGroupIds[gi]] != null)) {
                            viaTeamGroup = true;
                            break;
                        }
                    }
                }
                var approved = !!(directLink || viaMesh || viaTeamGroup);
                var meshName = (mObj[n.meshid] && mObj[n.meshid].name) ? mObj[n.meshid].name : 'Default Group';

                if (groupFilter && n.meshid !== groupFilter) return;
                if (statusFilter === 'online' && !isOnline) return;
                if (statusFilter === 'offline' && isOnline) return;
                if (statusFilter === 'approved' && !approved) return;
                if (statusFilter === 'unapproved' && approved) return;
                if (q) {
                    var hay = (String(n.name || '') + ' ' + String(n.ip || '') + ' ' + meshName + ' ' + String(n.osdesc || '')).toLowerCase();
                    if (hay.indexOf(q) < 0) return;
                }

                var badgeTxt = 'Not Approved';
                var badgeClass = 'nc-chip-muted';
                if (directLink) {
                    badgeTxt = describeRights(directLink.rights);
                    badgeClass = 'nc-chip-green';
                } else if (viaMesh) {
                    badgeTxt = 'ALL via Device Group';
                    badgeClass = 'nc-chip-blue';
                } else if (viaTeamGroup) {
                    badgeTxt = 'Via Team Group';
                    badgeClass = 'nc-chip-blue';
                }

                var isSel = !!ncCheckedNodes[n._id];
                nHtml.push(
                    '<label class="nc-sys-item ' + (approved ? 'approved ' : '') + (isSel ? 'selected' : '') + '">' +
                    '<span style="display:flex;align-items:center;gap:9px;min-width:0;flex:1;">' +
                    '<input type="checkbox" class="nc-node-chk" value="' + esc(n._id) + '"' + (isSel ? ' checked' : '') + ' onchange="window.svllAdv.onNodeCheckChange(this)">' +
                    '<span class="nc-dot ' + (isOnline ? 'nc-dot-on' : 'nc-dot-off') + '" title="' + (isOnline ? 'Online' : 'Offline') + '"></span>' +
                    '<span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;"><strong>' + esc(n.name) + '</strong><br><span style="font-size:11px;opacity:0.75;">' + esc(meshName) + (isOnline ? ' · Online' : ' · Offline') + '</span></span>' +
                    '</span>' +
                    '<span class="nc-chip ' + badgeClass + '">' + esc(badgeTxt) + '</span>' +
                    '</label>'
                );
            });
            nEl.innerHTML = nHtml.join('') || '<div style="opacity:0.75;font-size:12.5px;padding:8px;">No computers match the current filter.</div>';
            if (byId('ncNodeSummary')) {
                byId('ncNodeSummary').innerText = 'Showing ' + nHtml.length + ' of ' + nList.length + ' computers (' + onlineTotal + ' online, ' + (nList.length - onlineTotal) + ' offline)';
            }

            var mHtml = [];
            mList.forEach(function (m) {
                if (q && String(m.name || '').toLowerCase().indexOf(q) < 0) return;
                var link = (m.links && targetId && m.links[targetId] != null) ? m.links[targetId] : null;
                var approved = (link != null);
                var isSel = !!ncCheckedMeshes[m._id];
                mHtml.push(
                    '<label class="nc-sys-item ' + (approved ? 'approved ' : '') + (isSel ? 'selected' : '') + '">' +
                    '<span style="display:flex;align-items:center;gap:9px;min-width:0;flex:1;">' +
                    '<input type="checkbox" class="nc-mesh-chk" value="' + esc(m._id) + '"' + (isSel ? ' checked' : '') + ' onchange="window.svllAdv.onMeshCheckChange(this)">' +
                    '<span><strong>' + esc(m.name) + '</strong><br><span style="font-size:11px;opacity:0.75;">Entire Device Group</span></span>' +
                    '</span>' +
                    '<span class="nc-chip ' + (approved ? 'nc-chip-green' : 'nc-chip-muted') + '">' + (approved ? esc(describeRights(link.rights)) : 'Not Approved') + '</span>' +
                    '</label>'
                );
            });
            mEl.innerHTML = mHtml.join('') || '<div style="opacity:0.75;font-size:12.5px;padding:8px;">No matching device groups.</div>';
            if (byId('ncMeshSummary')) {
                byId('ncMeshSummary').innerText = mHtml.length + ' device group(s)';
            }
            updateSelectedCountUi();
        },
        applySelectedSystems: function (approve) {
            var targetId = selectedTargetId || (byId('ncAccessTarget') ? byId('ncAccessTarget').value : '');
            if (!targetId) { alert('Select a Team User or Team Group first.'); return; }
            var rights = approve ? buildRightsMask() : 0;

            var nodeById = {};
            getAllNodesList().forEach(function (n) { nodeById[n._id] = n; });
            var meshById = (typeof meshes !== 'undefined' && meshes) ? meshes : {};

            var checkedMeshIds = Object.keys(ncCheckedMeshes).filter(function (mid) { return !!ncCheckedMeshes[mid] && !!meshById[mid]; });
            if (approve && checkedMeshIds.length > 0) {
                if (!confirm('You checked an Entire Device Group. That will grant access to EVERY computer inside that group. Continue?')) {
                    return;
                }
            }

            var count = 0;
            Object.keys(ncCheckedNodes).forEach(function (nid) {
                if (!ncCheckedNodes[nid]) return;
                var n = nodeById[nid];
                if (n) {
                    sendWs({ action: 'adddeviceuser', nodeid: n._id, nodename: n.name, userids: [targetId], rights: rights, remove: !approve });
                    n.links = n.links || {};
                    if (approve) n.links[targetId] = { rights: rights };
                    else delete n.links[targetId];
                    count++;
                }
            });
            checkedMeshIds.forEach(function (mid) {
                var m = meshById[mid];
                if (m) {
                    m.links = m.links || {};
                    if (approve) {
                        sendWs({ action: 'addmeshuser', meshid: m._id, meshname: m.name, userids: [targetId], meshadmin: rights, remove: false });
                        m.links[targetId] = { rights: rights };
                    } else {
                        sendWs({ action: 'removemeshuser', meshid: m._id, userid: targetId });
                        delete m.links[targetId];
                    }
                    count++;
                }
            });
            if (!count) { alert('Select one or more computers or device groups first.'); return; }
            refreshDynamicTables(true);
            flashMsg((approve ? 'Approved ' : 'Revoked ') + count + ' system(s)');
            setTimeout(function () {
                sendWs({ action: 'meshes' });
                sendWs({ action: 'nodes', id: '', filter: '', skip: 0 });
                sendWs({ action: 'users' });
                setTimeout(function () { refreshDynamicTables(true); }, 650);
            }, 500);
        },
        saveBrandTitle: function () {
            var v = (byId('ncCustomBrandInput').value || '').trim() || 'NeonCentral';
            try { localStorage.setItem('nc_brand_title', v); } catch (e) { }
            applyNeonCentralBranding();
            renderProShell(true);
            flashMsg('Brand updated to "' + v + '"');
        },
        setTheme: function (mode) {
            try {
                if (typeof putstore === 'function') putstore('nightMode', mode);
                else localStorage.setItem('nightMode', mode);
                if (typeof setNightMode === 'function') setNightMode();
            } catch (e) { }
            refreshPanelState(false);
            renderProShell(true);
            flashMsg('Theme switched to ' + (mode === '1' ? 'Dark Mode' : mode === '2' ? 'Light Mode' : 'Auto'));
        },
        setLayout: function (mode) {
            try {
                if (typeof userInterfaceSelectMenu === 'function') userInterfaceSelectMenu(mode);
            } catch (e) { }
            window.go(70);
            refreshPanelState(false);
            renderProShell(true);
            flashMsg('Navigation layout updated');
        },
        toggleFooter: function () {
            try {
                if (typeof toggleFooterBarMode === 'function') toggleFooterBarMode();
            } catch (e) { }
            refreshPanelState(false);
            flashMsg('Footer visibility updated');
        },
        toggleOsNames: function () {
            var chk = byId('RealNameCheckBox');
            if (chk) {
                chk.checked = !chk.checked;
                try { if (typeof onRealNameCheckBox === 'function') onRealNameCheckBox(); } catch (e) { }
            }
            refreshPanelState(false);
            flashMsg('Device tile OS Name visibility updated');
        },
        openDevicesView: function (viewIdx) {
            if (viewIdx != null && Number(viewIdx) > 1) {
                proState.route = 'multi';
            } else {
                proState.route = 'devices';
            }
            window.go(1);
            try { if (typeof onDeviceViewChange === 'function') onDeviceViewChange(viewIdx); } catch (e) { }
            renderProShell(true);
        },
        toggleFleetViewMode: function () {
            proState.deviceViewMode = (proState.deviceViewMode === 'cards') ? 'table' : 'cards';
            try { localStorage.setItem('nc_device_view_mode', proState.deviceViewMode); } catch (e) { }
            renderProShell(true);
        },
        openNodeTab: function (nodeId, viewNum, autoConnect) {
            try {
                if (typeof gotoDevice === 'function') {
                    gotoDevice(nodeId, viewNum || 10);
                } else if (typeof window.go === 'function') {
                    window.go(viewNum || 10);
                }
                if (autoConnect && viewNum === 11) {
                    var tries = 0;
                    var tryConnect = function () {
                        try {
                            var cb = byId('connectbutton1');
                            var isConn = (typeof desktop !== 'undefined' && desktop && desktop.State > 0);
                            if (cb && !cb.disabled && !isConn && typeof connectDesktop === 'function') {
                                connectDesktop(null, 3);
                                return;
                            }
                        } catch (e) { }
                        if (++tries < 25) setTimeout(tryConnect, 20);
                    };
                    tryConnect();
                }
            } catch (e) { }
        },
        openRelayPortal: function () {
            var base = window.location.hostname.indexOf('.ts.net') >= 0
                ? ('https://' + window.location.hostname + ':8443')
                : ('http://' + window.location.hostname + ':5000');
            window.open(base + '/panel', '_blank');
        },
        setDesktopProfile: function (key) {
            var prof = DESKTOP_PROFILES[key] || DESKTOP_PROFILES.turbo;
            try {
                if (typeof d7encoding !== 'undefined' && d7encoding) d7encoding.value = String(prof.agentencoding);
                if (typeof d7bitmapquality !== 'undefined' && d7bitmapquality) d7bitmapquality.value = String(prof.quality);
                if (typeof d7bitmapscaling !== 'undefined' && d7bitmapscaling) d7bitmapscaling.value = String(prof.scaling);
                if (typeof d7framelimiter !== 'undefined' && d7framelimiter) d7framelimiter.value = String(prof.framerate);

                if (typeof showDesktopSettingsChanged === 'function') {
                    showDesktopSettingsChanged();
                } else if (typeof localStorage !== 'undefined') {
                    var ds = {};
                    try { ds = JSON.parse(localStorage.getItem('desktopsettings') || '{}') || {}; } catch (e) { ds = {}; }
                    ds.agentencoding = prof.agentencoding;
                    ds.quality = prof.quality;
                    ds.scaling = prof.scaling;
                    ds.framerate = prof.framerate;
                    localStorage.setItem('desktopsettings', JSON.stringify(ds));
                }
                if (typeof localStorage !== 'undefined') {
                    localStorage.setItem('svll_perf_profile_v1', key);
                }
            } catch (e) { }
            refreshPanelState(false);
            renderProShell(true);
            flashMsg('Remote Desktop profile: ' + prof.label);
        },
        resetUiDefaults: function () {
            try {
                localStorage.removeItem('nc_brand_title');
                applyProAccent('cobalt');
                if (typeof putstore === 'function') {
                    putstore('nightMode', '1');
                    putstore('footerBar', '1');
                }
                if (typeof setNightMode === 'function') setNightMode();
                if (typeof userInterfaceSelectMenu === 'function') userInterfaceSelectMenu(1);
                window.svllAdv.setDesktopProfile('turbo');
            } catch (e) { }
            window.go(70);
            refreshPanelState(true);
            renderProShell(true);
            flashMsg('Reset to NeonCentral defaults');
        }
    };

    function detectDesktopProfile() {
        try {
            var ds = (typeof desktopsettings !== 'undefined' && desktopsettings) ? desktopsettings : null;
            if (!ds && typeof localStorage !== 'undefined') {
                var raw = localStorage.getItem('desktopsettings');
                if (raw) ds = JSON.parse(raw);
            }
            if (!ds) return 'turbo';
            var keys = Object.keys(DESKTOP_PROFILES);
            for (var i = 0; i < keys.length; i++) {
                var p = DESKTOP_PROFILES[keys[i]];
                if (String(ds.agentencoding) === String(p.agentencoding) &&
                    String(ds.quality) === String(p.quality) &&
                    String(ds.scaling) === String(p.scaling) &&
                    String(ds.framerate) === String(p.framerate)) {
                    return keys[i];
                }
            }
            return (typeof localStorage !== 'undefined' && localStorage.getItem('svll_perf_profile_v1')) || '';
        } catch (e) { return 'turbo'; }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initSeventhCategory);
    } else {
        initSeventhCategory();
    }
})();
