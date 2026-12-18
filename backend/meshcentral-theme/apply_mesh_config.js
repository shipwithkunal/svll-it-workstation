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
    cfg.domains[''].allowedOrigin = true;
}

if (!cfg.settings || typeof cfg.settings !== 'object') {
    cfg.settings = {};
}
// Disable WebRTC ICE peer negotiation so Files/Desktop/Terminal relay reliably across Tailscale Funnel & WAN NAT
cfg.settings.webrtc = false;
delete cfg.settings.webrtcConfig;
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
console.log('[OK] Applied Tailscale Funnel / WAN relay compatibility (ignoreAgentHashCheck, WebSocket relay, trustedProxy, allowedOrigin) in ' + cfgPath);
