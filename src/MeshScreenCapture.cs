using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SVLL_IT_Workstation;

public readonly record struct CapturedFrameResult(byte[]? JpegBytes, int SourceWidth, int SourceHeight, bool Unchanged);
public readonly record struct NeonMonitorInfo(int Index, string DeviceName, int Left, int Top, int Width, int Height, bool IsPrimary);

public static class MeshScreenCapture
{
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hObject, int nXDest, int nYDest, int nWidth, int nHeight, IntPtr hObjSource, int nXSrc, int nYSrc, int dwRop);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    private delegate bool MonitorEnumDelegate(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumDelegate lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    private const int SRCCOPY = 0x00CC0020;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;
    private const uint MONITORINFOF_PRIMARY = 1;

    private static readonly ImageCodecInfo? _jpegEncoder = FindJpegEncoder();
    private static readonly object _captureLock = new();

    // Reusable GDI capture buffers to eliminate per-frame Large Object Heap (LOH) allocations
    private static Bitmap? _captureBmp;
    private static Graphics? _captureGfx;
    private static int _captureW;
    private static int _captureH;

    private static Bitmap? _scaledBmp;
    private static Graphics? _scaledGfx;
    private static int _scaledW;
    private static int _scaledH;

    private static MemoryStream? _jpegStream;
    private static ulong _lastFrameHash;
    private static bool _hasLastFrameHash;
    private static long _lastEncodedQuality = -1;
    private static int _lastEncodedOutW = -1;
    private static int _lastMonitorIndex = 0;
    private static DateTime _lastEncodedUtc = DateTime.MinValue;

    public static int ScreenWidth => Math.Max(1024, GetSystemMetrics(SM_CXSCREEN));
    public static int ScreenHeight => Math.Max(768, GetSystemMetrics(SM_CYSCREEN));

    /// <summary>
    /// Enumerates connected displays with primary monitor first for consistent viewer indexing.
    /// </summary>
    public static List<NeonMonitorInfo> GetMonitors()
    {
        var raw = new List<NeonMonitorInfo>();
        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref RECT _, IntPtr _) =>
            {
                var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    int w = Math.Max(1, mi.rcMonitor.Right - mi.rcMonitor.Left);
                    int h = Math.Max(1, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
                    bool primary = (mi.dwFlags & MONITORINFOF_PRIMARY) != 0;
                    string dev = string.IsNullOrWhiteSpace(mi.szDevice) ? $"DISPLAY{raw.Count + 1}" : mi.szDevice;
                    raw.Add(new NeonMonitorInfo(raw.Count, dev, mi.rcMonitor.Left, mi.rcMonitor.Top, w, h, primary));
                }
                return true;
            }, IntPtr.Zero);
        }
        catch { }

        if (raw.Count == 0)
        {
            raw.Add(new NeonMonitorInfo(0, "Primary Display", 0, 0, ScreenWidth, ScreenHeight, true));
            return raw;
        }

        // Order primary monitor at index 0, remaining monitors by Left coordinate
        var ordered = new List<NeonMonitorInfo>(raw.Count);
        raw.Sort((a, b) =>
        {
            if (a.IsPrimary != b.IsPrimary) return a.IsPrimary ? -1 : 1;
            int cmp = a.Left.CompareTo(b.Left);
            return cmp != 0 ? cmp : a.Top.CompareTo(b.Top);
        });
        for (int i = 0; i < raw.Count; i++)
        {
            var m = raw[i];
            ordered.Add(m with { Index = i });
        }
        return ordered;
    }

    /// <summary>
    /// Resolves capture bounds for monitorIndex (-1 = Virtual All Monitors, 0..N-1 = specific display).
    /// </summary>
    public static (int Left, int Top, int Width, int Height) GetMonitorCaptureBounds(int monitorIndex = 0)
    {
        if (monitorIndex == -1)
        {
            int vw = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int vh = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            if (vw > 0 && vh > 0)
            {
                return (GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN), vw, vh);
            }
        }

        var monitors = GetMonitors();
        if (monitorIndex >= 0 && monitorIndex < monitors.Count)
        {
            var m = monitors[monitorIndex];
            return (m.Left, m.Top, m.Width, m.Height);
        }

        var first = monitors[0];
        return (first.Left, first.Top, first.Width, first.Height);
    }

    public static byte[] CaptureDesktopJpeg(long quality = 60, int maxTargetWidth = 1920, int monitorIndex = 0)
    {
        var result = CaptureDesktopFrameIfChanged(quality, maxTargetWidth, forceEncode: true, monitorIndex: monitorIndex);
        return result.JpegBytes ?? Array.Empty<byte>();
    }

    /// <summary>
    /// Captures the target display (or all monitors when monitorIndex == -1) using reusable GDI buffers
    /// and skips JPEG encoding when sampled scanlines and cursor coordinates are unchanged.
    /// </summary>
    public static CapturedFrameResult CaptureDesktopFrameIfChanged(long quality = 50, int maxTargetWidth = 1366, bool forceEncode = false, int monitorIndex = 0)
    {
        var bounds = GetMonitorCaptureBounds(monitorIndex);
        int left = bounds.Left;
        int top = bounds.Top;
        int w = Math.Max(64, bounds.Width);
        int h = Math.Max(64, bounds.Height);

        int outW = w;
        int outH = h;
        if (w > maxTargetWidth && maxTargetWidth > 640)
        {
            double scale = (double)maxTargetWidth / w;
            outW = maxTargetWidth;
            outH = Math.Max(1, (int)(h * scale));
        }

        long clampedQuality = Math.Clamp(quality, 15, 95);

        // Fast Path: Native Rust DXGI Desktop Duplication + SIMD JPEG encoder (0.02ms idle, 1-20ms active)
        if (monitorIndex >= 0)
        {
            bool keepAliveDue = (DateTime.UtcNow - _lastEncodedUtc).TotalMilliseconds >= 2500;
            if (SvllNativeCore.TryCaptureDxgiJpeg(
                monitorIndex,
                maxTargetWidth,
                clampedQuality,
                forceEncode || keepAliveDue,
                out var dxgiResult))
            {
                if (!dxgiResult.Unchanged)
                {
                    _lastEncodedUtc = DateTime.UtcNow;
                }
                return dxgiResult;
            }
        }

        lock (_captureLock)
        {
            try
            {
                EnsureCaptureSurface(w, h);
                var bmp = _captureBmp!;
                var g = _captureGfx!;

                g.CopyFromScreen(left, top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);

                int curX = -1, curY = -1;
                if (GetCursorPos(out POINT pt) &&
                    pt.X >= left && pt.X < left + w &&
                    pt.Y >= top && pt.Y < top + h)
                {
                    curX = pt.X - left;
                    curY = pt.Y - top;
                    using var cursorBrush = new SolidBrush(Color.FromArgb(220, 239, 68, 68));
                    using var cursorPen = new Pen(Color.White, 2);
                    g.FillEllipse(cursorBrush, curX - 5, curY - 5, 12, 12);
                    g.DrawEllipse(cursorPen, curX - 5, curY - 5, 12, 12);
                }

                ulong hash = ComputeBitmapSampleHash(bmp, curX, curY);
                bool settingsChanged = clampedQuality != _lastEncodedQuality || outW != _lastEncodedOutW || monitorIndex != _lastMonitorIndex;
                bool keepAliveExpired = (DateTime.UtcNow - _lastEncodedUtc).TotalMilliseconds >= 1500;

                if (!forceEncode && !settingsChanged && _hasLastFrameHash && hash == _lastFrameHash && !keepAliveExpired)
                {
                    return new CapturedFrameResult(null, w, h, true);
                }

                byte[] encoded = (outW != w || outH != h)
                    ? EncodeScaledJpegLocked(bmp, outW, outH, clampedQuality)
                    : EncodeJpegLocked(bmp, clampedQuality);

                _lastFrameHash = hash;
                _hasLastFrameHash = true;
                _lastEncodedQuality = clampedQuality;
                _lastEncodedOutW = outW;
                _lastMonitorIndex = monitorIndex;
                _lastEncodedUtc = DateTime.UtcNow;

                return new CapturedFrameResult(encoded, w, h, false);
            }
            catch { }

            // Fallback: BitBlt from Desktop DC
            try
            {
                IntPtr hDesktop = GetDesktopWindow();
                IntPtr hdcSrc = GetWindowDC(hDesktop);
                if (hdcSrc != IntPtr.Zero)
                {
                    try
                    {
                        EnsureCaptureSurface(w, h);
                        var bmp = _captureBmp!;
                        var g = _captureGfx!;
                        IntPtr hdcDest = g.GetHdc();
                        try
                        {
                            BitBlt(hdcDest, 0, 0, w, h, hdcSrc, 0, 0, SRCCOPY);
                        }
                        finally
                        {
                            g.ReleaseHdc(hdcDest);
                        }

                        byte[] encoded = (outW != w || outH != h)
                            ? EncodeScaledJpegLocked(bmp, outW, outH, clampedQuality)
                            : EncodeJpegLocked(bmp, clampedQuality);

                        _lastEncodedUtc = DateTime.UtcNow;
                        return new CapturedFrameResult(encoded, w, h, false);
                    }
                    finally
                    {
                        ReleaseDC(hDesktop, hdcSrc);
                    }
                }
            }
            catch { }

            // Diagnostic frame if locked, session 0, or headless display
            byte[] diag = GenerateDiagnosticDesktopFrame(outW, outH, clampedQuality);
            _lastEncodedUtc = DateTime.UtcNow;
            return new CapturedFrameResult(diag, outW, outH, false);
        }
    }

    public static void ResetFrameCache()
    {
        lock (_captureLock)
        {
            _hasLastFrameHash = false;
            _lastFrameHash = 0;
            _lastEncodedUtc = DateTime.MinValue;
        }
    }

    public static void ReleaseBuffers()
    {
        lock (_captureLock)
        {
            try { _captureGfx?.Dispose(); } catch { }
            try { _captureBmp?.Dispose(); } catch { }
            try { _scaledGfx?.Dispose(); } catch { }
            try { _scaledBmp?.Dispose(); } catch { }
            try { _jpegStream?.Dispose(); } catch { }

            _captureGfx = null;
            _captureBmp = null;
            _scaledGfx = null;
            _scaledBmp = null;
            _jpegStream = null;
            _captureW = 0;
            _captureH = 0;
            _scaledW = 0;
            _scaledH = 0;
            _hasLastFrameHash = false;
        }
    }

    private static void EnsureCaptureSurface(int w, int h)
    {
        if (_captureBmp != null && _captureW == w && _captureH == h)
            return;

        try { _captureGfx?.Dispose(); } catch { }
        try { _captureBmp?.Dispose(); } catch { }

        _captureBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        _captureGfx = Graphics.FromImage(_captureBmp);
        _captureW = w;
        _captureH = h;
        _hasLastFrameHash = false;
    }

    private static void EnsureScaledSurface(int outW, int outH)
    {
        if (_scaledBmp != null && _scaledW == outW && _scaledH == outH)
            return;

        try { _scaledGfx?.Dispose(); } catch { }
        try { _scaledBmp?.Dispose(); } catch { }

        _scaledBmp = new Bitmap(outW, outH, PixelFormat.Format24bppRgb);
        _scaledGfx = Graphics.FromImage(_scaledBmp);
        _scaledGfx.CompositingMode = CompositingMode.SourceCopy;
        _scaledGfx.CompositingQuality = CompositingQuality.HighSpeed;
        _scaledGfx.InterpolationMode = InterpolationMode.Bilinear;
        _scaledGfx.SmoothingMode = SmoothingMode.HighSpeed;
        _scaledGfx.PixelOffsetMode = PixelOffsetMode.HighSpeed;
        _scaledW = outW;
        _scaledH = outH;
    }

    private static byte[] EncodeScaledJpegLocked(Bitmap source, int outW, int outH, long quality)
    {
        EnsureScaledSurface(outW, outH);
        _scaledGfx!.DrawImage(source, 0, 0, outW, outH);
        return EncodeJpegLocked(_scaledBmp!, quality);
    }

    internal static ulong ComputeBitmapSampleHash(Bitmap bmp, int cursorX, int cursorY)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        BitmapData? data = null;
        try
        {
            data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            return ComputeStrideSampleHash(data.Scan0, data.Stride, w * 3, h, cursorX, cursorY);
        }
        finally
        {
            if (data != null)
            {
                try { bmp.UnlockBits(data); } catch { }
            }
        }
    }

    /// <summary>
    /// Samples 24 evenly spaced scanlines x 16 horizontal 64-bit chunks with zero heap allocation
    /// to detect whether desktop pixels or cursor changed.
    /// </summary>
    internal static ulong ComputeStrideSampleHash(IntPtr scan0, int stride, int rowBytes, int height, int cursorX, int cursorY)
    {
        const ulong fnvOffset = 14695981039346656037UL;
        const ulong fnvPrime = 1099511628211UL;

        ulong hash = fnvOffset;
        hash = (hash ^ unchecked((ulong)(uint)cursorX)) * fnvPrime;
        hash = (hash ^ unchecked((ulong)(uint)cursorY)) * fnvPrime;

        if (scan0 == IntPtr.Zero || stride == 0 || rowBytes < 8 || Math.Abs(stride) < rowBytes || height <= 0)
            return hash;

        int rowStep = Math.Max(1, height / 24);
        int maxByteOffset = Math.Max(0, rowBytes - 8);
        int colStep = Math.Max(8, maxByteOffset / 16);

        for (int y = 0; y < height; y += rowStep)
        {
            int rowBase = y * stride;
            for (int x = 0; x <= maxByteOffset; x += colStep)
            {
                ulong sample = unchecked((ulong)Marshal.ReadInt64(scan0, rowBase + x));
                hash = (hash ^ sample) * fnvPrime;
            }
        }

        return hash;
    }

    private static byte[] GenerateDiagnosticDesktopFrame(int w, int h, long quality)
    {
        using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var bgBrush = new LinearGradientBrush(new Point(0, 0), new Point(w, h), Color.FromArgb(15, 23, 42), Color.FromArgb(30, 41, 59));
        g.FillRectangle(bgBrush, 0, 0, w, h);

        int cardW = Math.Min(680, w - 40);
        int cardH = 280;
        int cardX = (w - cardW) / 2;
        int cardY = (h - cardH) / 2;

        using var cardBrush = new SolidBrush(Color.FromArgb(220, 15, 23, 42));
        using var cardPen = new Pen(Color.FromArgb(37, 99, 235), 2);
        g.FillRectangle(cardBrush, cardX, cardY, cardW, cardH);
        g.DrawRectangle(cardPen, cardX, cardY, cardW, cardH);

        using var fontTitle = new Font("Segoe UI", 18, FontStyle.Bold);
        using var fontSub = new Font("Segoe UI", 11, FontStyle.Regular);
        using var fontMono = new Font("Consolas", 11, FontStyle.Regular);
        using var brushWhite = new SolidBrush(Color.White);
        using var brushBlue = new SolidBrush(Color.FromArgb(96, 165, 250));
        using var brushGreen = new SolidBrush(Color.FromArgb(52, 211, 153));

        g.DrawString($"🖥️ SVLL NEON Agent: {Environment.MachineName}", fontTitle, brushWhite, cardX + 24, cardY + 24);
        g.DrawString("NEON Remote Desktop Session Active", fontSub, brushBlue, cardX + 24, cardY + 60);

        g.DrawString($"• User: {Environment.UserName} | OS: {Environment.OSVersion}", fontMono, brushWhite, cardX + 24, cardY + 100);
        g.DrawString($"• Resolution: {w}x{h} | Quality: {quality}%", fontMono, brushWhite, cardX + 24, cardY + 125);
        g.DrawString("• Screen buffer waiting for interactive desktop unlock or wake event.", fontMono, brushGreen, cardX + 24, cardY + 150);
        g.DrawString($"• Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}", fontMono, brushWhite, cardX + 24, cardY + 185);

        return EncodeJpegLocked(bmp, quality);
    }

    private static byte[] EncodeJpegLocked(Bitmap bmp, long quality)
    {
        _jpegStream ??= new MemoryStream(131072);
        _jpegStream.Position = 0;
        _jpegStream.SetLength(0);

        if (_jpegEncoder != null)
        {
            using var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, quality);
            bmp.Save(_jpegStream, _jpegEncoder, encoderParams);
        }
        else
        {
            bmp.Save(_jpegStream, ImageFormat.Jpeg);
        }
        return _jpegStream.ToArray();
    }

    private static ImageCodecInfo? FindJpegEncoder()
    {
        foreach (var codec in ImageCodecInfo.GetImageDecoders())
        {
            if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
        }
        return null;
    }
}
