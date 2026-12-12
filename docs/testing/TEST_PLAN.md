# Test plan

Build MORPHFLEX in Release with the .NET 10 SDK. Run Morphflex.Tests.exe directly so the process-lifecycle fixture uses the expected apphost. The test harness uses new local runtime roots, synthetic account records, an executable fixture, and no credentials. Its default checks cover paths, data models, persistence and migrations, concurrency, launch plans, quotas, ownership, shortcuts, backup, and rollback.

Use `scripts/Test-Release.ps1 -Archive <ZIP>` to extract a fresh copy, verify archive and payload hashes, drive the dashboard through Windows UI Automation with a synthetic 100-seat registry, and exercise live Chromium with distinct profiles and reserved .invalid hostnames. The live browser fixture exercises a generated shortcut and graceful closure from another process. It uses the documented launch path and leaves personal browser data untouched.

Use the benchmarks against a clean fixture runtime and against the headless Win32 baseline. Validate interactive logins, live provider quota, Taskbar pinning and grouping, and actual user workflows separately with the authorized operator. Never load-test a provider or access personal profiles.
