<h1 align="center">Port Hawk</h1>
<p align="center">
 <img src="./src/icon.png" width="120" />
</p>

## Find what's holding your file or port — and kill it

Port Hawk answers two questions and lets you act on the answer:

- **Files** — which processes have a given file open (or, for a folder, are holding any file inside it)?
- **Ports** — which processes are using a given port?

Each result shows the process (icon, name, PID, executable path, owning user) with a **Kill**
button. Terminating a process owned by another user or SYSTEM prompts for elevation on demand —
Port Hawk relaunches itself under UAC just for that one kill, so the app itself stays unelevated.

## Using it

- **Files tab** — type a path (with filesystem autocomplete), or use **File…** / **Folder…** to
  browse. Press **Enter** or click **Search**. Files are checked via the Windows Restart Manager.
  For a folder, Port Hawk both scans the files inside it (Restart Manager) **and** runs a
  system-wide handle scan to find a process merely holding the folder open (a terminal parked
  there, an editor, a server's working directory) — those rows are tagged "Holds this folder open".
  Handles owned by other users or SYSTEM are only visible when Port Hawk runs as administrator.
- **Ports tab** — enter a port (1–65535) and search. Covers TCP and UDP over IPv4 and IPv6; each
  process is listed once with its protocol/state.
- **Kill** — click Kill, confirm in the dialog, and the list refreshes once the process is gone.
- **Shortcuts** — **Enter** searches; **F5** refreshes the current tab.

Window size/position and the last-used tab are remembered between runs.

## Development

.NET 10 WPF app. Run it locally:

```
dotnet run --project src\PortHawk.csproj
```

Run the tests (Restart Manager, port lookup, process inspection, and kill paths are all exercised
against real OS resources):

```
dotnet test tests\PortHawk.Tests.csproj
```

## Installing

Install (or update) on Windows with the PowerShell one-liner:

```powershell
irm https://raw.githubusercontent.com/ArcticGizmo/port-hawk/main/install.ps1 | iex
```

It fetches the latest GitHub release, verifies `PortHawk-win-Setup.exe` against the published
`SHA256SUMS.txt`, and runs the installer — per-user, no admin required. Pin a version with
`$env:PORTHAWK_VERSION = '1.2.3'` before the pipe.

## Publishing

`publish.bat` produces a self-contained `win-x64` build and packages a Velopack release into
`releases\`. The packaging step needs the Velopack CLI:

```
dotnet tool install -g vpk
publish.bat [version]
```

Releases are cut in CI by pushing a `v*` tag. See [docs/packaging.md](docs/packaging.md) for the full
release process, [CHANGELOG.md](CHANGELOG.md) for release history, and [plan.md](plan.md) for the design.
