using System.Diagnostics;
using PortHawk.Services;
using Xunit;

namespace PortHawk.Tests;

public class ProcessKillerTests
{
    static Process StartSleeper()
    {
        // A short-lived child we own, so terminating it needs no elevation.
        var psi = new ProcessStartInfo("cmd.exe", "/c ping -n 20 127.0.0.1 > NUL")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        return Process.Start(psi)!;
    }

    [Fact]
    public void Kill_ProcessWeOwn_Succeeds()
    {
        var child = StartSleeper();
        try
        {
            var outcome = ProcessKiller.Kill(child.Id);

            Assert.Equal(KillOutcome.Success, outcome);
            Assert.True(child.WaitForExit(5000));
        }
        finally
        {
            if (!child.HasExited) child.Kill();
            child.Dispose();
        }
    }

    [Fact]
    public void Kill_NonexistentProcess_ReturnsAlreadyGone()
    {
        var child = StartSleeper();
        int pid = child.Id;
        child.Kill();
        child.WaitForExit(5000);
        child.Dispose();

        // The PID is now free; killing it again should report it's already gone.
        Assert.Equal(KillOutcome.AlreadyGone, ProcessKiller.Kill(pid));
    }

    [Fact]
    public void KillFromCommandLine_ProcessWeOwn_ReturnsZero()
    {
        var child = StartSleeper();
        try
        {
            Assert.Equal(0, ProcessKiller.KillFromCommandLine(child.Id));
            Assert.True(child.WaitForExit(5000));
        }
        finally
        {
            if (!child.HasExited) child.Kill();
            child.Dispose();
        }
    }
}
