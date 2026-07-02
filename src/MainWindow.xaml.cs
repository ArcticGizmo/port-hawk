using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Interop;
using PortHawk.ViewModels;

namespace PortHawk;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Phase 1 demo: hard-coded rows to prove the styled list renders. Replaced by real
        // lookups in Phases 3–4.
        var demo = new ObservableCollection<ProcessRowViewModel>
        {
            new(4242)
            {
                DisplayName = "notepad",
                ExecutablePath = @"C:\Windows\System32\notepad.exe",
                OwningUser = @"DESKTOP\jon",
            },
            new(9001)
            {
                DisplayName = "MyApp.Server",
                ExecutablePath = @"C:\dev\myapp\bin\MyApp.Server.exe",
                OwningUser = "NT AUTHORITY\\SYSTEM",
                Detail = "TCP • Listening",
            },
        };
        FilesResults.ItemsSource = demo;
        FilesResults.State = ResultsState.Results;

        PortsResults.State = ResultsState.Idle;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.UseDarkTitleBar(hwnd);
    }
}
