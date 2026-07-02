using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using PortHawk.Services;
using Xunit;

namespace PortHawk.Tests;

public class ProcessInspectorTests
{
    static int CurrentPid => Process.GetCurrentProcess().Id;

    [Fact]
    public void QueryImagePath_ForCurrentProcess_ReturnsExistingExe()
    {
        string? path = ProcessInspector.QueryImagePath(CurrentPid);

        Assert.False(string.IsNullOrEmpty(path));
        Assert.True(File.Exists(path), $"expected an existing file, got '{path}'");
        Assert.EndsWith(".exe", path, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void QueryOwningUser_ForCurrentProcess_MatchesCurrentIdentity()
    {
        string? user = ProcessInspector.QueryOwningUser(CurrentPid);
        string expected = WindowsIdentity.GetCurrent().Name;

        Assert.Equal(expected, user, ignoreCase: true);
    }

    [Fact]
    public void QueryImagePath_ForNonexistentPid_ReturnsNull()
    {
        // PID 0 is the System Idle Process; it can't be opened for image-name queries.
        Assert.Null(ProcessInspector.QueryImagePath(0));
    }

    [Fact]
    public void Inspect_ForCurrentProcess_PopulatesNameAndPid()
    {
        ProcessDetails details = ProcessInspector.Inspect(CurrentPid);

        Assert.Equal(CurrentPid, details.Pid);
        Assert.False(string.IsNullOrEmpty(details.Name));
        Assert.False(string.IsNullOrEmpty(details.User));
    }
}
