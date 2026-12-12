# Acceptance report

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
