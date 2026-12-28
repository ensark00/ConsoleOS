# Contributing to ConsoleOS

Thank you for helping improve ConsoleOS!

## Development Setup

- Windows 10 (19041+) or Windows 11 x64
- .NET 8.0 SDK

```powershell
dotnet build ConsoleOS.sln -c Debug
dotnet run --project tests\ConsoleOS.Tests\ConsoleOS.Tests.csproj -c Debug
```

## Guidelines

1. Keep `ConsoleOS.Core` free of UI/Win32 dependencies so business logic stays unit-testable.
2. Never commit personal paths, usernames, credentials, or third-party trademarked/copyrighted logos, audio, or videos.
3. Preserve OS safety: never replace `explorer.exe`, never bypass UAC, and never fabricate system metrics or playtime.
4. Ensure every new screen or modal supports full controller navigation (`Up`, `Down`, `Left`, `Right`, `Confirm`, `Back`).
5. Run `ConsoleOS.Tests` and update `CHANGELOG.md` / `PROGRESS.md` before opening a pull request.
