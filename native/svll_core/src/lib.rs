#![allow(non_snake_case)]

mod tools_engine;
pub use tools_engine::*;

use jpeg_encoder::{ColorType, Encoder, SamplingFactor};
use std::collections::HashMap;
use std::net::{SocketAddr, TcpStream, ToSocketAddrs};
use std::slice;
use std::sync::{Mutex, OnceLock};
use std::thread;
use std::time::Duration;
use windows::core::Interface;
use windows::Win32::Graphics::Direct3D::{D3D_DRIVER_TYPE_UNKNOWN, D3D_FEATURE_LEVEL_11_0};
use windows::Win32::Graphics::Direct3D11::{
    D3D11CreateDevice, ID3D11Device, ID3D11DeviceContext, ID3D11Texture2D, D3D11_CPU_ACCESS_READ,
    D3D11_CREATE_DEVICE_BGRA_SUPPORT, D3D11_MAPPED_SUBRESOURCE, D3D11_MAP_READ,
    D3D11_SDK_VERSION, D3D11_TEXTURE2D_DESC, D3D11_USAGE_STAGING,
};
use windows::Win32::Graphics::Dxgi::Common::DXGI_FORMAT_B8G8R8A8_UNORM;
use windows::Win32::Graphics::Dxgi::{
    CreateDXGIFactory1, IDXGIAdapter1, IDXGIFactory1, IDXGIOutput1, IDXGIOutputDuplication,
    DXGI_ERROR_ACCESS_LOST, DXGI_ERROR_WAIT_TIMEOUT, DXGI_OUTDUPL_FRAME_INFO,
};
use zune_jpeg::zune_core::colorspace::ColorSpace;
use zune_jpeg::zune_core::options::DecoderOptions;
use zune_jpeg::JpegDecoder;

const SVLL_CORE_VERSION: u32 = 0x0001_0604;

struct DxgiSession {
    monitor_index: i32,
    width: u32,
    height: u32,
    _device: ID3D11Device,
    context: ID3D11DeviceContext,
    duplication: IDXGIOutputDuplication,
    staging: ID3D11Texture2D,
    last_hash: u64,
    has_last_hash: bool,
    last_quality: u8,
    last_max_width: i32,
    row_scratch: Vec<u32>,
    sx_lut: Vec<usize>,
    last_lut_src_w: usize,
    last_lut_dst_w: usize,
    scale_buf: Vec<u8>,
    last_jpeg: Vec<u8>,
}

// SAFETY: Access is serialized behind a global Mutex, and D3D11 device/context/duplication
// are safe to move between threads when externally synchronized.
unsafe impl Send for DxgiSession {}

static DXGI_STATE: OnceLock<Mutex<Option<DxgiSession>>> = OnceLock::new();

fn dxgi_mutex() -> &'static Mutex<Option<DxgiSession>> {
    DXGI_STATE.get_or_init(|| Mutex::new(None))
}

fn create_dxgi_session(monitor_index: i32) -> Result<DxgiSession, ()> {
    unsafe {
        let factory: IDXGIFactory1 = CreateDXGIFactory1().map_err(|_| ())?;

        // Collect all active outputs across adapters so monitor_index matches display enumeration.
        let mut outputs: Vec<(IDXGIAdapter1, IDXGIOutput1, u32, u32)> = Vec::new();
        let mut adapter_idx = 0u32;
        while let Ok(adapter) = factory.EnumAdapters1(adapter_idx) {
            adapter_idx += 1;
            let mut out_idx = 0u32;
            while let Ok(output) = adapter.EnumOutputs(out_idx) {
                out_idx += 1;
                if let Ok(desc) = output.GetDesc() {
                    if desc.AttachedToDesktop.as_bool() {
                        let w = (desc.DesktopCoordinates.right - desc.DesktopCoordinates.left).max(0) as u32;
                        let h = (desc.DesktopCoordinates.bottom - desc.DesktopCoordinates.top).max(0) as u32;
                        if w > 0 && h > 0 {
                            if let Ok(out1) = output.cast::<IDXGIOutput1>() {
                                outputs.push((adapter.clone(), out1, w, h));
                            }
                        }
                    }
                }
            }
        }

        if outputs.is_empty() {
            return Err(());
        }

        let target_idx = if monitor_index < 0 || (monitor_index as usize) >= outputs.len() {
            0
        } else {
            monitor_index as usize
        };

        let (adapter, output1, width, height) = &outputs[target_idx];
        let mut device: Option<ID3D11Device> = None;
        let mut context: Option<ID3D11DeviceContext> = None;
        let feature_levels = [D3D_FEATURE_LEVEL_11_0];

        D3D11CreateDevice(
            adapter,
            D3D_DRIVER_TYPE_UNKNOWN,
            None,
            D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            Some(&feature_levels),
            D3D11_SDK_VERSION,
            Some(&mut device),
            None,
            Some(&mut context),
        )
        .map_err(|_| ())?;

        let device = device.ok_or(())?;
        let context = context.ok_or(())?;

        let duplication = output1.DuplicateOutput(&device).map_err(|_| ())?;

        let staging_desc = D3D11_TEXTURE2D_DESC {
            Width: *width,
            Height: *height,
            MipLevels: 1,
            ArraySize: 1,
            Format: DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc: windows::Win32::Graphics::Dxgi::Common::DXGI_SAMPLE_DESC {
                Count: 1,
                Quality: 0,
            },
            Usage: D3D11_USAGE_STAGING,
            BindFlags: 0,
            CPUAccessFlags: D3D11_CPU_ACCESS_READ.0 as u32,
            MiscFlags: 0,
        };

        let mut staging: Option<ID3D11Texture2D> = None;
        device
            .CreateTexture2D(&staging_desc, None, Some(&mut staging))
            .map_err(|_| ())?;
        let staging = staging.ok_or(())?;

        Ok(DxgiSession {
            monitor_index,
            width: *width,
            height: *height,
            _device: device,
            context,
            duplication,
            staging,
            last_hash: 0,
            has_last_hash: false,
            last_quality: 0,
            last_max_width: 0,
            row_scratch: vec![0u32; (*width as usize).max(1)],
            sx_lut: Vec::new(),
            last_lut_src_w: 0,
            last_lut_dst_w: 0,
            scale_buf: Vec::with_capacity((*width as usize) * (*height as usize) * 4),
            last_jpeg: Vec::new(),
        })
    }
}

#[inline]
fn compute_bgra_stride_hash(data: &[u8], row_pitch: usize, width: usize, height: usize) -> u64 {
    let mut hash: u64 = 14695981039346656037;
    let row_step = (height / 24).max(1);
    let col_step = (width / 16).max(1);

    let mut y = 0usize;
    while y < height {
        let row_start = y * row_pitch;
        let mut x = 0usize;
        while x < width {
            let idx = row_start + x * 4;
            if idx + 3 < data.len() {
                let px = u32::from_le_bytes([data[idx], data[idx + 1], data[idx + 2], 0]);
                hash ^= px as u64;
                hash = hash.wrapping_mul(1099511628211);
            }
            x += col_step;
        }
        y += row_step;
    }
    hash
}

fn prepare_tight_bgra(
    session: &mut DxgiSession,
    data: &[u8],
    row_pitch: usize,
    src_w: usize,
    src_h: usize,
    dst_w: usize,
    dst_h: usize,
) {
    let needed = dst_w * dst_h * 4;
    if session.scale_buf.len() != needed {
        session.scale_buf.resize(needed, 0);
    }
    if session.row_scratch.len() < src_w {
        session.row_scratch.resize(src_w, 0);
    }

    if dst_w == src_w && dst_h == src_h {
        let copy_bytes = src_w * 4;
        unsafe {
            let src_ptr = data.as_ptr();
            let dst_ptr = session.scale_buf.as_mut_ptr();
            for y in 0..src_h {
                std::ptr::copy_nonoverlapping(
                    src_ptr.add(y * row_pitch),
                    dst_ptr.add(y * copy_bytes),
                    copy_bytes,
                );
            }
        }
        return;
    }

    if session.last_lut_src_w != src_w || session.last_lut_dst_w != dst_w || session.sx_lut.len() != dst_w {
        session.sx_lut.clear();
        session.sx_lut.reserve(dst_w);
        for dx in 0..dst_w {
            session.sx_lut.push((dx * src_w) / dst_w);
        }
        session.last_lut_src_w = src_w;
        session.last_lut_dst_w = dst_w;
    }

    let row_words = session.row_scratch.as_mut_ptr();
    let dst_words = session.scale_buf.as_mut_ptr() as *mut u32;
    let sx_ptr = session.sx_lut.as_ptr();
    let copy_bytes = src_w * 4;

    unsafe {
        let src_ptr = data.as_ptr();
        for dy in 0..dst_h {
            let sy = (dy * src_h) / dst_h;
            // Linear copy out of uncached WC GPU memory into L1-cached row_scratch first!
            std::ptr::copy_nonoverlapping(
                src_ptr.add(sy * row_pitch),
                row_words as *mut u8,
                copy_bytes,
            );
            let dst_row = dst_words.add(dy * dst_w);
            for dx in 0..dst_w {
                *dst_row.add(dx) = *row_words.add(*sx_ptr.add(dx));
            }
        }
    }
}

fn alloc_return_bytes(bytes: &[u8], out_len: *mut usize) -> *mut u8 {
    let mut boxed = bytes.to_vec().into_boxed_slice();
    let len = boxed.len();
    let ptr = boxed.as_mut_ptr();
    std::mem::forget(boxed);
    unsafe {
        if !out_len.is_null() {
            *out_len = len;
        }
    }
    ptr
}

#[no_mangle]
pub extern "C" fn svll_core_version() -> u32 {
    SVLL_CORE_VERSION
}

#[no_mangle]
pub unsafe extern "C" fn svll_free_buffer(ptr: *mut u8, len: usize) {
    if !ptr.is_null() && len > 0 {
        let _ = Vec::from_raw_parts(ptr, len, len);
    }
}

/// Captures the specified display via DXGI Desktop Duplication and encodes to JPEG.
/// Returns a Rust-allocated buffer (free with `svll_free_buffer`), or null on DXGI failure/unchanged.
/// Check `*out_unchanged == 1` when null is returned to distinguish an unchanged frame from an error.
#[no_mangle]
pub unsafe extern "C" fn svll_capture_dxgi_jpeg(
    monitor_index: i32,
    max_width: i32,
    quality: u8,
    force_encode: i32,
    out_src_w: *mut i32,
    out_src_h: *mut i32,
    out_unchanged: *mut i32,
    out_len: *mut usize,
) -> *mut u8 {
    if !out_unchanged.is_null() {
        *out_unchanged = 0;
    }
    if !out_len.is_null() {
        *out_len = 0;
    }

    let mut guard = match dxgi_mutex().lock() {
        Ok(g) => g,
        Err(poisoned) => poisoned.into_inner(),
    };

    let needs_recreate = match guard.as_ref() {
        Some(s) => s.monitor_index != monitor_index,
        None => true,
    };

    if needs_recreate {
        *guard = None;
        match create_dxgi_session(monitor_index) {
            Ok(s) => *guard = Some(s),
            Err(_) => return std::ptr::null_mut(),
        }
    }

    let session = match guard.as_mut() {
        Some(s) => s,
        None => return std::ptr::null_mut(),
    };

    if !out_src_w.is_null() {
        *out_src_w = session.width as i32;
    }
    if !out_src_h.is_null() {
        *out_src_h = session.height as i32;
    }

    let mut frame_info = DXGI_OUTDUPL_FRAME_INFO::default();
    let mut resource = None;
    let wait_ms = if session.has_last_hash { 0 } else { 25 };
    let acquire_res = session.duplication.AcquireNextFrame(wait_ms, &mut frame_info, &mut resource);

    let settings_match = session.has_last_hash
        && session.last_quality == quality
        && session.last_max_width == max_width;

    if let Err(err) = acquire_res {
        if err.code() == DXGI_ERROR_WAIT_TIMEOUT {
            if session.has_last_hash {
                if force_encode == 0 {
                    if !out_unchanged.is_null() {
                        *out_unchanged = 1;
                    }
                    return std::ptr::null_mut();
                }
                if settings_match && !session.last_jpeg.is_empty() {
                    return alloc_return_bytes(&session.last_jpeg, out_len);
                }
            } else {
                // First DXGI frame wasn't ready yet; fall back cleanly without sending black pixels
                return std::ptr::null_mut();
            }
        } else {
            if err.code() == DXGI_ERROR_ACCESS_LOST {
                *guard = None;
            }
            return std::ptr::null_mut();
        }
    } else if let Some(res) = resource {
        let no_pixel_updates = frame_info.AccumulatedFrames == 0 && frame_info.TotalMetadataBufferSize == 0;
        if no_pixel_updates && session.has_last_hash {
            let _ = session.duplication.ReleaseFrame();
            if force_encode == 0 {
                if !out_unchanged.is_null() {
                    *out_unchanged = 1;
                }
                return std::ptr::null_mut();
            }
            if settings_match && !session.last_jpeg.is_empty() {
                return alloc_return_bytes(&session.last_jpeg, out_len);
            }
        }

        // Guard against blank frame right after DuplicateOutput creation before DWM presents
        if no_pixel_updates && !session.has_last_hash && frame_info.LastPresentTime == 0 {
            let _ = session.duplication.ReleaseFrame();
            return std::ptr::null_mut();
        }

        let tex_res: Result<ID3D11Texture2D, _> = res.cast();
        if let Ok(tex) = tex_res {
            session.context.CopyResource(&session.staging, &tex);
        }
        let _ = session.duplication.ReleaseFrame();
    }

    let mut mapped = D3D11_MAPPED_SUBRESOURCE::default();
    if session
        .context
        .Map(&session.staging, 0, D3D11_MAP_READ, 0, Some(&mut mapped))
        .is_err()
    {
        return std::ptr::null_mut();
    }

    let src_w = session.width as usize;
    let src_h = session.height as usize;
    let row_pitch = mapped.RowPitch as usize;
    let total_mapped = row_pitch.saturating_mul(src_h);
    let data = slice::from_raw_parts(mapped.pData as *const u8, total_mapped);

    let hash = compute_bgra_stride_hash(data, row_pitch, src_w, src_h);
    if force_encode == 0 && settings_match && hash == session.last_hash {
        session.context.Unmap(&session.staging, 0);
        if !out_unchanged.is_null() {
            *out_unchanged = 1;
        }
        return std::ptr::null_mut();
    }
    if force_encode != 0 && settings_match && hash == session.last_hash && !session.last_jpeg.is_empty() {
        session.context.Unmap(&session.staging, 0);
        return alloc_return_bytes(&session.last_jpeg, out_len);
    }

    let (dst_w, dst_h) = if max_width > 0 && (src_w as i32) > max_width {
        let ratio = (max_width as f64) / (src_w as f64);
        let dw = max_width as usize;
        let dh = (((src_h as f64) * ratio).round() as usize).max(1);
        (dw, dh)
    } else {
        (src_w, src_h)
    };

    prepare_tight_bgra(session, data, row_pitch, src_w, src_h, dst_w, dst_h);
    session.context.Unmap(&session.staging, 0);

    // Match GDI+ bitrate (~60-80 KB < 85 KB LOH) while preserving sharp text edges
    let q = ((quality as i32) - 8).clamp(15, 90) as u8;
    let mut jpeg_buf: Vec<u8> = Vec::with_capacity((dst_w * dst_h) / 10);
    let mut encoder = Encoder::new(&mut jpeg_buf, q);
    encoder.set_sampling_factor(SamplingFactor::F_2_2);
    encoder.set_optimized_huffman_tables(false);
    if encoder
        .encode(&session.scale_buf, dst_w as u16, dst_h as u16, ColorType::Bgra)
        .is_err()
    {
        return std::ptr::null_mut();
    }

    session.last_hash = hash;
    session.has_last_hash = true;
    session.last_quality = quality;
    session.last_max_width = max_width;

    let ptr = alloc_return_bytes(&jpeg_buf, out_len);
    session.last_jpeg = jpeg_buf;
    ptr
}

/// Decodes a JPEG byte buffer directly into a caller-provided BGRA32 pixel buffer (e.g. WPF WriteableBitmap.BackBuffer).
/// Return codes:
///  0 = success
///  2 = buffer too small (inspect *out_required_bytes, resize WriteableBitmap, and retry)
/// -1 = invalid arguments or decode failure
#[no_mangle]
pub unsafe extern "C" fn svll_decode_jpeg_bgra(
    jpeg_ptr: *const u8,
    jpeg_len: usize,
    out_w: *mut i32,
    out_h: *mut i32,
    bgra_out: *mut u8,
    bgra_cap: usize,
    out_required_bytes: *mut usize,
) -> i32 {
    if jpeg_ptr.is_null() || jpeg_len == 0 {
        return -1;
    }

    let jpeg_slice = slice::from_raw_parts(jpeg_ptr, jpeg_len);
    let options = DecoderOptions::default().jpeg_set_out_colorspace(ColorSpace::BGRA);
    let mut decoder = JpegDecoder::new_with_options(jpeg_slice, options);

    if decoder.decode_headers().is_err() {
        return -1;
    }

    let Some((w, h)) = decoder.dimensions() else {
        return -1;
    };

    if !out_w.is_null() {
        *out_w = w as i32;
    }
    if !out_h.is_null() {
        *out_h = h as i32;
    }

    let required = w.saturating_mul(h).saturating_mul(4);
    if !out_required_bytes.is_null() {
        *out_required_bytes = required;
    }

    if bgra_out.is_null() || bgra_cap < required {
        return 2;
    }

    let out_slice = slice::from_raw_parts_mut(bgra_out, required);
    match decoder.decode_into(out_slice) {
        Ok(_) => 0,
        Err(_) => -1,
    }
}

/// Probes multiple "host:port" endpoints concurrently using native OS sockets.
/// Input: UTF-8 newline-separated "host:port" list.
/// Output: UTF-8 "0" or "1" byte per entry in `out_results` (1 byte per line).
/// Returns number of entries written, or -1 on error.
#[no_mangle]
pub unsafe extern "C" fn svll_probe_tcp_batch(
    hosts_ptr: *const u8,
    hosts_len: usize,
    timeout_ms: u32,
    out_results: *mut u8,
    out_cap: usize,
) -> i32 {
    if hosts_ptr.is_null() || hosts_len == 0 || out_results.is_null() || out_cap == 0 {
        return -1;
    }

    let raw = slice::from_raw_parts(hosts_ptr, hosts_len);
    let Ok(text) = std::str::from_utf8(raw) else {
        return -1;
    };

    let targets: Vec<String> = text
        .lines()
        .map(|l| l.trim().to_string())
        .filter(|l| !l.is_empty())
        .take(out_cap)
        .collect();

    if targets.is_empty() {
        return 0;
    }

    let timeout = Duration::from_millis(timeout_ms.clamp(100, 10_000) as u64);
    let count = targets.len();
    let results_map: Mutex<HashMap<usize, u8>> = Mutex::new(HashMap::with_capacity(count));

    thread::scope(|s| {
        for (idx, target) in targets.iter().enumerate() {
            let map_ref = &results_map;
            s.spawn(move || {
                let reachable = probe_single_target(target, timeout);
                if let Ok(mut m) = map_ref.lock() {
                    m.insert(idx, if reachable { 1 } else { 0 });
                }
            });
        }
    });

    let out_slice = slice::from_raw_parts_mut(out_results, count);
    if let Ok(m) = results_map.lock() {
        for (i, slot) in out_slice.iter_mut().enumerate() {
            *slot = *m.get(&i).unwrap_or(&0);
        }
    }

    count as i32
}

fn probe_single_target(target: &str, timeout: Duration) -> bool {
    if let Ok(addr) = target.parse::<SocketAddr>() {
        return TcpStream::connect_timeout(&addr, timeout).is_ok();
    }
    if let Ok(addrs) = target.to_socket_addrs() {
        for addr in addrs {
            if TcpStream::connect_timeout(&addr, timeout).is_ok() {
                return true;
            }
        }
    }
    false
}
