# MORPHFLEX repository instructions

Build with the x64 .NET 10 SDK and run the local Windows test executable after changes:

```powershell
dotnet build Morphflex.sln -c Release
.\tests\Morphflex.Tests\bin\Release\net10.0-windows\Morphflex.Tests.exe
```

Use separate runtime roots for tests. Keep the original logo, runtime data, private provider metadata, actual login data, and repository history intact. Provider changes require verified public documentation, synthetic fixtures, and an update to the capability matrix and acceptance report. Account sign-in belongs to the provider. Keep process operations tied to kernel job membership. Log only controlled event codes. Do not add background polling, mandatory server endpoints, or direct secret management without revisiting the threat model.

Keep docs/PROJECT_STATUS.md current at significant milestones. For release work use the scripts and signed-off scope in docs/testing.

For Windows development follow [Developer B onboarding](docs/handoff/DEVELOPER-B-ONBOARDING.md) and use the source-pinned Core Bridge through its shared contract. Use the original orange `Morphflex-logo.png` artwork across MORPHFLEX product surfaces. Follow [official branding](docs/requirements/BRANDING.md) for Windows icons and provider-aware seat appearance.
