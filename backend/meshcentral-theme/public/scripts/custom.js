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

    // Fast JPEG + 87.5% LAN scaling profiles to minimize Agent CPU/RAM & remote lag
    var DESKTOP_PROFILES = {
        turbo: { agentencoding: 1, quality: 40, scaling: 896, framerate: 35, label: 'Turbo Low-CPU (JPEG 87.5%)' },
        balanced: { agentencoding: 1, quality: 50, scaling: 1024, framerate: 50, label: 'Balanced Sharp (JPEG 100%)' },
        ultralow: { agentencoding: 1, quality: 30, scaling: 768, framerate: 50, label: 'Ultra Light (JPEG 75%)' },
        webp: { agentencoding: 4, quality: 40, scaling: 1024, framerate: 50, label: 'WebP Legacy' }
    };

    (function seedLowLatencyDesktopDefaults() {
        if (typeof localStorage === 'undefined') return;
        try {
            var perfVer = localStorage.getItem('svll_perf_profile_v1');
            var raw = localStorage.getItem('desktopsettings');
            if (raw === null) {
                localStorage.setItem('desktopsettings', JSON.stringify({
                    encoding: 2, showfocus: false, showmouse: true, showcad: true,
                    quality: 40, scaling: 896, framerate: 35,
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
                    ds.framerate = 35;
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
            return localStorage.getItem('nc_fleet_cards') !== '0';
        } catch (e) {
            return true;
        }
    }

    var lastFleetCardsSig = '';
    function renderFleetCards(force) {
        var p1 = byId('p1');
        if (!p1) return;
        var cardsOn = isCardsModeEnabled();
        p1.classList.toggle('nc-cards-mode', cardsOn);

        var wrap = byId('ncFleetWrap');
        if (!cardsOn) {
            if (wrap) wrap.style.display = 'none';
            return;
        }

        if (!wrap) {
            wrap = document.createElement('div');
            wrap.id = 'ncFleetWrap';
            wrap.innerHTML =
                '<div class="nc-fleet-toolbar">' +
                '<div class="nc-fleet-filters">' +
                '<input id="ncFleetSearch" type="text" placeholder="Search computer name, user, IP, or group...">' +
                '<select id="ncFleetGroupFilter"><option value="">All Device Groups</option></select>' +
                '<select id="ncFleetStatusFilter">' +
                '<option value="all">All Statuses</option>' +
                '<option value="online">Online Only</option>' +
                '<option value="offline">Offline Only</option>' +
                '</select>' +
                '</div>' +
                '<div class="svll-btn-row">' +
                '<span class="nc-sel-pill" id="ncFleetShownPill">0 Shown</span>' +
                '<button type="button" id="ncFleetSyncBtn">↻ Sync</button>' +
                '</div>' +
                '</div>' +
                '<div id="ncFleetGrid" class="nc-fleet-grid"></div>';
            var xdev = byId('xdevices');
            if (xdev && xdev.parentNode === p1) p1.insertBefore(wrap, xdev);
            else p1.appendChild(wrap);

            byId('ncFleetSearch').addEventListener('input', function () { renderFleetCards(true); });
            byId('ncFleetGroupFilter').addEventListener('change', function () { renderFleetCards(true); });
            byId('ncFleetStatusFilter').addEventListener('change', function () { renderFleetCards(true); });
            byId('ncFleetSyncBtn').addEventListener('click', function () {
                sendWs({ action: 'nodes', id: '', filter: '', skip: 0 });
                renderFleetCards(true);
            });
            wrap.addEventListener('click', function (ev) {
                var tgt = ev.target && ev.target.nodeType === 3 ? ev.target.parentElement : ev.target;
                var actBtn = tgt && tgt.closest ? tgt.closest('[data-nc-node]') : null;
                if (!actBtn) return;
                ev.preventDefault();
                ev.stopPropagation();
                var nid = actBtn.getAttribute('data-nc-node');
                var view = parseInt(actBtn.getAttribute('data-nc-view') || '10', 10);
                var auto = actBtn.getAttribute('data-nc-autoconn') === '1';
                if (window.svllAdv && window.svllAdv.openNodeTab) {
                    window.svllAdv.openNodeTab(nid, view, auto);
                }
            });
        }
        wrap.style.display = 'flex';

        var nList = getAllNodesList();
        var mList = getAllMeshesList();
        var mObj = (typeof meshes !== 'undefined' && meshes) ? meshes : {};
        var q = (byId('ncFleetSearch') ? byId('ncFleetSearch').value : '').toLowerCase().trim();
        var gf = byId('ncFleetGroupFilter') ? byId('ncFleetGroupFilter').value : '';
        var sf = byId('ncFleetStatusFilter') ? byId('ncFleetStatusFilter').value : 'all';

        var gSel = byId('ncFleetGroupFilter');
        if (gSel) {
            var curG = gSel.value;
            var gOpts = '<option value="">All Device Groups (' + mList.length + ')</option>' +
                mList.map(function (m) { return '<option value="' + esc(m._id) + '">' + esc(m.name) + '</option>'; }).join('');
            if (gSel.dataset.optLen !== String(mList.length)) {
                gSel.innerHTML = gOpts;
                gSel.dataset.optLen = String(mList.length);
                if (curG && mObj[curG]) gSel.value = curG;
            }
        }

        var cardsSig = q + '::' + gf + '::' + sf + '::' + nList.map(function (n) {
            return n._id + ':' + (n.conn || 0) + ':' + (n.users ? n.users.join(',') : '') + ':' + (n.ip || '');
        }).join('|');
        if (!force && cardsSig === lastFleetCardsSig) return;
        lastFleetCardsSig = cardsSig;

        var admin = isMasterAdminUser();
        var filtered = [];
        nList.forEach(function (n) {
            var isOnline = !!(n.conn && (n.conn & 1) !== 0);
            if (gf && n.meshid !== gf) return;
            if (sf === 'online' && !isOnline) return;
            if (sf === 'offline' && isOnline) return;
            var meshName = (mObj[n.meshid] && mObj[n.meshid].name) ? mObj[n.meshid].name : 'Default Group';
            var uTxt = (n.users && n.users.length) ? n.users.join(', ') : '';
            if (q) {
                var hay = (String(n.name || '') + ' ' + uTxt + ' ' + String(n.ip || '') + ' ' + meshName + ' ' + String(n.osdesc || '')).toLowerCase();
                if (hay.indexOf(q) < 0) return;
            }
            filtered.push({ n: n, isOnline: isOnline, meshName: meshName, uTxt: uTxt });
        });

        var shownPill = byId('ncFleetShownPill');
        if (shownPill) shownPill.innerText = filtered.length + ' of ' + nList.length + ' Shown';

        var grid = byId('ncFleetGrid');
        if (!grid) return;

        if (!admin && nList.length === 0) {
            grid.innerHTML = '';
            return;
        }
        if (!filtered.length) {
            grid.innerHTML = '<div class="nc-empty-state" style="grid-column:1/-1;margin:4px 0;"><h3>No matching computers</h3><p>Adjust your search or status filter above, or click Sync.</p></div>';
            return;
        }

        grid.innerHTML = filtered.map(function (item) {
            var n = item.n;
            var isOnline = item.isOnline;
            var r = getEffectiveNodeRights(n);
            var ur = (r >>> 0);
            var isFull = admin || (ur === 0xFFFFFFFF);
            var canDesk = isFull || (((r & 65536) === 0) && ((r & 8) !== 0 || (r & 256) !== 0));
            var canShell = isFull || ((r & 8) !== 0 && (r & 512) === 0);
            var canFiles = isFull || ((r & 8) !== 0 && (r & 1024) === 0);
            var canConsole = isFull || ((r & 16) !== 0 && (r & 8) !== 0);
            var canApps = isFull || ((r & 8) !== 0 && (r & 8388608) === 0);

            var statusChip = isOnline
                ? '<span class="nc-chip nc-chip-green"><span class="nc-dot nc-dot-on"></span> Online</span>'
                : '<span class="nc-chip nc-chip-muted"><span class="nc-dot nc-dot-off"></span> Offline</span>';
            var permTxt = isFull ? 'Full Control' : describeRights(r);
            var permChip = '<span class="nc-chip nc-chip-blue">' + esc(permTxt) + '</span>';

            var deskBtn = '<button type="button" class="svll-btn-primary" data-nc-node="' + esc(n._id) + '" data-nc-view="11" data-nc-autoconn="1"' +
                ((!isOnline || !canDesk) ? ' disabled title="' + (!canDesk ? 'Remote Desktop not granted' : 'Workstation is offline') + '"' : ' title="Launch Remote Desktop"') + '>🖥️ Desktop</button>';
            var shellBtn = canShell
                ? '<button type="button" data-nc-node="' + esc(n._id) + '" data-nc-view="12"' + (!isOnline ? ' disabled' : '') + '>💻 Shell</button>'
                : '';
            var filesBtn = canFiles
                ? '<button type="button" data-nc-node="' + esc(n._id) + '" data-nc-view="13"' + (!isOnline ? ' disabled' : '') + '>📁 Files</button>'
                : '';
            var consoleBtn = canConsole
                ? '<button type="button" data-nc-node="' + esc(n._id) + '" data-nc-view="15">🔌 Console</button>'
                : '';
            var appsBtn = canApps
                ? '<button type="button" data-nc-node="' + esc(n._id) + '" data-nc-view="18">📦 Apps</button>'
                : '';
            var detBtn = '<button type="button" data-nc-node="' + esc(n._id) + '" data-nc-view="10" title="Open General, Registry, Events, Info &amp; All Tools">⚙️ All Tools</button>';

            return '<div class="nc-dev-card ' + (isOnline ? 'online' : '') + '">' +
                '<div class="nc-dev-top">' +
                '<div style="min-width:0;">' +
                '<div class="nc-dev-name" data-nc-node="' + esc(n._id) + '" data-nc-view="10">' + esc(n.name) + '</div>' +
                '<div class="nc-dev-sub">🏢 ' + esc(item.meshName) + (item.uTxt ? ' · 👤 ' + esc(item.uTxt) : '') + '</div>' +
                '</div>' +
                statusChip +
                '</div>' +
                '<div class="nc-dev-meta">' +
                '<div><div class="nc-dev-meta-k">IP Address</div><div class="nc-dev-meta-v">' + esc(n.ip || 'Cloud / WAN') + '</div></div>' +
                '<div><div class="nc-dev-meta-k">OS / Agent</div><div class="nc-dev-meta-v">' + esc(n.osdesc || (isOnline ? 'Neon Agent Connected' : 'Standby')) + '</div></div>' +
                '</div>' +
                '<div style="display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;">' + permChip + '</div>' +
                '<div class="nc-dev-actions">' + deskBtn + shellBtn + filesBtn + consoleBtn + appsBtn + detBtn + '</div>' +
                '</div>';
        }).join('');
    }

    function syncP10QuickBar() {
        var p10 = byId('p10');
        var p10Html = byId('p10html');
        if (!p10 || !p10Html || p10.style.display === 'none') return;
        if (typeof currentNode === 'undefined' || !currentNode || !currentNode._id) return;
        var qb = byId('ncP10QuickBar');
        if (!qb) {
            qb = document.createElement('div');
            qb.id = 'ncP10QuickBar';
            qb.className = 'nc-p10-quickbar';
            p10Html.parentNode.insertBefore(qb, p10Html);
            qb.addEventListener('click', function (ev) {
                var tgt = ev.target && ev.target.nodeType === 3 ? ev.target.parentElement : ev.target;
                var b = tgt && tgt.closest ? tgt.closest('[data-nc-p10view]') : null;
                if (!b || !currentNode) return;
                ev.preventDefault();
                var v = parseInt(b.getAttribute('data-nc-p10view') || '11', 10);
                window.svllAdv.openNodeTab(currentNode._id, v, v === 11);
            });
        }
        var isOn = !!(currentNode.conn && (currentNode.conn & 1) !== 0);
        var r = getEffectiveNodeRights(currentNode);
        var isFull = isMasterAdminUser() || (r >>> 0) === 0xFFFFFFFF;
        var canDesk = isFull || (((r & 65536) === 0) && ((r & 8) !== 0 || (r & 256) !== 0));
        var canShell = isFull || ((r & 8) !== 0 && (r & 512) === 0);
        var canFiles = isFull || ((r & 8) !== 0 && (r & 1024) === 0);

        qb.innerHTML =
            '<strong style="margin-right:6px;">Quick Remote:</strong>' +
            '<button type="button" class="svll-btn-primary" data-nc-p10view="11"' + ((!isOn || !canDesk) ? ' disabled' : '') + '>🖥️ Connect Desktop</button>' +
            (canShell ? '<button type="button" data-nc-p10view="12"' + (!isOn ? ' disabled' : '') + '>💻 Terminal Shell</button>' : '') +
            (canFiles ? '<button type="button" data-nc-p10view="13"' + (!isOn ? ' disabled' : '') + '>📁 File Transfer</button>' : '');
    }

    var lastRoleSig = '';
    function hookDeviceViewSelectorOnce() {
        try {
            if (typeof window.onDeviceViewChange === 'function' && !window.onDeviceViewChange._ncWrapped) {
                var origDvc = window.onDeviceViewChange;
                window.onDeviceViewChange = function (viewIdx) {
                    if (viewIdx != null && Number(viewIdx) > 1) {
                        try { localStorage.setItem('nc_fleet_cards', '0'); } catch (e) { }
                    }
                    var r = origDvc.apply(this, arguments);
                    lastRoleSig = '';
                    lastFleetCardsSig = '';
                    syncRoleExperience();
                    return r;
                };
                window.onDeviceViewChange._ncWrapped = true;
            }
        } catch (e) { }
    }

    function syncRoleExperience() {
        if (!document.body || document.body.classList.contains('login')) return;
        hookDeviceViewSelectorOnce();
        var hasUser = (typeof userinfo !== 'undefined' && userinfo && userinfo.name);
        if (!hasUser) return;

        var admin = isMasterAdminUser();
        document.body.classList.toggle('nc-role-admin', admin);
        document.body.classList.toggle('nc-role-subuser', !admin);

        // Update 7th rail/top-tab label based on role
        var lbLbl = document.querySelector('#LeftMenuSvllAdvanced .svll-lb7-lbl');
        if (lbLbl) lbLbl.textContent = admin ? 'Neon Access' : 'Display';
        var mmBtn = byId('MainMenuSvllAdvanced');
        if (mmBtn) mmBtn.textContent = admin ? 'Neon Access' : 'Display & Speed';

        // Customize #p70 heading & KPI strip cleanly for Sub-Users vs Admins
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

        // Masthead Role Badge
        var logCtrl = byId('logoutControlSpan2') || byId('logoncontrolspan');
        if (logCtrl && !byId('ncRoleHeaderBadge')) {
            var badge = document.createElement('span');
            badge.id = 'ncRoleHeaderBadge';
            logCtrl.parentNode.insertBefore(badge, logCtrl);
        }
        var hdrBadge = byId('ncRoleHeaderBadge');
        if (hdrBadge) {
            hdrBadge.className = 'nc-hdr-pill ' + (admin ? 'nc-hdr-pill-admin' : 'nc-hdr-pill-sub');
            hdrBadge.textContent = admin ? ('Master Admin · ' + userinfo.name) : ('Team User · ' + userinfo.name);
        }

        // My Devices (#p1) role banner + Figma Device Cards + Sub-User Empty State
        var p1 = byId('p1');
        var xdev = byId('xdevices');
        if (p1) {
            var nList = getAllNodesList();
            var onCount = 0;
            for (var i = 0; i < nList.length; i++) {
                if (nList[i].conn && (nList[i].conn & 1) !== 0) onCount++;
            }
            var groups = admin ? [] : getUserAssignedGroupNames();
            var cardsOn = isCardsModeEnabled();
            var sig = (admin ? 'A' : 'S') + ':' + userinfo.name + ':' + nList.length + ':' + onCount + ':' + groups.join(',') + ':' + (cardsOn ? '1' : '0');

            var banner = byId('ncRoleBanner');
            if (!banner) {
                banner = document.createElement('div');
                banner.id = 'ncRoleBanner';
                banner.className = 'nc-role-banner';
                if (xdev && xdev.parentNode === p1) p1.insertBefore(banner, xdev);
                else p1.insertBefore(banner, p1.firstChild);
            }
            if (sig !== lastRoleSig) {
                lastRoleSig = sig;
                var viewBtn = '<button type="button" onclick="window.svllAdv.toggleFleetViewMode()">' + (cardsOn ? '🎛️ Classic View' : '✨ Neon Cards') + '</button>';
                if (admin) {
                    banner.innerHTML =
                        '<div class="nc-role-banner-l">' +
                        '<div class="nc-role-banner-title"><span>Workstation Fleet Command Center</span>' +
                        '<span class="nc-chip nc-chip-blue">' + nList.length + ' Computers</span>' +
                        '<span class="nc-chip nc-chip-green">' + onCount + ' Online</span></div>' +
                        '<div class="nc-role-banner-sub">Click Desktop on any computer below to take instant remote control, or manage Team Access.</div>' +
                        '</div>' +
                        '<div class="nc-role-banner-r">' +
                        '<button type="button" class="svll-btn-primary" onclick="window.go(70)">👥 Neon Access</button>' +
                        '<button type="button" onclick="window.svllAdv.openDevicesView(3)">🖥️ Multi-Desktop</button>' +
                        '<button type="button" onclick="window.svllAdv.openRelayPortal()">🛡️ Relay (:5000)</button>' +
                        viewBtn +
                        '</div>';
                } else {
                    var grpPills = groups.length
                        ? groups.map(function (gn) { return '<span class="nc-chip nc-chip-blue">👥 ' + esc(gn) + '</span>'; }).join(' ')
                        : '<span class="nc-chip nc-chip-muted">Direct PC Grants Only</span>';
                    banner.innerHTML =
                        '<div class="nc-role-banner-l">' +
                        '<div class="nc-role-banner-title"><span>My Approved Systems</span>' +
                        '<span class="nc-chip nc-chip-blue">' + nList.length + ' Approved</span>' +
                        '<span class="nc-chip nc-chip-green">' + onCount + ' Online</span> ' + grpPills + '</div>' +
                        '<div class="nc-role-banner-sub">Showing Admin-approved computers only. Click Desktop, Shell, or Files to connect.</div>' +
                        '</div>' +
                        '<div class="nc-role-banner-r">' +
                        '<button type="button" class="svll-btn-primary" onclick="window.go(70)">🎨 Display &amp; Speed</button>' +
                        viewBtn +
                        '</div>';
                }
            }

            renderFleetCards(false);

            // Friendly 0-Approved Empty State for Sub-Users
            var emptyEl = byId('ncSubUserEmpty');
            if (!admin && nList.length === 0) {
                if (!emptyEl) {
                    emptyEl = document.createElement('div');
                    emptyEl.id = 'ncSubUserEmpty';
                    emptyEl.className = 'nc-empty-state';
                    emptyEl.innerHTML =
                        '<span class="nc-chip nc-chip-muted">ACCESS RESTRICTED TO APPROVED DEVICES</span>' +
                        '<h3>No computers approved for your account yet</h3>' +
                        '<p>Contact your SVLL Master Admin to approve workstations for your User ID or add you to a Team Group (such as IT_TEAM).</p>' +
                        '<button type="button" class="svll-btn-primary" onclick="if(typeof meshserver!==\'undefined\'&&meshserver)meshserver.send({action:\'nodes\',id:\'\',filter:\'\',skip:0});">↻ Refresh My Approved Systems</button>';
                    p1.appendChild(emptyEl);
                }
                emptyEl.style.display = 'flex';
            } else if (emptyEl) {
                emptyEl.style.display = 'none';
            }
        }

        syncP10QuickBar();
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

        // Clear tab authorization whenever the user signs out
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

        // 1. Add 7th Category Icon Button ("Neon Access")
        var lbBtn = document.createElement('div');
        lbBtn.id = 'LeftMenuSvllAdvanced';
        lbBtn.tabIndex = 0;
        lbBtn.className = 'lbbutton';
        lbBtn.title = 'NeonCentral Team Access & Controls';
        lbBtn.innerHTML =
            '<div class="lbtg svll-lb7">' +
            '<svg viewBox="0 0 24 24" width="28" height="28" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">' +
            '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"></path>' +
            '<circle cx="9" cy="7" r="4" stroke="#38bdf8"></circle>' +
            '<path d="M23 21v-2a4 4 0 0 0-3-3.87" stroke="#10b981"></path>' +
            '<path d="M16 3.13a4 4 0 0 1 0 7.75" stroke="#10b981"></path>' +
            '</svg>' +
            '<span class="svll-lb7-lbl">Neon Access</span>' +
            '</div>';
        lbBtn.onmouseup = function (e) { window.go(70, e); };
        lbBtn.onkeypress = function (e) { if (e.key === 'Enter') window.go(70); };
        leftbar.appendChild(lbBtn);

        // 2. Add 7th Category Tab in Top Bar Menu (#MainMenuSpan)
        if (mainMenuTable && mainMenuTable.rows && mainMenuTable.rows[0]) {
            var row = mainMenuTable.rows[0];
            var endCell = row.querySelector('.topbar_td_end');
            var td = document.createElement('td');
            td.id = 'MainMenuSvllAdvanced';
            td.tabIndex = 0;
            td.className = 'topbar_td style3x';
            td.innerText = 'Neon Access';
            td.onmouseup = function (e) { window.go(70, e); };
            td.onkeypress = function (e) { if (e.key === 'Enter') window.go(70); };
            if (endCell) row.insertBefore(td, endCell);
            else row.appendChild(td);
        }

        // 3. Create Panel #p70 inside #column_l + top-level modals on document.body
        var p70 = document.createElement('div');
        p70.id = 'p70';
        p70.style.display = 'none';
        p70.innerHTML = buildPanelHtml();
        col.appendChild(p70);
        ensureBodyModals();

        // 3b. Unified capture+direct action handler for Team Members / Team Groups row buttons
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

        // 4. Wrap window.go cleanly so built-in views 1..6 and 70 interoperate seamlessly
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
                        window.history.replaceState({}, document.title, '/?viewmode=70');
                    }
                } catch (e) { }

                window.svllAdv.syncDirectory(true);
                refreshPanelState(true);
                startP70AutoRefresh();
                return;
            }

            stopP70AutoRefresh();
            if (p70El) p70El.style.display = 'none';
            if (lb7) { lb7.classList.remove('lbbuttonsel'); lb7.classList.remove('lbbuttonsel2'); }
            if (mm7) { mm7.classList.remove('fullselect'); mm7.classList.remove('semiselect'); }

            return origGo.apply(this, arguments);
        };

        try {
            if (window.location.search && window.location.search.indexOf('viewmode=70') >= 0) {
                setTimeout(function () { window.go(70); }, 300);
            }
        } catch (e) { }

        syncRoleExperience();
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
            var p70El = byId('p70');
            if (p70El && p70El.style.display !== 'none') {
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
            flashMsg('Brand updated to "' + v + '"');
        },
        setTheme: function (mode) {
            try {
                if (typeof putstore === 'function') putstore('nightMode', mode);
                else localStorage.setItem('nightMode', mode);
                if (typeof setNightMode === 'function') setNightMode();
            } catch (e) { }
            refreshPanelState(false);
            flashMsg('Theme switched to ' + (mode === '1' ? 'Dark Mode' : mode === '2' ? 'Light Mode' : 'Auto'));
        },
        setLayout: function (mode) {
            try {
                if (typeof userInterfaceSelectMenu === 'function') userInterfaceSelectMenu(mode);
            } catch (e) { }
            window.go(70);
            refreshPanelState(false);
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
            try { localStorage.setItem('nc_fleet_cards', '0'); } catch (e) { }
            window.go(1);
            try { if (typeof onDeviceViewChange === 'function') onDeviceViewChange(viewIdx); } catch (e) { }
            syncRoleExperience();
        },
        toggleFleetViewMode: function () {
            try {
                var next = isCardsModeEnabled() ? '0' : '1';
                localStorage.setItem('nc_fleet_cards', next);
            } catch (e) { }
            lastRoleSig = '';
            lastFleetCardsSig = '';
            syncRoleExperience();
        },
        openNodeTab: function (nodeId, viewNum, autoConnect) {
            try {
                if (typeof gotoDevice === 'function') {
                    gotoDevice(nodeId, viewNum || 10);
                } else if (typeof window.go === 'function') {
                    window.go(viewNum || 10);
                }
                if (autoConnect && viewNum === 11) {
                    setTimeout(function () {
                        try {
                            var cb = byId('connectbutton1');
                            if (cb && !cb.disabled && typeof connectDesktop === 'function' && (typeof deskState === 'undefined' || deskState === 0)) {
                                connectDesktop(null, 3);
                            }
                        } catch (e) { }
                    }, 300);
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
            flashMsg('Remote Desktop profile: ' + prof.label);
        },
        resetUiDefaults: function () {
            try {
                localStorage.removeItem('nc_brand_title');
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
