using System.Windows;
using Velopack;

namespace PortHawk;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Must run before we touch the UI: when the installer/updater relaunches us with its hook
        // arguments, this handles install/update/uninstall and exits. In normal launches it's a
        // no-op that returns immediately.
        VelopackApp.Build().Run();

        base.OnStartup(e);
    }
}
