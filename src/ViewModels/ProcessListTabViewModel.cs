using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using PortHawk.Mvvm;
using PortHawk.Services;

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

    /// <summary>Handles a Kill click. The termination itself is wired up in Phase 5.</summary>
    protected virtual void OnKillRequested(ProcessRowViewModel row)
    {
        // Placeholder until Phase 5 adds confirmation + elevate-on-demand kill.
    }

    /// <summary>Re-runs the current search (used after a kill).</summary>
    protected void Refresh() => Application.Current.Dispatcher.InvokeAsync(async () => await RunSearchAsync());
}
