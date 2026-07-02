using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace PortHawk;

public partial class MainWindow : Window
{
    readonly Settings _settings;

    public MainWindow()
    {
        InitializeComponent();

        _settings = Settings.Load();
        RestorePlacement();

        Closing += OnClosing;
    }

    // Swaps the visible view when the nav selection changes.
    void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        bool files = Nav.SelectedIndex != 1;
        FilesView.Visibility = files ? Visibility.Visible : Visibility.Collapsed;
        PortsView.Visibility = files ? Visibility.Collapsed : Visibility.Visible;
    }

    void RestorePlacement()
    {
        if (_settings.Width is > 0 && _settings.Height is > 0)
        {
            Width = _settings.Width.Value;
            Height = _settings.Height.Value;
        }
        if (_settings.Left is { } left && _settings.Top is { } top && IsOnScreen(left, top))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }
        if (_settings.Maximized) WindowState = WindowState.Maximized;

        Nav.SelectedIndex = _settings.TabIndex >= 0 && _settings.TabIndex < Nav.Items.Count
            ? _settings.TabIndex
            : 0;
    }

    // Guard against restoring onto a monitor that's no longer attached.
    static bool IsOnScreen(double left, double top)
        => left + 100 > SystemParameters.VirtualScreenLeft
        && top + 40 > SystemParameters.VirtualScreenTop
        && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
        && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

    void OnClosing(object? sender, CancelEventArgs e)
    {
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds; // the pre-maximize placement
        _settings.Left = bounds.Left;
        _settings.Top = bounds.Top;
        _settings.Width = bounds.Width;
        _settings.Height = bounds.Height;
        _settings.Maximized = WindowState == WindowState.Maximized;
        _settings.TabIndex = Nav.SelectedIndex;
        _settings.Save();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.UseDarkTitleBar(hwnd);
    }
}
