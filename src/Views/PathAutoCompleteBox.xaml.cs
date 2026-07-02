using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PortHawk.Services;

namespace PortHawk.Views;

/// <summary>
/// A textbox that suggests matching files and folders as you type, via a dropdown. Completion is
/// debounced and runs off the UI thread so slow (e.g. network) directories don't freeze typing.
/// Exposes <see cref="Text"/> for two-way binding.
/// </summary>
public partial class PathAutoCompleteBox : UserControl
{
    readonly DispatcherTimer _debounce;
    bool _suppress; // guards against re-suggesting when we set the text ourselves

    public PathAutoCompleteBox()
    {
        InitializeComponent();
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); _ = UpdateSuggestionsAsync(); };
    }

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(PathAutoCompleteBox),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTextChanged));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var box = (PathAutoCompleteBox)d;
        var value = (string)e.NewValue;
        if (box.Input.Text == value) return;

        // External set (binding, Browse button): update the textbox without popping suggestions.
        box._suppress = true;
        box.Input.Text = value;
        box.Input.CaretIndex = value.Length;
        box._suppress = false;
        box.Suggestions.IsOpen = false;
    }

    void Input_TextChanged(object sender, TextChangedEventArgs e)
    {
        Text = Input.Text;
        if (_suppress) return;
        _debounce.Stop();
        _debounce.Start();
    }

    async Task UpdateSuggestionsAsync()
    {
        string query = Input.Text;
        var items = await Task.Run(() => PathAutocomplete.GetSuggestions(query));

        // A newer keystroke may have arrived while we were computing; if so, let its tick win.
        if (Input.Text != query) return;

        if (items.Count == 0 || !Input.IsKeyboardFocusWithin)
        {
            Suggestions.IsOpen = false;
            return;
        }

        List.ItemsSource = items;
        Suggestions.IsOpen = true;
    }

    void Input_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Suggestions.IsOpen && List.Items.Count > 0)
        {
            List.SelectedIndex = 0;
            var item = (ListBoxItem?)List.ItemContainerGenerator.ContainerFromIndex(0);
            item?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Suggestions.IsOpen)
        {
            Suggestions.IsOpen = false;
            e.Handled = true;
        }
    }

    void List_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AcceptSelection();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Suggestions.IsOpen = false;
            Input.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Up && List.SelectedIndex <= 0)
        {
            Suggestions.IsOpen = false;
            Input.Focus();
            Input.CaretIndex = Input.Text.Length;
            e.Handled = true;
        }
    }

    void List_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => AcceptSelection();

    void AcceptSelection()
    {
        if (List.SelectedItem is not string value) return;
        _suppress = true;
        Input.Text = value;
        Input.CaretIndex = value.Length;
        _suppress = false;
        Suggestions.IsOpen = false;
        Input.Focus();
    }
}
