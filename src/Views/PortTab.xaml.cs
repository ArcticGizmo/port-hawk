using System.Windows.Controls;
using PortHawk.ViewModels;

namespace PortHawk.Views;

public partial class PortTab : UserControl
{
    public PortTab()
    {
        InitializeComponent();
        DataContext = new PortTabViewModel();
    }
}
