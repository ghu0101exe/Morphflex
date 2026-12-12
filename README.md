# MORPHFLEX

**One workstation. Multiple AI identities. Independent execution.**

MORPHFLEX is a local Windows x64 manager for independent AI profiles. Each supported seat owns a separate browser profile, CLI configuration directory, or supported desktop environment. The Dashboard and optional native Tray provide access to Windows sessions and available quota information.

## Run

The Windows x64 release requires the .NET 10 Windows Desktop Runtime. The stable local executable is `D:\Morphflex_App\Morphflex.exe`. The operational runtime is `D:\Morphflex_Data\runtime`. The portable ZIP is also available in the local release archive. [Installation guide](docs/user-guide/INSTALLATION.md) · [Quick start](docs/user-guide/QUICK_START.md)

## Build and verify

```powershell
dotnet build Morphflex.sln -c Release --artifacts-path D:\Morphflex_Data\development-cache\build
D:\Morphflex_Data\development-cache\build\bin\Morphflex.Tests\release\Morphflex.Tests.exe
```

Use the .NET 10 x64 SDK. The app uses Windows' SQLite library. Local snapshots identify the source for each verified release. [Local development](docs/COLLABORATION.md) · [Test plan](docs/testing/TEST_PLAN.md)

See the [capability matrix](docs/architecture/PROVIDER_CAPABILITIES.md), [security model](docs/security/SECURITY_MODEL.md), [known limitations](docs/KNOWN_LIMITATIONS.md), and [project status](docs/PROJECT_STATUS.md).
