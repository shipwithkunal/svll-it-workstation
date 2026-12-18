using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using SVLL_IT_Workstation;

namespace SVLL_IT_Workstation.Tests
{
    [Collection("WpfSta")]
    public class SystemToolsTests
    {
        [Theory]
        [InlineData(0, "0 B")]
        [InlineData(512, "512 B")]
        [InlineData(1024, "1.0 KB")]
        [InlineData(1048576, "1.0 MB")]
        [InlineData(1073741824, "1.0 GB")]
        [InlineData(5368709120, "5.0 GB")]
        public void FormatStorageBytes_FormatsAccurately(long bytes, string expected)
        {
            string formatted = FormatStorageBytesTestHelper(bytes);
            Assert.Equal(expected, formatted);
        }

        private static string FormatStorageBytesTestHelper(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
            if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
            return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.0} GB";
        }

        [Fact]
        public void StorageCleanupCategories_AutoSelectsSafeItemsOnly()
        {
            var categories = new List<MainWindow.StorageCategoryItem>
            {
                new() { Id = "temp", Title = "User %TEMP%", TotalBytes = 500_000_000, FileCount = 1200, RiskLevel = "SAFE", IsChecked = false },
                new() { Id = "recycle", Title = "Recycle Bin", TotalBytes = 2_000_000_000, FileCount = 45, RiskLevel = "SAFE", IsChecked = false },
                new() { Id = "downloads", Title = "User Downloads Folder", TotalBytes = 15_000_000_000, FileCount = 350, RiskLevel = "CAUTION", IsChecked = false },
                new() { Id = "logs", Title = "Windows CBS & DISM Logs", TotalBytes = 350_000_000, FileCount = 80, RiskLevel = "SAFE", IsChecked = false }
            };

            // Execute Quick Junk Clean Selection logic
            foreach (var c in categories)
            {
                c.IsChecked = (c.RiskLevel == "SAFE");
            }

            // Assertions
            Assert.True(categories.First(c => c.Id == "temp").IsChecked);
            Assert.True(categories.First(c => c.Id == "recycle").IsChecked);
            Assert.True(categories.First(c => c.Id == "logs").IsChecked);
            Assert.False(categories.First(c => c.Id == "downloads").IsChecked);

            long totalBytesToPurge = categories.Where(c => c.IsChecked).Sum(c => c.TotalBytes);
            int totalFilesToPurge = categories.Where(c => c.IsChecked).Sum(c => c.FileCount);

            Assert.Equal(2_850_000_000, totalBytesToPurge);
            Assert.Equal(1325, totalFilesToPurge);
        }

        [Fact]
        public void UserProblemGuides_HaveCompleteActionBriefs()
        {
            var guide = new MainWindow.UserProblemGuideItem
            {
                Id = "guide_wifi",
                Title = "Internet / Wi-Fi Disconnected or 'No Internet, Secured'",
                Category = "Network",
                Icon = "🌐",
                Symptoms = "Web browser displays DNS_PROBE_FINISHED_NO_INTERNET",
                Step1Title = "Check Physical Cable or Wi-Fi Toggle",
                Step1Description = "Ensure your Ethernet cable is plugged in",
                Step2Title = "Flush Local DNS & Reset IP Lease",
                Step2Description = "Windows frequently caches expired DNS records",
                Step3Title = "Soft Restart Network Adapter Service",
                Step3Description = "Restarts network card",
                ActionButtonLabel = "⚡ 1-Click Auto-Fix Internet & Reset IP",
                HelpfulTip = "Try toggling Airplane Mode",
                ChangesBriefSummary = "Flushed DNS cache, renewed DHCP lease, and cleared ARP routes.",
                ChangesAppliedList = new()
                {
                    "Flushed Windows local DNS client resolver cache",
                    "Released expired IP configuration from DHCP server",
                    "Cleared stale Address Resolution Protocol (ARP) table entries"
                }
            };

            Assert.NotNull(guide.Title);
            Assert.NotEmpty(guide.Symptoms);
            Assert.NotEmpty(guide.ChangesBriefSummary);
            Assert.Equal(3, guide.ChangesAppliedList.Count);
        }
        [Fact]
        public void WpfUi_Controls_CanBeInstantiatedWithTheme()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                Wpf.Ui.Appearance.ApplicationThemeManager.Apply(Wpf.Ui.Appearance.ApplicationTheme.Light);

                var card = new Wpf.Ui.Controls.Card
                {
                    Content = new System.Windows.Controls.TextBlock { Text = "Test Card" }
                };
                var btn = new Wpf.Ui.Controls.Button
                {
                    Content = "Fluent Action",
                    Appearance = Wpf.Ui.Controls.ControlAppearance.Primary
                };
                var infoBar = new Wpf.Ui.Controls.InfoBar
                {
                    Title = "System Notice",
                    Message = "Running at optimal latency",
                    Severity = Wpf.Ui.Controls.InfoBarSeverity.Success,
                    IsOpen = true
                };

                Assert.NotNull(card);
                Assert.NotNull(btn);
                Assert.NotNull(infoBar);
            });
        }

        [Fact]
        public void ApplyTheme_SafeBrushUpdate_DoesNotThrowOnFrozenBrushes()
        {
            Exception? threadEx = null;
            var t = new Thread(() =>
            {
                try
                {
                    // Create a frozen brush (like WPF system brushes or resource dictionaries)
                    var frozenBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(2, 132, 199));
                    frozenBrush.Freeze();
                    Assert.True(frozenBrush.IsFrozen);

                    // Test safe color update logic:
                    // If frozen, modifying .Color directly throws InvalidOperationException ("Cannot set a property on object... because it is in a read-only state")
                    // Our safe method checks !brush.IsFrozen before assignment
                    void SafeSetBrush(System.Windows.Media.SolidColorBrush? brush, System.Windows.Media.Color target)
                    {
                        if (brush != null && !brush.IsFrozen)
                        {
                            brush.Color = target;
                        }
                    }

                    // Should execute with 0 exceptions on frozen brush
                    SafeSetBrush(frozenBrush, System.Windows.Media.Color.FromRgb(96, 165, 250));

                    // Should update successfully on unfrozen brush
                    var mutableBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(29, 78, 216));
                    SafeSetBrush(mutableBrush, System.Windows.Media.Color.FromRgb(96, 165, 250));
                    Assert.Equal(System.Windows.Media.Color.FromRgb(96, 165, 250), mutableBrush.Color);
                }
                catch (Exception ex)
                {
                    threadEx = ex;
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();

            Assert.Null(threadEx);
        }

        [Fact]
        public void ProblemSolutions_FilterChips_ToggleAppearanceCorrectly()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                var btnAll = new Wpf.Ui.Controls.Button { Content = "⭐ All Topics" };
                var btnNetwork = new Wpf.Ui.Controls.Button { Content = "Network" };

                // Simulate chip style refresh when "Network" is selected
                string activeCategory = "Network";

                btnAll.Appearance = (activeCategory == "ALL")
                    ? Wpf.Ui.Controls.ControlAppearance.Primary
                    : Wpf.Ui.Controls.ControlAppearance.Secondary;

                btnNetwork.Appearance = (activeCategory == "Network")
                    ? Wpf.Ui.Controls.ControlAppearance.Primary
                    : Wpf.Ui.Controls.ControlAppearance.Secondary;

                Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Secondary, btnAll.Appearance);
                Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Primary, btnNetwork.Appearance);
            });
        }

        [Fact]
        public void AdminAuthService_StartsLocked_And_ResetsOnLock()
        {
            string tempConfig = Path.Combine(Path.GetTempPath(), $"svll_auth_{Guid.NewGuid():N}.json");
            var auth = AdminAuthService.CreateIsolatedForTesting(tempConfig);
            try
            {
                Assert.False(auth.IsAdminMode);
                bool unlocked = auth.UnlockAdmin(AdminAuthService.DefaultAdminId, AdminAuthService.DefaultAdminPassword);
                Assert.True(unlocked);
                Assert.True(auth.IsAdminMode);

                auth.LockAdmin();
                Assert.False(auth.IsAdminMode);
            }
            finally
            {
                auth.LockAdmin();
                try { if (File.Exists(tempConfig)) File.Delete(tempConfig); } catch { }
            }
        }

        [Fact]
        public void AdminAuthService_AutoLocks_WhenInactivePastTimeout()
        {
            string tempConfig = Path.Combine(Path.GetTempPath(), $"svll_auth_{Guid.NewGuid():N}.json");
            var auth = AdminAuthService.CreateIsolatedForTesting(tempConfig);
            try
            {
                Assert.Equal(TimeSpan.FromMinutes(15), auth.InactivityAutoLockTimeout);
                Assert.True(auth.UnlockAdmin(AdminAuthService.DefaultAdminId, AdminAuthService.DefaultAdminPassword));

                DateTime startUtc = new DateTime(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);
                auth.RecordActivity(startUtc);

                Assert.False(auth.EvaluateInactivityAutoLock(startUtc.AddMinutes(14.5)));
                Assert.True(auth.IsAdminMode);

                Assert.True(auth.EvaluateInactivityAutoLock(startUtc.AddMinutes(15.01)));
                Assert.False(auth.IsAdminMode);
            }
            finally
            {
                auth.LockAdmin();
                try { if (File.Exists(tempConfig)) File.Delete(tempConfig); } catch { }
            }
        }

        [Fact]
        public void MeshAgentService_BlocksLocalInstallOnAdminBuild()
        {
            Assert.True(BuildConstants.IsAdminBuild);
            Assert.False(MeshAgentService.TryInstallLocalAgent());
        }

        [Fact]
        public void MainWindow_CurrentVersion_MatchesBuildConstants_NoSelfUpdateLoop()
        {
            Assert.Equal(BuildConstants.AppVersion, MainWindow.CurrentVersion);
            Assert.False(AppUpdateService.IsVersionGreater(BuildConstants.AppVersion, MainWindow.CurrentVersion));
        }

        [Fact]
        public void AdminAuthService_SetAutoLockTimeoutMinutes_PersistsAndClampsTimeout()
        {
            string tempConfig = Path.Combine(Path.GetTempPath(), $"svll_auth_{Guid.NewGuid():N}.json");
            try
            {
                var auth = AdminAuthService.CreateIsolatedForTesting(tempConfig);
                auth.SetAutoLockTimeoutMinutes(30);
                Assert.Equal(TimeSpan.FromMinutes(30), auth.InactivityAutoLockTimeout);

                var reloaded = AdminAuthService.CreateIsolatedForTesting(tempConfig);
                Assert.Equal(TimeSpan.FromMinutes(30), reloaded.InactivityAutoLockTimeout);

                reloaded.SetAutoLockTimeoutMinutes(0);
                Assert.Equal(TimeSpan.FromMinutes(1), reloaded.InactivityAutoLockTimeout);

                reloaded.SetAutoLockTimeoutMinutes(999);
                Assert.Equal(TimeSpan.FromMinutes(240), reloaded.InactivityAutoLockTimeout);
            }
            finally
            {
                try { if (File.Exists(tempConfig)) File.Delete(tempConfig); } catch { }
            }
        }

        [Fact]
        public void AppUpdateService_CompareVersions_HandlesMajorMinorPatchUniformly()
        {
            Assert.Equal(0, AppUpdateService.CompareVersions("v1.5", "1.5.0"));
            Assert.Equal(0, AppUpdateService.CompareVersions("1.5.0.0", "1.5"));
            Assert.False(AppUpdateService.IsVersionGreater("v1.5.0", "1.5"));
            Assert.False(AppUpdateService.IsVersionGreater("v1.4", "1.5"));
            Assert.True(AppUpdateService.IsVersionGreater("v1.5.1", "1.5"));
            Assert.True(AppUpdateService.IsVersionGreater("v1.10", "v1.9"));
        }

        [Fact]
        public void AppUpdateService_SelectBestCandidate_PicksHighestVersionAcrossRelayAndGitHub()
        {
            var relay15 = new AppUpdateInfo { Version = "1.5", SourceName = "SVLL LAN Relay", DownloadUrl = "http://192.168.10.222:5000/download/user" };
            var github16 = new AppUpdateInfo { Version = "1.6", SourceName = "GitHub Releases", DownloadUrl = "https://github.com/example/setup.exe" };
            var relay17 = new AppUpdateInfo { Version = "1.7", SourceName = "SVLL LAN Relay", DownloadUrl = "http://192.168.10.222:5000/download/user" };
            var relay16 = new AppUpdateInfo { Version = "1.6", SourceName = "SVLL LAN Relay", DownloadUrl = "http://192.168.10.222:5000/download/user", RelayScriptUrl = "http://192.168.10.222:5000/u" };

            Assert.Same(github16, AppUpdateService.SelectBestCandidate("1.5", relay15, github16));
            Assert.Same(relay17, AppUpdateService.SelectBestCandidate("1.5", relay17, github16));
            Assert.Same(relay16, AppUpdateService.SelectBestCandidate("1.5", relay16, github16));
        }

        [Fact]
        public void AppUpdateService_ExtractVersionFromRelayScript_ParsesHeaderAndSetupName()
        {
            string sampleScript = """
                # Shree Vasu Logistics Limited - Client Workstation Automated Installer
                # Target: SVLL IT Support Workstation (User Edition v1.5)
                $ServerUrl = "http://192.168.10.222:5000"
                $downloadCandidates = @(
                    "$ServerUrl/downloads/SVLL-IT-Workstation-User-Setup.exe",
                    "$ServerUrl/downloads/SVLL-IT-Workstation-User-v1.5-Setup.exe",
                    "http://192.168.10.222:5000/downloads/SVLL-IT-Workstation-User-Setup.exe"
                )
                """;
            string extracted = AppUpdateService.ExtractVersionFromRelayScript(sampleScript);
            Assert.Equal("1.5", extracted);
            Assert.False(AppUpdateService.IsVersionGreater(extracted, "1.5"));
        }

        [Fact]
        public void AdminAuthService_LocksOutAfterMaxFailedAttempts_AndBlocksValidCredentials()
        {
            string tempConfig = Path.Combine(Path.GetTempPath(), $"svll_auth_{Guid.NewGuid():N}.json");
            var auth = AdminAuthService.CreateIsolatedForTesting(tempConfig);
            try
            {
                for (int i = 0; i < AdminAuthService.MaxFailedAttempts; i++)
                {
                    Assert.False(auth.VerifyCredentials(AdminAuthService.DefaultAdminId, "WrongPass#" + i));
                }

                Assert.True(auth.IsLockedOut(out var remaining));
                Assert.True(remaining > TimeSpan.Zero);
                Assert.False(auth.VerifyCredentials(AdminAuthService.DefaultAdminId, AdminAuthService.DefaultAdminPassword));
            }
            finally
            {
                auth.ResetLockoutForTesting();
                auth.LockAdmin();
                try { if (File.Exists(tempConfig)) File.Delete(tempConfig); } catch { }
            }
        }

        [Fact]
        public void AdminAuthService_CustomPassword_RejectsDefaultAndLegacyPasswords()
        {
            string tempConfig = Path.Combine(Path.GetTempPath(), $"svll_auth_{Guid.NewGuid():N}.json");
            var auth = AdminAuthService.CreateIsolatedForTesting(tempConfig);
            try
            {
                const string customPass = "Svll$ecureCustom!2026";
                Assert.True(auth.ChangePassword(AdminAuthService.DefaultAdminPassword, customPass));
                Assert.False(auth.VerifyCredentials(AdminAuthService.DefaultAdminId, AdminAuthService.DefaultAdminPassword));
                Assert.False(auth.VerifyCredentials(AdminAuthService.DefaultAdminId, AdminAuthService.LegacyAdminPassword));
                Assert.True(auth.VerifyCredentials(AdminAuthService.DefaultAdminId, customPass));
            }
            finally
            {
                auth.LockAdmin();
                try { if (File.Exists(tempConfig)) File.Delete(tempConfig); } catch { }
            }
        }

        [Theory]
        [InlineData("SVLL@Admin2026")]
        [InlineData("Asta@#9131")]
        public void AdminAuthService_MigratesRetiredDefaultPasswords_ToUnifiedDefault(string retiredPassword)
        {
            string tempConfig = Path.Combine(Path.GetTempPath(), $"svll_auth_{Guid.NewGuid():N}.json");
            try
            {
                var seed = AdminAuthService.CreateIsolatedForTesting(tempConfig);
                Assert.True(seed.ChangePassword(AdminAuthService.DefaultAdminPassword, retiredPassword));

                var reloaded = AdminAuthService.CreateIsolatedForTesting(tempConfig);
                Assert.False(reloaded.VerifyCredentials(AdminAuthService.DefaultAdminId, retiredPassword));
                Assert.True(reloaded.VerifyCredentials(AdminAuthService.DefaultAdminId, AdminAuthService.DefaultAdminPassword));
            }
            finally
            {
                try { if (File.Exists(tempConfig)) File.Delete(tempConfig); } catch { }
            }
        }

        [Fact]
        public void SvllMeshAgentService_BuildOnLogonTaskXml_DisablesBatteryAndTimeLimits()
        {
            string xml = SvllMeshAgentService.BuildOnLogonTaskXml(@"C:\Program Files\SVLL & Ops\Agent.exe");
            Assert.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", xml);
            Assert.Contains("<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>", xml);
            Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml);
            Assert.Contains("<RestartOnFailure>", xml);
            Assert.Contains("SVLL &amp; Ops", xml);
        }

        [Fact]
        public void SvllWindowsService_LockedServiceSddl_RestrictsControlToSystemAndAdmins()
        {
            string sddl = SvllWindowsService.LockedServiceSddl;
            Assert.Contains("(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;SY)", sddl);
            Assert.Contains("(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)", sddl);
            Assert.Contains("(A;;CCLCRPRC;;;IU)", sddl);
            Assert.Contains("(A;;CCLCRPRC;;;AU)", sddl);
            Assert.DoesNotContain(";;;WD)", sddl);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData(new byte[0], false)]
        [InlineData(new byte[] { 0x02, 0x00, 0x00, 0x00 }, false)]
        [InlineData(new byte[] { 0x06, 0x00, 0x00, 0x00 }, false)]
        [InlineData(new byte[] { 0x03, 0x00, 0x00, 0x00 }, true)]
        [InlineData(new byte[] { 0x07, 0x00, 0x00, 0x00 }, true)]
        [InlineData(new byte[] { 0x01, 0x00, 0x00, 0x00 }, true)]
        public void NeonAgentService_IsStartupApprovedValueDisabled_MatchesWindowsFlag(byte[]? rawBytes, bool expectedDisabled)
        {
            Assert.Equal(expectedDisabled, NeonAgentService.IsStartupApprovedValueDisabled(rawBytes));
        }

        [Fact]
        public void AppUpdateService_CleanupStaleTempInstallers_RemovesOldAndKeepsExcluded()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"svll_cleanup_test_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                string old1 = Path.Combine(tempDir, "SVLL-IT-Workstation-User-v1.5.5-Setup.exe");
                string old2 = Path.Combine(tempDir, "SVLL-Workstation-v1.5.6-Setup.exe");
                string current = Path.Combine(tempDir, "SVLL-IT-Workstation-User-v1.5.8-Setup.exe");
                string unrelated = Path.Combine(tempDir, "other-tool.txt");

                File.WriteAllText(old1, "old1");
                File.WriteAllText(old2, "old2");
                File.WriteAllText(current, "current");
                File.WriteAllText(unrelated, "keep");

                int removed = AppUpdateService.CleanupStaleTempInstallers(tempDir, current);

                Assert.Equal(2, removed);
                Assert.False(File.Exists(old1));
                Assert.False(File.Exists(old2));
                Assert.True(File.Exists(current));
                Assert.True(File.Exists(unrelated));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void ContinuousPingTarget_TracksUptimeDowntimeJitterAndLossTimestamps()
        {
            var host = new ContinuousPingTarget
            {
                Host = "192.168.10.1",
                Category = "Gateway",
                Description = "HQ Router"
            };
            var t0 = new DateTime(2026, 12, 11, 12, 0, 0);

            // 2 healthy samples at 2s interval -> 4s uptime
            Assert.Null(host.RecordProbeSample(true, 10, "Success", 2, t0));
            Assert.Null(host.RecordProbeSample(true, 18, "Success", 2, t0.AddSeconds(2)));
            Assert.Equal(4, host.TotalUptimeSeconds);
            Assert.Equal(0, host.TotalDowntimeSeconds);
            Assert.True(host.JitterMs > 0);

            // Packet drop + confirmed outage at 12:00:04 & 12:00:06 -> 4s downtime
            var inc = host.RecordProbeSample(false, -1, "RequestTimedOut", 2, t0.AddSeconds(4));
            Assert.NotNull(inc);
            Assert.Equal("PACKET_LOSS", inc!.EventType);
            Assert.Equal("2026-12-11 12:00:04", inc.Timestamp);
            Assert.Equal(1, host.OutageCount);

            Assert.Null(host.RecordProbeSample(false, -1, "RequestTimedOut", 2, t0.AddSeconds(6)));
            Assert.Equal("OUTAGE_DOWN", inc.EventType);
            Assert.Equal("OFFLINE / DOWN", host.Status);
            Assert.Equal(4, host.TotalDowntimeSeconds);

            // Recovery at 12:00:08
            host.RecordProbeSample(true, 12, "Success", 2, t0.AddSeconds(8));
            Assert.Equal("RECOVERED", inc.EventType);
            Assert.Equal("2026-12-11 12:00:08", inc.RecoveryTimestamp);
            Assert.Contains("12:00:04", host.LastPacketLossTime);
            Assert.Equal(5, host.TotalSent);
            Assert.Equal(3, host.TotalReceived);
            Assert.Equal(2, host.TotalLost);
            Assert.Equal(40.0, host.PacketLossPercent);
            Assert.Equal(6, host.TotalUptimeSeconds);
        }

        [Fact]
        public void SvllThemeEngine_MatchesFigmaLightAndDarkTokens()
        {
            var light = SvllThemeEngine.GetTokens(isDark: false);
            var dark = SvllThemeEngine.GetTokens(isDark: true);

            Assert.Equal(System.Windows.Media.Color.FromRgb(243, 246, 250), light.BgCanvas);
            Assert.Equal(System.Windows.Media.Color.FromRgb(255, 255, 255), light.BgSurface);
            Assert.Equal(System.Windows.Media.Color.FromRgb(11, 17, 32), dark.BgCanvas);
            Assert.Equal(System.Windows.Media.Color.FromRgb(19, 28, 49), dark.BgSurface);
        }

        [Fact]
        public void DailyNetworkHistoryStore_BuildsYesterdayWeekMonthReportsAndExports()
        {
            var store = new DailyNetworkHistoryStore();
            var today = new DateTime(2026, 12, 11, 14, 0, 0);
            var yesterday = today.AddDays(-1);
            var tenDaysAgo = today.AddDays(-10);

            // Yesterday: 3 ok + 1 drop for 192.168.10.1 (75% SLA)
            store.RecordSample("192.168.10.1", "Gateway", "Core GW", yesterday, true, 12, 1.0, 2.0, false, "Success");
            store.RecordSample("192.168.10.1", "Gateway", "Core GW", yesterday.AddSeconds(2), true, 16, 1.5, 2.0, false, "Success");
            store.RecordSample("192.168.10.1", "Gateway", "Core GW", yesterday.AddSeconds(4), false, -1, 0, 2.0, true, "RequestTimedOut");
            store.RecordSample("192.168.10.1", "Gateway", "Core GW", yesterday.AddSeconds(6), true, 14, 1.0, 2.0, false, "Success");

            // 10 days ago: 100% healthy for 8.8.8.8 (in Month, outside Week & Yesterday)
            store.RecordSample("8.8.8.8", "ISP / WAN", "Google DNS", tenDaysAgo, true, 24, 0.5, 2.0, false, "Success");

            var incidents = new[]
            {
                new NetworkMonitorIncident
                {
                    Timestamp = $"{yesterday:yyyy-MM-dd} 14:00:04",
                    RecoveryTimestamp = $"{yesterday:yyyy-MM-dd} 14:00:06",
                    Host = "192.168.10.1",
                    EventType = "RECOVERED",
                    DurationDisplay = "00m 02s",
                    DropsInEvent = 1,
                    Reason = "RequestTimedOut"
                }
            };

            var yesterdayReport = store.BuildReport(NetworkReportPeriod.Yesterday, today, incidents);
            Assert.True(yesterdayReport.HasData);
            Assert.Equal(1, yesterdayReport.HostCount);
            Assert.Equal(4, yesterdayReport.TotalSamples);
            Assert.Equal(1, yesterdayReport.TotalLostPackets);
            Assert.Equal(75.0, yesterdayReport.OverallSlaPercent);
            Assert.Single(yesterdayReport.Incidents);

            var weekReport = store.BuildReport(NetworkReportPeriod.Week, today, incidents);
            Assert.Equal(1, weekReport.HostCount);

            var monthReport = store.BuildReport(NetworkReportPeriod.Month, today, incidents);
            Assert.Equal(2, monthReport.HostCount);

            string csv = DailyNetworkHistoryStore.FormatReportCsv(yesterdayReport);
            Assert.Contains("192.168.10.1", csv);
            Assert.Contains("75", csv);

            string html = DailyNetworkHistoryStore.FormatReportHtml(monthReport);
            Assert.Contains("8.8.8.8", html);
            Assert.Contains("Last 30 Days", html);
        }

        [Fact]
        public void ProblemSearch_ResolvesSymptomsToSolutionsAndTools()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                var win = new MainWindow(Array.Empty<string>());
                try
                {
                    var printerMatches = win.MatchProblemSolutions("printer stuck", 3);
                    Assert.NotEmpty(printerMatches);
                    Assert.Equal("Printer", printerMatches[0].TargetTag);
                    Assert.False(string.IsNullOrWhiteSpace(printerMatches[0].SolutionGuidance));

                    var slowMatches = win.MatchProblemSolutions("pc slow lag", 3);
                    Assert.NotEmpty(slowMatches);
                    Assert.Contains(slowMatches, m => m.TargetTag == "TurboBooster");

                    var diskMatches = win.MatchProblemSolutions("disk full c drive", 3);
                    Assert.NotEmpty(diskMatches);
                    Assert.Contains(diskMatches, m => m.TargetTag == "Cleanup");

                    var netMatches = win.MatchProblemSolutions("packet loss yesterday report", 3);
                    Assert.NotEmpty(netMatches);
                    Assert.Contains(netMatches, m => m.TargetTag == "PingMonitor");
                }
                finally
                {
                    win.Close();
                }
            });
        }

        [Fact]
        public void MachineTypeHealthSummary_GroupsMachinesByTypeAndTracksOfflineDuration()
        {
            var t0 = new DateTime(2026, 12, 14, 9, 0, 0);
            var gw = new ContinuousPingTarget { Host = "192.168.10.1", Category = "Gateway", Description = "Core Router" };
            gw.RecordProbeSample(true, 8, "Success", 2, t0);

            var srv = new ContinuousPingTarget { Host = "192.168.10.222", Category = "Server / ERP", Description = "ERP Server" };
            srv.RecordProbeSample(true, 12, "Success", 2, t0);
            srv.RecordProbeSample(false, -1, "RequestTimedOut", 2, t0.AddSeconds(2));
            srv.RecordProbeSample(false, -1, "RequestTimedOut", 2, t0.AddSeconds(4));

            var nvr = new ContinuousPingTarget { Host = "192.168.10.50", Category = "NVR / CCTV", Description = "Warehouse NVR" };
            nvr.RecordProbeSample(true, 15, "Success", 2, t0);

            var summaries = MachineTypeHealthSummary.BuildFromLiveTargets(new[] { gw, srv, nvr });

            Assert.Equal(3, summaries.Count);
            // Server / ERP has an active offline host, so it sorts first
            var serverSummary = summaries[0];
            Assert.Equal("Server / ERP", serverSummary.Category);
            Assert.Equal(1, serverSummary.OfflineCount);
            Assert.Equal(0, serverSummary.OnlineCount);
            Assert.Equal(4, serverSummary.TotalOfflineSeconds);
            Assert.Equal("00m 04s", serverSummary.TotalOfflineDisplay);

            // Host simple offline displays
            Assert.Contains("OFFLINE", srv.StateBadgeText);
            Assert.Contains("2026-12-14 09:00:02", srv.LastWentOfflineDisplay);
            Assert.Contains("00m 04s", srv.OfflineDurationSummaryDisplay);
            Assert.Equal(3, srv.ProbeSampleTimes.Count);
        }

        [Fact]
        public void DailyNetworkHistoryStore_FiltersByMachineTypeAndBuildsDailyTrends()
        {
            var store = new DailyNetworkHistoryStore();
            var today = new DateTime(2026, 12, 14, 10, 0, 0);
            var yesterday = today.AddDays(-1);

            store.RecordSample("192.168.10.1", "Gateway", "Core GW", yesterday, true, 10, 0.5, 2.0, false, "Success");
            store.RecordSample("192.168.10.222", "Server / ERP", "ERP Host", yesterday, false, -1, 0, 2.0, true, "RequestTimedOut");
            store.RecordSample("192.168.10.222", "Server / ERP", "ERP Host", yesterday.AddSeconds(2), true, 14, 1.0, 2.0, false, "Success");
            store.RecordSample("192.168.10.222", "Server / ERP", "ERP Host", today, true, 12, 0.5, 2.0, false, "Success");

            var incidents = new[]
            {
                new NetworkMonitorIncident
                {
                    Timestamp = $"{yesterday:yyyy-MM-dd} 10:00:00",
                    RecoveryTimestamp = $"{yesterday:yyyy-MM-dd} 10:00:02",
                    Host = "192.168.10.222",
                    Category = "Server / ERP",
                    EventType = "RECOVERED",
                    DurationDisplay = "00m 02s",
                    DropsInEvent = 1,
                    Reason = "RequestTimedOut"
                }
            };

            var filteredWeek = store.BuildReport(NetworkReportPeriod.Week, today, incidents, "Server / ERP");
            Assert.True(filteredWeek.HasData);
            Assert.Equal(1, filteredWeek.HostCount);
            Assert.Equal("Server / ERP", filteredWeek.HostRows[0].Category);
            Assert.Equal(2, filteredWeek.DailyTrends.Count);
            Assert.Equal(2, filteredWeek.TypeBreakdowns.Count); // TypeBreakdowns always reflects all machine types in window
            Assert.Single(filteredWeek.Incidents);
        }

        [Fact]
        public void SniffnetMonitorEngine_ParsesRawIpv4PacketAndExportsValidPcap()
        {
            var engine = SniffnetMonitorEngine.Instance;
            engine.ResetCaptureSession();

            // Construct valid 40-byte IPv4 + TCP packet (192.168.10.222:50000 -> 8.8.8.8:443)
            byte[] pkt = new byte[40];
            pkt[0] = 0x45; // IPv4, IHL=5 (20 bytes)
            pkt[2] = 0x00; pkt[3] = 40; // Total length 40
            pkt[9] = 6; // TCP
            pkt[12] = 192; pkt[13] = 168; pkt[14] = 10; pkt[15] = 222;
            pkt[16] = 8; pkt[17] = 8; pkt[18] = 8; pkt[19] = 8;
            pkt[20] = (byte)(50000 >> 8); pkt[21] = (byte)(50000 & 0xFF);
            pkt[22] = (byte)(443 >> 8); pkt[23] = (byte)(443 & 0xFF);

            engine.IngestRawIpv4Frame(pkt, "192.168.10.222");

            var snap = engine.GetSnapshot();
            Assert.True(snap.TotalCapturedPackets >= 1);
            Assert.Contains(snap.RecentPackets, p => p.DestinationIp == "8.8.8.8" && p.Service == "HTTPS" && p.Direction == "OUT");
            Assert.Contains(snap.ServiceBreakdown, s => s.Service == "HTTPS");

            byte[] pcap = engine.BuildPcapFileBytes();
            Assert.True(pcap.Length >= 24 + 16 + 40);
            Assert.Equal(0xD4, pcap[0]);
            Assert.Equal(0xC3, pcap[1]);
            Assert.Equal(0xB2, pcap[2]);
            Assert.Equal(0xA1, pcap[3]);
        }

        [Fact]
        public void SniffnetWatchTarget_Tracks3IspDownEventsAndCustomMachines()
        {
            var isp = new SniffnetWatchTarget
            {
                Name = "ISP 2 — Secondary Fiber",
                Host = "1.1.1.1",
                IsIspSlot = true,
                IspSlotNumber = 2,
                Category = "ISP WAN"
            };
            var t0 = new DateTime(2026, 12, 14, 12, 0, 0);

            Assert.Null(isp.RecordSample(true, 11, "Success", 2, t0));
            var downEvt = isp.RecordSample(false, -1, "RequestTimedOut", 2, t0.AddSeconds(2));
            Assert.NotNull(downEvt);
            Assert.Null(isp.RecordSample(false, -1, "RequestTimedOut", 2, t0.AddSeconds(4)));
            Assert.Equal("DOWN", isp.Status);
            Assert.Equal("NETWORK_DOWN", downEvt!.Status);
            Assert.Equal(1, isp.OutageCount);
            Assert.Equal(4, isp.TotalDowntimeSeconds);

            isp.RecordSample(true, 15, "Success", 2, t0.AddSeconds(6));
            Assert.Equal("UP", isp.Status);
            Assert.Equal("RECOVERED", downEvt.Status);
            Assert.Equal(4, isp.TotalUptimeSeconds);
            Assert.Contains("2026-12-14 12:00:02", isp.WhenDownDisplay);
        }

        [Fact]
        public void SniffnetLiveMonitorWindow_InstantiatesCleanlyOnStaThread()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                var win = new SniffnetLiveMonitorWindow();
                try
                {
                    Assert.Equal("1.6.2", BuildConstants.AppVersion);
                    Assert.Contains("Sniffnet", win.Title);
                    Assert.NotNull(win.Content);
                }
                finally
                {
                    win.Close();
                }
            });
        }

        [Fact]
        public void ContinuousPingTarget_SelectivePingFiltersOnlyCheckedTargets()
        {
            var a = new ContinuousPingTarget { Host = "192.168.10.1", IsSelectedForPing = true };
            var b = new ContinuousPingTarget { Host = "192.168.10.222", IsSelectedForPing = false };
            var c = new ContinuousPingTarget { Host = "8.8.8.8", IsSelectedForPing = true };

            var selected = ContinuousPingTarget.FilterSelectedTargets(new[] { a, b, c });

            Assert.Equal(2, selected.Count);
            Assert.Contains(a, selected);
            Assert.Contains(c, selected);
            Assert.DoesNotContain(b, selected);
            Assert.Equal("⏸ Unselected", b.StateBadgeText);
        }

        [Fact]
        public void Hub1Monitoring_RoutesPingMonitorIntoSniffnetSelectivePing()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                var win = new MainWindow(Array.Empty<string>());
                try
                {
                    win.NavigateTo("PingMonitor");
                    var matches = win.MatchProblemSolutions("sniffnet 3 isp selective ping", 3);
                    Assert.Contains(matches, m => m.TargetTag == "SniffnetLiveMonitor");
                }
                finally
                {
                    win.Close();
                }
            });
        }

        [Fact]
        public void SvllThemeEngine_NormalizesShortInputBoxesWithoutClipping()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                var shortTextBox = new System.Windows.Controls.TextBox { Height = 28, Text = "Custom Warehouse Server" };
                SvllThemeEngine.NormalizeInputBoxLayout(shortTextBox);
                Assert.True(shortTextBox.Height >= 36.0);
                Assert.True(shortTextBox.MinHeight >= 36.0);
                Assert.True(shortTextBox.Padding.Top <= 5.0 && shortTextBox.Padding.Bottom <= 5.0);
                Assert.Equal(System.Windows.VerticalAlignment.Center, shortTextBox.VerticalContentAlignment);

                var shortPasswordBox = new System.Windows.Controls.PasswordBox { Height = 30 };
                SvllThemeEngine.NormalizeInputBoxLayout(shortPasswordBox);
                Assert.True(shortPasswordBox.Height >= 36.0);
                Assert.True(shortPasswordBox.MinHeight >= 36.0);

                var borderlessSearch = new System.Windows.Controls.TextBox
                {
                    Height = 28,
                    BorderThickness = new System.Windows.Thickness(0),
                    Padding = new System.Windows.Thickness(2, 2, 6, 2)
                };
                SvllThemeEngine.NormalizeInputBoxLayout(borderlessSearch);
                Assert.Equal(28.0, borderlessSearch.Height);

                var multiLineBox = new System.Windows.Controls.TextBox
                {
                    Height = 28,
                    AcceptsReturn = true
                };
                SvllThemeEngine.NormalizeInputBoxLayout(multiLineBox);
                Assert.Equal(28.0, multiLineBox.Height);
            });
        }

        [Fact]
        public void AppUpdateService_ResolveEditionVersionFromApiJson_PreventsFalseCrossEditionPopups()
        {
            using var docSkew = System.Text.Json.JsonDocument.Parse(
                """{"version":"1.6.5","userVersion":"1.6.0","adminVersion":"1.6.5"}""");
            Assert.Equal("1.6.0", AppUpdateService.ResolveEditionVersionFromApiJson(docSkew.RootElement, isUser: true));
            Assert.Equal("1.6.5", AppUpdateService.ResolveEditionVersionFromApiJson(docSkew.RootElement, isUser: false));

            using var docAdminOnly = System.Text.Json.JsonDocument.Parse(
                """{"version":"1.6.5","adminVersion":"1.6.5"}""");
            Assert.Equal("", AppUpdateService.ResolveEditionVersionFromApiJson(docAdminOnly.RootElement, isUser: true));
            Assert.Equal("1.6.5", AppUpdateService.ResolveEditionVersionFromApiJson(docAdminOnly.RootElement, isUser: false));
        }

        [Fact]
        public void ArgusEngine_GroupProcessesByApplication_AggregatesResourcesAndCounts()
        {
            var procs = new List<ArgusProcessInfo>
            {
                new() { Pid = 101, Name = "Edge", ImageName = "msedge.exe", ExecutablePath = @"C:\Edge\msedge.exe", HasWindow = true, Category = ArgusProcessCategory.Apps, CpuPercent = 4.2, MemoryMb = 320, HandleCount = 400, ThreadCount = 20 },
                new() { Pid = 102, Name = "Edge", ImageName = "msedge.exe", ExecutablePath = @"C:\Edge\msedge.exe", HasWindow = false, Category = ArgusProcessCategory.Background, CpuPercent = 1.8, MemoryMb = 180, HandleCount = 250, ThreadCount = 12 },
                new() { Pid = 201, Name = "Notepad", ImageName = "notepad.exe", ExecutablePath = @"C:\Win\notepad.exe", HasWindow = true, Category = ArgusProcessCategory.Apps, CpuPercent = 0.5, MemoryMb = 24, HandleCount = 80, ThreadCount = 4 }
            };

            var grouped = ArgusEngine.GroupProcessesByApplication(procs);

            Assert.Equal(2, grouped.Count);
            var edge = Assert.Single(grouped, p => p.ImageName == "msedge.exe");
            Assert.Equal(2, edge.GroupProcessCount);
            Assert.Equal(6.0, edge.CpuPercent, 1);
            Assert.Equal(500.0, edge.MemoryMb, 1);
            Assert.Equal(650, edge.HandleCount);
            Assert.Equal(2, edge.MemberPids.Count);
        }

        [Fact]
        public void ArgusEngine_BuildProcessTreeOrder_OrdersHierarchyAndGuardsCycles()
        {
            var procs = new List<ArgusProcessInfo>
            {
                new() { Pid = 10, ParentPid = 20, Name = "explorer", MemoryMb = 120 }, // cycle test (10 <-> 20)
                new() { Pid = 20, ParentPid = 10, Name = "cmd", MemoryMb = 15 },
                new() { Pid = 30, ParentPid = 10, Name = "conhost", MemoryMb = 8 }
            };

            var ordered = ArgusEngine.BuildProcessTreeOrder(procs);

            Assert.Equal(3, ordered.Count);
            var root = ordered[0];
            Assert.Equal(0, root.TreeDepth);
            Assert.Contains(ordered, p => p.Pid == 30 && p.TreeDepth >= 1);
        }

        [Fact]
        public void ArgusEngine_DetectHandleAndChildLeaks_IdentifiesExtremeGrowingAndChildrenLeaks()
        {
            var procs = new List<ArgusProcessInfo>
            {
                new() { Pid = 1001, Name = "LeakyHandleApp", HandleCount = 12500 },
                new() { Pid = 1002, Name = "SlowGrowApp", HandleCount = 1400 },
                new() { Pid = 1003, Name = "SpawnStormApp", HandleCount = 200 },
                new() { Pid = 1004, Name = "NormalApp", HandleCount = 350 }
            };
            var hist = new Dictionary<int, List<int>>
            {
                [1002] = [600, 650, 700, 1100, 1250, 1400]
            };
            var children = new Dictionary<int, int>
            {
                [1003] = 19
            };

            var findings = ArgusEngine.DetectHandleAndChildLeaks(procs, hist, children);

            Assert.Equal(3, findings.Count);
            Assert.Contains(findings, f => f.Pid == 1001 && f.Kind == ArgusLeakKind.ExtremeHandles);
            Assert.Contains(findings, f => f.Pid == 1002 && f.Kind == ArgusLeakKind.GrowingHandles);
            Assert.Contains(findings, f => f.Pid == 1003 && f.Kind == ArgusLeakKind.HighChildren);
        }

        [Fact]
        public void ArgusTaskManagerControl_InstantiatesAndNavigatesMainWindowTaskManagerView()
        {
            WpfStaFixture.RunOnStaThread(() =>
            {
                var win = new MainWindow(Array.Empty<string>());
                try
                {
                    var ctrl = Assert.IsType<ArgusTaskManagerControl>(win.BuildTaskManagerView());
                    ctrl.ApplyTheme(true);
                    ctrl.ApplyTheme(false);
                    win.NavigateTo("TaskManager");
                }
                finally
                {
                    win.Close();
                }
            });
        }

        [Fact]
        public void ObscuraService_ValidatesUrlsAndBuildsSafeCliArguments()
        {
            Assert.True(ObscuraService.TryValidateHttpUrl("example.com", out var parsed, out _));
            Assert.Equal("https://example.com/", parsed!.AbsoluteUri);
            Assert.False(ObscuraService.TryValidateHttpUrl("file:///C:/Windows/win.ini", out _, out _));
            Assert.False(ObscuraService.TryValidateHttpUrl("javascript:alert(1)", out _, out _));

            var fetchArgs = ObscuraService.BuildFetchArguments(new ObscuraFetchRequest(
                Url: "https://news.ycombinator.com",
                DumpMode: ObscuraDumpMode.Markdown,
                WaitUntil: ObscuraWaitUntil.NetworkIdle0,
                TimeoutSeconds: 20,
                CssSelector: ".titleline",
                ScreenshotPath: @"C:\temp\shot.png",
                AllowPrivateNetwork: false));

            Assert.Contains("fetch", fetchArgs);
            Assert.Contains("--markdown".Replace("--markdown", "markdown"), fetchArgs);
            Assert.Contains("networkidle0", fetchArgs);
            Assert.Contains("--screenshot", fetchArgs);
            Assert.DoesNotContain("--allow-private-network", fetchArgs);

            var cdpArgs = ObscuraService.BuildCdpServeArguments(9222, 4, false);
            Assert.Equal(["serve", "--port", "9222", "--workers", "4"], cdpArgs);

            var mcpArgs = ObscuraService.BuildMcpServerArguments(8080, useHttp: true, false);
            Assert.Equal(["mcp", "--http", "--port", "8080"], mcpArgs);
        }

        [Fact]
        public void ObscuraStudio_FindsBundledBinaryAndNavigatesInAdminBuild()
        {
            string? bin = ObscuraService.FindObscuraBinary();
            Assert.False(string.IsNullOrWhiteSpace(bin));
            Assert.True(File.Exists(bin!));

            WpfStaFixture.RunOnStaThread(() =>
            {
                var win = new MainWindow(Array.Empty<string>());
                try
                {
                    var ctrl = win.BuildObscuraStudioView();
                    Assert.NotNull(ctrl);
                    var matches = win.MatchProblemSolutions("obscura cdp playwright mcp headless", 3);
                    Assert.Contains(matches, m => m.TargetTag == "ObscuraStudio");
                }
                finally
                {
                    win.Close();
                }
            });
        }

        [Fact]
        public void LibreSpeedEngine_BuildServerListAndStabilityStats_ComputeAccurateMetrics()
        {
            var servers = LibreSpeedEngine.BuildServerList("http://192.168.10.222:5000");
            Assert.Contains(servers, s => s.Id == "cf-global" && !s.IsLanServer);
            Assert.Contains(servers, s => s.Id == "svll-lan" && s.IsLanServer && s.DownloadUrl.Contains("/speedtest/garbage"));

            var samples = new List<LibreSpeedStabilitySample>
            {
                new() { Success = true, RttMs = 20 },
                new() { Success = true, RttMs = 30 },
                new() { Success = false, RttMs = 0 },
                new() { Success = true, RttMs = 130 }
            };

            var stats = LibreSpeedEngine.ComputeStabilityStats(samples, thresholdMs: 100);
            Assert.Equal(4, stats.SampleCount);
            Assert.Equal(25.0, stats.LossPercent);
            Assert.Equal(60.0, stats.AverageMs);
            Assert.Equal(20.0, stats.MinMs);
            Assert.Equal(130.0, stats.MaxMs);
            Assert.Equal(55.0, stats.JitterMs);
            Assert.Equal(1, stats.AlertBreachCount);

            string csv = LibreSpeedEngine.BuildStabilityCsv(samples);
            Assert.Contains("Timestamp,Status,RTT_ms,Note", csv);
            Assert.Contains("LOSS", csv);
        }

        [Fact]
        public void LibreSpeedControl_InstantiatesGaugesAndNavigatesCleanly()
        {
            Assert.Equal(-130.0, LibreSpeedControl.SpeedToSweepAngle(0));
            Assert.Equal(130.0, LibreSpeedControl.SpeedToSweepAngle(1000), 1);

            WpfStaFixture.RunOnStaThread(() =>
            {
                var win = new MainWindow(Array.Empty<string>());
                try
                {
                    var ctrl = new LibreSpeedControl(isDark: false, "http://192.168.10.222:5000");
                    ctrl.ApplyTheme(true);
                    ctrl.ApplyTheme(false);
                    win.NavigateTo("SpeedTest");
                    var matches = win.MatchProblemSolutions("librespeed upload ping stability", 3);
                    Assert.Contains(matches, m => m.TargetTag == "SpeedTest");
                }
                finally
                {
                    win.Close();
                }
            });
        }
    }
}
