using PortHawk.Services;

namespace PortHawk.ViewModels;

/// <summary>The Ports tab: find processes using a given port (TCP/UDP, IPv4/IPv6).</summary>
public class PortTabViewModel : ProcessListTabViewModel
{
    string _portText = "";
    public string PortText { get => _portText; set => SetProperty(ref _portText, value); }

    int _port; // set by TryValidate, read by Lookup

    protected override string EmptyResultMessage => $"No processes are using port {_port}.";

    protected override bool TryValidate(out string error)
    {
        string text = PortText?.Trim() ?? "";
        if (string.IsNullOrEmpty(text))
        {
            error = "Enter a port number.";
            return false;
        }
        if (!int.TryParse(text, out int port) || port < 1 || port > 65535)
        {
            error = "Enter a port between 1 and 65535.";
            return false;
        }
        _port = port;
        error = "";
        return true;
    }

    protected override IReadOnlyList<ProcessMatch> Lookup()
    {
        var entries = PortLookup.GetProcessesUsing(_port);

        // One row per PID; combine the protocol/state descriptors of every socket it owns.
        return entries
            .GroupBy(e => e.Pid)
            .Select(g => new ProcessMatch(g.Key, string.Join(", ", g.Select(e => e.Descriptor).Distinct())))
            .ToList();
    }
}
