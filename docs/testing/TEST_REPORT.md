# Test report

The latest Developer A verification is recorded in the [alpha.2 acceptance report](ACCEPTANCE_REPORT.md#v020-alpha2-developer-a-evaluation). The results below describe the original 0.1.0 release.

Release builds use the x64 .NET 10 SDK. The solution compiles with warnings treated as errors. The automated suite exercises domain and quota models, path validation, registry migration and persistence, concurrency, profile lifecycle, launch arguments, audit redaction, asset versioning and rollback, and Shell Link creation.

The final portable ZIP passed verification of the archive hash and all 14 payload hashes. The Windows suite passed 17 of 17 checks with no failures or skips. This includes two native CLI fixture processes with separate CODEX_HOME paths and working directories, and two live Brave app profiles with separate data directories. A Shell Link started the first browser without the dashboard. Its job was still queryable after the launcher exited. One Brave job closed gracefully while the second kept running.

Four additional Windows UI Automation checks passed against the extracted dashboard. They covered Vietnamese at first launch with 100 seeded seats, opening and cancelling the seat editor, navigation into Settings, and switching to English at runtime. The Windows smoke runner used random local profile paths and reserved .invalid addresses. Personal provider profiles and real sign-ins were outside the test.

The installed Codex CLI 0.177.0-alpha.2.1 produced its App Server schema in an empty fixture home. A separate live process passed the stdio `initialize` and signed-out `account/read` checks with empty fixture storage. Authenticated protocol parsing and storage are exercised with synthetic responses. Real provider connectivity, interactive OAuth, live quota, Windows 11, third-party Taskbar pinning/grouping, and provider-native conversation recovery require further verification. Large asset and quota datasets were not stress-tested.

See [acceptance](ACCEPTANCE_REPORT.md) for status by criterion and [performance](PERFORMANCE_REPORT.md) for collected values.
