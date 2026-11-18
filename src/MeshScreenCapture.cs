using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SVLL_IT_Workstation;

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

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    private const int SRCCOPY = 0x00CC0020;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;

    public static int ScreenWidth => Math.Max(1024, GetSystemMetrics(SM_CXSCREEN));
    public static int ScreenHeight => Math.Max(768, GetSystemMetrics(SM_CYSCREEN));

    public static byte[] CaptureDesktopJpeg(long quality = 60, int maxTargetWidth = 1920)
    {
        int w = ScreenWidth;
        int h = ScreenHeight;

        // Scale down if larger than target resolution to save bandwidth & CPU
        int outW = w;
        int outH = h;
        if (w > maxTargetWidth && maxTargetWidth > 640)
        {
            double scale = (double)maxTargetWidth / w;
            outW = maxTargetWidth;
            outH = (int)(h * scale);
        }

        try
        {
            using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(0, 0, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);

                // Draw mouse cursor on the captured frame so Admin sees where User mouse is
                if (GetCursorPos(out POINT pt))
                {
                    using var cursorBrush = new SolidBrush(Color.FromArgb(220, 239, 68, 68));
                    using var cursorPen = new Pen(Color.White, 2);
                    g.FillEllipse(cursorBrush, pt.X - 5, pt.Y - 5, 12, 12);
                    g.DrawEllipse(cursorPen, pt.X - 5, pt.Y - 5, 12, 12);
                }
            }

            if (outW != w || outH != h)
            {
                using var scaledBmp = new Bitmap(bmp, new Size(outW, outH));
                return EncodeJpeg(scaledBmp, quality);
            }
            return EncodeJpeg(bmp, quality);
        }
        catch { }

        // Fallback: BitBlt from Desktop DC
        try
        {
            IntPtr hDesktop = GetDesktopWindow();
            IntPtr hdcSrc = GetWindowDC(hDesktop);
            if (hdcSrc != IntPtr.Zero)
            {
                using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdcDest = g.GetHdc();
                    BitBlt(hdcDest, 0, 0, w, h, hdcSrc, 0, 0, SRCCOPY);
                    g.ReleaseHdc(hdcDest);
                }
                ReleaseDC(hDesktop, hdcSrc);

                if (outW != w || outH != h)
                {
                    using var scaledBmp = new Bitmap(bmp, new Size(outW, outH));
                    return EncodeJpeg(scaledBmp, quality);
                }
                return EncodeJpeg(bmp, quality);
            }
        }
        catch { }

        // Diagnostic frame if locked, session 0, or headless display
        return GenerateDiagnosticDesktopFrame(outW, outH, quality);
    }

    private static bool IsBitmapBlank(Bitmap bmp)
    {
        int stepX = Math.Max(1, bmp.Width / 8);
        int stepY = Math.Max(1, bmp.Height / 8);
        for (int x = 20; x < bmp.Width - 20; x += stepX)
        {
            for (int y = 20; y < bmp.Height - 20; y += stepY)
            {
                var p = bmp.GetPixel(x, y);
                if (p.R > 10 || p.G > 10 || p.B > 10) return false;
            }
        }
        return true;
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

        g.DrawString($"🖥️ SVLL Workstation: {Environment.MachineName}", fontTitle, brushWhite, cardX + 24, cardY + 24);
        g.DrawString("Inbuilt AegisMesh Remote Desktop Session Active", fontSub, brushBlue, cardX + 24, cardY + 60);

        g.DrawString($"• User: {Environment.UserName} | OS: {Environment.OSVersion}", fontMono, brushWhite, cardX + 24, cardY + 100);
        g.DrawString($"• Resolution: {w}x{h} | Quality: {quality}%", fontMono, brushWhite, cardX + 24, cardY + 125);
        g.DrawString("• Screen buffer waiting for interactive desktop unlock or wake event.", fontMono, brushGreen, cardX + 24, cardY + 150);
        g.DrawString($"• Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}", fontMono, brushWhite, cardX + 24, cardY + 185);

        return EncodeJpeg(bmp, quality);
    }

    private static byte[] EncodeJpeg(Bitmap bmp, long quality)
    {
        using var ms = new MemoryStream();
        var encoder = GetEncoder(ImageFormat.Jpeg);
        if (encoder != null)
        {
            using var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, quality);
            bmp.Save(ms, encoder, encoderParams);
        }
        else
        {
            bmp.Save(ms, ImageFormat.Jpeg);
        }
        return ms.ToArray();
    }

    private static ImageCodecInfo? GetEncoder(ImageFormat format)
    {
        var codecs = ImageCodecInfo.GetImageDecoders();
        foreach (var codec in codecs)
        {
            if (codec.FormatID == format.Guid) return codec;
        }
        return null;
    }
}
