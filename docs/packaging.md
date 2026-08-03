# Packaging & releases

Port Hawk's desktop app is packaged for Windows with [Velopack](https://velopack.io). A tag-triggered
CI job publishes an installer (`PortHawk-win-Setup.exe`), the Velopack feed, and a `SHA256SUMS.txt`
manifest as a GitHub Release, and the PowerShell one-liner installs from it. Builds are **not
code-signed** yet.

## Prerequisites

- .NET 10 SDK
- The `vpk` CLI:
  ```sh
  dotnet tool install -g vpk
  ```

## Build a release locally

`publish.bat` produces a self-contained `win-x64` build and packs a Velopack release into `releases\`:

```sh
publish.bat [version]
```

With no argument it reads `<Version>` from `src/PortHawk.csproj`. `releases\` then contains
`PortHawk-win-Setup.exe`, `PortHawk-<version>-full.nupkg`, a portable zip, and a `RELEASES` index. This
is the local equivalent of CI **minus the `SHA256SUMS.txt` manifest**, which only the CI job writes.

## Cutting a release (CI)

Releases are automated by [`.github/workflows/release.yml`](../.github/workflows/release.yml),
triggered by **pushing a `v*` tag**. On a `windows-latest` runner it derives the version from the tag,
publishes, `vpk pack`s, generates a `SHA256SUMS.txt` describing every packed asset, and creates the
GitHub Release with the Velopack feed attached.

The `SHA256SUMS.txt` step runs **after** the pack, so it hashes exactly the bytes being uploaded, and it
fails the build if `PortHawk-win-Setup.exe` is missing or the manifest doesn't match it — a release
without a matching manifest can't be installed by the one-liner, so it's caught before publish. The
manifest is sha256sum's own format (lower-case hex, two spaces, filename), so `sha256sum -c
SHA256SUMS.txt` validates a downloaded release directory as-is.

The flow for a release:

1. Bump `<Version>` in `src/PortHawk.csproj` and add a `CHANGELOG.md` section for the new version.
2. Commit those files.
3. Tag and push: `git tag vX.Y.Z && git push origin vX.Y.Z`. The tag is the source of truth for the
   version, so keep the tag and the csproj in step.

## Install

The primary install path is the PowerShell one-liner ([`install.ps1`](../install.ps1) at the repo root):

```powershell
irm https://raw.githubusercontent.com/ArcticGizmo/port-hawk/main/install.ps1 | iex
```

It resolves the latest GitHub release, fetches `SHA256SUMS.txt` + `PortHawk-win-Setup.exe`, verifies the
installer against the manifest (deleting it rather than running it on any mismatch), then hands off to
Velopack's setup. Downloading via PowerShell rather than a browser skips the mark-of-the-web, so it
avoids the SmartScreen "Windows protected your PC" dialog. Pin a version with
`$env:PORTHAWK_VERSION = '1.2.3'` before the pipe, or a fork with `$env:PORTHAWK_REPO`.

> **`install.ps1` must stay pure ASCII** (no BOM) — Windows PowerShell 5.1 decodes it as the system
> codepage, and a stray em dash becomes a curly quote that silently terminates a string. Run
> `tools/test-install.ps1` after editing it; it asserts ASCII purity and exercises the manifest parsing.

`PortHawk-win-Setup.exe` itself installs per-user to `%LocalAppData%\PortHawk` (no admin needed) with a
Start Menu shortcut. `--silent` installs without UI. Uninstall via `%LocalAppData%\PortHawk\Update.exe
--uninstall` (or Add/Remove Programs).

## Not yet done (future)

- **Code signing** — `vpk pack` currently warns that files are unsigned. Add `--signParams` (or the
  platform-specific signing flags) once a certificate is available.
