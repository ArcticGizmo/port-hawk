using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PortHawk.Services;

/// <summary>A process rendered for display: everything the UI needs about one PID.</summary>
public record ProcessDetails(int Pid, string Name, string? Path, string User, ImageSource? Icon);

/// <summary>
/// Turns a PID into displayable details — name, executable path, owning user, and icon — degrading
/// gracefully when a field can't be read (protected processes, insufficient rights). Path and user
/// resolution are WPF-free so they can be unit-tested without a UI.
/// </summary>
public static class ProcessInspector
{
    const string UnknownUser = "(unknown user)";

    // Icons are keyed by executable path and frozen, so they're cheap to reuse and safe to hand to
    // the UI thread from a background lookup.
    static readonly ConcurrentDictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Full details for a PID. Never throws; unreadable fields fall back to placeholders.</summary>
    public static ProcessDetails Inspect(int pid)
    {
        string? path = QueryImagePath(pid);
        string user = QueryOwningUser(pid) ?? UnknownUser;
        string name = DeriveName(pid, path);
        ImageSource? icon = LoadIcon(path);
        return new ProcessDetails(pid, name, path, user, icon);
    }

    static string DeriveName(int pid, string? path)
    {
        if (!string.IsNullOrEmpty(path))
            return Path.GetFileNameWithoutExtension(path);
        try { return Process.GetProcessById(pid).ProcessName; }
        catch { return $"PID {pid}"; }
    }

    // ── Executable path ──────────────────────────────────────────────────────
    // QueryFullProcessImageName with PROCESS_QUERY_LIMITED_INFORMATION works for most processes
    // without elevation, and is more reliable across bitness than Process.MainModule.

    public static string? QueryImagePath(int pid)
    {
        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var buffer = new StringBuilder(1024);
            int size = buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref size) ? buffer.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }

    // ── Owning user ────────────────────────────────────────────────────────────
    // Read the process token's user SID and translate it to DOMAIN\user. Requires being able to
    // open the token, which may fail for other users' or system processes without elevation.

    public static string? QueryOwningUser(int pid)
    {
        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;
        IntPtr token = IntPtr.Zero;
        IntPtr info = IntPtr.Zero;
        try
        {
            if (!OpenProcessToken(handle, TOKEN_QUERY, out token)) return null;

            GetTokenInformation(token, TokenUser, IntPtr.Zero, 0, out int len);
            if (len <= 0) return null;

            info = Marshal.AllocHGlobal(len);
            if (!GetTokenInformation(token, TokenUser, info, len, out _)) return null;

            // TOKEN_USER begins with SID_AND_ATTRIBUTES whose first field is the SID pointer.
            IntPtr sidPtr = Marshal.ReadIntPtr(info);
            var sid = new SecurityIdentifier(sidPtr);
            try
            {
                return ((NTAccount)sid.Translate(typeof(NTAccount))).Value;
            }
            catch (IdentityNotMappedException)
            {
                return sid.Value; // fall back to the raw SID string
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            if (info != IntPtr.Zero) Marshal.FreeHGlobal(info);
            if (token != IntPtr.Zero) CloseHandle(token);
            CloseHandle(handle);
        }
    }

    // ── Icon ────────────────────────────────────────────────────────────────────

    public static ImageSource? LoadIcon(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        return IconCache.GetOrAdd(path, ExtractIcon);
    }

    static ImageSource? ExtractIcon(string path)
    {
        var info = new SHFILEINFO();
        IntPtr result = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(),
            SHGFI_ICON | SHGFI_LARGEICON);
        if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(
                info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze(); // frozen so a background thread can hand it to the UI
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            DestroyIcon(info.hIcon);
        }
    }

    // ── Interop ──────────────────────────────────────────────────────────────────

    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    const uint TOKEN_QUERY = 0x0008;
    const int TokenUser = 1;
    const uint SHGFI_ICON = 0x000000100;
    const uint SHGFI_LARGEICON = 0x000000000;

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder buffer, ref int size);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetTokenInformation(IntPtr token, int tokenInfoClass, IntPtr info, int length, out int returnLength);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint fileAttributes, ref SHFILEINFO info, uint sizeInfo, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyIcon(IntPtr icon);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }
}
