/* ============================================================================
   SVLL IT Fleet Support — MeshCentral (:8086) 7th Category Extension
   Injects "Advanced & UI Controls" (#LeftMenuSvllAdvanced / #MainMenuSvllAdvanced
   / panel #p70) cleanly via scripts/custom.js without modifying core files.
   ============================================================================ */
(function () {
    'use strict';

    // Default fresh browsers to Obsidian Dark while keeping Dark/Light switching unlocked.
    try {
        if (typeof localStorage !== 'undefined' && localStorage.getItem('nightMode') === null) {
            localStorage.setItem('nightMode', '1');
        }
    } catch (e) { }

    // Fast JPEG + 87.5% LAN scaling profiles to minimize MeshAgent CPU/RAM & remote lag
    var DESKTOP_PROFILES = {
        turbo:    { agentencoding: 1, quality: 40, scaling: 896,  framerate: 20,  label: 'Turbo Low-CPU (JPEG 87.5%)' },
        balanced: { agentencoding: 1, quality: 50, scaling: 1024, framerate: 50,  label: 'Balanced Sharp (JPEG 100%)' },
        ultralow: { agentencoding: 1, quality: 30, scaling: 768,  framerate: 50,  label: 'Ultra Light (JPEG 75%)' },
        webp:     { agentencoding: 4, quality: 40, scaling: 1024, framerate: 50,  label: 'WebP Legacy' }
    };

    (function seedLowLatencyDesktopDefaults() {
        if (typeof localStorage === 'undefined') return;
        try {
            var perfVer = localStorage.getItem('svll_perf_profile_v1');
            var raw = localStorage.getItem('desktopsettings');
            if (raw === null) {
                localStorage.setItem('desktopsettings', JSON.stringify({
                    encoding: 2, showfocus: false, showmouse: true, showcad: true,
                    quality: 40, scaling: 896, framerate: 20,
                    localkeymap: false, swapmouse: false, remotekeymap: false,
                    autoclipboard: false, autolock: false, agentencoding: 1
                }));
                localStorage.setItem('svll_perf_profile_v1', 'turbo');
            } else if (perfVer === null) {
                var ds = JSON.parse(raw);
                if (ds && (String(ds.agentencoding) === '4' || !ds.agentencoding) && String(ds.scaling) === '1024') {
                    ds.agentencoding = 1;
                    ds.quality = 40;
                    ds.scaling = 896;
                    ds.framerate = 20;
                    localStorage.setItem('desktopsettings', JSON.stringify(ds));
                }
                localStorage.setItem('svll_perf_profile_v1', 'turbo');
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
            .replace(/"/g, '&quot;');
    }

    function byId(id) {
        return document.getElementById(id);
    }

    function initSeventhCategory() {
        var leftbar = byId('page_leftbar');
        var col = byId('column_l');
        var mainMenuTable = byId('MainMenuSpan');
        if (!leftbar || !col || typeof window.go !== 'function') {
            return; // Not on main console page (e.g. login2, player, sharing)
        }

        if (byId('LeftMenuSvllAdvanced')) return;

        // 1. Add 7th Category Icon Button on #page_leftbar
        var lbBtn = document.createElement('div');
        lbBtn.id = 'LeftMenuSvllAdvanced';
        lbBtn.tabIndex = 0;
        lbBtn.className = 'lbbutton';
        lbBtn.title = 'Advanced Features & Appearance';
        lbBtn.innerHTML =
            '<div class="lbtg svll-lb7">' +
                '<svg viewBox="0 0 24 24" width="28" height="28" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">' +
                    '<line x1="4" y1="6" x2="20" y2="6"></line>' +
                    '<circle cx="9" cy="6" r="2.2" fill="#38bdf8" stroke="#38bdf8"></circle>' +
                    '<line x1="4" y1="12" x2="20" y2="12"></line>' +
                    '<circle cx="15" cy="12" r="2.2" fill="#10b981" stroke="#10b981"></circle>' +
                    '<line x1="4" y1="18" x2="20" y2="18"></line>' +
                    '<circle cx="10" cy="18" r="2.2" fill="#8b5cf6" stroke="#8b5cf6"></circle>' +
                '</svg>' +
                '<span class="svll-lb7-lbl">Advanced</span>' +
            '</div>';
        lbBtn.onmouseup = function (e) { window.go(70, e); };
        lbBtn.onkeypress = function (e) { if (e.key === 'Enter') window.go(70); };
        leftbar.appendChild(lbBtn);

        // 2. Add 7th Category Tab in Top Bar Menu (#MainMenuSpan) for Stack/Top-bar mode
        if (mainMenuTable && mainMenuTable.rows && mainMenuTable.rows[0]) {
            var row = mainMenuTable.rows[0];
            var endCell = row.querySelector('.topbar_td_end');
            var td = document.createElement('td');
            td.id = 'MainMenuSvllAdvanced';
            td.tabIndex = 0;
            td.className = 'topbar_td style3x';
            td.innerText = 'Advanced';
            td.onmouseup = function (e) { window.go(70, e); };
            td.onkeypress = function (e) { if (e.key === 'Enter') window.go(70); };
            if (endCell) row.insertBefore(td, endCell);
            else row.appendChild(td);
        }

        // 3. Create Panel #p70 inside #column_l
        var p70 = document.createElement('div');
        p70.id = 'p70';
        p70.style.display = 'none';
        p70.innerHTML = buildPanelHtml();
        col.appendChild(p70);

        // 4. Wrap window.go cleanly so tabs 1..6 and 70 interoperate seamlessly
        var origGo = window.go;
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

                var mainBars = ['MainMenuMyDevices', 'MainMenuMyAccount', 'MainMenuMyEvents', 'MainMenuMyFiles', 'MainMenuMyUsers', 'MainMenuMyServer'];
                mainBars.forEach(function (id) {
                    var el = byId(id);
                    if (el) { el.classList.remove('fullselect'); el.classList.remove('semiselect'); }
                });
                var leftBars = ['LeftMenuMyDevices', 'LeftMenuMyAccount', 'LeftMenuMyEvents', 'LeftMenuMyFiles', 'LeftMenuMyUsers', 'LeftMenuMyServer'];
                leftBars.forEach(function (id) {
                    var el = byId(id);
                    if (el) { el.classList.remove('lbbuttonsel'); el.classList.remove('lbbuttonsel2'); }
                });
                if (lb7) { lb7.classList.remove('lbbuttonsel'); lb7.classList.add('lbbuttonsel2'); }
                if (mm7) { mm7.classList.add('fullselect'); }

                ['MainSubMenuSpan', 'MeshSubMenuSpan', 'UserSubMenuSpan', 'ServerSubMenuSpan', 'UsersSubMenuSpan', 'EventsSubMenuSpan'].forEach(function (id) {
                    var el = byId(id);
                    if (el) el.style.display = 'none';
                });
                var dummy = byId('UserDummyMenuSpan');
                if (dummy) dummy.style.display = (typeof webPageFullScreen !== 'undefined' && webPageFullScreen) ? '' : 'none';

                try {
                    if (window.location && window.history && window.history.replaceState) {
                        window.history.replaceState({}, document.title, window.location.pathname + '?viewmode=70');
                    }
                } catch (e) { }

                refreshPanelState();
                return;
            }

            if (p70El) p70El.style.display = 'none';
            if (lb7) { lb7.classList.remove('lbbuttonsel'); lb7.classList.remove('lbbuttonsel2'); }
            if (mm7) { mm7.classList.remove('fullselect'); mm7.classList.remove('semiselect'); }

            return origGo.apply(this, arguments);
        };

        // Re-check if URL requested ?viewmode=70 on load
        try {
            if (window.location.search && window.location.search.indexOf('viewmode=70') >= 0) {
                setTimeout(function () { window.go(70); }, 250);
            }
        } catch (e) { }
    }

    function buildPanelHtml() {
        return (
            '<div class="svll-adv-wrap">' +
                '<div class="svll-adv-header">' +
                    '<div>' +
                        '<h1>Advanced Features &amp; Workspace Controls</h1>' +
                        '<p>Theme switching, layout toggles, fleet shortcuts &amp; SVLL Command Center bridge</p>' +
                    '</div>' +
                    '<span id="svllAdvStatusPill" class="svll-adv-pill">Obsidian Dark Active</span>' +
                '</div>' +

                '<div class="svll-adv-grid">' +

                    /* Card 1: Theme & Appearance */
                    '<div class="svll-adv-card">' +
                        '<div class="svll-adv-card-head">' +
                            '<h3>Theme &amp; Appearance</h3>' +
                            '<span class="svll-adv-sub">Switches instantly across all panels</span>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Color Theme Mode</strong><div class="svll-adv-hint">Choose Obsidian Dark, Clean Daylight, or OS Browser Auto</div></div>' +
                            '<div class="svll-seg" id="svllThemeSeg">' +
                                '<button type="button" data-theme="1" onclick="window.svllAdv.setTheme(\'1\')">Dark Mode</button>' +
                                '<button type="button" data-theme="2" onclick="window.svllAdv.setTheme(\'2\')">Light Mode</button>' +
                                '<button type="button" data-theme="0" onclick="window.svllAdv.setTheme(\'0\')">Auto</button>' +
                            '</div>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Navigation Layout</strong><div class="svll-adv-hint">Left icon rail, top bar tabs, or centered fixed layout</div></div>' +
                            '<div class="svll-seg" id="svllLayoutSeg">' +
                                '<button type="button" data-ui="1" onclick="window.svllAdv.setLayout(1)">Left Bar</button>' +
                                '<button type="button" data-ui="2" onclick="window.svllAdv.setLayout(2)">Top Bar</button>' +
                                '<button type="button" data-ui="3" onclick="window.svllAdv.setLayout(3)">Centered</button>' +
                            '</div>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Bottom Footer Bar</strong><div class="svll-adv-hint">Show or hide the bottom organization status bar</div></div>' +
                            '<button type="button" id="svllToggleFooter" class="svll-switch" onclick="window.svllAdv.toggleFooter()">ON</button>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Show OS Name on Device Tiles</strong><div class="svll-adv-hint">Display OS label below hostnames in My Devices</div></div>' +
                            '<button type="button" id="svllToggleOsName" class="svll-switch" onclick="window.svllAdv.toggleOsNames()">OFF</button>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Browser Full Screen &amp; Engine</strong><div class="svll-adv-hint">Toggle fullscreen canvas or alternate Bootstrap 5 mode</div></div>' +
                            '<div class="svll-btn-row">' +
                                '<button type="button" onclick="window.svllAdv.toggleFullscreen()">Full Screen</button>' +
                                '<button type="button" onclick="window.svllAdv.toggleBootstrap()">Switch UI Mode</button>' +
                            '</div>' +
                        '</div>' +
                    '</div>' +

                    /* Card 2: Fleet & View Productivity Toggles */
                    '<div class="svll-adv-card">' +
                        '<div class="svll-adv-card-head">' +
                            '<h3>Fleet &amp; Power Tools</h3>' +
                            '<span class="svll-adv-sub">Quick group actions, live views &amp; tools</span>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Device List View Mode</strong><div class="svll-adv-hint">Switch how My Devices renders workstations</div></div>' +
                            '<div class="svll-btn-row">' +
                                '<button type="button" onclick="window.svllAdv.openDevicesView(1)">Grid Cards</button>' +
                                '<button type="button" onclick="window.svllAdv.openDevicesView(2)">Table List</button>' +
                                '<button type="button" onclick="window.svllAdv.openDevicesView(3)">Multi-Desktop</button>' +
                                '<button type="button" onclick="window.svllAdv.openDevicesView(4)">Map</button>' +
                            '</div>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Device Groups</strong><div class="svll-adv-hint">Expand or collapse all workstation groups at once</div></div>' +
                            '<div class="svll-btn-row">' +
                                '<button type="button" onclick="window.svllAdv.expandAll(1)">Expand All</button>' +
                                '<button type="button" onclick="window.svllAdv.expandAll(2)">Collapse All</button>' +
                                '<button type="button" onclick="window.svllAdv.createGroup()">+ New Group</button>' +
                            '</div>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Mesh Tools &amp; Utilities</strong><div class="svll-adv-hint">Launch CLI, TCP port router, or encrypted operator notes</div></div>' +
                            '<div class="svll-btn-row">' +
                                '<button type="button" onclick="window.svllAdv.openNotes()">Personal Notes</button>' +
                                '<button type="button" onclick="window.svllAdv.openMeshCmd()">MeshCmd CLI</button>' +
                                '<button type="button" onclick="window.svllAdv.openRouter()">Mesh Router</button>' +
                            '</div>' +
                        '</div>' +
                        '<div class="svll-adv-row">' +
                            '<div><strong>Remote Desktop Speed Profile</strong><div class="svll-adv-hint">Use fast JPEG encoding &amp; scaling instead of heavy WebP to eliminate remote lag</div></div>' +
                            '<div class="svll-seg" id="svllDeskProfileSeg">' +
                                '<button type="button" data-prof="turbo" onclick="window.svllAdv.setDesktopProfile(\'turbo\')">Turbo Low-CPU</button>' +
                                '<button type="button" data-prof="balanced" onclick="window.svllAdv.setDesktopProfile(\'balanced\')">Balanced 100%</button>' +
                                '<button type="button" data-prof="ultralow" onclick="window.svllAdv.setDesktopProfile(\'ultralow\')">Ultra Light</button>' +
                                '<button type="button" data-prof="webp" onclick="window.svllAdv.setDesktopProfile(\'webp\')">WebP Legacy</button>' +
                            '</div>' +
                        '</div>' +
                        '<div class="svll-adv-row" id="svllAdminServerRow">' +
                            '<div><strong>Server Diagnostics (Admin)</strong><div class="svll-adv-hint">Jump to live telemetry charts, server console, or session archive</div></div>' +
                            '<div class="svll-btn-row">' +
                                '<button type="button" onclick="window.go(40)">Server Stats</button>' +
                                '<button type="button" onclick="window.go(115)">Server Console</button>' +
                                '<button type="button" onclick="window.go(41)">Live Trace</button>' +
                                '<button type="button" onclick="window.go(52)">Recordings</button>' +
                            '</div>' +
                        '</div>' +
                    '</div>' +

                    /* Card 3: SVLL Integration & NEON Agent v2.0 Bridge */
                    '<div class="svll-adv-card svll-adv-wide">' +
                        '<div class="svll-adv-card-head">' +
                            '<h3>SVLL NEON Agent v2.0 &amp; Command Center Bridge (v1.5.6)</h3>' +
                            '<span class="svll-adv-sub" id="svllAdvMeta">Live Fleet Telemetry Connected · Low-CPU Mode</span>' +
                        '</div>' +
                        '<div class="svll-adv-stats">' +
                            '<div class="svll-stat"><span class="svll-stat-k">Signed-In Admin</span><strong id="svllStatUser">-</strong></div>' +
                            '<div class="svll-stat"><span class="svll-stat-k">Total Nodes</span><strong id="svllStatNodes">0</strong></div>' +
                            '<div class="svll-stat"><span class="svll-stat-k">Online Agents</span><strong id="svllStatOnline" style="color:#34d399">0</strong></div>' +
                            '<div class="svll-stat"><span class="svll-stat-k">Device Groups</span><strong id="svllStatGroups">0</strong></div>' +
                            '<div class="svll-stat"><span class="svll-stat-k">NEON / Theme</span><strong id="svllStatTheme">Dark</strong></div>' +
                        '</div>' +
                        '<div class="svll-adv-footer-actions">' +
                            '<div class="svll-btn-row">' +
                                '<button type="button" class="svll-btn-primary" onclick="window.svllAdv.openRelayPortal()">Open NEON Fleet Relay (:5000)</button>' +
                                '<button type="button" onclick="window.svllAdv.openDownloadUser()">Download Workstation v1.5.6</button>' +
                                '<button type="button" onclick="window.svllAdv.resetUiDefaults()">Reset UI to SVLL Defaults</button>' +
                            '</div>' +
                            '<span id="svllAdvToast" class="svll-adv-toast"></span>' +
                        '</div>' +
                    '</div>' +

                '</div>' +
            '</div>'
        );
    }

    function flashMsg(txt) {
        var el = byId('svllAdvToast');
        if (!el) return;
        el.innerText = txt;
        el.style.opacity = '1';
        clearTimeout(el._t);
        el._t = setTimeout(function () { el.style.opacity = '0'; }, 2400);
    }

    function refreshPanelState() {
        var curTheme = '1';
        try { curTheme = typeof getstore === 'function' ? String(getstore('nightMode', '1')) : (localStorage.getItem('nightMode') || '1'); } catch (e) { }
        var isDark = document.body.classList.contains('night');

        var pill = byId('svllAdvStatusPill');
        if (pill) pill.innerText = isDark ? 'Obsidian Dark Active' : 'Clean Daylight Active';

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

        var srvRow = byId('svllAdminServerRow');
        if (srvRow) {
            var isServerAdmin = (typeof userinfo !== 'undefined' && userinfo && (userinfo.siteadmin === -1 || userinfo.siteadmin === 0xFFFFFFFF || (userinfo.siteadmin & 1) !== 0));
            srvRow.style.display = isServerAdmin ? '' : 'none';
        }

        var profSeg = byId('svllDeskProfileSeg');
        if (profSeg) {
            var activeProf = detectDesktopProfile();
            Array.prototype.forEach.call(profSeg.querySelectorAll('button'), function (b) {
                b.classList.toggle('active', b.getAttribute('data-prof') === activeProf);
            });
        }

        try {
            var nMap = (typeof nodes !== 'undefined' && nodes) ? nodes : {};
            var mMap = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
            var allNodes = Object.keys(nMap);
            var onlineNodes = allNodes.filter(function (k) { return nMap[k] && nMap[k].conn && (nMap[k].conn & 1) !== 0; });
            if (byId('svllStatUser')) byId('svllStatUser').innerText = (typeof userinfo !== 'undefined' && userinfo && userinfo.name) ? userinfo.name : 'admin';
            if (byId('svllStatNodes')) byId('svllStatNodes').innerText = String(allNodes.length);
            if (byId('svllStatOnline')) byId('svllStatOnline').innerText = String(onlineNodes.length);
            if (byId('svllStatGroups')) byId('svllStatGroups').innerText = String(Object.keys(mMap).length);
            if (byId('svllStatTheme')) byId('svllStatTheme').innerText = isDark ? 'Dark' : 'Light';
        } catch (e) { }
    }

    window.svllAdv = {
        setTheme: function (mode) {
            try {
                if (typeof putstore === 'function') putstore('nightMode', mode);
                else localStorage.setItem('nightMode', mode);
                if (typeof setNightMode === 'function') setNightMode();
            } catch (e) { }
            refreshPanelState();
            flashMsg('Theme switched to ' + (mode === '1' ? 'Dark Mode' : mode === '2' ? 'Light Mode' : 'Auto'));
        },
        setLayout: function (mode) {
            try {
                if (typeof userInterfaceSelectMenu === 'function') userInterfaceSelectMenu(mode);
            } catch (e) { }
            window.go(70);
            refreshPanelState();
            flashMsg('Navigation layout updated');
        },
        toggleFooter: function () {
            try {
                if (typeof toggleFooterBarMode === 'function') toggleFooterBarMode();
            } catch (e) { }
            refreshPanelState();
            flashMsg('Footer visibility updated');
        },
        toggleOsNames: function () {
            var chk = byId('RealNameCheckBox');
            if (chk) {
                chk.checked = !chk.checked;
                try { if (typeof onRealNameCheckBox === 'function') onRealNameCheckBox(); } catch (e) { }
            }
            refreshPanelState();
            flashMsg('Device tile OS Name visibility updated');
        },
        toggleFullscreen: function () {
            try { if (typeof toggleBrowserFullscreen === 'function') toggleBrowserFullscreen(); } catch (e) { }
        },
        toggleBootstrap: function () {
            try { if (typeof toggleBootstrapUIMode === 'function') toggleBootstrapUIMode(); } catch (e) { }
        },
        openDevicesView: function (viewIdx) {
            window.go(1);
            try { if (typeof onDeviceViewChange === 'function') onDeviceViewChange(viewIdx); } catch (e) { }
        },
        expandAll: function (mode) {
            window.go(1);
            try { if (typeof cmexpandaction === 'function') cmexpandaction(mode); } catch (e) { }
        },
        createGroup: function () {
            try { if (typeof account_createMesh === 'function') account_createMesh(); } catch (e) { }
        },
        openNotes: function () {
            try { if (typeof showNotes === 'function') showNotes(false); } catch (e) { }
        },
        openMeshCmd: function () {
            try { if (typeof p10showMeshCmdDialog === 'function') p10showMeshCmdDialog(0); } catch (e) { }
        },
        openRouter: function () {
            try { if (typeof p10showMeshRouterDialog === 'function') p10showMeshRouterDialog(); } catch (e) { }
        },
        openRelayPortal: function () {
            var url = 'http://' + window.location.hostname + ':5000/panel';
            window.open(url, '_blank');
        },
        openDownloadUser: function () {
            var url = 'http://' + window.location.hostname + ':5000/download/user';
            window.open(url, '_blank');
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
            refreshPanelState();
            flashMsg('Remote Desktop profile: ' + prof.label);
        },
        resetUiDefaults: function () {
            try {
                if (typeof putstore === 'function') {
                    putstore('nightMode', '1');
                    putstore('footerBar', '1');
                }
                if (typeof setNightMode === 'function') setNightMode();
                if (typeof userInterfaceSelectMenu === 'function') userInterfaceSelectMenu(1);
                window.svllAdv.setDesktopProfile('turbo');
            } catch (e) { }
            window.go(70);
            refreshPanelState();
            flashMsg('UI & Remote Desktop reset to SVLL Turbo defaults');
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
