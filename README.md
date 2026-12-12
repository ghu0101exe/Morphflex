# MORPHFLEX

**One workstation. Multiple AI identities. Independent execution.**

MORPHFLEX is a local Windows x64 dashboard and shortcut launcher for AI seats. Each supported seat owns a separate Chromium profile or CLI configuration directory. The dashboard manages account records, quota observations, Windows sessions, and versioned prompts, rules, skills, and MCP definitions.

## Run

The portable release requires the .NET 10 Windows Desktop Runtime (x64). Extract the ZIP and open `Morphflex.exe`. Runtime data defaults to `D:\Morphflex\runtime`. See the [installation guide](docs/user-guide/INSTALLATION.md) and [quick start](docs/user-guide/QUICK_START.md).

## Build and verify

```powershell
dotnet build Morphflex.sln -c Release
.\tests\Morphflex.Tests\bin\Release\net10.0-windows\Morphflex.Tests.exe
.\scripts\Publish-Morphflex.ps1
```

Use the .NET 10 x64 SDK. The app uses Windows' SQLite library and does not restore third-party NuGet packages. The [test plan](docs/testing/TEST_PLAN.md) covers release verification and performance measurement.

See the [capability matrix](docs/architecture/PROVIDER_CAPABILITIES.md), [security model](docs/security/SECURITY_MODEL.md), [known limitations](docs/KNOWN_LIMITATIONS.md), and [project status](docs/PROJECT_STATUS.md).
