using System.IO;
using PortHawk.Services;

namespace PortHawk.ViewModels;

/// <summary>The Files tab: find processes holding a handle on a given file or folder.</summary>
public class FileTabViewModel : ProcessListTabViewModel
{
    string _path = "";
    public string Path { get => _path; set => SetProperty(ref _path, value); }

    protected override string EmptyResultMessage => Directory.Exists(Path?.Trim() ?? "")
        ? "No processes are holding a file inside this folder open."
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
        var processes = RestartManager.GetProcessesUsing(Path.Trim());
        return processes.Select(p => new ProcessMatch(p.Pid)).ToList();
    }
}
