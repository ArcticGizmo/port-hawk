using System.Windows;
using System.Windows.Interop;
using PortHawk.ViewModels;

namespace PortHawk;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        PortsResults.State = ResultsState.Idle;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.UseDarkTitleBar(hwnd);
    }
}
