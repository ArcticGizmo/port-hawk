using System.Windows.Input;
using System.Windows.Media;
using PortHawk.Mvvm;

namespace PortHawk.ViewModels;

/// <summary>
/// One process shown in a results list: its icon, name, PID, executable path, and owning user,
/// plus a command to terminate it. The actual kill is wired up by the owning tab (Phase 5); this
/// row just raises <see cref="KillRequested"/> when the button is clicked.
/// </summary>
public class ProcessRowViewModel : ObservableObject
{
    public ProcessRowViewModel(int pid)
    {
        Pid = pid;
        KillCommand = new RelayCommand(() => KillRequested?.Invoke(this));
    }

    public int Pid { get; }

    ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set => SetProperty(ref _icon, value); }

    string _displayName = "";
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }

    string _executablePath = "";
    public string ExecutablePath { get => _executablePath; set => SetProperty(ref _executablePath, value); }

    string _owningUser = "";
    public string OwningUser { get => _owningUser; set => SetProperty(ref _owningUser, value); }

    /// <summary>Optional extra context shown under the name (e.g. protocol/state for a port).</summary>
    string? _detail;
    public string? Detail { get => _detail; set => SetProperty(ref _detail, value); }

    public ICommand KillCommand { get; }

    /// <summary>Raised when the user clicks Kill; the owning tab performs the termination.</summary>
    public event Action<ProcessRowViewModel>? KillRequested;
}
