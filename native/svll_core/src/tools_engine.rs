use crate::alloc_return_bytes;
use serde::Serialize;
use sha2::{Digest, Sha256};
use std::collections::{HashMap, HashSet};
use std::fs::{self, File};
use std::io::Read;
use std::net::{Ipv4Addr, ToSocketAddrs};
use std::path::{Path, PathBuf};
use std::slice;
use std::sync::Mutex;
use std::thread;
use std::time::{Instant, UNIX_EPOCH};
use windows::core::PWSTR;
use windows::Win32::Foundation::{CloseHandle, INVALID_HANDLE_VALUE};
use windows::Win32::NetworkManagement::IpHelper::{
    GetExtendedTcpTable, IcmpCloseHandle, IcmpCreateFile, IcmpSendEcho, ICMP_ECHO_REPLY,
    MIB_TCPROW_OWNER_PID, MIB_TCPTABLE_OWNER_PID, TCP_TABLE_OWNER_PID_ALL,
};
use windows::Win32::Networking::WinSock::{AF_INET, IN_ADDR};
use windows::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS,
};
use windows::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};
use windows::Win32::System::ProcessStatus::{
    EmptyWorkingSet, GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS,
};
use windows::Win32::System::Threading::{
    OpenProcess, QueryFullProcessImageNameW, PROCESS_NAME_WIN32, PROCESS_QUERY_INFORMATION,
    PROCESS_QUERY_LIMITED_INFORMATION, PROCESS_SET_QUOTA, PROCESS_VM_READ,
};

fn return_json<T: Serialize>(value: &T, out_len: *mut usize) -> *mut u8 {
    match serde_json::to_vec(value) {
        Ok(bytes) => alloc_return_bytes(&bytes, out_len),
        Err(_) => std::ptr::null_mut(),
    }
}

unsafe fn utf8_from_raw<'a>(ptr: *const u8, len: usize) -> Option<&'a str> {
    if ptr.is_null() || len == 0 {
        return None;
    }
    let slice = slice::from_raw_parts(ptr, len);
    std::str::from_utf8(slice).ok()
}

fn sha256_file_internal(path: &Path, max_bytes: u64) -> Option<String> {
    let meta = fs::metadata(path).ok()?;
    if meta.len() > max_bytes {
        return None;
    }
    let mut f = File::open(path).ok()?;
    let mut hasher = Sha256::new();
    let mut buf = [0u8; 262144];
    loop {
        let n = f.read(&mut buf).ok()?;
        if n == 0 {
            break;
        }
        hasher.update(&buf[..n]);
    }
    Some(hex::encode(hasher.finalize()))
}

// -----------------------------------------------------------------------------
// 1. USB DEPOT FAST SCANNER (Strictly Selected Folder Only by Default!)
// -----------------------------------------------------------------------------

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct DepotScanEntry {
    name: String,
    full_path: String,
    relative_path: String,
    extension: String,
    file_size_bytes: u64,
    modified_epoch: u64,
    installer_hint: String,
}

fn detect_installer_hint(path: &Path, ext: &str) -> String {
    if ext == ".msi" {
        return "msi".into();
    }
    if ext != ".exe" {
        return ext.trim_start_matches('.').to_string();
    }
    let mut buf = vec![0u8; 131_072];
    if let Ok(mut f) = File::open(path) {
        if let Ok(n) = f.read(&mut buf) {
            let chunk = &buf[..n];
            let lower_lossy = String::from_utf8_lossy(chunk).to_lowercase();
            if lower_lossy.contains("inno setup") {
                return "inno".into();
            }
            if lower_lossy.contains("nullsoft") || lower_lossy.contains("nsis") {
                return "nsis".into();
            }
            if lower_lossy.contains("installshield") {
                return "installshield".into();
            }
        }
    }
    let fname = path
        .file_name()
        .map(|s| s.to_string_lossy().to_lowercase())
        .unwrap_or_default();
    if fname.contains("setup") {
        "setup_exe".into()
    } else {
        "exe".into()
    }
}

fn scan_depot_dir(
    dir: &Path,
    root: &Path,
    valid_exts: &HashSet<String>,
    skip_dirs: &HashSet<String>,
    include_subfolders: bool,
    depth: usize,
    max_depth: usize,
    out: &mut Vec<DepotScanEntry>,
) {
    if depth > max_depth {
        return;
    }
    let Ok(entries) = fs::read_dir(dir) else {
        return;
    };
    for ent in entries.flatten() {
        let p = ent.path();
        if p.is_dir() {
            if !include_subfolders {
                continue;
            }
            let dname = ent.file_name().to_string_lossy().to_lowercase();
            if dname.starts_with('.') || skip_dirs.contains(&dname) {
                continue;
            }
            scan_depot_dir(
                &p,
                root,
                valid_exts,
                skip_dirs,
                include_subfolders,
                depth + 1,
                max_depth,
                out,
            );
            continue;
        }

        let name = ent.file_name().to_string_lossy().to_string();
        let lower_name = name.to_lowercase();
        if lower_name.contains("unins000") || lower_name.contains("uninstall") {
            continue;
        }
        let ext = p
            .extension()
            .map(|e| format!(".{}", e.to_string_lossy().to_lowercase()))
            .unwrap_or_default();
        if !valid_exts.contains(&ext) {
            continue;
        }
        let meta = match ent.metadata() {
            Ok(m) => m,
            Err(_) => continue,
        };
        let modified_epoch = meta
            .modified()
            .ok()
            .and_then(|t| t.duration_since(UNIX_EPOCH).ok())
            .map(|d| d.as_secs())
            .unwrap_or(0);
        let rel = p
            .parent()
            .and_then(|par| par.strip_prefix(root).ok())
            .map(|r| {
                let s = r.to_string_lossy().to_string();
                if s.is_empty() {
                    "\\ (Selected Folder)".into()
                } else {
                    s
                }
            })
            .unwrap_or_else(|| "\\ (Selected Folder)".into());

        let hint = detect_installer_hint(&p, &ext);
        out.push(DepotScanEntry {
            name,
            full_path: p.to_string_lossy().to_string(),
            relative_path: rel,
            extension: ext,
            file_size_bytes: meta.len(),
            modified_epoch,
            installer_hint: hint,
        });
    }
}

#[no_mangle]
pub unsafe extern "C" fn svll_scan_usb_depot_json(
    root_ptr: *const u8,
    root_len: usize,
    include_subfolders: i32,
    exts_ptr: *const u8,
    exts_len: usize,
    out_len: *mut usize,
) -> *mut u8 {
    let Some(root_str) = utf8_from_raw(root_ptr, root_len) else {
        return std::ptr::null_mut();
    };
    let root = PathBuf::from(root_str.trim());
    if !root.is_dir() {
        return return_json(&Vec::<DepotScanEntry>::new(), out_len);
    }

    let mut valid_exts = HashSet::new();
    if let Some(exts_str) = utf8_from_raw(exts_ptr, exts_len) {
        for token in exts_str.split([',', ';', '|', '\n']) {
            let clean = token.trim().to_lowercase();
            if !clean.is_empty() {
                valid_exts.insert(if clean.starts_with('.') {
                    clean
                } else {
                    format!(".{}", clean)
                });
            }
        }
    }
    if valid_exts.is_empty() {
        for e in [".msi", ".exe", ".inf", ".ps1", ".bat", ".cmd", ".reg"] {
            valid_exts.insert(e.into());
        }
    }

    let mut skip_dirs = HashSet::new();
    for s in [
        "$recycle.bin",
        "system volume information",
        ".git",
        ".vs",
        "windows",
        "program files",
        "program files (x86)",
    ] {
        skip_dirs.insert(s.to_string());
    }

    let recurse = include_subfolders != 0;
    let max_depth = if recurse { 5 } else { 0 };
    let mut items = Vec::new();
    scan_depot_dir(
        &root,
        &root,
        &valid_exts,
        &skip_dirs,
        recurse,
        0,
        max_depth,
        &mut items,
    );
    items.sort_by(|a, b| a.name.to_lowercase().cmp(&b.name.to_lowercase()));
    return_json(&items, out_len)
}

// -----------------------------------------------------------------------------
// 2. FAST WIN32 NATIVE ICMP PING ENGINE (SUBNET & HOST BATCH)
// -----------------------------------------------------------------------------

fn icmp_ping_ipv4(ip: Ipv4Addr, timeout_ms: u32) -> (bool, i64) {
    unsafe {
        let handle = match IcmpCreateFile() {
            Ok(h) if h != INVALID_HANDLE_VALUE => h,
            _ => return (false, -1),
        };
        let payload = b"SVLL";
        let mut reply_buf = vec![0u8; std::mem::size_of::<ICMP_ECHO_REPLY>() + payload.len() + 32];
        let octets = ip.octets();
        let addr = IN_ADDR {
            S_un: windows::Win32::Networking::WinSock::IN_ADDR_0 {
                S_addr: u32::from_ne_bytes(octets),
            },
        };
        let addr_u32: u32 = std::mem::transmute(addr);
        let t0 = Instant::now();
        let count = IcmpSendEcho(
            handle,
            addr_u32,
            payload.as_ptr() as *const _,
            payload.len() as u16,
            None,
            reply_buf.as_mut_ptr() as *mut _,
            reply_buf.len() as u32,
            timeout_ms.clamp(100, 10_000),
        );
        let _ = IcmpCloseHandle(handle);

        if count > 0 {
            let reply = &*(reply_buf.as_ptr() as *const ICMP_ECHO_REPLY);
            if reply.Status == 0 {
                return (true, reply.RoundTripTime as i64);
            }
        }
        let _ = t0;
        (false, -1)
    }
}

#[derive(Clone, Serialize)]
#[serde(rename_all = "camelCase")]
struct IcmpHostResult {
    host: String,
    ip: String,
    reachable: bool,
    latency_ms: i64,
}

#[no_mangle]
pub unsafe extern "C" fn svll_probe_icmp_subnet_json(
    prefix_ptr: *const u8,
    prefix_len: usize,
    timeout_ms: u32,
    out_len: *mut usize,
) -> *mut u8 {
    let Some(prefix_raw) = utf8_from_raw(prefix_ptr, prefix_len) else {
        return std::ptr::null_mut();
    };
    let clean = prefix_raw.trim().trim_end_matches('.');
    let octs: Vec<u8> = clean.split('.').filter_map(|p| p.parse::<u8>().ok()).collect();
    if octs.len() < 3 {
        return return_json(&Vec::<IcmpHostResult>::new(), out_len);
    }

    let results: Mutex<Vec<IcmpHostResult>> = Mutex::new(Vec::with_capacity(254));
    let tmo = timeout_ms.clamp(120, 4000);

    thread::scope(|s| {
        for last in 1u8..=254u8 {
            let ip = Ipv4Addr::new(octs[0], octs[1], octs[2], last);
            let res_ref = &results;
            s.spawn(move || {
                let (ok, rtt) = icmp_ping_ipv4(ip, tmo);
                if ok {
                    if let Ok(mut g) = res_ref.lock() {
                        g.push(IcmpHostResult {
                            host: ip.to_string(),
                            ip: ip.to_string(),
                            reachable: true,
                            latency_ms: rtt,
                        });
                    }
                }
            });
        }
    });

    let mut list = results.into_inner().unwrap_or_default();
    list.sort_by_key(|r| {
        r.ip.split('.')
            .last()
            .and_then(|s| s.parse::<u32>().ok())
            .unwrap_or(0)
    });
    return_json(&list, out_len)
}

#[no_mangle]
pub unsafe extern "C" fn svll_probe_hosts_icmp_json(
    hosts_ptr: *const u8,
    hosts_len: usize,
    timeout_ms: u32,
    out_len: *mut usize,
) -> *mut u8 {
    let Some(hosts_str) = utf8_from_raw(hosts_ptr, hosts_len) else {
        return std::ptr::null_mut();
    };
    let hosts: Vec<String> = hosts_str
        .lines()
        .map(|l| l.trim().to_string())
        .filter(|l| !l.is_empty())
        .collect();
    if hosts.is_empty() {
        return return_json(&Vec::<IcmpHostResult>::new(), out_len);
    }

    let results: Mutex<Vec<Option<IcmpHostResult>>> = Mutex::new(vec![None; hosts.len()]);
    let tmo = timeout_ms.clamp(150, 8000);

    thread::scope(|s| {
        for (idx, host) in hosts.iter().enumerate() {
            let res_ref = &results;
            s.spawn(move || {
                let ipv4 = if let Ok(ip) = host.parse::<Ipv4Addr>() {
                    Some(ip)
                } else {
                    (host.as_str(), 0u16)
                        .to_socket_addrs()
                        .ok()
                        .and_then(|mut it| it.find_map(|sa| match sa {
                            std::net::SocketAddr::V4(v4) => Some(*v4.ip()),
                            _ => None,
                        }))
                };
                let entry = if let Some(ip) = ipv4 {
                    let (ok, rtt) = icmp_ping_ipv4(ip, tmo);
                    IcmpHostResult {
                        host: host.clone(),
                        ip: ip.to_string(),
                        reachable: ok,
                        latency_ms: rtt,
                    }
                } else {
                    IcmpHostResult {
                        host: host.clone(),
                        ip: String::new(),
                        reachable: false,
                        latency_ms: -1,
                    }
                };
                if let Ok(mut g) = res_ref.lock() {
                    g[idx] = Some(entry);
                }
            });
        }
    });

    let list: Vec<IcmpHostResult> = results
        .into_inner()
        .unwrap_or_default()
        .into_iter()
        .flatten()
        .collect();
    return_json(&list, out_len)
}

// -----------------------------------------------------------------------------
// 3. NATIVE WIN32 PROCESS SCANNER & TURBO WORKING-SET TRIMMER
// -----------------------------------------------------------------------------

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct NativeProcessInfo {
    pid: u32,
    parent_pid: u32,
    name: String,
    exe_path: String,
    memory_mb: f64,
    threads: u32,
    sha256: String,
}

fn snapshot_processes_map(hash_temp_paths: bool) -> HashMap<u32, NativeProcessInfo> {
    let mut map = HashMap::new();
    unsafe {
        let Ok(snap) = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0) else {
            return map;
        };
        let mut pe = PROCESSENTRY32W {
            dwSize: std::mem::size_of::<PROCESSENTRY32W>() as u32,
            ..Default::default()
        };
        if Process32FirstW(snap, &mut pe).is_ok() {
            loop {
                let name_len = pe.szExeFile.iter().position(|&c| c == 0).unwrap_or(pe.szExeFile.len());
                let name = String::from_utf16_lossy(&pe.szExeFile[..name_len]);
                let pid = pe.th32ProcessID;
                let mut exe_path = String::new();
                let mut mem_mb = 0.0;
                let mut sha256 = String::new();

                if pid > 4 {
                    if let Ok(h) = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_VM_READ, false, pid)
                        .or_else(|_| OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid))
                    {
                        let mut buf = [0u16; 1024];
                        let mut sz = buf.len() as u32;
                        if QueryFullProcessImageNameW(h, PROCESS_NAME_WIN32, PWSTR(buf.as_mut_ptr()), &mut sz).is_ok() {
                            exe_path = String::from_utf16_lossy(&buf[..sz as usize]);
                        }
                        let mut pmc = PROCESS_MEMORY_COUNTERS {
                            cb: std::mem::size_of::<PROCESS_MEMORY_COUNTERS>() as u32,
                            ..Default::default()
                        };
                        if GetProcessMemoryInfo(h, &mut pmc, pmc.cb).is_ok() {
                            mem_mb = ((pmc.WorkingSetSize as f64 / 1_048_576.0) * 10.0).round() / 10.0;
                        }
                        let _ = CloseHandle(h);
                    }
                    if hash_temp_paths && !exe_path.is_empty() {
                        let lower = exe_path.to_lowercase();
                        if lower.contains("\\temp\\")
                            || lower.contains("\\appdata\\")
                            || lower.contains("\\public\\")
                            || lower.contains("\\downloads\\")
                        {
                            sha256 = sha256_file_internal(Path::new(&exe_path), 40 * 1024 * 1024)
                                .unwrap_or_default();
                        }
                    }
                }

                map.insert(
                    pid,
                    NativeProcessInfo {
                        pid,
                        parent_pid: pe.th32ParentProcessID,
                        name,
                        exe_path,
                        memory_mb: mem_mb,
                        threads: pe.cntThreads,
                        sha256,
                    },
                );
                if Process32NextW(snap, &mut pe).is_err() {
                    break;
                }
            }
        }
        let _ = CloseHandle(snap);
    }
    map
}

#[no_mangle]
pub unsafe extern "C" fn svll_scan_processes_json(
    hash_suspicious: i32,
    out_len: *mut usize,
) -> *mut u8 {
    let mut list: Vec<NativeProcessInfo> = snapshot_processes_map(hash_suspicious != 0)
        .into_values()
        .collect();
    list.sort_by(|a, b| b.memory_mb.total_cmp(&a.memory_mb));
    return_json(&list, out_len)
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct TrimResult {
    trimmed_count: u32,
    freed_mb: f64,
    ram_before_pct: u32,
    ram_after_pct: u32,
}

#[no_mangle]
pub unsafe extern "C" fn svll_trim_working_sets_json(out_len: *mut usize) -> *mut u8 {
    let mut mem_before = MEMORYSTATUSEX {
        dwLength: std::mem::size_of::<MEMORYSTATUSEX>() as u32,
        ..Default::default()
    };
    let _ = GlobalMemoryStatusEx(&mut mem_before);

    let self_pid = std::process::id();
    let procs = snapshot_processes_map(false);
    let mut trimmed = 0u32;

    for (pid, p) in procs {
        if pid <= 4 || pid == self_pid {
            continue;
        }
        let lower = p.name.to_lowercase();
        if matches!(
            lower.as_str(),
            "system" | "smss.exe" | "csrss.exe" | "wininit.exe" | "services.exe" | "lsass.exe" | "dwm.exe" | "audiodg.exe"
        ) {
            continue;
        }
        if let Ok(h) = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_INFORMATION, false, pid) {
            if EmptyWorkingSet(h).is_ok() {
                trimmed += 1;
            }
            let _ = CloseHandle(h);
        }
    }

    let mut mem_after = MEMORYSTATUSEX {
        dwLength: std::mem::size_of::<MEMORYSTATUSEX>() as u32,
        ..Default::default()
    };
    let _ = GlobalMemoryStatusEx(&mut mem_after);
    let freed_bytes = mem_after.ullAvailPhys.saturating_sub(mem_before.ullAvailPhys);

    let res = TrimResult {
        trimmed_count: trimmed,
        freed_mb: ((freed_bytes as f64 / 1_048_576.0) * 10.0).round() / 10.0,
        ram_before_pct: mem_before.dwMemoryLoad,
        ram_after_pct: mem_after.dwMemoryLoad,
    };
    return_json(&res, out_len)
}

// -----------------------------------------------------------------------------
// 4. NATIVE TCP SOCKET TABLE (Zero netstat.exe Spawning!)
// -----------------------------------------------------------------------------

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct NativeTcpSocket {
    local_address: String,
    local_port: u16,
    remote_address: String,
    remote_port: u16,
    state: String,
    pid: u32,
    process_name: String,
}

fn tcp_state_name(state: u32) -> &'static str {
    match state {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => "UNKNOWN",
    }
}

#[no_mangle]
pub unsafe extern "C" fn svll_get_tcp_sockets_json(out_len: *mut usize) -> *mut u8 {
    let procs = snapshot_processes_map(false);
    let mut size: u32 = 0;
    let _ = GetExtendedTcpTable(None, &mut size, false, AF_INET.0 as u32, TCP_TABLE_OWNER_PID_ALL, 0);
    if size == 0 {
        return return_json(&Vec::<NativeTcpSocket>::new(), out_len);
    }

    let mut buf = vec![0u8; size as usize + 1024];
    let err = GetExtendedTcpTable(
        Some(buf.as_mut_ptr() as *mut _),
        &mut size,
        false,
        AF_INET.0 as u32,
        TCP_TABLE_OWNER_PID_ALL,
        0,
    );
    if err != 0 {
        return return_json(&Vec::<NativeTcpSocket>::new(), out_len);
    }

    let table = &*(buf.as_ptr() as *const MIB_TCPTABLE_OWNER_PID);
    let rows_ptr = table.table.as_ptr();
    let count = table.dwNumEntries as usize;
    let rows: &[MIB_TCPROW_OWNER_PID] = slice::from_raw_parts(rows_ptr, count);

    let mut out = Vec::with_capacity(count);
    for r in rows {
        let local_ip = Ipv4Addr::from(u32::from_be(r.dwLocalAddr)).to_string();
        let remote_ip = Ipv4Addr::from(u32::from_be(r.dwRemoteAddr)).to_string();
        let local_port = u16::from_be(r.dwLocalPort as u16);
        let remote_port = u16::from_be(r.dwRemotePort as u16);
        let pid = r.dwOwningPid;
        let pname = procs
            .get(&pid)
            .map(|p| p.name.clone())
            .unwrap_or_else(|| if pid == 0 { "System Idle".into() } else { format!("PID {}", pid) });

        out.push(NativeTcpSocket {
            local_address: local_ip,
            local_port,
            remote_address: remote_ip,
            remote_port,
            state: tcp_state_name(r.dwState).to_string(),
            pid,
            process_name: pname,
        });
    }

    return_json(&out, out_len)
}

// -----------------------------------------------------------------------------
// 5. FAST PARALLEL STORAGE / CLEANUP ANALYZER & PURGER + FILE SHA-256
// -----------------------------------------------------------------------------

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct StorageScanResult {
    total_bytes: u64,
    file_count: u64,
    large_files: Vec<LargeFileItem>,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct LargeFileItem {
    file_name: String,
    full_path: String,
    extension: String,
    size_bytes: u64,
    modified_epoch: u64,
}

fn walk_storage(
    dir: &Path,
    min_bytes: u64,
    depth: usize,
    max_depth: usize,
    total_bytes: &mut u64,
    file_count: &mut u64,
    large: &mut Vec<LargeFileItem>,
) {
    if depth > max_depth {
        return;
    }
    let Ok(entries) = fs::read_dir(dir) else {
        return;
    };
    for ent in entries.flatten() {
        let p = ent.path();
        let Ok(meta) = ent.metadata() else {
            continue;
        };
        if meta.is_dir() {
            let name = ent.file_name().to_string_lossy().to_lowercase();
            if matches!(name.as_str(), "$recycle.bin" | "system volume information" | "winsxs") {
                continue;
            }
            walk_storage(&p, min_bytes, depth + 1, max_depth, total_bytes, file_count, large);
        } else {
            let sz = meta.len();
            *total_bytes += sz;
            *file_count += 1;
            if sz >= min_bytes {
                let ext = p
                    .extension()
                    .map(|e| format!(".{}", e.to_string_lossy().to_lowercase()))
                    .unwrap_or_default();
                let mod_sec = meta
                    .modified()
                    .ok()
                    .and_then(|t| t.duration_since(UNIX_EPOCH).ok())
                    .map(|d| d.as_secs())
                    .unwrap_or(0);
                large.push(LargeFileItem {
                    file_name: ent.file_name().to_string_lossy().to_string(),
                    full_path: p.to_string_lossy().to_string(),
                    extension: ext,
                    size_bytes: sz,
                    modified_epoch: mod_sec,
                });
            }
        }
    }
}

#[no_mangle]
pub unsafe extern "C" fn svll_scan_storage_json(
    root_ptr: *const u8,
    root_len: usize,
    min_large_mb: u32,
    max_depth: u32,
    out_len: *mut usize,
) -> *mut u8 {
    let Some(root_str) = utf8_from_raw(root_ptr, root_len) else {
        return std::ptr::null_mut();
    };
    let mut total = 0u64;
    let mut files = 0u64;
    let mut large = Vec::new();
    let min_bytes = (min_large_mb as u64).saturating_mul(1_048_576);
    walk_storage(
        Path::new(root_str.trim()),
        min_bytes,
        0,
        max_depth.min(8) as usize,
        &mut total,
        &mut files,
        &mut large,
    );
    large.sort_by(|a, b| b.size_bytes.cmp(&a.size_bytes));
    large.truncate(250);
    return_json(
        &StorageScanResult {
            total_bytes: total,
            file_count: files,
            large_files: large,
        },
        out_len,
    )
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct PurgeResult {
    deleted_files: u64,
    freed_bytes: u64,
    skipped_locked: u64,
}

fn clean_dir_contents(dir: &Path, res: &mut PurgeResult) {
    let Ok(entries) = fs::read_dir(dir) else {
        return;
    };
    for ent in entries.flatten() {
        let p = ent.path();
        if let Ok(meta) = ent.metadata() {
            if meta.is_dir() {
                clean_dir_contents(&p, res);
                let _ = fs::remove_dir(&p);
            } else {
                let sz = meta.len();
                if fs::remove_file(&p).is_ok() {
                    res.deleted_files += 1;
                    res.freed_bytes += sz;
                } else {
                    res.skipped_locked += 1;
                }
            }
        }
    }
}

#[no_mangle]
pub unsafe extern "C" fn svll_purge_paths_json(
    paths_ptr: *const u8,
    paths_len: usize,
    out_len: *mut usize,
) -> *mut u8 {
    let Some(paths_raw) = utf8_from_raw(paths_ptr, paths_len) else {
        return std::ptr::null_mut();
    };
    let mut res = PurgeResult {
        deleted_files: 0,
        freed_bytes: 0,
        skipped_locked: 0,
    };
    for line in paths_raw.lines() {
        let p = Path::new(line.trim());
        if p.is_dir() {
            clean_dir_contents(p, &mut res);
        }
    }
    return_json(&res, out_len)
}

#[no_mangle]
pub unsafe extern "C" fn svll_sha256_file_utf8(
    path_ptr: *const u8,
    path_len: usize,
    out_len: *mut usize,
) -> *mut u8 {
    let Some(path_str) = utf8_from_raw(path_ptr, path_len) else {
        return std::ptr::null_mut();
    };
    match sha256_file_internal(Path::new(path_str.trim()), 512 * 1024 * 1024) {
        Some(hex) => alloc_return_bytes(hex.as_bytes(), out_len),
        None => std::ptr::null_mut(),
    }
}
