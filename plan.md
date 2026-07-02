# Port Hawk — Implementation Plan

A small Windows desktop tool to answer two questions and act on the answer:

1. **Which processes have a handle open on this file/folder?** — and let me kill them.
2. **Which processes are using this port?** — and let me kill them.

Modelled on the [`otter`](../otter) toolchain but as a **WPF** app instead of WinForms.

---

## Clarifying questions & answers

These were agreed up front and drive the design below.

| # | Question | Answer |
|---|----------|--------|
| 1 | App shape & packaging | **Standalone WPF window** (tabbed, not a tray app), on the otter stack: .NET 10, self-contained publish, Velopack auto-update, otter's dark theme. |
| 2 | Privilege handling for kills | **Elevate on demand** — run normally; when a kill needs admin, relaunch/prompt UAC just for that action. |
| 3 | File tab search scope | **Files and folders** — detect handles on a file *or* a locked directory. Uses the Windows **Restart Manager** API. |
| 4 | Port tab scope | **TCP + UDP, IPv4 + IPv6** — listeners and active connections. |
| 5 | Info shown per process | **Icon + display name + PID**, **executable path**, and **owning user**. (Command line / file description deferred.) |
| 6 | Kill behaviour | **Confirmation dialog** with process details before terminating. |
| 7 | File path input | Both **Explorer browse button** *and* an **autocompleted textbox** (filesystem path completion as you type). |

---

## Technical approach (key APIs)

- **File/folder → processes**: Windows **Restart Manager** (`rstrtmgr.dll`):
  `RmStartSession` → `RmRegisterResources` (file paths; folders register as resources too) → `RmGetList`
  returns an array of `RM_PROCESS_INFO` (PID + `RM_UNIQUE_PROCESS` start time) → `RmEndSession`.
  This is the same mechanism Explorer's "file in use" dialog uses. Works without admin for
  processes the caller can query; matching a PID to its details is a separate step.
- **Port → processes**: `iphlpapi.dll` `GetExtendedTcpTable` / `GetExtendedUdpTable`
  with `TCP_TABLE_OWNER_PID_ALL` / `UDP_TABLE_OWNER_PID`, called for both `AF_INET` (IPv4)
  and `AF_INET6` (IPv6). Each row carries local port + owning PID. Filter rows by the queried port.
- **Process details**: `System.Diagnostics.Process` for name/PID; `QueryFullProcessImageName`
  for the executable path (more reliable than `MainModule` across bitness/elevation);
  owning user via `OpenProcessToken` + `GetTokenInformation(TokenUser)` + `LookupAccountSid`;
  icon via `ExtractAssociatedIcon` / `SHGetFileInfo` on the exe path.
- **Kill**: `Process.Kill()`. On `Win32Exception` (Access Denied, error 5) → trigger the
  elevate-on-demand path.
- **Elevate on demand**: relaunch `port-hawk.exe` with `Verb = "runas"` and a small CLI
  contract (e.g. `--kill <pid>`), so only the kill runs elevated; the main window stays
  non-elevated. Alternative fallback documented in Phase 5.

---

## Project layout (target)

```
port-hawk/
  src/
    PortHawk.csproj          # net10.0-windows, WPF, self-contained, Velopack
    App.xaml / App.xaml.cs
    MainWindow.xaml/.cs       # tab host
    Views/
      FileTab.xaml/.cs
      PortTab.xaml/.cs
    ViewModels/
      FileTabViewModel.cs
      PortTabViewModel.cs
      ProcessRowViewModel.cs
    Services/
      RestartManager.cs       # file/folder handle lookup (P/Invoke)
      PortLookup.cs           # GetExtendedTcp/UdpTable (P/Invoke)
      ProcessInspector.cs     # path, user, icon for a PID
      ProcessKiller.cs        # kill + elevate-on-demand
      PathAutocomplete.cs     # filesystem completion source
    NativeMethods.cs          # shared P/Invoke signatures & structs
    Theme.cs                  # dark theme (port from otter)
    icon.ico / icon.png
  publish.bat                 # port of otter's publish + vpk pack
  CHANGELOG.md
  README.md
```

---

## Phase 0 — Project scaffold & toolchain
**Goal:** a runnable empty WPF window on the otter stack.

- [ ] `PortHawk.csproj`: `Sdk=Microsoft.NET.Sdk`, `net10.0-windows`, `UseWPF=true`,
      `OutputType=WinExe`, `Nullable=enable`, `ImplicitUsings=enable`, icon, `Version=0.1.0`.
- [ ] `App.xaml` + `MainWindow.xaml` with a `TabControl` (two tabs: **Files**, **Ports**).
- [ ] Add Velopack `PackageReference` and wire `VelopackApp.Build().Run()` at startup (mirror otter).
- [ ] Port `publish.bat` from otter (self-contained `win-x64`, `vpk pack`).
- [ ] Confirm `dotnet run --project src\PortHawk.csproj` shows the window.

**Deliverable:** blank two-tab window that builds and publishes.

---

## Phase 1 — Dark theme & shared UI shell
**Goal:** consistent look, reusable process-row component.

- [ ] Port otter's dark theme: dark title bar (`DwmSetWindowAttribute`), dark scrollbars,
      WPF resource dictionary for colours/controls.
- [ ] Build a reusable **process row** control/DataTemplate showing: icon, display name, PID,
      exe path, owning user, and a **Kill** button. Data-bound to `ProcessRowViewModel`.
- [ ] Empty-state and loading/spinner states for each tab's results list.

**Deliverable:** styled shell with a dummy, hard-coded process list rendering correctly.

---

## Phase 2 — Process inspection service
**Goal:** given a PID, produce a fully populated `ProcessRowViewModel`.

- [ ] `ProcessInspector`: PID → name, `QueryFullProcessImageName` path, owning user
      (token SID → account name), and cached exe icon.
- [ ] Graceful degradation when a field can't be read (e.g. protected process): show
      what's available, mark unknowns rather than throwing.
- [ ] Unit-test the SID→user and path resolution against known processes (e.g. current process).

**Deliverable:** a service that turns any PID into a display row.

---

## Phase 3 — File/folder handle tab
**Goal:** the first tab works end to end (minus kill).

- [ ] `RestartManager` service: path → list of PIDs via `RmStartSession`/`RmRegisterResources`/
      `RmGetList`/`RmEndSession`. Handle both file and directory paths.
- [ ] `FileTabViewModel`: path input, browse command, search command → PIDs →
      `ProcessInspector` → rows.
- [ ] **Browse** button opens Explorer file/folder picker.
- [ ] **Autocomplete textbox**: `PathAutocomplete` completes filesystem paths as the user types
      (directory enumeration of the current partial path; debounced; handles UNC/drive roots).
- [ ] Validation & friendly errors (path not found, no processes hold it, access denied while
      enumerating).

**Deliverable:** type/pick a path → see every process holding it, fully detailed.

---

## Phase 4 — Port tab
**Goal:** the second tab works end to end (minus kill).

- [ ] `PortLookup` service: port number → PIDs via `GetExtendedTcpTable` + `GetExtendedUdpTable`
      for `AF_INET` and `AF_INET6`. Return protocol + state alongside PID so the UI can show them.
- [ ] `PortTabViewModel`: numeric port input (validate 1–65535), search command → PIDs →
      `ProcessInspector` → rows (dedupe a PID that owns the port on multiple protocols, but note
      each protocol/state).
- [ ] Empty/invalid-port states.

**Deliverable:** enter a port → see every process using it, fully detailed.

---

## Phase 5 — Kill + elevate-on-demand
**Goal:** terminate a process safely, elevating only when required.

- [ ] `ProcessKiller.Kill(pid)`: try `Process.Kill()`; on Access Denied, escalate.
- [ ] **Elevate-on-demand**: relaunch self with `Verb="runas"` and `--kill <pid>` (+ maybe a
      start-time guard to avoid PID reuse). Elevated instance kills and exits; main window refreshes.
- [ ] **Confirmation dialog** before any kill: shows icon, name, PID, path, user; Cancel/Kill.
- [ ] After a successful kill, auto-refresh the current tab's results.
- [ ] Surface failures (kill denied even elevated, process already gone, PID reused).

**Deliverable:** kill works from both tabs, prompting for UAC only when needed.

---

## Phase 6 — Polish, packaging & docs
**Goal:** shippable.

- [ ] Refresh button + optional keyboard shortcuts (Enter to search, F5 refresh).
- [ ] Remember last window size/position (and maybe last-used tab).
- [ ] App icon + branding.
- [ ] `README.md` (usage + dev instructions, otter style) and `CHANGELOG.md`.
- [ ] Verify `publish.bat` produces a Velopack release; smoke-test the installed build,
      including the elevate-on-demand kill path.

**Deliverable:** v0.1.0 release artifact.

---

## Open questions / deferred

- **Command line & file description per process** — deferred from the row (Q5). Easy to add later
  (WMI `Win32_Process.CommandLine` or `NtQueryInformationProcess`).
- **Live/auto-refresh** — current plan is manual refresh; could add polling.
- **PID reuse safety** — Restart Manager returns a process start time; consider threading that
  through the kill path to guard against reused PIDs.
- **Drag-and-drop a file onto the window** — nice-to-have for the file tab.
