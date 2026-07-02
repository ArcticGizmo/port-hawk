using System.Windows.Controls;
using Microsoft.Win32;
using PortHawk.ViewModels;

namespace PortHawk.Views;

public partial class FileTab : UserControl
{
    readonly FileTabViewModel _vm = new();

    public FileTab()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    void BrowseFile_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select a file", CheckFileExists = true };
        if (dialog.ShowDialog() == true)
            _vm.Path = dialog.FileName;
    }

    void BrowseFolder_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select a folder" };
        if (dialog.ShowDialog() == true)
            _vm.Path = dialog.FolderName;
    }
}
