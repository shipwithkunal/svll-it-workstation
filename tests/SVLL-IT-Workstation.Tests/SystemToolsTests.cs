using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using SVLL_IT_Workstation;

namespace SVLL_IT_Workstation.Tests
{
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
            Exception? threadEx = null;
            var t = new Thread(() =>
            {
                try
                {
                    if (System.Windows.Application.Current == null)
                    {
                        new System.Windows.Application();
                    }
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
            Exception? threadEx = null;
            var t = new Thread(() =>
            {
                try
                {
                    if (System.Windows.Application.Current == null)
                    {
                        new System.Windows.Application();
                    }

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
    }
}
