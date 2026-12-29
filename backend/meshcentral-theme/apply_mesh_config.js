// Ensures Dark/Light mode switching remains unlocked AND applies low-latency LAN/WebRTC tuning
// (custom.js defaults sessions to Obsidian Dark + JPEG Turbo low-CPU Mesh Agent streaming).
const fs = require('fs');
const cfgPath = process.argv[2] || 'C:\\meshcentral\\meshcentral-data\\config.json';

if (!fs.existsSync(cfgPath)) {
    console.error('[!] MeshCentral config not found:', cfgPath);
    process.exit(1);
}

const raw = fs.readFileSync(cfgPath, 'utf8').replace(/^\uFEFF/, '');
const cfg = JSON.parse(raw);

if (cfg.domains && cfg.domains[''] && typeof cfg.domains[''] === 'object') {
    delete cfg.domains[''].nightMode;
    delete cfg.domains[''].nightmode;
    cfg.domains[''].title = 'NeonCentral';
    cfg.domains[''].title2 = 'Shree Vasu Logistics Limited';
    cfg.domains[''].footer = 'Shree Vasu Logistics Limited &bull; NeonCentral Remote Access';
    cfg.domains[''].newAccounts = false;
    cfg.domains[''].allowedOrigin = true;
}

if (!cfg.settings || typeof cfg.settings !== 'object') {
    cfg.settings = {};
}
cfg.settings.title = 'NeonCentral (SVLL)';
cfg.settings.title2 = 'Shree Vasu Logistics Limited';
// Enable WebRTC direct P2P data channel (post-WebSocket upgrade) with STUN so LAN & NAT peers bypass double DERP hops
cfg.settings.allowLoginToken = false;
cfg.settings.sessionsamesite = 'strict';
cfg.settings.sessionTime = 15;
cfg.settings.webrtc = true;
cfg.settings.webrtcConfig = {
    iceServers: [
        { urls: 'stun:stun.cloudflare.com:3478' },
        { urls: 'stun:stun.l.google.com:19302' }
    ]
};
// Disable WebSocket perMessageDeflate on binary JPEG frames to eliminate CPU compression latency
cfg.settings.wsCompression = false;
cfg.settings.agentWsCompression = false;
// Prevent self-signed :8086 servertlshash mismatch when agents tunnel back through Tailscale Funnel Edge TLS (:443)
cfg.settings.ignoreAgentHashCheck = true;
// Accept Tailscale local reverse-proxy headers over both IPv4 and IPv6 loopback
cfg.settings.trustedProxy = ['127.0.0.1', '::1'];
// Keep control & relay WebSockets warm through NAT/Tailscale proxies
cfg.settings.agentPing = 30;
cfg.settings.agentPong = 30;
// Enable Express HTTP gzip compression for portal assets without adding WebSocket JPEG overhead
cfg.settings.compression = true;

fs.writeFileSync(cfgPath, JSON.stringify(cfg, null, 4) + '\r\n', 'utf8');
console.log('[OK] Applied WebRTC P2P + Tailscale Funnel / WAN low-latency relay config in ' + cfgPath);
