using System;
using System.Runtime.InteropServices;
using System.Text;

namespace SVLL_IT_Workstation;

internal static unsafe class SvllNativeCore
{
    private const string DllName = "svll_core.dll";

    // =========================================================================
    // v1.6.4 Native Rust Engines (tools_engine.rs -> svll_core.dll)
    // =========================================================================

    private static readonly global::System.Text.Json.JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public sealed class NativeDepotEntry
    {
        public string Name { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public string RelativePath { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public ulong FileSizeBytes { get; set; }
        public ulong ModifiedEpoch { get; set; }
        public string InstallerHint { get; set; } = string.Empty;
    }

    public sealed class NativeIcmpResult
    {
        public string Host { get; set; } = string.Empty;
        public string Ip { get; set; } = string.Empty;
        public bool Reachable { get; set; }
        public long LatencyMs { get; set; }
    }

    public sealed class NativeProcessItem
    {
        public uint Pid { get; set; }
        public uint ParentPid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ExePath { get; set; } = string.Empty;
        public double MemoryMb { get; set; }
        public uint Threads { get; set; }
        public string Sha256 { get; set; } = string.Empty;
    }

    public sealed class NativeTrimResult
    {
        public uint TrimmedCount { get; set; }
        public double FreedMb { get; set; }
        public uint RamBeforePct { get; set; }
        public uint RamAfterPct { get; set; }
    }

    public sealed class NativeTcpSocketItem
    {
        public string LocalAddress { get; set; } = string.Empty;
        public ushort LocalPort { get; set; }
        public string RemoteAddress { get; set; } = string.Empty;
        public ushort RemotePort { get; set; }
        public string State { get; set; } = string.Empty;
        public uint Pid { get; set; }
        public string ProcessName { get; set; } = string.Empty;
    }

    public sealed class NativeLargeFileItem
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public ulong SizeBytes { get; set; }
        public ulong ModifiedEpoch { get; set; }
    }

    public sealed class NativeStorageScanResult
    {
        public ulong TotalBytes { get; set; }
        public ulong FileCount { get; set; }
        public global::System.Collections.Generic.List<NativeLargeFileItem> LargeFiles { get; set; } = new();
    }

    public sealed class NativePurgeResult
    {
        public ulong DeletedFiles { get; set; }
        public ulong FreedBytes { get; set; }
        public ulong SkippedLocked { get; set; }
    }

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_free_buffer")]
    private static extern void svll_free_buffer_tools(global::System.IntPtr ptr, global::System.UIntPtr len);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_scan_usb_depot_json")]
    private static extern global::System.IntPtr svll_scan_usb_depot_json(
        byte* rootPtr,
        global::System.UIntPtr rootLen,
        int includeSubfolders,
        byte* extsPtr,
        global::System.UIntPtr extsLen,
        out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_probe_icmp_subnet_json")]
    private static extern global::System.IntPtr svll_probe_icmp_subnet_json(
        byte* prefixPtr,
        global::System.UIntPtr prefixLen,
        uint timeoutMs,
        out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_probe_hosts_icmp_json")]
    private static extern global::System.IntPtr svll_probe_hosts_icmp_json(
        byte* hostsPtr,
        global::System.UIntPtr hostsLen,
        uint timeoutMs,
        out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_scan_processes_json")]
    private static extern global::System.IntPtr svll_scan_processes_json(
        int hashSuspicious,
        out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_trim_working_sets_json")]
    private static extern global::System.IntPtr svll_trim_working_sets_json(out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_get_tcp_sockets_json")]
    private static extern global::System.IntPtr svll_get_tcp_sockets_json(out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_scan_storage_json")]
    private static extern global::System.IntPtr svll_scan_storage_json(
        byte* rootPtr,
        global::System.UIntPtr rootLen,
        uint minLargeMb,
        uint maxDepth,
        out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_purge_paths_json")]
    private static extern global::System.IntPtr svll_purge_paths_json(
        byte* pathsPtr,
        global::System.UIntPtr pathsLen,
        out global::System.UIntPtr outLen);

    [global::System.Runtime.InteropServices.DllImport(DllName, CallingConvention = global::System.Runtime.InteropServices.CallingConvention.Cdecl, EntryPoint = "svll_sha256_file_utf8")]
    private static extern global::System.IntPtr svll_sha256_file_utf8(
        byte* pathPtr,
        global::System.UIntPtr pathLen,
        out global::System.UIntPtr outLen);

    public static bool IsToolsEngineAvailable
    {
        get
        {
            try
            {
                return svll_core_version() >= 0x0001_0604;
            }
            catch
            {
                return false;
            }
        }
    }

    private static string? TakeOwnedUtf8(global::System.IntPtr ptr, global::System.UIntPtr len)
    {
        if (ptr == global::System.IntPtr.Zero) return null;
        try
        {
            int byteLen = checked((int)len.ToUInt64());
            if (byteLen <= 0) return null;
            return global::System.Runtime.InteropServices.Marshal.PtrToStringUTF8(ptr, byteLen);
        }
        finally
        {
            try { svll_free_buffer_tools(ptr, len); } catch { }
        }
    }

    private static T? DeserializeOwnedJson<T>(global::System.IntPtr ptr, global::System.UIntPtr len)
    {
        string? json = TakeOwnedUtf8(ptr, len);
        if (string.IsNullOrEmpty(json)) return default;
        return global::System.Text.Json.JsonSerializer.Deserialize<T>(json, _jsonOpts);
    }

    public static bool TryScanUsbDepot(
        string rootPath,
        bool includeSubfolders,
        string? extensionsCsv,
        out global::System.Collections.Generic.List<NativeDepotEntry> items)
    {
        items = new();
        if (string.IsNullOrWhiteSpace(rootPath) || !IsToolsEngineAvailable) return false;
        try
        {
            byte[] rootBytes = global::System.Text.Encoding.UTF8.GetBytes(rootPath);
            byte[] extBytes = string.IsNullOrWhiteSpace(extensionsCsv)
                ? global::System.Array.Empty<byte>()
                : global::System.Text.Encoding.UTF8.GetBytes(extensionsCsv);

            fixed (byte* rPtr = rootBytes)
            fixed (byte* ePtr = extBytes)
            {
                global::System.IntPtr resPtr = svll_scan_usb_depot_json(
                    rPtr,
                    (global::System.UIntPtr)rootBytes.Length,
                    includeSubfolders ? 1 : 0,
                    extBytes.Length > 0 ? ePtr : null,
                    (global::System.UIntPtr)extBytes.Length,
                    out global::System.UIntPtr outLen);

                var parsed = DeserializeOwnedJson<global::System.Collections.Generic.List<NativeDepotEntry>>(resPtr, outLen);
                if (parsed == null) return false;
                items = parsed;
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    public static bool TryProbeIcmpSubnet(
        string subnetPrefix,
        uint timeoutMs,
        out global::System.Collections.Generic.List<NativeIcmpResult> reachableHosts)
    {
        reachableHosts = new();
        if (string.IsNullOrWhiteSpace(subnetPrefix) || !IsToolsEngineAvailable) return false;
        try
        {
            byte[] prefixBytes = global::System.Text.Encoding.UTF8.GetBytes(subnetPrefix);
            fixed (byte* pPtr = prefixBytes)
            {
                global::System.IntPtr resPtr = svll_probe_icmp_subnet_json(
                    pPtr,
                    (global::System.UIntPtr)prefixBytes.Length,
                    timeoutMs,
                    out global::System.UIntPtr outLen);

                var parsed = DeserializeOwnedJson<global::System.Collections.Generic.List<NativeIcmpResult>>(resPtr, outLen);
                if (parsed == null) return false;
                reachableHosts = parsed;
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    public static bool TryProbeHostsIcmp(
        global::System.Collections.Generic.IEnumerable<string> hosts,
        uint timeoutMs,
        out global::System.Collections.Generic.List<NativeIcmpResult> results)
    {
        results = new();
        if (!IsToolsEngineAvailable) return false;
        try
        {
            string joined = string.Join("\n", hosts);
            if (string.IsNullOrWhiteSpace(joined)) return true;
            byte[] hostBytes = global::System.Text.Encoding.UTF8.GetBytes(joined);
            fixed (byte* hPtr = hostBytes)
            {
                global::System.IntPtr resPtr = svll_probe_hosts_icmp_json(
                    hPtr,
                    (global::System.UIntPtr)hostBytes.Length,
                    timeoutMs,
                    out global::System.UIntPtr outLen);

                var parsed = DeserializeOwnedJson<global::System.Collections.Generic.List<NativeIcmpResult>>(resPtr, outLen);
                if (parsed == null) return false;
                results = parsed;
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    public static bool TryScanProcesses(
        bool hashSuspicious,
        out global::System.Collections.Generic.List<NativeProcessItem> processes)
    {
        processes = new();
        if (!IsToolsEngineAvailable) return false;
        try
        {
            global::System.IntPtr resPtr = svll_scan_processes_json(
                hashSuspicious ? 1 : 0,
                out global::System.UIntPtr outLen);
            var parsed = DeserializeOwnedJson<global::System.Collections.Generic.List<NativeProcessItem>>(resPtr, outLen);
            if (parsed == null) return false;
            processes = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryTrimWorkingSets(out NativeTrimResult? result)
    {
        result = null;
        if (!IsToolsEngineAvailable) return false;
        try
        {
            global::System.IntPtr resPtr = svll_trim_working_sets_json(out global::System.UIntPtr outLen);
            result = DeserializeOwnedJson<NativeTrimResult>(resPtr, outLen);
            return result != null;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryGetTcpSockets(out global::System.Collections.Generic.List<NativeTcpSocketItem> sockets)
    {
        sockets = new();
        if (!IsToolsEngineAvailable) return false;
        try
        {
            global::System.IntPtr resPtr = svll_get_tcp_sockets_json(out global::System.UIntPtr outLen);
            var parsed = DeserializeOwnedJson<global::System.Collections.Generic.List<NativeTcpSocketItem>>(resPtr, outLen);
            if (parsed == null) return false;
            sockets = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryScanStorage(
        string rootPath,
        uint minLargeMb,
        uint maxDepth,
        out NativeStorageScanResult? scanResult)
    {
        scanResult = null;
        if (string.IsNullOrWhiteSpace(rootPath) || !IsToolsEngineAvailable) return false;
        try
        {
            byte[] rootBytes = global::System.Text.Encoding.UTF8.GetBytes(rootPath);
            fixed (byte* rPtr = rootBytes)
            {
                global::System.IntPtr resPtr = svll_scan_storage_json(
                    rPtr,
                    (global::System.UIntPtr)rootBytes.Length,
                    minLargeMb,
                    maxDepth,
                    out global::System.UIntPtr outLen);

                scanResult = DeserializeOwnedJson<NativeStorageScanResult>(resPtr, outLen);
                return scanResult != null;
            }
        }
        catch
        {
            return false;
        }
    }

    public static bool TryPurgePaths(
        global::System.Collections.Generic.IEnumerable<string> paths,
        out NativePurgeResult? purgeResult)
    {
        purgeResult = null;
        if (!IsToolsEngineAvailable) return false;
        try
        {
            string joined = string.Join("\n", paths);
            if (string.IsNullOrWhiteSpace(joined)) return false;
            byte[] pathBytes = global::System.Text.Encoding.UTF8.GetBytes(joined);
            fixed (byte* pPtr = pathBytes)
            {
                global::System.IntPtr resPtr = svll_purge_paths_json(
                    pPtr,
                    (global::System.UIntPtr)pathBytes.Length,
                    out global::System.UIntPtr outLen);

                purgeResult = DeserializeOwnedJson<NativePurgeResult>(resPtr, outLen);
                return purgeResult != null;
            }
        }
        catch
        {
            return false;
        }
    }

    public static bool TryComputeSha256(string filePath, out string? hexHash)
    {
        hexHash = null;
        if (string.IsNullOrWhiteSpace(filePath) || !IsToolsEngineAvailable) return false;
        try
        {
            byte[] pathBytes = global::System.Text.Encoding.UTF8.GetBytes(filePath);
            fixed (byte* pPtr = pathBytes)
            {
                global::System.IntPtr resPtr = svll_sha256_file_utf8(
                    pPtr,
                    (global::System.UIntPtr)pathBytes.Length,
                    out global::System.UIntPtr outLen);

                hexHash = TakeOwnedUtf8(resPtr, outLen);
                return !string.IsNullOrEmpty(hexHash);
            }
        }
        catch
        {
            return false;
        }
    }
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
