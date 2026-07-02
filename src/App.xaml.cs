using System.Windows;
using PortHawk.Services;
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

        // Elevated relaunch to terminate a single process (see ProcessKiller.Elevate): do the kill
        // and exit with a status code, without ever showing the UI.
        if (e.Args.Length >= 2 && e.Args[0] == "--kill" && int.TryParse(e.Args[1], out int pid))
        {
            Shutdown(ProcessKiller.KillFromCommandLine(pid));
            return;
        }

        new MainWindow().Show();
    }
}
