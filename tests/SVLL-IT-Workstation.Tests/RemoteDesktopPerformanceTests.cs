using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using Xunit;
using SVLL_IT_Workstation;

namespace SVLL_IT_Workstation.Tests
{
    public class RemoteDesktopPerformanceTests
    {
        [Fact]
        public void ComputeStrideSampleHash_IdenticalPixelsAndCursor_Matches()
        {
            const int width = 320;
            const int height = 180;
            const int stride = width * 3;
            byte[] buffer = new byte[stride * height];
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = (byte)((i * 31) & 0xFF);

            GCHandle pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                ulong h1 = MeshScreenCapture.ComputeStrideSampleHash(pin.AddrOfPinnedObject(), stride, stride, height, 100, 50);
                ulong h2 = MeshScreenCapture.ComputeStrideSampleHash(pin.AddrOfPinnedObject(), stride, stride, height, 100, 50);
                Assert.Equal(h1, h2);
            }
            finally
            {
                pin.Free();
            }
        }

        [Fact]
        public void ComputeStrideSampleHash_CursorMoveOrPixelEdit_ChangesHash()
        {
            const int width = 320;
            const int height = 180;
            const int stride = width * 3;
            byte[] buffer = new byte[stride * height];
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = 0x22;

            GCHandle pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                IntPtr ptr = pin.AddrOfPinnedObject();
                ulong baseline = MeshScreenCapture.ComputeStrideSampleHash(ptr, stride, stride, height, 100, 50);
                ulong cursorMoved = MeshScreenCapture.ComputeStrideSampleHash(ptr, stride, stride, height, 104, 52);
                Assert.NotEqual(baseline, cursorMoved);

                // Modify sampled interior pixel bytes matching ComputeStrideSampleHash's step grid
                int rowStep = Math.Max(1, height / 24);
                int colStep = Math.Max(8, Math.Max(0, stride - 8) / 16);
                int offset = (rowStep * 10 * stride) + (colStep * 6);
                buffer[offset] ^= 0xFF;

                ulong pixelChanged = MeshScreenCapture.ComputeStrideSampleHash(ptr, stride, stride, height, 100, 50);
                Assert.NotEqual(baseline, pixelChanged);
            }
            finally
            {
                pin.Free();
            }
        }

        [Fact]
        public void ComputeBitmapSampleHash_DetectsVisualChange()
        {
            using var bmp = new Bitmap(640, 360, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(18, 28, 48));
            }

            ulong before = MeshScreenCapture.ComputeBitmapSampleHash(bmp, 20, 20);

            using (var g = Graphics.FromImage(bmp))
            {
                g.FillRectangle(Brushes.White, 160, 100, 320, 160);
            }

            ulong after = MeshScreenCapture.ComputeBitmapSampleHash(bmp, 20, 20);
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void CaptureDesktopFrameIfChanged_ForcedCaptureProducesValidJpegAndCleansUp()
        {
            MeshScreenCapture.ResetFrameCache();
            try
            {
                var frame = MeshScreenCapture.CaptureDesktopFrameIfChanged(quality: 50, maxTargetWidth: 1366, forceEncode: true);
                Assert.False(frame.Unchanged);
                Assert.NotNull(frame.JpegBytes);
                Assert.True(frame.JpegBytes!.Length > 100);
                // Standard JPEG SOI marker FF D8
                Assert.Equal(0xFF, frame.JpegBytes[0]);
                Assert.Equal(0xD8, frame.JpegBytes[1]);
                Assert.True(frame.SourceWidth > 0);
                Assert.True(frame.SourceHeight > 0);
            }
            finally
            {
                MeshScreenCapture.ReleaseBuffers();
            }
        }

        [Fact]
        public void MeshScreenCapture_GetMonitorsAndBounds_ReturnsPrimaryDisplay()
        {
            var monitors = MeshScreenCapture.GetMonitors();
            Assert.NotEmpty(monitors);
            Assert.Equal(0, monitors[0].Index);
            Assert.True(monitors[0].Width > 0);
            Assert.True(monitors[0].Height > 0);

            var allBounds = MeshScreenCapture.GetMonitorCaptureBounds(-1);
            Assert.True(allBounds.Width >= monitors[0].Width);
            Assert.True(allBounds.Height > 0);
        }

        [Fact]
        public void NeonAgentService_BuildInventoryAndTelemetry_ReportNeonEngine()
        {
            Assert.Equal("NeonAgent", SvllWindowsService.WindowsServiceName);

            string json = JsonSerializer.Serialize(NeonAgentService.BuildInventorySnapshot());
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            Assert.Equal("neon_inventory_reply", root.GetProperty("type").GetString());
            Assert.Equal(NeonAgentService.EngineVersion, root.GetProperty("agentEngine").GetString());
            Assert.True(root.GetProperty("cpuCores").GetInt32() > 0);

            string hbJson = NeonAgentService.Instance.BuildTelemetryPacket("heartbeat");
            using var hbDoc = JsonDocument.Parse(hbJson);
            Assert.Equal(NeonAgentService.EngineVersion, hbDoc.RootElement.GetProperty("agentEngine").GetString());
        }

        [Fact]
        public void SvllMeshListener_ParseMonitorList_ParsesJsonMonitorsCorrectly()
        {
            const string payload = """
            {
              "type": "monitors_list_reply",
              "monitors": [
                { "Index": 0, "DeviceName": "\\\\.\\DISPLAY1", "Left": 0, "Top": 0, "Width": 1920, "Height": 1080, "IsPrimary": true },
                { "Index": 1, "DeviceName": "\\\\.\\DISPLAY2", "Left": 1920, "Top": 0, "Width": 1280, "Height": 1024, "IsPrimary": false }
              ]
            }
            """;
            using var doc = JsonDocument.Parse(payload);
            var parsed = SvllMeshListener.ParseMonitorList(doc.RootElement);
            Assert.Equal(2, parsed.Count);
            Assert.True(parsed[0].IsPrimary);
            Assert.Equal(1920, parsed[1].Left);
            Assert.Equal(1024, parsed[1].Height);
        }

        [Fact]
        public void BuildConstants_AppVersion_IsUpdatedTo163()
        {
            Assert.Equal("1.6.3", BuildConstants.AppVersion);
            Assert.Equal("1.6.3", BuildConstants.BuildVersion);
            Assert.Equal("https://dt-asta.tail1b7972.ts.net:8443", BuildConstants.DefaultRelayUrl);
            Assert.Equal("https://dt-asta.tail1b7972.ts.net", BuildConstants.DefaultMeshCentralUrl);
            Assert.Equal("wss://dt-asta.tail1b7972.ts.net:443/agent.ashx", BuildConstants.MeshAgentWanServerUrl);
        }

        [Fact]
        public void SvllNativeCore_IsAvailableAndDecodesJpegToBgra_AndProbesTcpBatch()
        {
            Assert.True(SvllNativeCore.IsAvailable, "Rust svll_core.dll must be built and available in output directory.");

            MeshScreenCapture.ResetFrameCache();
            var frame = MeshScreenCapture.CaptureDesktopFrameIfChanged(quality: 50, maxTargetWidth: 1280, forceEncode: true);
            Assert.NotNull(frame.JpegBytes);
            Assert.True(frame.JpegBytes!.Length > 100);

            byte[]? bgra = null;
            bool decoded = SvllNativeCore.TryDecodeJpegToBgra(frame.JpegBytes, ref bgra, out int w, out int h, out int reqBytes);
            Assert.True(decoded);
            Assert.True(w > 0 && h > 0);
            Assert.Equal(w * h * 4, reqBytes);
            Assert.NotNull(bgra);

            using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            int openPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            bool[]? probeResults = SvllNativeCore.TryProbeTcpBatch(new[] { $"127.0.0.1:{openPort}", "127.0.0.1:65499" }, 400);
            listener.Stop();

            Assert.NotNull(probeResults);
            Assert.Equal(2, probeResults!.Length);
            Assert.True(probeResults[0]);
            Assert.False(probeResults[1]);
        }
    }
}
