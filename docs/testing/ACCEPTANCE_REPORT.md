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
