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
}

if (!cfg.settings || typeof cfg.settings !== 'object') {
    cfg.settings = {};
}
// Eliminate external Google/Cloudflare STUN timeouts on LAN/VPN WebRTC peer negotiation
cfg.settings.webrtc = true;
cfg.settings.webrtcConfig = { iceServers: [] };
// Enable Express HTTP gzip compression for portal assets without adding WebSocket JPEG overhead
cfg.settings.compression = true;

fs.writeFileSync(cfgPath, JSON.stringify(cfg, null, 4) + '\r\n', 'utf8');
console.log('[OK] Applied unlocked Dark/Light switching + low-latency LAN/WebRTC config in ' + cfgPath);
