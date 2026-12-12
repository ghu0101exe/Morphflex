# Project status

## Official Codex Desktop profile feasibility

The custom graphical Coding client and its integration were rolled back from the development source. Recovery snapshot `0.2.0-alpha.9-20261212T165834299Z` preserves the pre-rollback source. The installed Alpha.8 Dashboard and private runtime remain in place.

The original Codex Desktop Windows package available for this evaluation, `26.1209.2433.0`, has no documented launch mechanism to select separate authenticated homes for concurrent native windows. Independent Codex Desktop profile launches and Taskbar identities therefore remain unavailable in MORPHFLEX. [Recorded feasibility](architecture/PROVIDER_CAPABILITIES.md#alpha5-desktop-feasibility)

## v0.2.0-alpha.8 local coding evaluation

The production Dashboard and the CB1 and CB2 shortcuts use `D:\Morphflex_Data\runtime`. Both adopted seats retained their identities and provider homes. The two synthetic Codex Desktop entries are archived with their files intact.

- Accounts adds **Open Codex in a project** and **Resume a Codex conversation** for Codex CLI seats. Both use Codex’s own terminal UI and approval flow. The account card and saved default project are preserved.
- CB2 completed the disposable project’s sandboxed file read, source edit, runnable build, and two unit tests. CB1’s workspace was out of credits. Both stored conversations reopened in their original seat homes and rejected cross-profile access. [Acceptance](testing/ACCEPTANCE_REPORT.md#v020-alpha8-local-coding-evaluation)
- The verified application is installed at `D:\Morphflex_App\Morphflex.exe`. The release archive is `D:\Morphflex_Backup\releases\0.2.0-alpha.8-20261212T162435289Z\Morphflex-win-x64.zip`. Its manifest points to source snapshot `0.2.0-alpha.8-20261212T162434979Z`. The hash-verified Alpha.7 rollback is `D:\Morphflex_Backup\rollbacks\install-20261212T162842759Z`. [Provider feasibility](architecture/PROVIDER_CAPABILITIES.md#local-codex-coding-acceptance)

## v0.2.0-alpha.7 installed evaluation

The stable Windows x64 executable is `D:\Morphflex_App\Morphflex.exe`. The verified ZIP is in `D:\Morphflex_Backup\releases\0.2.0-alpha.7-20261212T155202346Z` and identifies build snapshot `0.2.0-alpha.7-20261212T155201838Z`. Alpha.5 remains archived for rollback, and the updater passed a fixture rollback to its verified executable.

- The approved Alpha.5 dashboard, account cards, and four workspaces remain. The asset manager was removed. An Alpha.6 database fixture retained a legacy asset record and existing provider-file bytes when opened by Alpha.7. The Dashboard and native Flyout use **Close All Sessions** for the reviewed closure action.
- The installed provider check verified two distinct, persistent Codex Business identities and live provider quota after relocation. The stable seat shortcuts launched four separate Windows jobs with zero resident MORPHFLEX managers. Authenticated Gemini and ChatGPT Web acceptance remains deferred by the operator.
- Explorer displayed the independent orange Dashboard button and separate groups for two Brave fixture windows. This Windows installation did not establish separate groups for Codex CLI consoles. Independent Codex Desktop sign-in remains unsupported. [Acceptance](testing/ACCEPTANCE_REPORT.md#v020-alpha7-local-profile-evaluation) · [Measurements](testing/PERFORMANCE_REPORT.md#v020-alpha7-local-profile-evaluation)

## Local-only development transition

Source is maintained in `D:\Morphflex`. The stable application path is `D:\Morphflex_App\Morphflex.exe`. Operational data lives in `D:\Morphflex_Data\runtime` and live acceptance in `D:\Morphflex_Data\acceptance\alpha5\runtime`. Local releases and source checkpoints live under `D:\Morphflex_Backup`. Older paths in historical release reports refer to artifacts preserved in the local release or development evidence archive.

The offline archive preserves the former repository and its verified recovery bundle. The active workspace uses source snapshots with explicit version and release identifiers. Both distinct Codex Business identities and official limits verified again from their new isolated homes after the runtime move. [Local development](COLLABORATION.md) · [Audit](security/SECURITY_AUDIT.md)

## v0.2.0-alpha.5 independent execution evaluation

The verified portable Windows x64 package is `artifacts/release/0.2.0-alpha.5-20261212T113629993Z`. Launch `Morphflex-win-x64/Morphflex.exe` for setup or use a generated seat shortcut. Alpha.4 at `849690a` remains the rollback reference.

- Launcher Only is the default. Lightweight Tray is opt-in, and Dashboard Only disables the Tray. All modes keep the launcher and on-demand Bridge transient. The existing Windows job assignment and runtime session records allow manager-free execution and later recovery.
- Onboarding creates an unverified local account and an isolated environment for supported applications. The Dashboard and native Flyout share the same status and fleet counts, including unavailable adapters and failed launches.
- Fresh extraction passed all 27 Windows system checks and verified two independent Brave jobs with zero resident managers. Installed VS Code passed independent launch and closure. Live acceptance subsequently verified two distinct Codex Business identities, persistent isolated sign-in, official quota, concurrent no-tool execution, and session recovery with zero resident managers. [Live account acceptance](testing/ACCEPTANCE_REPORT.md#v020-alpha5-live-account-acceptance)
- See [Alpha.5 acceptance](testing/ACCEPTANCE_REPORT.md#v020-alpha5-independent-execution), [resource measurements](testing/PERFORMANCE_REPORT.md#v020-alpha5-independent-execution), and [installed desktop feasibility](architecture/PROVIDER_CAPABILITIES.md#alpha5-desktop-feasibility).

## v0.2.0-alpha.4 native Windows evaluation

The integrated portable Windows x64 release is `artifacts/release/0.2.0-alpha.4-20261212T102909770Z`. Open `Morphflex-win-x64/Morphflex.exe` and choose **Start Tray Agent** in Settings. Alpha.3 at `42b5830` remains the rollback reference.

- The production Win32 agent owns the notification icon and Quick Fleet Flyout. Closing the Dashboard in Tray Mode releases its process. Tray exit leaves independent seat jobs running. The Startup folder shortcut is opt-in.
- Seat Appearance persists provider or imported artwork, aliases, badges, and colors under the existing seat ID. New Chromium profiles receive seat-specific directory leaves. The two Brave fixtures reported different running-window AppUserModelIDs and rendered two corresponding Explorer buttons. See the [provider matrix](architecture/PROVIDER_CAPABILITIES.md) for other adapters and the boundaries of the Taskbar result.
- This evaluation reused the independent bridge contract test. The historical branches and handoff remain in the offline archive.
- See [native acceptance](testing/V0.2-TRAY-ACCEPTANCE.md), [release acceptance](testing/ACCEPTANCE_REPORT.md#v020-alpha4-native-windows-experience), and [production measurements](testing/PERFORMANCE_REPORT.md#v020-alpha4-native-windows-experience).

## v0.2.0-alpha.3 Developer A evaluation

The native dashboard redesign is packaged at `artifacts/release/0.2.0-alpha.3-20261212T094121408Z`. Open `Morphflex-win-x64/Morphflex.exe` there. Alpha.2 remains the rollback package.

- Accounts, Sessions, AI Assets, Security, and Settings use the shared dark WPF theme. AI Assets has MCP, Skills, Rules, and Prompts categories. Settings now contains declarative web-manifest import, DNS diagnostics, and About.
- Both development skills were discovered at repository scope by the installed Codex. The [design contract](requirements/NATIVE-UI-DESIGN.md) applies to WPF and Developer B's future native presentation. Provider, job, and Core Bridge implementation remain on their established interfaces.
- Review the [alpha.3 visual and regression evidence](testing/ACCEPTANCE_REPORT.md#v020-alpha3-dashboard-redesign) and [dashboard measurements](testing/PERFORMANCE_REPORT.md). Authenticated real provider checks, Windows 11, and production native Tray acceptance remain pending.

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
- The historical Git baseline was `8106f73` on `main`. The offline archive preserves the release checkpoints.

Next executable action for the operator is to launch the tested package and sign in through each intended provider. A full Win32 equivalent is the documented next engineering investigation for the memory and startup targets.

## v0.2.0 Developer A checkpoint

The [v0.2.0 requirements](requirements/V0.2-NATIVE-FLEET.md) and [ownership](BACKLOG.md) extend the verified 0.1.0 source. Developer A's branch supplies the [private local bridge](architecture/TRAY_PROTOCOL.md), shared quota and job services, and the [native feasibility evidence](testing/V0.2-TRAY-CORE-REPORT.md). The production Shell client, flyout, appearance editor, and Windows lifecycle belong to Developer B's branch. Full Windows 10/11 acceptance requires the integrated build. The [handoff](handoff/DEVELOPER-B.md) identifies B's next steps.
