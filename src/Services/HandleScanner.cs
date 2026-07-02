using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PortHawk.Services;

/// <summary>A process found holding a handle to the queried path (or something under it).</summary>
public record HandleMatch(int Pid, string Path, bool IsTargetItself);

/// <summary>
/// Finds processes holding an open handle to a file or directory by enumerating every handle in the
/// system (<c>NtQuerySystemInformation</c>), duplicating the ones we can reach, and resolving each
/// to a filesystem path with <c>GetFinalPathNameByHandle</c>. Unlike the Restart Manager, this can
/// report a process merely holding a <em>directory</em> handle (a shell/terminal parked in the
/// folder, an editor with it open, a server with it as its working directory).
///
/// Path resolution uses <c>GetFinalPathNameByHandle</c> rather than <c>NtQueryObject</c> because the
/// latter can block indefinitely on named-pipe handles (of which a busy machine has hundreds);
/// <c>GetFinalPathNameByHandle</c> fails fast on non-file objects instead. A timeout-guarded worker
/// still backstops the rare handle (e.g. a stalled network file) that blocks anyway.
///
/// Best-effort: handles owned by processes we can't open (other users, SYSTEM, protected) are
/// skipped, so a full picture of those needs Port Hawk to run elevated.
/// </summary>
public static class HandleScanner
{
    // Duplicating a handle with exactly this access mask can block; the well-known mitigation is to
    // skip it before we ever touch it.
    const uint GRANTED_ACCESS_HANG = 0x0012019F;

    public static IReadOnlyList<HandleMatch> FindProcessesUsing(string path)
    {
        bool isDir = Directory.Exists(path);
        string target = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        int me = Environment.ProcessId;

        // A handle to the target itself lets us learn the "File" object-type index cheaply, so the
        // main loop can skip non-file handles (events, mutexes, sections, …) without any syscall.
        IntPtr probe = OpenProbe(path, isDir);
        long probeVal = probe.ToInt64();

        var entries = EnumerateHandles();
        int fileTypeIndex = -1;
        if (probe != INVALID_HANDLE)
        {
            foreach (var e in entries)
                if ((int)e.UniqueProcessId == me && e.HandleValue.ToInt64() == probeVal)
                {
                    fileTypeIndex = e.ObjectTypeIndex;
                    break;
                }
            CloseHandle(probe);
        }

        var results = new Dictionary<int, HandleMatch>();
        var procCache = new Dictionary<int, IntPtr>();
        IntPtr self = GetCurrentProcess();
        using var resolver = new PathResolver();
        try
        {
            foreach (var e in entries)
            {
                int pid = (int)e.UniqueProcessId;
                if (pid <= 4) continue;                                          // Idle / System
                if (pid == me && e.HandleValue.ToInt64() == probeVal) continue;  // our own probe
                if (fileTypeIndex >= 0 && e.ObjectTypeIndex != fileTypeIndex) continue;
                if (e.GrantedAccess == GRANTED_ACCESS_HANG) continue;

                IntPtr src = OpenCached(procCache, pid);
                if (src == IntPtr.Zero) continue;

                if (!DuplicateHandle(src, e.HandleValue, self, out IntPtr dup, 0, false, DUPLICATE_SAME_ACCESS))
                    continue;
                try
                {
                    // GetFileType is cheap and non-blocking; only disk files/dirs have a path worth
                    // resolving, and skipping pipes/char devices here avoids the calls that hang.
                    if (GetFileType(dup) != FILE_TYPE_DISK) continue;

                    string? resolved = resolver.Resolve(dup);
                    if (resolved is null) continue;

                    if (TryMatch(resolved, target, isDir, out bool exact))
                    {
                        if (!results.TryGetValue(pid, out var existing) || (!existing.IsTargetItself && exact))
                            results[pid] = new HandleMatch(pid, resolved, exact);
                    }
                }
                finally { CloseHandle(dup); }
            }
        }
        finally
        {
            foreach (var h in procCache.Values)
                if (h != IntPtr.Zero) CloseHandle(h);
        }

        return results.Values.ToList();
    }

    static bool TryMatch(string resolved, string target, bool targetIsDir, out bool exact)
    {
        exact = string.Equals(resolved, target, StringComparison.OrdinalIgnoreCase);
        if (exact) return true;
        if (!targetIsDir) return false;
        string prefix = target + Path.DirectorySeparatorChar;
        return resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    static IntPtr OpenCached(Dictionary<int, IntPtr> cache, int pid)
    {
        if (cache.TryGetValue(pid, out IntPtr h)) return h;
        h = OpenProcess(PROCESS_DUP_HANDLE, false, pid); // IntPtr.Zero if we can't (other user/SYSTEM)
        cache[pid] = h;
        return h;
    }

    // ── Handle table enumeration ───────────────────────────────────────────────
    static List<SYSTEM_HANDLE_ENTRY> EnumerateHandles()
    {
        int len = 0x100000; // 1 MB; grows as needed
        IntPtr buffer = Marshal.AllocHGlobal(len);
        try
        {
            int status;
            while ((status = NtQuerySystemInformation(SystemExtendedHandleInformation, buffer, len, out _))
                   == STATUS_INFO_LENGTH_MISMATCH)
            {
                Marshal.FreeHGlobal(buffer);
                len *= 2;
                buffer = Marshal.AllocHGlobal(len);
            }
            var list = new List<SYSTEM_HANDLE_ENTRY>();
            if (status != 0) return list;

            long count = Marshal.ReadIntPtr(buffer).ToInt64();
            int entrySize = Marshal.SizeOf<SYSTEM_HANDLE_ENTRY>();
            IntPtr cursor = buffer + IntPtr.Size * 2; // skip NumberOfHandles + Reserved
            for (long i = 0; i < count; i++)
            {
                list.Add(Marshal.PtrToStructure<SYSTEM_HANDLE_ENTRY>(cursor));
                cursor += entrySize;
            }
            return list;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    // ── Path resolution (timeout-guarded) ──────────────────────────────────────
    // GetFinalPathNameByHandle is fast and fails cleanly on non-file objects, but a handle to a
    // stalled network file can still block. Run it on a reusable worker with a timeout; if one
    // blocks, abandon that worker (left parked in the syscall as a harmless background thread) and
    // start a fresh one, so a single bad handle can't stall the scan.
    sealed class PathResolver : IDisposable
    {
        const int TimeoutMs = 250;

        sealed class Worker
        {
            public readonly AutoResetEvent Start = new(false);
            public readonly AutoResetEvent Done = new(false);
            public IntPtr Handle;
            public volatile string? Result;
            public volatile bool Alive = true;
            public Thread Thread = null!;
        }

        Worker? _worker;

        public string? Resolve(IntPtr handle)
        {
            Worker w = _worker ??= StartWorker();
            w.Handle = handle;
            w.Result = null;
            w.Start.Set();
            if (w.Done.WaitOne(TimeoutMs))
                return w.Result;

            w.Alive = false; // stuck — retire it and make a new one next time
            _worker = null;
            return null;
        }

        static Worker StartWorker()
        {
            var w = new Worker();
            w.Thread = new Thread(() =>
            {
                while (w.Alive)
                {
                    w.Start.WaitOne();
                    if (!w.Alive) return;
                    w.Result = GetFinalPath(w.Handle);
                    w.Done.Set();
                }
            })
            { IsBackground = true, Name = "PortHawk-HandlePath" };
            w.Thread.Start();
            return w;
        }

        public void Dispose()
        {
            if (_worker is { } w) { w.Alive = false; w.Start.Set(); }
        }
    }

    static string? GetFinalPath(IntPtr handle)
    {
        var sb = new StringBuilder(512);
        uint rc = GetFinalPathNameByHandle(handle, sb, (uint)sb.Capacity, 0);
        if (rc == 0) return null;          // not a file/dir (pipe, socket, …) or access denied
        if (rc > sb.Capacity)
        {
            sb = new StringBuilder((int)rc);
            rc = GetFinalPathNameByHandle(handle, sb, (uint)sb.Capacity, 0);
            if (rc == 0) return null;
        }
        string p = sb.ToString();
        if (p.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) return @"\\" + p[8..];
        if (p.StartsWith(@"\\?\", StringComparison.Ordinal)) return p[4..];
        return p;
    }

    // ── Interop ────────────────────────────────────────────────────────────────
    const int SystemExtendedHandleInformation = 64;
    const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);
    const uint PROCESS_DUP_HANDLE = 0x0040;
    const uint DUPLICATE_SAME_ACCESS = 0x0002;
    const uint FILE_SHARE_ALL = 0x00000007;
    const uint OPEN_EXISTING = 3;
    const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
    const uint FILE_TYPE_DISK = 0x0001;
    static readonly IntPtr INVALID_HANDLE = new(-1);

    static IntPtr OpenProbe(string path, bool isDir)
    {
        uint flags = isDir ? FILE_FLAG_BACKUP_SEMANTICS : 0;
        IntPtr h = CreateFile(path, 0, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, flags, IntPtr.Zero);
        if (h != INVALID_HANDLE) return h;
        string? exe = Environment.ProcessPath; // fallback: any file gives us the File type index
        if (!string.IsNullOrEmpty(exe))
            h = CreateFile(exe, 0, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        return h;
    }

    [DllImport("ntdll.dll")]
    static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int length, out int returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll")]
    static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DuplicateHandle(IntPtr srcProc, IntPtr srcHandle, IntPtr dstProc,
        out IntPtr dstHandle, uint access, bool inherit, uint options);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr sec,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern uint GetFinalPathNameByHandle(IntPtr handle, StringBuilder path, uint cch, uint flags);

    [DllImport("kernel32.dll")]
    static extern uint GetFileType(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    struct SYSTEM_HANDLE_ENTRY
    {
        public IntPtr Object;
        public IntPtr UniqueProcessId;
        public IntPtr HandleValue;
        public uint GrantedAccess;
        public ushort CreatorBackTraceIndex;
        public ushort ObjectTypeIndex;
        public uint HandleAttributes;
        public uint Reserved;
    }
}
