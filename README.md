# ClaudeStats

A lightweight Windows system-tray app that gives a quick look at your current Claude subscription
usage, when the limit resets, and a 30-day usage-statistics trend.

- **Glance (tray):** the tray icon shows the most-constraining limit window's usage %; hover for a
  tooltip and click for a popup listing each window (rolling ~5h and weekly) with its reset countdown.
- **Statistics:** a 30-day per-day trend of tokens, messages, and estimated cost.
- **Warnings:** the icon turns amber at ≥80% and red at 100% of the most-constraining window.
- **Autostart:** optionally launch at Windows logon.

## Requirements

- Windows 10/11
- .NET 11 SDK (build) / .NET 11 Desktop Runtime (run)
- Claude Code signed in on this machine. The app runs its `/usage` command every 5 minutes, which does
  not consume the plan, and never reads or writes your credentials. The Claude desktop app has a
  sign-in of its own: if you only use that, run the sign-in command shown in **Settings…** once.
  Historical statistics come from `%USERPROFILE%\.claude\projects\**\*.jsonl`.

## Build & run

```powershell
dotnet build ClaudeStats.slnx -c Release
dotnet run --project src/ClaudeStats/ClaudeStats.csproj
```

An icon appears in the notification area — there is no main window. Right-click it for
**Refresh**, **Usage stats…**, **Settings…**, and **Exit**.

## Test

```powershell
dotnet test ClaudeStats.slnx
```

## Architecture

WPF (.NET 11) + CommunityToolkit.Mvvm, hosted on the .NET Generic Host with constructor DI. See
[specs/001-claude-usage-tray/](specs/001-claude-usage-tray/) for the full spec, plan, data model, and
consumed-endpoint contracts. Note: the usage report of Claude Code is
experimental and may change; the app isolates it behind `IUsageClient` and degrades gracefully when data
is unavailable.
