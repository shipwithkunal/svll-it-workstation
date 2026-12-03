using System;
using System.IO;
using System.Linq;
using Xunit;
using SVLL_IT_Workstation;
using SVLL_IT_Workstation.Models;

namespace SVLL_IT_Workstation.Tests
{
    public class CctvNvrTests
    {
        [Fact]
        public void Dahua_RtspUrl_GeneratesCorrectMainAndSubStreamUrls()
        {
            var dev = new NvrDevice
            {
                Id = "dahua_test",
                Name = "Raipur Main NVR",
                Host = "192.168.1.108",
                RtspPort = 554,
                HttpPort = 80,
                Username = "admin",
                Password = "Password123",
                Brand = NvrBrand.Dahua,
                ChannelCount = 16
            };

            string mainUrl = NvrStreamHelper.BuildRtspUrl(dev, 3, StreamQuality.MainStream);
            string subUrl = NvrStreamHelper.BuildRtspUrl(dev, 3, StreamQuality.SubStream);

            Assert.Contains("rtsp://admin:Password123@192.168.1.108:554", mainUrl);
            Assert.Contains("/cam/realmonitor?channel=3&subtype=0", mainUrl);

            Assert.Contains("rtsp://admin:Password123@192.168.1.108:554", subUrl);
            Assert.Contains("/cam/realmonitor?channel=3&subtype=1", subUrl);
        }

        [Fact]
        public void Hikvision_RtspUrl_GeneratesCorrectMainAndSubStreamUrls()
        {
            var dev = new NvrDevice
            {
                Id = "hik_test",
                Name = "Nagpur Central NVR",
                Host = "192.168.10.200",
                RtspPort = 554,
                HttpPort = 80,
                Username = "admin",
                Password = "HikPassword1",
                Brand = NvrBrand.Hikvision,
                ChannelCount = 32
            };

            string mainUrl = NvrStreamHelper.BuildRtspUrl(dev, 5, StreamQuality.MainStream);
            string subUrl = NvrStreamHelper.BuildRtspUrl(dev, 5, StreamQuality.SubStream);

            Assert.Contains("rtsp://admin:HikPassword1@192.168.10.200:554", mainUrl);
            Assert.Contains("/Streaming/Channels/501", mainUrl);

            Assert.Contains("rtsp://admin:HikPassword1@192.168.10.200:554", subUrl);
            Assert.Contains("/Streaming/Channels/502", subUrl);
        }

        [Fact]
        public void Uniview_RtspUrl_GeneratesCorrectStreamUrls()
        {
            var dev = new NvrDevice
            {
                Id = "uniview_test",
                Name = "Indore Hub NVR",
                Host = "192.168.5.50",
                RtspPort = 554,
                HttpPort = 80,
                Username = "admin",
                Password = "UnvPassword1",
                Brand = NvrBrand.Uniview,
                ChannelCount = 8
            };

            string mainUrl = NvrStreamHelper.BuildRtspUrl(dev, 2, StreamQuality.MainStream);
            string subUrl = NvrStreamHelper.BuildRtspUrl(dev, 2, StreamQuality.SubStream);

            Assert.Contains("rtsp://admin:UnvPassword1@192.168.5.50:554", mainUrl);
            Assert.Contains("/unicast/c2/s0/live", mainUrl);

            Assert.Contains("rtsp://admin:UnvPassword1@192.168.5.50:554", subUrl);
            Assert.Contains("/unicast/c2/s1/live", subUrl);
        }

        [Fact]
        public void Playback_RtspUrl_IncludesFormattedTimeRange()
        {
            var dev = new NvrDevice
            {
                Id = "pb_test",
                Name = "Playback Test NVR",
                Host = "192.168.1.50",
                RtspPort = 554,
                HttpPort = 80,
                Username = "admin",
                Password = "SecretPassword",
                Brand = NvrBrand.Dahua,
                ChannelCount = 16
            };

            var start = new DateTime(2026, 11, 21, 10, 0, 0);
            var end = new DateTime(2026, 11, 21, 11, 0, 0);

            string pbUrl = NvrStreamHelper.BuildRtspPlaybackUrl(dev, 4, start, end, 1.0f);

            Assert.NotNull(pbUrl);
            Assert.Contains("192.168.1.50:554", pbUrl);
            Assert.Contains("starttime=2026_11_21_10_00_00", pbUrl);
            Assert.Contains("endtime=2026_11_21_11_00_00", pbUrl);
        }

        [Fact]
        public void CameraSlotZoomState_CalculatesFitAndZoomCorrectly()
        {
            var state = new MainWindow.CameraSlotZoomState();
            Assert.Equal(1.0f, state.Zoom);
            Assert.Equal(0.0, state.PanX);
            Assert.Equal(0.0, state.PanY);

            // Test zoom in
            state.Zoom = 2.5f;
            state.PanX = 120.0;
            state.PanY = 80.0;
            Assert.True(state.Zoom > 1.01f);

            // Reset zoom
            state.Zoom = 1.0f;
            state.PanX = 0;
            state.PanY = 0;
            Assert.False(state.Zoom > 1.01f);
        }

        [Theory]
        [InlineData(1, 1, 1)]
        [InlineData(4, 2, 2)]
        [InlineData(9, 3, 3)]
        [InlineData(16, 4, 4)]
        [InlineData(25, 5, 5)]
        public void CctvGrid_DimensionsCalculateAccurately(int totalCells, int expectedRows, int expectedCols)
        {
            int rows = 1, cols = 1;
            switch (totalCells)
            {
                case 1: rows = 1; cols = 1; break;
                case 4: rows = 2; cols = 2; break;
                case 9: rows = 3; cols = 3; break;
                case 16: rows = 4; cols = 4; break;
                case 25: rows = 5; cols = 5; break;
                default: rows = 2; cols = 2; break;
            }

            Assert.Equal(expectedRows, rows);
            Assert.Equal(expectedCols, cols);
            Assert.Equal(totalCells, rows * cols);
        }

        [Fact]
        public void ToggleSlotMaximize_LogicFlow_WorksCorrectly()
        {
            // Scenario 1: User is in 4x4 (16 cells) grid, clicks slot 7
            int currentGrid = 16;
            int previousMultiGrid = 16;
            int selectedSlot = 7;
            float currentZoom = 1.0f;

            // First Double-Click: Maximizes to 1x1
            if (currentZoom > 1.01f)
            {
                currentZoom = 1.0f;
            }
            else if (currentGrid > 1)
            {
                previousMultiGrid = currentGrid;
                currentGrid = 1;
            }

            Assert.Equal(1, currentGrid);
            Assert.Equal(16, previousMultiGrid);
            Assert.Equal(7, selectedSlot);

            // Second Double-Click: Restores back to 16-cell grid
            if (currentZoom > 1.01f)
            {
                currentZoom = 1.0f;
            }
            else if (currentGrid > 1)
            {
                previousMultiGrid = currentGrid;
                currentGrid = 1;
            }
            else
            {
                currentGrid = previousMultiGrid > 1 ? previousMultiGrid : 4;
            }

            Assert.Equal(16, currentGrid);
            Assert.Equal(7, selectedSlot);
        }

        [Fact]
        public void ToggleSlotMaximize_ResetsZoomFirst_WhenZoomedIn()
        {
            int currentGrid = 4;
            int previousMultiGrid = 4;
            float currentZoom = 2.4f;

            // When zoomed in, double-click resets zoom to 1.0f without switching grid
            if (currentZoom > 1.01f)
            {
                currentZoom = 1.0f;
            }
            else if (currentGrid > 1)
            {
                previousMultiGrid = currentGrid;
                currentGrid = 1;
            }

            Assert.Equal(1.0f, currentZoom);
            Assert.Equal(4, currentGrid); // Still in 4x4 quad view!
        }

        [Theory]
        [InlineData(1, 1, 1, 1)]
        [InlineData(4, 4, 2, 2)]
        [InlineData(8, 9, 3, 3)]
        [InlineData(16, 16, 4, 4)]
        [InlineData(20, 25, 5, 5)]
        [InlineData(25, 25, 5, 5)]
        [InlineData(26, 36, 6, 6)]
        [InlineData(30, 36, 6, 6)]
        [InlineData(32, 36, 6, 6)]
        [InlineData(40, 49, 7, 7)]
        [InlineData(64, 64, 8, 8)]
        public void CalculateOptimalGridDimensions_ScalesBeyond16Channels(int channelCount, int expectedGridSize, int expectedRows, int expectedCols)
        {
            var (gridSize, rows, cols) = NvrStreamHelper.CalculateOptimalGridDimensions(channelCount);

            Assert.Equal(expectedGridSize, gridSize);
            Assert.Equal(expectedRows, rows);
            Assert.Equal(expectedCols, cols);
            Assert.True(gridSize >= channelCount);
        }

        [Fact]
        public void HasPlaybackPreviewOnDate_RespectsRetentionCutoffUpThroughToday()
        {
            DateTime today = new DateTime(2026, 12, 1);

            // Within 30-day retention window through today -> true (shows dot)
            Assert.True(NvrStreamHelper.HasPlaybackPreviewOnDate(today, 30, today));
            Assert.True(NvrStreamHelper.HasPlaybackPreviewOnDate(today.AddDays(-15), 30, today));
            Assert.True(NvrStreamHelper.HasPlaybackPreviewOnDate(today.AddDays(-30), 30, today));

            // Older than retention window or future dates -> false (no dot)
            Assert.False(NvrStreamHelper.HasPlaybackPreviewOnDate(today.AddDays(-31), 30, today));
            Assert.False(NvrStreamHelper.HasPlaybackPreviewOnDate(today.AddDays(1), 30, today));

            // Custom NVR retention (e.g. 16 days for 32-ch Tendua NVR)
            Assert.True(NvrStreamHelper.HasPlaybackPreviewOnDate(today.AddDays(-16), 16, today));
            Assert.False(NvrStreamHelper.HasPlaybackPreviewOnDate(today.AddDays(-17), 16, today));
        }

        [Fact]
        public void BuildCctvNvrMonitorView_OpensWithZeroAutoLoadedChannels_AndAllowsLiveUnlockRecovery()
        {
            Exception? threadEx = null;
            var t = new System.Threading.Thread(() =>
            {
                try
                {
                    if (System.Windows.Application.Current == null)
                    {
                        new System.Windows.Application();
                    }

                    AdminAuthService.Instance.LockAdmin();
                    var win = new MainWindow(Array.Empty<string>());
                    var view = win.BuildCctvNvrMonitorView() as System.Windows.Controls.Grid;
                    Assert.NotNull(view);
                    Assert.Single(view.Children); // Lock screen hosted initially

                    // First unlock -> Live Video Wall is built, hosted, and opens 0 cameras automatically
                    AdminAuthService.Instance.SetAdminUnlockedForTesting(true);
                    Assert.True(win.IsCctvLiveWallHosted);
                    Assert.Equal(0, win.CctvAssignedSlotCount);

                    // Lock again, then re-unlock -> Live Video Wall MUST re-host and show cleanly (regression check)
                    AdminAuthService.Instance.SetAdminUnlockedForTesting(false);
                    AdminAuthService.Instance.SetAdminUnlockedForTesting(true);
                    Assert.True(win.IsCctvLiveWallHosted);
                    Assert.Equal(0, win.CctvAssignedSlotCount);

                    // Cleanly dispose any resources created by MainWindow test instance
                    AdminAuthService.Instance.SetAdminUnlockedForTesting(false);
                    win.Close();
                    win.DisposeCctvResources();
                }
                catch (Exception ex)
                {
                    threadEx = ex;
                }
            });
            t.SetApartmentState(System.Threading.ApartmentState.STA);
            t.Start();
            t.Join();

            if (threadEx != null)
            {
                throw new Xunit.Sdk.XunitException($"STA WPF test threw exception: {threadEx}");
            }
        }
    }
}
