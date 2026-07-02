using System.Diagnostics;
using System.IO;
using PortHawk.Services;
using Xunit;

namespace PortHawk.Tests;

public class RestartManagerTests
{
    [Fact]
    public void GetProcessesUsing_FileLockedByThisProcess_ReportsThisProcess()
    {
        string temp = Path.GetTempFileName();
        try
        {
            // Hold an exclusive handle so the Restart Manager sees us as a user of the file.
            using var stream = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            var processes = RestartManager.GetProcessesUsing(temp);

            int me = Process.GetCurrentProcess().Id;
            Assert.Contains(processes, p => p.Pid == me);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact]
    public void GetProcessesUsing_UnlockedFile_ReportsNothing()
    {
        string temp = Path.GetTempFileName();
        try
        {
            // No open handle -> no process should be reported.
            var processes = RestartManager.GetProcessesUsing(temp);
            Assert.Empty(processes);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}

public class PathAutocompleteTests
{
    [Fact]
    public void GetSuggestions_ListsFilesAndFoldersInDirectory()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_ac").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            File.WriteAllText(Path.Combine(dir, "alpha.txt"), "");
            File.WriteAllText(Path.Combine(dir, "beta.txt"), "");

            var all = PathAutocomplete.GetSuggestions(dir + Path.DirectorySeparatorChar);
            Assert.Contains(all, s => s.EndsWith("sub" + Path.DirectorySeparatorChar));
            Assert.Contains(all, s => s.EndsWith("alpha.txt"));
            Assert.Contains(all, s => s.EndsWith("beta.txt"));

            var filtered = PathAutocomplete.GetSuggestions(Path.Combine(dir, "al"));
            Assert.Contains(filtered, s => s.EndsWith("alpha.txt"));
            Assert.DoesNotContain(filtered, s => s.EndsWith("beta.txt"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void GetSuggestions_EmptyInput_ReturnsEmpty()
    {
        Assert.Empty(PathAutocomplete.GetSuggestions(""));
        Assert.Empty(PathAutocomplete.GetSuggestions(null));
    }
}
