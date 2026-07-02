using System.Runtime.InteropServices;

namespace PortHawk;

/// <summary>
/// P/Invoke helpers. Currently just the dark title bar; process/port lookup interop is added in
/// later phases.
/// </summary>
static class NativeMethods
{
    // ── Dark title bar ─────────────────────────────────────────────────────────
    // Opts a window's non-client area (title bar, border) into the system dark theme so it matches
    // Port Hawk's dark content. Best-effort: silently no-ops on builds that don't support it.

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void UseDarkTitleBar(IntPtr hwnd)
    {
        int enabled = 1;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE on Win10 20H1+/Win11; 19 on earlier 20xx builds.
        if (DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
    }
}
