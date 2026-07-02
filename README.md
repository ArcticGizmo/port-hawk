<h1 align="center">Port Hawk</h1>

## Find what's holding your file or port — and kill it

Port Hawk answers two questions and lets you act on the answer:

- **Which processes have a handle open on this file or folder?**
- **Which processes are using this port?**

Each result shows the process (icon, name, PID, executable path, owning user) with an option to
terminate it — elevating only when a kill requires admin rights.

> Windows desktop app (WPF / .NET 10). Work in progress — see [plan.md](plan.md) for the roadmap.

## Development

Run it locally:

```
dotnet run --project src\PortHawk.csproj
```

See [CHANGELOG.md](CHANGELOG.md) for release history.
