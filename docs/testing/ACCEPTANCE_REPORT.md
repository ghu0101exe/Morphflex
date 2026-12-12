# Acceptance report

## v0.2.0-alpha.8 local coding evaluation

The verified release is installed at `D:\Morphflex_App\Morphflex.exe`. Release `0.2.0-alpha.8-20261212T162435289Z` has ZIP SHA-256 `18f5e6a074f9bb2971cf64764654ff023ceab80873fcba1fe44dccb17e1389de`. The installer verified all 22 payload files and kept the hash-verified Alpha.7 directory at `D:\Morphflex_Backup\rollbacks\install-20261212T162842759Z`.

The production Dashboard now uses `D:\Morphflex_Data\runtime`. CB1 and CB2 were adopted from the acceptance runtime with the same seat and provider records, profile directories, and past session history. The previous acceptance entries were archived. The synthetic production entries `23432` and `vv` are archived and retain their files. Separate protected SQLite rollback copies are under `D:\Morphflex_Data\acceptance\adoption-20261212T161635258Z`.

| Check | Result |
|---|---|
| Production provider identity | Both authorized Business identities confirmed through the installed provider implementation after adoption. Each seat has its own `CODEX_HOME` and a production launcher shortcut. |
| CB2 local coding | PASS. The official App Server read the fixture README, modified `src/__main__.py`, ran the Python zipapp build, and ran both unit tests. A separate verifier ran the built archive and both tests successfully. The README and supplied test file were unchanged. The turn took 17.5 seconds. |
| CB1 local coding | BLOCKED. The provider reported that this Business workspace is out of credits. The turn stopped before tool execution. No account rotation or paid API path was used. |
| Concurrent operation | The two authenticated, seat-scoped turns overlapped in separate working folders. Only CB2 reached coding and validation. |
| Sandbox, approvals and persistence | The harness used the installed Codex `workspaceWrite` policy with an explicit project root, `on-request` approval and network access disabled for tools. The supported unelevated Windows sandbox was selected for the successful run. Earlier elevation requests were declined. Both identities were reverified and both stored fixture threads reopened from fresh App Server processes. Two cross-profile reads were rejected. |
| Offline sandbox boundary | PASS. A clean provider home allowed a write to the project and rejected a write to a separate disposable fixture directory. |
| Installed interactive workflow | PASS. The Dashboard used the production runtime from its default launch and had its own Windows AppUserModelID. The installed Resume action opened an owned CB2 terminal at the exact selected disposable project with `codex resume`. Two production shortcuts yielded separate owned Codex windows with zero resident MORPHFLEX managers. Distinct CLI window AppUserModelIDs were not observed. |
| Fresh-extraction regression | PASS. 21 core, 24 Windows system, 22 extracted Bridge, eight standalone wire and eight Dashboard UI checks. Suites that run the core checks overlap. The new project and resume menu actions appeared in English and Vietnamese at 120 DPI. |
| Client feasibility | Confirmed local stdio, streamed message deltas and terminal output, controlled approval replies and stored-thread resume. CB2’s App Server used 141.59 MiB working set, peaked at 143.58 MiB and used 50.72 MiB private bytes at turn completion. A production graphical client and independent branded CLI Taskbar groups remain open. |

The private run under `D:\Morphflex_Data\acceptance\coding-20261212T162217191Z` contains the separate projects and sanitized result JSON. The workspace’s historical Windows Taskbar evidence verifies the MORPHFLEX Dashboard identity and distinct Brave groups. Shortcut icons and separate console windows do not establish distinct Codex CLI Taskbar groups. [Provider capability matrix](../architecture/PROVIDER_CAPABILITIES.md)

## v0.2.0-alpha.7 local profile evaluation

The installed build is `0.2.0-alpha.7-20261212T155202346Z` at `D:\Morphflex_App\Morphflex.exe`. Its archive SHA-256 is `b4fbb8200600cb83b576e6f83aad2a1874a22afe74deeaa70964b0ace867bc71`. Source snapshot `0.2.0-alpha.7-20261212T155201838Z` identifies the packaged source.

| Scope | Windows 10 result |
|---|---|
| Build, archive and regression | PASS. Zero compiler warnings or errors. All 22 package hashes, 21 core checks, 24 Windows system checks, 22 extracted Bridge checks, eight wire-contract checks, and eight Dashboard UI assertions passed. The Windows and Bridge counts each include the core suite. |
| Approved UI and historic assets | PASS. Actual navigation retained Accounts, Sessions, Security and Settings. Alpha.7 opened an Alpha.6 database with a legacy asset record and preserved that record and a provider-settings fixture byte for byte. |
| Native Tray and session safety | PASS. English Flyout lifecycle, separate Vietnamese mode checks, appearance persistence, Tray release of the Dashboard, and 25 opening cycles on retry. The first run timed out on a cycle. Close All Sessions drained only reviewed, owned fixture jobs and preserved an unmanaged fixture. |
| Windows identity | PASS for a separate Explorer Dashboard button, orange branding, and two independently grouped Brave fixture windows. Both Brave windows activated correctly. Separate Codex CLI console groups and independently authenticated Codex Desktop sessions remain unsupported on the checked setup. |
| Private data and installation | PASS. The two relocated Codex Business accounts returned live quota with their same distinct identities. Four acceptance jobs launched from the stable shortcuts on separate project paths without resident managers. The stable Dashboard opened with its independent Windows identity and exited normally. The archive upgrade test preserved the prior executable and rolled back to Alpha.5. |
| Concurrent live inference | PASS. Each authenticated Codex seat ran one no-tool task using its own controlled project and provider session. Both returned the expected result. CB1 completed in 7.3 seconds and CB2 in 11.2 seconds. CB2 remained active after the CB1 workload exited. |
| Web sign-in | MANUAL VERIFICATION REQUIRED. Gemini and ChatGPT Web opened in their own Brave profiles. The operator deferred interactive authentication. |

## v0.2.0-alpha.5 live account acceptance

The Windows 10 x64 evaluation used the original `0.2.0-alpha.5-20261212T113629993Z` package and a dedicated private runtime. The operator completed provider-native browser authorization for both accounts. Screenshots identify the test seats by alias. Private provider identities, runtime data, and credentials are outside the report and release ZIP.

| Scope | Result |
|---|---|
| CB1 and CB2 authentication and quota | PASS. Fresh Codex App Server processes confirmed two distinct authenticated identities and the provider's `team` plan code for ChatGPT Business. Both identities persisted in separate `CODEX_HOME` directories. Each provider returned numeric quota and reset times for its 300-minute and 10,080-minute windows. The account response supplies plan and identity fields. Exact workspace names and billing seat tiers were unavailable through the checked interface. |
| Concurrent provider execution | PASS. Both Codex CLI processes ran at the same time in different controlled project directories. One no-tool inference turn per seat returned the expected seat-specific result. Each process completed in its own Codex session and the second remained alive after the first exited. The first attempt to read project fixture files was BLOCKED by Windows tool approval in noninteractive mode. The successful inference check used the same security settings. |
| Manager lifecycle and independent close | PASS. Both authenticated CLI seats launched through their Shell Links with no resident MORPHFLEX processes from the evaluation package. Reopening the Dashboard recovered both original Windows job-backed sessions. The Dashboard and optional Tray exited while both jobs stayed live. Reviewed MORPHFLEX closure correctly returned `close-in-provider`. A normal Windows close of the verified CB1 provider window ended only CB1 and left CB2's original job live. |
| Dashboard and Quick Fleet Flyout | PASS. The actual Dashboard and native Flyout both displayed four registered, two running, two standby and zero other. The production Tray Bridge refreshed both active accounts and the Flyout showed their latest usage and reset information. The resident Tray measured 8.89 MiB with 0% sampled CPU. The two managed CLI jobs totaled 255.54 MiB working set in the Launcher Only sample. |
| Windows Taskbar and activation | PASS for both Shell Links and for bringing each exact owned console to the foreground from Quick Fleet. Separate running Taskbar groups were NOT SUPPORTED for the checked Codex CLI installation. The two verified console windows exposed no distinct AppUserModelIDs and Explorer exposed no separately labeled Codex buttons. The earlier real Gemini and ChatGPT windows each exposed a different Brave window identity. |
| Personal profiles and Codex Desktop | The observed pre-existing Brave window process kept its identity during the lifecycle test. Acceptance commands used only the dedicated runtime and recorded its Windows jobs. Independent Codex Desktop authentication remains NOT SUPPORTED. Authenticated Gemini Ultra and ChatGPT Plus acceptance remains MANUAL VERIFICATION REQUIRED. |

Alpha.5 remains the evaluation package. The live run established no MORPHFLEX implementation defect requiring a rebuild. [Codex App Server account and quota methods](https://learn.chatgpt.com/docs/app-server#authentication) · [ChatGPT Business plan naming](https://help.openai.com/en/articles/8801848)

## v0.2.0-alpha.5 independent execution

The unsigned portable package is `artifacts/release/0.2.0-alpha.5-20261212T113629993Z/Morphflex-win-x64.zip`. SHA-256 is `6b412dc51548da6662361e30812f2ab1de100cddc4cced298f765b21a0f33afe`. The x64 Release build used .NET SDK 10.0.405 and the native MSVC toolchain. The managed build had zero warnings and errors. An independent extraction verified the archive and all 22 payload hashes. The original logo matches the shipped copy. Alpha.4 remains available at `artifacts/release/0.2.0-alpha.4-20261212T102909770Z`.

| Scope | Observed Windows 10 result |
|---|---|
| Regression and portable launch | PASS. 24 core, 27 Windows system, seven Dashboard UI, 25 extracted Bridge, and eight standalone wire-contract checks. The Windows system and extracted Bridge suites include the core checks. |
| Preferences, modes and startup | PASS for fresh Launcher Only default, Alpha.4 migration, both disabled modes, explicit Tray start and stop, and Dashboard Only closing the manager. Native controls passed in English and Vietnamese on the Alpha.5 `112026100Z` candidate. Preference fixtures verified startup is opt-in. A real Windows sign-in test remains pending. |
| Fleet status and onboarding | PASS in English and Vietnamese at 120 DPI. Dashboard and Flyout showed exactly two registered, zero running, zero standby and two other for unavailable seats. Core tests cover signed-out, failed and unknown states. Add AI account explained the Codex Desktop limitation and created an unverified Web account, seat and Shell Link. |
| Launcher Only with real browser windows | PASS. Two isolated Brave instances outlived all four manager executables. Both exact session IDs and jobs were recovered after reopening and closing the Dashboard. Two independent Explorer buttons and both Flyout window activations were verified. Both buttons displayed the browser's generic page icon. |
| Independent CLI and closure | PASS. Two synthetic Codex processes retained separate CLI state and project folders across Dashboard restart. Two installed Codex App Servers (CLI 0.177.0-alpha.2.1) independently reported signed out from empty `CODEX_HOME` directories. Closing one left the other running. A reviewed browser close left the other owned job running. Reviewed hibernation left an unmanaged fixture running. Claude Code and Gemini CLI plans produced independent configuration roots. |
| Installed VS Code | PASS for two concurrent, job-owned VS Code windows with distinct user-data, extension, and project folders. The packaged launchers exited. Each window closed independently without closing the other. The test used synthetic settings and no Microsoft sign-in. |
| Authenticated and desktop acceptance | Real account sign-in was outside the portable regression run. The [live account acceptance](#v020-alpha5-live-account-acceptance) records the later Business account results. The [provider matrix](../architecture/PROVIDER_CAPABILITIES.md#alpha5-desktop-feasibility) covers the installed Codex Desktop and its limitations. |

The fixture-only `VISUAL_QA.zip` includes the operating-mode controls, matching fleet statistics, onboarding and unavailable-provider diagnostics, the native Windows views and actual Explorer buttons. Real Explorer restart, Windows 11, additional DPI configurations, pinning and pinned relaunch remain pending. [Production measurements](PERFORMANCE_REPORT.md#v020-alpha5-independent-execution)

## v0.2.0-alpha.4 native Windows experience

The unsigned portable package is `artifacts/release/0.2.0-alpha.4-20261212T102909770Z/Morphflex-win-x64.zip`. Archive SHA-256 is `dffb23dd6dba17dbc9cd1285ef0e782a3e984ef49062f2ade459825ff8e8e747`. A fresh extraction verified the archive and all 22 payload hashes. The packaged PNG matches the repository's original logo. Alpha.3 remains available at `artifacts/release/0.2.0-alpha.3-20261212T094121408Z`.

| Scope | Result |
|---|---|
| x64 Release build | PASS with .NET SDK 10.0.405 and the MSVC x64 toolchain. Zero managed build warnings and errors. |
| Registry, isolation, telemetry, AI Assets, backup and rollback | PASS. 22 core checks, 25 Windows system checks and 23 extracted bridge suite checks. The latter suites include the core checks. All eight standalone wire-contract assertions also passed. |
| Dashboard and localization | PASS. Seven UI Automation checks including actual account and seat creation, manual quota and the English/Vietnamese switch. Both languages were captured in the new native GUI. |
| Native shell and appearance | PASS for notification registration, duplicate handling, click dispatch, Escape, context menu, reviewed Hibernate, close-to-Tray, native exit preserving sessions, and appearance persistence. Recovery passed with a synthetic `TaskbarCreated` message. |
| Browser Taskbar and desktop feasibility | Two live Brave fixture windows reported distinct Windows identities, occupied two independently observed Explorer buttons, and both activated from the production Flyout. Custom running-window icons and pinned relaunch remain unverified. See the [provider capability matrix](../architecture/PROVIDER_CAPABILITIES.md). |
| Scope and cleanup | Tests used isolated runtime roots, `.invalid` browser fixtures, and session-bound close with an unmanaged fixture preserved. Windows 11, other display configurations, true Explorer restart and authenticated provider workflows remain pending. |

The [native acceptance report](V0.2-TRAY-ACCEPTANCE.md) lists the exercised and pending behaviors. Captures in the sibling `VISUAL_QA.zip` include the Explorer notification icon, native context menu, active and standby flyout, unavailable quota, appearance editor, empty fleet, both live Brave windows, and their two actual Explorer Taskbar buttons. [Production measurements](PERFORMANCE_REPORT.md#v020-alpha4-native-windows-experience)

## v0.2.0-alpha.3 dashboard redesign

The Developer A Windows 10 x64 evaluation ZIP is `artifacts/release/0.2.0-alpha.3-20261212T094121408Z/Morphflex-win-x64.zip`. SHA-256 is `3db97fa16ab980bbe56668275410d94c6312e7ab3e5ed65a73f17d520cd9f3a1`. The archive and all 20 payload paths, sizes, and checksums were verified from an independent extraction. The packaged logo matches the original PNG byte-for-byte. Repository development skills and visual fixtures are outside the ZIP.

| Check | Status | Evidence |
|---|---|---|
| Release build and regression | PASS | .NET SDK 10.0.405 x64. Zero warnings and errors. 21 core checks, seven dashboard UI checks, 24 Windows system checks, and 22 bridge checks passed. The test executable reuses its basic checks in the system and bridge runs. |
| Daily-use workflows | PASS | Created a local account and linked seat through the extracted dashboard. Fixture coverage included launcher operation, two independent CLI environments, two Brave profiles, quota refresh and manual detail, reviewed Hibernate Fleet, deployment and rollback, and portable roots. |
| Navigation and presentation | PASS | Reviewed Accounts, Sessions, all four populated AI Assets categories, Security, and Settings in the extracted application. Native captions, contextual actions, empty states, startup recovery, and profile and job status were visible. |
| Screenshot matrix | PASS | Actual windows captured in English and Vietnamese at 120 DPI (125% scaling), including normal, maximized, compact list and resized one- and two-column layouts. Extra captures show new-account, dropdown, context menu, Hibernate review, and runtime startup error. |
| Theme contrast | PASS | Representative normal text combinations measured 5.48:1 to 17.24:1. Accent action text measured 6.95:1 and the focus outline on hover measured 7.85:1. |
| Additional desktop accessibility modes | NOT TESTED | Windows High Contrast has a system-palette implementation. Other OS scaling levels and screen-reader acceptance remain open. |
| Provider sessions and Developer B integration | MANUAL VERIFICATION REQUIRED | Real provider sign-in and live quota, and integrated native Tray, appearance, Taskbar and Windows 11 remain outside this run. |

Before screenshots are under `artifacts/visual/0.2.0-alpha.3/before-alpha.2`. After screenshots are under `artifacts/visual/0.2.0-alpha.3/verified`. Each used sanitized data and captured only the launched application's windows. Review caught the DPI capture crop, a wrapped sort control, the badge fallback rendering in place of provider glyphs, an oversized asset preview, and a clipped Vietnamese filter label. The final capture includes the corrections. [Design contract](../requirements/NATIVE-UI-DESIGN.md) · [Performance evidence](PERFORMANCE_REPORT.md)

## v0.1.0 historical acceptance

MORPHFLEX 0.1.0 is an unsigned evaluation release for Windows x64. See the [test report](TEST_REPORT.md), [provider matrix](../architecture/PROVIDER_CAPABILITIES.md), and [known limitations](../KNOWN_LIMITATIONS.md).

| ID | Status | Evidence |
|---|---|---|
| AC-01 | PASS | Release build using .NET 10.0.405, zero warnings and errors |
| AC-02 | PASS | Dashboard launched from the independent ZIP extraction |
| AC-03 | PASS | Original branded PNG integrated and multi-resolution ICO generated from it |
| AC-04 | PASS | Fresh repository instance reads persisted seats |
| AC-05 | PASS | Independent live Brave jobs coexist |
| AC-06 | PASS | Two Brave profiles generated separate fixture Local State files |
| AC-07 | PASS | Two live native CLI fixture processes wrote separate CODEX_HOME and working-directory markers |
| AC-08 | PASS | Synthetic verified subjects/emails, shared account records and observed seat mismatch checks |
| AC-09 | PASS | Generated Shell Link started the extracted launcher and registered a real browser job |
| AC-10 | MANUAL VERIFICATION REQUIRED | Generated shortcut identities are documented per adapter. Live grouping and pinning remain manual |
| AC-11 | MANUAL VERIFICATION REQUIRED | Both fixtures used only their test directories. Personal browser data was not inspected |
| AC-12 | PASS | One browser job closed while a separate browser job stayed live. Unverified processes are skipped |
| AC-13 | PASS | Reviewed graceful stop on owned job, skip on unknown without review, no force path |
| AC-14 | MANUAL VERIFICATION REQUIRED | Installed Codex schema, signed-out `account/read`, and fixture observations checked. User-authorized provider sign-in is required for authentic quota |
| AC-15 | PASS | Unsupported data remains unavailable. Missing fixture percentage remains null |
| AC-16 | PASS | Asset checksum, independent-content conflict and rollback tests |
| AC-17 | PASS | Runtime, database and credential patterns are ignored. Release manifest lists app payload only |
| AC-18 | PASS | Controlled event codes and credential isolation tests |
| AC-19 | PASS | Extracted dashboard launched in Vietnamese and switched to English through Settings |
| AC-20 | PASS | 100 synthetic seats inserted concurrently, reopened and rendered in the dashboard fixture |
| AC-21 | PASS | Reproducible benchmark script and measurements. Working-set and startup targets missed |
| AC-22 | PASS | Local registry, dashboard and fixture startup have no cloud prerequisite |
| AC-23 | PASS | Application issues no paid inference requests. Launching subscribed provider tools is user's own usage |
| AC-24 | PASS | ZIP, extracted binaries, release manifest and checksums generated |
| AC-25 | PASS | Documented available and deferred capabilities, benchmarks and workflow limitations |

Manual operator checks cover interactive sign-in for intended seats, authenticated Codex quota and identity, and manual Taskbar pinning and live window grouping.

## v0.2.0-alpha.2 Developer A evaluation

Windows 10 x64 build 19045, .NET 10 Desktop Runtime 10.0.2, SDK 10.0.405. The release run extracted the archive into `.tooling/release-smoke` and used fresh runtime directories. Published dashboard, launcher and bridge binaries ran from that extraction. The ordinary suite passed 21 checks, the system run passed 24, the bridge run passed 22, and the dashboard UI run passed seven. Counts overlap where the executable reruns its base checks.

| Workflow | Status | Evidence |
|---|---|---|
| Account, seat, aliases, metadata, working folders, edits, persistence, deletion and duplicate identity | PASS | Dashboard created an account and linked browser seat. Registry fixtures cover identity matches, 100 seats, restart, safe removal and separately scoped profile deletion. Typed email duplicates are warnings and keep independent records. |
| Launcher Mode and independent Chromium profiles | PASS | A generated shortcut launched the extracted launcher. Two Brave jobs created independent Local State files on reserved fixture URLs. |
| Parallel Codex CLI, per-seat authentication state and working directories, dashboard restart | PASS | Two native synthetic Codex fixtures wrote distinct home and working-directory markers, and remained active through two extracted dashboard restarts. One exited independently while the other and a separate fixture profile stayed intact. |
| Codex App Server protocol, refresh and fallback | PASS | Installed Codex CLI 0.177.0-alpha.2.1 generated its schema and answered a signed-out `account/read` in an empty fixture home. The synthetic stdio exchange verified identity and plan, a 75-minute quota bucket, reset, cached data on an empty result, and structured 401. The extracted UI displayed manual used and remaining percentages. |
| Real Codex Business OAuth, both authorized identities, live rate limits and expired credentials | MANUAL VERIFICATION REQUIRED | Use the two-seat checklist in [First launch](../user-guide/QUICK_START.md). Fixture 401 behavior does not establish the provider's error shape for every expiry case. |
| Gemini Ultra and ChatGPT Plus web sign-in | MANUAL VERIFICATION REQUIRED | Use their own seat windows and verify the provider's displayed account and subscription. |
| Automatic quota for non-Codex adapters and independent Codex Desktop and Antigravity | NOT SUPPORTED | Use manual quota observations where applicable. |
| Individual close, Hibernate Fleet, unmanaged process protection | PASS | One Brave job went from seven processes and 212,209,664 bytes of summed working set to zero. The other stayed live until reviewed Fleet hibernation, when its seven processes and 329,826,304 bytes went to zero. A live process without kernel job ownership was skipped even when explicitly reviewed. CLI sessions require exit in the terminal. |
| Shared assets and runtime portability | PASS | Versioning, bounded imports, linked MCP consent, conflict detection, rollback, and metadata export exercised in fixtures. Fresh extraction and isolated explicit runtime roots exercised. |
| Core Bridge and localization | PASS | Extracted bridge exercised versioned process pipes, 100+ seats, and preference persistence. Dashboard opened in Vietnamese and switched to English. |
| Dashboard performance | FAIL | Working set and warm startup exceeded product targets. See the [performance report](PERFORMANCE_REPORT.md). |
| Production Tray, appearance editor, actual Taskbar grouping and Windows 11 | NOT TESTED | Track the integrated checks in the [native fleet acceptance matrix](V0.2-TRAY-ACCEPTANCE.md). |

The exact package was `artifacts/release/0.2.0-alpha.2-20261212T085620164Z/Morphflex-win-x64.zip`. Its archive SHA-256 is `4f03ffd6fa1fb37171f4dfbb89cebfa68261f11e4b04ed9f59227f23b3b42a45`. All 20 payload paths, sizes and hashes matched the manifest. The audit scope and process ownership controls are recorded in the [security audit](../security/SECURITY_AUDIT.md).
