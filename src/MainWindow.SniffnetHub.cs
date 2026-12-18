#if BUILD_ADMIN
using System;
using System.Windows;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private SniffnetLiveMonitorWindow? _standaloneSniffnetWindow;
    private SniffnetLiveMonitorControl? _embeddedSniffnetControl;

    public UIElement BuildSniffnetMonitorView(int initialTab = 0)
    {
        var host = new SniffnetLiveMonitorControl(
            isStandaloneWindow: false,
            darkOverride: null,
            selectivePingViewFactory: () => BuildPingMonitorView(),
            initialTab: initialTab);
        host.OnOpenStandaloneRequested = OpenStandaloneSniffnetWindow;
        _embeddedSniffnetControl = host;
        return host;
    }

    public void OpenStandaloneSniffnetWindow()
    {
        try
        {
            if (_standaloneSniffnetWindow != null && _standaloneSniffnetWindow.IsLoaded)
            {
                if (_standaloneSniffnetWindow.WindowState == WindowState.Minimized)
                    _standaloneSniffnetWindow.WindowState = WindowState.Normal;
                _standaloneSniffnetWindow.Activate();
                return;
            }

            _standaloneSniffnetWindow = new SniffnetLiveMonitorWindow();
            _standaloneSniffnetWindow.Closed += (_, _) => _standaloneSniffnetWindow = null;
            _standaloneSniffnetWindow.Show();
            Log("[SNIFFNET GUI] Launched standalone Sniffnet Live & 3-ISP Monitor window.");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open Sniffnet Monitor window: {ex.Message}", "Sniffnet Monitor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
#endif
