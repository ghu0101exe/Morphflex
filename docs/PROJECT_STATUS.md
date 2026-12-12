# Project status

## Developer B readiness

The Windows integration baseline includes the v0.2 requirements, shared wire contract and official branding clarification. Developer A retains Core ownership on `feat/core-performance`. Developer B builds the bridge separately from `45752d9` and verifies it through the shared transport fixture. The [onboarding package](handoff/DEVELOPER-B-ONBOARDING.md) gives the exact commands and issue ownership. The [readiness audit](testing/DEVELOPER-B-READINESS.md) records the branch ancestry, build and test results. Production Tray Agent, Quick Fleet Flyout, real Explorer restart, and Windows 11 validation remain open.

Task 1 has a Windows x64 native Bridge client. The native smoke suite passed all five groups against the source-pinned Bridge and synthetic helper fixtures. The managed Release build passed with zero warnings and errors, the regression executable passed 15 checks, and the Bridge contract script passed eight checks. The [native integration guide](architecture/TRAY-INTEGRATION.md#native-tray-client) records the API and test command.

Phase 10 produced an unsigned evaluation release. MORPHFLEX 0.1.0 has a working dashboard and portable launcher, private SQLite registry, per-seat browser and CLI directories, owned Windows sessions, an explicit quota refresh workflow, manual observations, versioned shared assets, and English and Vietnamese localization.

- Architecture uses C#, .NET 10, WPF, OS SQLite, and documented Windows job and Shell Link APIs. See [ADR 0001](adr/0001-windows-stack.md) and the [security model](security/SECURITY_MODEL.md).
- Build passes in Release with SDK 10.0.405 and no warnings. The final Windows suite passed all 17 checks, and four UI Automation checks verified dashboard startup, the seat editor, Settings, and switching from Vietnamese to English. The installed Codex CLI 0.177.0-alpha.2.1 generated a protocol schema from a fixture home.
- The tested release is `artifacts/release/0.1.0-20261212T070426415Z`. Its archive and all 14 payload hashes passed verification using a fresh extraction. The live Brave test verified two fixture profiles and independent graceful closure through an owned job. The live native CLI fixture verified separate configuration roots.
- WPF exceeded the working-set and startup budget. The final dashboard used 92.0–109.2 MiB working set and had a 764 ms warm median. The minimal Win32 baseline measured approximately 22.5 MiB working set and 90–116 ms startup. The full app uses WPF.
- Authenticated provider observations, Taskbar grouping, and Windows 11 remain pending operator acceptance. Live Codex quota is not claimed. See the [acceptance report](testing/ACCEPTANCE_REPORT.md).
- Git baseline is `8106f73` on `main`. Use `git log -1 --oneline -- docs/PROJECT_STATUS.md` to locate the release checkpoint. Runtime fixtures and release payloads remain outside Git.

Next executable action for the operator is to launch the tested package and sign in through each intended provider. A full Win32 equivalent is the documented next engineering investigation for the memory and startup targets.
