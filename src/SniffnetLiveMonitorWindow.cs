#if BUILD_ADMIN
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace SVLL_IT_Workstation;

/// <summary>
/// Standalone Sniffnet Live Network Monitor, 3-ISP & 24/7 Selective Ping Window (Admin Only).
/// Shares SniffnetMonitorEngine.Instance with Hub 1 Sniffnet sub-category seamlessly.
/// </summary>
public sealed class SniffnetLiveMonitorWindow : Window
{
    private readonly SniffnetLiveMonitorControl _control;

    public SniffnetLiveMonitorWindow()
    {
        Title = $"SVLL Sniffnet Live Monitor & 24/7 Selective Ping — Admin v{BuildConstants.AppVersion}";
        Width = 1320;
        Height = 820;
        MinWidth = 980;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SvllThemeEngine.ConfigureWindowTypography(this);
        SvllThemeEngine.ApplyWindowTitleBarTheme(this, isDark: true);

        try
        {
            Icon = new BitmapImage(new Uri("pack://application:,,,/svll_brand_logo.png", UriKind.Absolute));
        }
        catch { }

        _control = new SniffnetLiveMonitorControl(
            isStandaloneWindow: true,
            darkOverride: true,
            selectivePingViewFactory: () => MainWindow.Instance?.BuildPingMonitorView()
                ?? new TextBlock { Text = "Main window required for selective ping archive." });
        Content = new Border
        {
            Padding = new Thickness(14),
            Child = _control
        };
        Background = _control.Background;
    }
}
#endif
