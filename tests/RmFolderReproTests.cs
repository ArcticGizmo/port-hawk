using System.Diagnostics;
using System.IO;
using PortHawk.Services;
using Xunit;

namespace PortHawk.Tests;

public class RmFolderTests
{
    [Fact]
    public void GetProcessesUsing_FolderWithLockedFileInside_ReportsThisProcess()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_folder").FullName;
        string nested = Directory.CreateDirectory(Path.Combine(dir, "nested")).FullName;
        string file = Path.Combine(nested, "locked.bin");
        File.WriteAllText(file, "x");
        try
        {
            // Lock a file inside a subfolder; scanning the top folder should find this process.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            var processes = RestartManager.GetProcessesUsing(dir);

            int me = Process.GetCurrentProcess().Id;
            Assert.Contains(processes, p => p.Pid == me);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void GetProcessesUsing_FolderWithNoLockedFiles_ReportsNothing()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_folder_empty").FullName;
        File.WriteAllText(Path.Combine(dir, "idle.txt"), "x"); // present but not held open
        try
        {
            Assert.Empty(RestartManager.GetProcessesUsing(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void GetProcessesUsing_EmptyFolder_ReportsNothing()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_folder_none").FullName;
        try
        {
            Assert.Empty(RestartManager.GetProcessesUsing(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
