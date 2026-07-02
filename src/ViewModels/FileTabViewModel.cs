using System.IO;
using PortHawk.Services;

namespace PortHawk.ViewModels;

/// <summary>The Files tab: find processes holding a handle on a given file or folder.</summary>
public class FileTabViewModel : ProcessListTabViewModel
{
    string _path = "";
    public string Path { get => _path; set => SetProperty(ref _path, value); }

    protected override string EmptyResultMessage => Directory.Exists(Path?.Trim() ?? "")
        ? "No processes are holding this folder or a file inside it open."
        : "No processes currently have this file open.";

    protected override bool TryValidate(out string error)
    {
        string path = Path?.Trim() ?? "";
        if (string.IsNullOrEmpty(path))
        {
            error = "Enter a file or folder path.";
            return false;
        }
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            error = "That path doesn't exist.";
            return false;
        }
        error = "";
        return true;
    }

    protected override IReadOnlyList<ProcessMatch> Lookup()
    {
        string path = Path.Trim();
        bool isDir = Directory.Exists(path);
        var details = new Dictionary<int, string?>();

        // Restart Manager: the file itself, or (for a folder) files locked inside it.
        try
        {
            foreach (var p in RestartManager.GetProcessesUsing(path))
                details.TryAdd(p.Pid, null);
        }
        catch (RestartManagerException) when (isDir)
        {
            // Odd RM failures on folders shouldn't block the handle scan below.
        }

        // Handle scan: catches a process holding the folder handle itself (or any file under it) —
        // the case the Restart Manager can't report. Best-effort; no elevation for same-user procs.
        if (isDir)
        {
            foreach (var m in HandleScanner.FindProcessesUsing(path))
            {
                if (m.IsTargetItself)
                    details[m.Pid] = "Holds this folder open";
                else
                    details.TryAdd(m.Pid, null);
            }
        }

        return details.Select(kv => new ProcessMatch(kv.Key, kv.Value)).ToList();
    }
}
