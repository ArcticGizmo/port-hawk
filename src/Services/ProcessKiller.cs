using System.ComponentModel;
using System.Diagnostics;

namespace PortHawk.Services;

public enum KillOutcome
{
    /// <summary>The process was terminated.</summary>
    Success,
    /// <summary>The process had already exited (or the PID no longer exists).</summary>
    AlreadyGone,
    /// <summary>Elevation was required but the user declined the UAC prompt.</summary>
    Cancelled,
    /// <summary>Termination failed for some other reason.</summary>
    Failed,
}

/// <summary>
/// Terminates a process, elevating on demand. A direct <see cref="Process.Kill()"/> is tried first;
/// if that's denied (process owned by another user or SYSTEM), Port Hawk relaunches itself elevated
/// with <c>--kill &lt;pid&gt;</c> so only the kill runs with admin rights.
/// </summary>
public static class ProcessKiller
{
    /// <summary>Exit code the elevated instance uses to signal "process was already gone".</summary>
    public const int ExitAlreadyGone = 2;

    const int ERROR_ACCESS_DENIED = 5;
    const int ERROR_CANCELLED = 1223;

    /// <summary>Terminates <paramref name="pid"/>, escalating to an elevated relaunch if denied.</summary>
    public static KillOutcome Kill(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill();
            p.WaitForExit(5000);
            return KillOutcome.Success;
        }
        catch (ArgumentException) { return KillOutcome.AlreadyGone; }      // no such PID
        catch (InvalidOperationException) { return KillOutcome.AlreadyGone; } // already exited
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_ACCESS_DENIED)
        {
            return Elevate(pid);
        }
        catch (Win32Exception)
        {
            return KillOutcome.Failed;
        }
    }

    static KillOutcome Elevate(int pid)
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return KillOutcome.Failed;

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = $"--kill {pid}",
            UseShellExecute = true, // required for the runas verb
            Verb = "runas",
        };
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return KillOutcome.Failed;
            p.WaitForExit();
            return p.ExitCode switch
            {
                0 => KillOutcome.Success,
                ExitAlreadyGone => KillOutcome.AlreadyGone,
                _ => KillOutcome.Failed,
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_CANCELLED)
        {
            return KillOutcome.Cancelled; // user dismissed the UAC prompt
        }
        catch
        {
            return KillOutcome.Failed;
        }
    }

    /// <summary>
    /// Entry point for the elevated relaunch: kill the PID and return a process exit code
    /// (0 = killed, <see cref="ExitAlreadyGone"/> = already gone, 1 = failed).
    /// </summary>
    public static int KillFromCommandLine(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill();
            p.WaitForExit(5000);
            return 0;
        }
        catch (ArgumentException) { return ExitAlreadyGone; }
        catch (InvalidOperationException) { return ExitAlreadyGone; }
        catch { return 1; }
    }
}
