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

    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    const int DWMWA_BORDER_COLOR = 34; // Win11: COLORREF (0x00BBGGRR) for the window frame

    public static void UseDarkTitleBar(IntPtr hwnd)
    {
        int enabled = 1;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE on Win10 20H1+/Win11; 19 on earlier 20xx builds.
        if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));

        // Tint the window frame to match the dark content (FormBg #181820) instead of the default
        // light border. Best-effort: no-ops on Windows 10. COLORREF is 0x00BBGGRR.
        int border = 0x00201818; // COLORREF 0x00BBGGRR ≈ FormBg #181820
        DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
    }
}
