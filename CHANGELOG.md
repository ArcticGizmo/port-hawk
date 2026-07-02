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
