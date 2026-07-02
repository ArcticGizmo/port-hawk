using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using PortHawk.Services;
using Xunit;
using Xunit.Abstractions;

namespace PortHawk.Tests;

public class HandleScannerTests
{
    readonly ITestOutputHelper _out;
    public HandleScannerTests(ITestOutputHelper o) => _out = o;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr sec,
        uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr h);

    const uint OPEN_EXISTING = 3;
    const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
    const uint FILE_SHARE_ALL = 0x7;

    [Fact]
    public void FindProcessesUsing_DirectoryHandleHeldByThisProcess_IsFoundAsTargetItself()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_dh").FullName;
        // Hold a handle to the directory ITSELF (no file inside is locked).
        IntPtr h = CreateFile(dir, 0, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING,
            FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
        Assert.NotEqual(new IntPtr(-1), h);
        try
        {
            var matches = HandleScanner.FindProcessesUsing(dir);
            int me = Process.GetCurrentProcess().Id;
            _out.WriteLine($"me={me}; matches: " +
                string.Join(", ", matches.Select(m => $"{m.Pid}(self={m.IsTargetItself})")));
            Assert.Contains(matches, m => m.Pid == me && m.IsTargetItself);
        }
        finally
        {
            CloseHandle(h);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FindProcessesUsing_DirectoryNotHeld_DoesNotReportThisProcess()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_dh_free").FullName;
        try
        {
            var matches = HandleScanner.FindProcessesUsing(dir);
            int me = Process.GetCurrentProcess().Id;
            Assert.DoesNotContain(matches, m => m.Pid == me);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FindProcessesUsing_FileHandleUnderDirectory_IsFoundButNotTargetItself()
    {
        string dir = Directory.CreateTempSubdirectory("porthawk_dh_file").FullName;
        string file = Path.Combine(dir, "held.dat");
        File.WriteAllText(file, "x");
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            var matches = HandleScanner.FindProcessesUsing(dir);
            int me = Process.GetCurrentProcess().Id;
            var mine = matches.SingleOrDefault(m => m.Pid == me);
            Assert.NotNull(mine);
            Assert.False(mine!.IsTargetItself); // it's a file under the folder, not the folder itself
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
