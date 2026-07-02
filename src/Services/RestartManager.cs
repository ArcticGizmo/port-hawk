using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace PortHawk.Services;

/// <summary>A process reported by the Restart Manager as using a queried resource.</summary>
public record RmProcess(int Pid, string AppName, DateTime? StartTime);

/// <summary>
/// Wraps the Windows Restart Manager (rstrtmgr.dll) to answer "which processes have this file open?"
/// — the same mechanism behind Explorer's "file in use" dialog. The Restart Manager only accepts
/// file paths (registering a directory path fails with ERROR_ACCESS_DENIED), so for a folder we
/// enumerate the files inside it and report processes holding any of them. That finds the usual
/// "a file in this folder is locked" case, but not a process merely holding the directory handle
/// itself (which the Restart Manager cannot report).
/// </summary>
public static class RestartManager
{
    /// <summary>Cap on files registered for a folder scan, to keep it responsive and bounded.</summary>
    public const int MaxFolderFiles = 10_000;

    /// <summary>
    /// Returns the processes currently using <paramref name="path"/>. For a file, that one file;
    /// for a folder, any file within it (recursively, up to <see cref="MaxFolderFiles"/>).
    /// Throws <see cref="RestartManagerException"/> if the Restart Manager call fails.
    /// </summary>
    public static IReadOnlyList<RmProcess> GetProcessesUsing(string path)
    {
        string[] files = Directory.Exists(path) ? EnumerateFolderFiles(path) : new[] { path };
        if (files.Length == 0) return Array.Empty<RmProcess>(); // empty folder — nothing to check

        var key = new StringBuilder(CCH_RM_SESSION_KEY + 1);
        int rv = RmStartSession(out uint session, 0, key);
        if (rv != 0) throw new RestartManagerException("RmStartSession", rv);

        try
        {
            rv = RmRegisterResources(session, (uint)files.Length, files, 0, null, 0, null);
            if (rv != 0) throw new RestartManagerException("RmRegisterResources", rv);

            uint needed = 0, count = 0;
            rv = RmGetList(session, out needed, ref count, null, out _);

            // Grow the buffer until it's big enough (processes can start between calls).
            while (rv == ERROR_MORE_DATA)
            {
                var array = new RM_PROCESS_INFO[needed];
                count = needed;
                rv = RmGetList(session, out needed, ref count, array, out _);
                if (rv == 0)
                    return Map(array, count);
            }

            if (rv != 0) throw new RestartManagerException("RmGetList", rv);
            return Array.Empty<RmProcess>(); // success with nothing holding the resource
        }
        finally
        {
            RmEndSession(session);
        }
    }

    /// <summary>
    /// Files under <paramref name="folder"/> to register, recursively and capped. Inaccessible
    /// subtrees are skipped rather than throwing.
    /// </summary>
    static string[] EnumerateFolderFiles(string folder)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0, // include hidden/system files — any of them could be the lock
        };
        try
        {
            return Directory.EnumerateFiles(folder, "*", options).Take(MaxFolderFiles).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Array.Empty<string>();
        }
    }

    static IReadOnlyList<RmProcess> Map(RM_PROCESS_INFO[] array, uint count)
    {
        var list = new List<RmProcess>((int)count);
        for (int i = 0; i < count; i++)
        {
            var p = array[i];
            list.Add(new RmProcess(p.Process.dwProcessId, p.strAppName, ToDateTime(p.Process.ProcessStartTime)));
        }
        return list;
    }

    static DateTime? ToDateTime(FILETIME ft)
    {
        long value = ((long)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;
        if (value == 0) return null;
        try { return DateTime.FromFileTime(value); }
        catch { return null; }
    }

    // ── Interop ──────────────────────────────────────────────────────────────────

    const int CCH_RM_SESSION_KEY = 32;
    const int CCH_RM_MAX_APP_NAME = 255;
    const int CCH_RM_MAX_SVC_NAME = 63;
    const int ERROR_MORE_DATA = 234;

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, StringBuilder strSessionKey);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[]? rgsFilenames,
        uint nApplications, RM_UNIQUE_PROCESS[]? rgApplications, uint nServices, string[]? rgsServiceNames);

    [DllImport("rstrtmgr.dll")]
    static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo,
        [In, Out] RM_PROCESS_INFO[]? rgAffectedApps, out uint lpdwRebootReasons);

    [DllImport("rstrtmgr.dll")]
    static extern int RmEndSession(uint pSessionHandle);

    [StructLayout(LayoutKind.Sequential)]
    struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public FILETIME ProcessStartTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_APP_NAME + 1)]
        public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_SVC_NAME + 1)]
        public string strServiceShortName;
        public int ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bRestartable;
    }
}

/// <summary>Raised when a Restart Manager API call returns a non-zero result.</summary>
public class RestartManagerException(string call, int error)
    : Exception($"{call} failed (error {error}).")
{
    public int ErrorCode { get; } = error;
}
