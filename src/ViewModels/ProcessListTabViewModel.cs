using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using PortHawk.Mvvm;
using PortHawk.Services;
using PortHawk.Views;

namespace PortHawk.ViewModels;

/// <summary>One process to show, plus any tab-specific context (e.g. protocol/state for a port).</summary>
public record ProcessMatch(int Pid, string? Detail = null);

/// <summary>
/// Shared behaviour for the two tabs: validate the query, run the (background) lookup, turn PIDs
/// into rows via <see cref="ProcessInspector"/>, and drive the results state. Subclasses supply the
/// validation and the actual lookup.
/// </summary>
public abstract class ProcessListTabViewModel : ObservableObject
{
    protected ProcessListTabViewModel()
    {
        SearchCommand = new RelayCommand(async () => await RunSearchAsync());
    }

    public ObservableCollection<ProcessRowViewModel> Results { get; } = new();

    public ICommand SearchCommand { get; }

    ResultsState _state = ResultsState.Idle;
    public ResultsState State { get => _state; set => SetProperty(ref _state, value); }

    string _statusMessage = "";
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

    /// <summary>Validates the current query. Returns false and an error message if it can't run.</summary>
    protected abstract bool TryValidate(out string error);

    /// <summary>Runs the lookup off the UI thread and returns the matching processes.</summary>
    protected abstract IReadOnlyList<ProcessMatch> Lookup();

    /// <summary>Message shown when a valid search returns no processes.</summary>
    protected abstract string EmptyResultMessage { get; }

    public async Task RunSearchAsync()
    {
        if (!TryValidate(out string error))
        {
            Results.Clear();
            StatusMessage = error;
            State = ResultsState.Empty;
            return;
        }

        State = ResultsState.Loading;
        try
        {
            var matches = await Task.Run(Lookup);
            var rows = await Task.Run(() => matches.Select(BuildRow).ToList());

            Results.Clear();
            foreach (var row in rows) Results.Add(row);

            if (Results.Count == 0)
            {
                StatusMessage = EmptyResultMessage;
                State = ResultsState.Empty;
            }
            else
            {
                State = ResultsState.Results;
            }
        }
        catch (Exception ex)
        {
            Results.Clear();
            StatusMessage = ex.Message;
            State = ResultsState.Empty;
        }
    }

    ProcessRowViewModel BuildRow(ProcessMatch match)
    {
        var d = ProcessInspector.Inspect(match.Pid);
        var row = new ProcessRowViewModel(match.Pid)
        {
            DisplayName = d.Name,
            ExecutablePath = d.Path ?? "(path unavailable)",
            OwningUser = d.User,
            Icon = d.Icon,
            Detail = match.Detail,
        };
        row.KillRequested += OnKillRequested;
        return row;
    }

    /// <summary>
    /// Handles a Kill click: confirm, terminate (elevating on demand), then refresh on success.
    /// </summary>
    async void OnKillRequested(ProcessRowViewModel row)
    {
        var owner = Application.Current.MainWindow;
        var dialog = new KillConfirmationWindow(row) { Owner = owner };
        if (dialog.ShowDialog() != true) return;

        var outcome = await Task.Run(() => ProcessKiller.Kill(row.Pid));
        switch (outcome)
        {
            case KillOutcome.Success:
            case KillOutcome.AlreadyGone:
                await RunSearchAsync(); // reflect that the process is gone
                break;
            case KillOutcome.Cancelled:
                break; // user declined the UAC prompt; leave the list as-is
            case KillOutcome.Failed:
                MessageBox.Show(owner,
                    $"Couldn't terminate {row.DisplayName} (PID {row.Pid}).",
                    "Port Hawk", MessageBoxButton.OK, MessageBoxImage.Warning);
                break;
        }
    }
}
