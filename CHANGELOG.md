# Changelog

## 0.1.0 (unreleased)

- Initial WPF scaffold: two-tab window (Files, Ports) on .NET 10 with Velopack wiring.
- Dark theme (ported palette from otter): themed window, buttons, textboxes, tabs, and scrollbars,
  plus a native dark title bar.
- Reusable `ProcessRow` (icon, name, PID, path, owning user, Kill button) and `ResultsView`
  (idle / loading / empty / results states). Minimal MVVM helpers (`ObservableObject`,
  `RelayCommand`) and value converters.
- `ProcessInspector`: resolves a PID to its executable path (`QueryFullProcessImageName`), owning
  user (token SID → account), and cached icon, degrading gracefully when a field can't be read.
  Covered by unit tests against the current process.
- Files tab: enter/browse a file or folder and see which processes hold it open, via the Windows
  Restart Manager. Includes a debounced path-autocomplete textbox, File/Folder Explorer pickers,
  and validation. Kill button present but wired up in Phase 5. Restart Manager and autocomplete
  covered by tests (locking a real file to confirm detection).
- Ports tab: enter a port and see which processes are using it (TCP + UDP, IPv4 + IPv6) via the
  iphlpapi extended tables, one row per PID with combined protocol/state descriptors, plus range
  validation. Covered by tests that bind a real TCP listener and UDP socket.
- Kill support: a confirmation dialog (icon, name, PID, path, user) then termination via
  `ProcessKiller`, which elevates on demand — a denied kill relaunches Port Hawk with
  `--kill <pid>` under UAC so only the kill runs as admin. Successful kills refresh the list.
  Direct-kill and command-line paths covered by tests.
- Polish: app icon, remembered window placement and last-used tab, and an F5 refresh shortcut.
  Verified the self-contained `win-x64` publish produces a runnable build.
- Shell: replaced the top `TabControl` (whose default light chrome broke the dark theme) with an
  otter-style left navigation rail and swappable content — fully custom, no stock-control chrome.
  Tinted the Win11 window border to match the dark theme.
- Fix: folder scans failed with "RmGetList failed (error 5)" — the Restart Manager rejects directory
  paths. Folders now enumerate the files inside them (recursively, capped) and register those, so a
  folder scan finds the process locking any file within it.
- Directory-handle detection: a new system-wide handle scan (à la Sysinternals `handle.exe`) finds a
  process merely holding a folder open — a terminal parked there, an editor, a server's working
  directory — which the Restart Manager can't report. Rows for those are tagged "Holds this folder
  open". Same-user processes need no elevation; each object-name query is timeout-guarded so a
  pathological handle can't hang the scan.
