using System.Collections;
using System.Windows;
using System.Windows.Controls;
using PortHawk.ViewModels;

namespace PortHawk.Views;

/// <summary>
/// Renders a list of <see cref="ProcessRowViewModel"/> rows with idle / loading / empty / results
/// states. Shared by both tabs; the owning view model drives <see cref="State"/> and
/// <see cref="ItemsSource"/>.
/// </summary>
public partial class ResultsView : UserControl
{
    public ResultsView()
    {
        InitializeComponent();
    }

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(ResultsView), new PropertyMetadata(null));

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(ResultsState), typeof(ResultsView),
        new PropertyMetadata(ResultsState.Idle));

    public ResultsState State
    {
        get => (ResultsState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public static readonly DependencyProperty EmptyMessageProperty = DependencyProperty.Register(
        nameof(EmptyMessage), typeof(string), typeof(ResultsView),
        new PropertyMetadata("No processes found."));

    public string EmptyMessage
    {
        get => (string)GetValue(EmptyMessageProperty);
        set => SetValue(EmptyMessageProperty, value);
    }

    public static readonly DependencyProperty IdleMessageProperty = DependencyProperty.Register(
        nameof(IdleMessage), typeof(string), typeof(ResultsView),
        new PropertyMetadata(""));

    public string IdleMessage
    {
        get => (string)GetValue(IdleMessageProperty);
        set => SetValue(IdleMessageProperty, value);
    }
}
