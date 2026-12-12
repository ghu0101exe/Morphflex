# MORPHFLEX repository instructions

Build with the x64 .NET 10 SDK and run the local Windows test executable after changes:

```powershell
dotnet build Morphflex.sln -c Release --artifacts-path D:\Morphflex_Data\development-cache\build
D:\Morphflex_Data\development-cache\build\bin\Morphflex.Tests\release\Morphflex.Tests.exe
```

Use separate runtime roots for tests. Keep the original logo, runtime data, private provider metadata, actual login data, and repository history intact. Provider changes require verified public documentation, synthetic fixtures, and an update to the capability matrix and acceptance report. Account sign-in belongs to the provider. Keep process operations tied to kernel job membership. Log only controlled event codes. Do not add background polling, mandatory server endpoints, or direct secret management without revisiting the threat model.

Keep docs/PROJECT_STATUS.md current at significant milestones. Use local source snapshots and release manifests as checkpoints. Keep source in `D:\Morphflex`, the verified installation in `D:\Morphflex_App`, private runtime and test output in `D:\Morphflex_Data`, and recovery artifacts in `D:\Morphflex_Backup`. For release work use the scripts, snapshot procedure, and signed-off scope in docs/testing. The active workspace is local-only.

Before changing the dashboard, native Tray, Flyout, Seat Appearance Editor, or any shared presentation, use the repository's [morphflex-native-ui skill](.agents/skills/morphflex-native-ui/SKILL.md) and [native design contract](docs/requirements/NATIVE-UI-DESIGN.md). Apply the same design roles, branding, accessibility, and localization rules throughout MORPHFLEX. Inspect fixture screenshots and record the verified modes. Keep the two design skills in the development source.
