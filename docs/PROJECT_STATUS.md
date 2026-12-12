# Project status

## v0.2.0-alpha.2 Developer A evaluation

The Windows 10 x64 package is `artifacts/release/0.2.0-alpha.2-20261212T085620164Z`. Open `Morphflex-win-x64/Morphflex.exe` in that directory, or extract its portable ZIP. The package includes Launcher Mode, the on-demand Core Bridge, the original logo, and the first-launch checklist. Alpha.1 remains available in its original directory.

- New account and seat setup, separate browser and Codex CLI environments, native Codex sign-in entry points, manual and official quota observation, and per-session close review are available in the dashboard. Shared assets include versioned prompts, rules, skills, and reviewed HTTPS MCP mapping for Codex CLI.
- The x64 .NET 10.0.405 build completed with zero warnings and errors. The basic suite passed 21 checks. Fresh ZIP extraction passed 20 payload hashes, seven dashboard UI checks, all 24 Windows system checks, and all 22 checks in the extracted bridge run. Browser lifecycle evidence includes verified individual close and Hibernate Fleet with an unmatched process left running.
- The installed Codex App Server confirmed schema and signed-out behavior from an empty fixture home. Two independent CLI fixture seats kept their own state and project paths across dashboard restarts. Real sign-in and authenticated quota require the authorized operator. The [acceptance report](testing/ACCEPTANCE_REPORT.md) records each boundary.
- WPF remains the dashboard for this evaluation. The fresh-runtime sample improved, while the warm startup and working set remain above target. See the [performance measurements](testing/PERFORMANCE_REPORT.md). The production Tray Agent, flyout, appearance and Taskbar work, and Windows 11 acceptance remain with Developer B and integrated testing.

## v0.1.0 history

Phase 10 produced an unsigned evaluation release. MORPHFLEX 0.1.0 has a working dashboard and portable launcher, private SQLite registry, per-seat browser and CLI directories, owned Windows sessions, an explicit quota refresh workflow, manual observations, versioned shared assets, and English and Vietnamese localization.

- Architecture uses C#, .NET 10, WPF, OS SQLite, and documented Windows job and Shell Link APIs. See [ADR 0001](adr/0001-windows-stack.md) and the [security model](security/SECURITY_MODEL.md).
- Build passes in Release with SDK 10.0.405 and no warnings. The final Windows suite passed all 17 checks, and four UI Automation checks verified dashboard startup, the seat editor, Settings, and switching from Vietnamese to English. The installed Codex CLI 0.177.0-alpha.2.1 generated a protocol schema from a fixture home.
- The tested release is `artifacts/release/0.1.0-20261212T070426415Z`. Its archive and all 14 payload hashes passed verification using a fresh extraction. The live Brave test verified two fixture profiles and independent graceful closure through an owned job. The live native CLI fixture verified separate configuration roots.
- WPF exceeded the working-set and startup budget. The final dashboard used 92.0–109.2 MiB working set and had a 764 ms warm median. The minimal Win32 baseline measured approximately 22.5 MiB working set and 90–116 ms startup. The full app uses WPF.
- Authenticated provider observations, Taskbar grouping, and Windows 11 remain pending operator acceptance. Live Codex quota is not claimed. See the [acceptance report](testing/ACCEPTANCE_REPORT.md).
- Git baseline is `8106f73` on `main`. Use `git log -1 --oneline -- docs/PROJECT_STATUS.md` to locate the release checkpoint. Runtime fixtures and release payloads remain outside Git.

Next executable action for the operator is to launch the tested package and sign in through each intended provider. A full Win32 equivalent is the documented next engineering investigation for the memory and startup targets.

## v0.2.0 Developer A checkpoint

The [v0.2.0 requirements](requirements/V0.2-NATIVE-FLEET.md) and [ownership](BACKLOG.md) extend the verified 0.1.0 source. Developer A's branch supplies the [private local bridge](architecture/TRAY_PROTOCOL.md), shared quota and job services, and the [native feasibility evidence](testing/V0.2-TRAY-CORE-REPORT.md). The production Shell client, flyout, appearance editor, and Windows lifecycle belong to Developer B's branch. Full Windows 10/11 acceptance requires the integrated build. The [handoff](handoff/DEVELOPER-B.md) identifies B's next steps.
