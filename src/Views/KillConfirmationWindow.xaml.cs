using System.Windows;
using System.Windows.Interop;
using PortHawk.ViewModels;

namespace PortHawk.Views;

/// <summary>Confirms termination of a process, showing its details. Returns true if the user confirms.</summary>
public partial class KillConfirmationWindow : Window
{
    public KillConfirmationWindow(ProcessRowViewModel row)
    {
        InitializeComponent();
        DataContext = row;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.UseDarkTitleBar(new WindowInteropHelper(this).Handle);
    }

    void Kill_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
