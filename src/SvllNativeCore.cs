using System;
using System.Runtime.InteropServices;
using System.Text;

namespace SVLL_IT_Workstation;

internal static unsafe class SvllNativeCore
{
    private const string DllName = "svll_core.dll";
    private static volatile bool _nativeUnavailable = false;

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint svll_core_version();

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern void svll_free_buffer(IntPtr ptr, nuint len);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr svll_capture_dxgi_jpeg(
        int monitorIndex,
        int maxWidth,
        byte quality,
        int forceEncode,
        out int outSrcW,
        out int outSrcH,
        out int outUnchanged,
        out nuint outLen);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern int svll_decode_jpeg_bgra(
        byte* jpegPtr,
        nuint jpegLen,
        out int outW,
        out int outH,
        byte* bgraOut,
        nuint bgraCap,
        out nuint outRequiredBytes);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern int svll_probe_tcp_batch(
        byte* hostsPtr,
        nuint hostsLen,
        uint timeoutMs,
        byte* outResults,
        nuint outCap);

    public static bool IsAvailable
    {
        get
        {
            if (_nativeUnavailable) return false;
            try
            {
                return svll_core_version() >= 0x0001_0602;
            }
            catch (DllNotFoundException)
            {
                _nativeUnavailable = true;
                return false;
            }
            catch (BadImageFormatException)
            {
                _nativeUnavailable = true;
                return false;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool TryCaptureDxgiJpeg(
        int monitorIndex,
        int maxTargetWidth,
        long quality,
        bool forceEncode,
        out CapturedFrameResult result)
    {
        result = default;
        if (_nativeUnavailable || monitorIndex < 0)
        {
            return false;
        }

        try
        {
            byte q = (byte)Math.Clamp(quality, 15, 95);
            IntPtr ptr = svll_capture_dxgi_jpeg(
                monitorIndex,
                maxTargetWidth,
                q,
                forceEncode ? 1 : 0,
                out int srcW,
                out int srcH,
                out int unchanged,
                out nuint len);

            if (unchanged == 1)
            {
                result = new CapturedFrameResult(null, srcW, srcH, Unchanged: true);
                return true;
            }

            if (ptr == IntPtr.Zero || len == 0)
            {
                return false;
            }

            try
            {
                int byteCount = checked((int)len);
                byte[] jpeg = new byte[byteCount];
                Marshal.Copy(ptr, jpeg, 0, byteCount);
                result = new CapturedFrameResult(jpeg, srcW, srcH, Unchanged: false);
                return true;
            }
            finally
            {
                svll_free_buffer(ptr, len);
            }
        }
        catch (DllNotFoundException)
        {
            _nativeUnavailable = true;
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            _nativeUnavailable = true;
            return false;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryDecodeJpegToBgra(
        byte[] jpegBytes,
        ref byte[]? reusableBgraBuffer,
        out int width,
        out int height,
        out int requiredBytes)
    {
        width = 0;
        height = 0;
        requiredBytes = 0;
        if (_nativeUnavailable || jpegBytes == null || jpegBytes.Length == 0)
        {
            return false;
        }

        try
        {
            fixed (byte* pJpeg = jpegBytes)
            {
                int status;
                if (reusableBgraBuffer != null && reusableBgraBuffer.Length > 0)
                {
                    fixed (byte* pOut = reusableBgraBuffer)
                    {
                        status = svll_decode_jpeg_bgra(
                            pJpeg,
                            (nuint)jpegBytes.Length,
                            out width,
                            out height,
                            pOut,
                            (nuint)reusableBgraBuffer.Length,
                            out nuint req);
                        requiredBytes = checked((int)req);
                    }
                }
                else
                {
                    status = svll_decode_jpeg_bgra(
                        pJpeg,
                        (nuint)jpegBytes.Length,
                        out width,
                        out height,
                        null,
                        0,
                        out nuint req);
                    requiredBytes = checked((int)req);
                }

                if (status == 0)
                {
                    return width > 0 && height > 0;
                }

                if (status == 2 && requiredBytes > 0)
                {
                    reusableBgraBuffer = new byte[requiredBytes];
                    fixed (byte* pOut = reusableBgraBuffer)
                    {
                        status = svll_decode_jpeg_bgra(
                            pJpeg,
                            (nuint)jpegBytes.Length,
                            out width,
                            out height,
                            pOut,
                            (nuint)reusableBgraBuffer.Length,
                            out nuint _);
                    }
                    return status == 0 && width > 0 && height > 0;
                }

                return false;
            }
        }
        catch (DllNotFoundException)
        {
            _nativeUnavailable = true;
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            _nativeUnavailable = true;
            return false;
        }
        catch
        {
            return false;
        }
    }

    public static bool[]? TryProbeTcpBatch(string[] hostPortList, int timeoutMs)
    {
        if (_nativeUnavailable || hostPortList == null || hostPortList.Length == 0)
        {
            return null;
        }

        try
        {
            string joined = string.Join('\n', hostPortList);
            byte[] input = Encoding.UTF8.GetBytes(joined);
            byte[] output = new byte[hostPortList.Length];

            fixed (byte* pIn = input)
            fixed (byte* pOut = output)
            {
                int count = svll_probe_tcp_batch(
                    pIn,
                    (nuint)input.Length,
                    (uint)Math.Clamp(timeoutMs, 100, 10_000),
                    pOut,
                    (nuint)output.Length);
                if (count != hostPortList.Length)
                {
                    return null;
                }
            }

            var bools = new bool[output.Length];
            for (int i = 0; i < output.Length; i++)
            {
                bools[i] = output[i] == 1;
            }
            return bools;
        }
        catch (DllNotFoundException)
        {
            _nativeUnavailable = true;
            return null;
        }
        catch
        {
            return null;
        }
    }
}
