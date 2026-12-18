using System.Threading.Tasks;
using System.Windows;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private ArgusTaskManagerControl? _argusTaskManagerControl;

    public UIElement BuildTaskManagerView()
    {
        _argusTaskManagerControl = new ArgusTaskManagerControl(IsDarkMode, async () =>
        {
            await ExecuteTurboBoostAsync();
        });
        return _argusTaskManagerControl;
    }

    private void ShutdownArgusTaskManager()
    {
        try
        {
            ArgusEngine.Instance.StopSampling();
        }
        catch { }
    }
}
