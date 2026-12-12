# Performance report

## v0.2.0-alpha.7 local profile evaluation

Windows 10 x64 at 125% scaling. Four empty-runtime Dashboard runs used a five-second settling interval and three-second CPU sample, with no working-set trimming. First fresh-runtime startup was 800 ms. Warm starts were 1,011, 793 and 836 ms, with an 836 ms median. Dashboard working set was 95.22–115.92 MiB. CPU samples on one logical core were 28.479%, 0%, 3.124% and 0%, with zero measured read and write bytes during the sampled intervals. The Dashboard remains above the warm-start and working-set targets.

The optional Tray used 8.93 MiB resident and 11.44 MiB with the Flyout open, both at 0% sampled CPU. Twenty-five Flyout cycles averaged 28.36 ms to visible, with a 47 ms maximum. Two native Brave fixture jobs ran with zero resident MORPHFLEX managers. The working sets include shared pages. Local evidence is under `D:\Morphflex_Data\development-evidence\0.2.0-alpha.7` and `D:\Morphflex_Data\development-cache\fixtures\benchmark\a0ac216dd4334a9d8e970d1801e421ba`.

## v0.2.0-alpha.5 independent execution

Windows 10 x64 build 19045 at 125% scaling with Desktop Runtime 10.0.2. The Windows cache was left intact. Working sets include shared pages. No working-set trimming was applied.

| Production scope | Working set | Timing and CPU |
|---|---:|---|
| Launcher Only after launch | 0 MiB across all four MORPHFLEX executables | Both isolated Brave jobs remained active. Reopening the Dashboard recovered the original two session IDs and closing it returned the manager process count to zero. |
| Transient Launcher | 32.65–32.66 MiB sampled peak | 254 and 410 ms to exit |
| Optional Tray resident | 7.96 MiB | 0% sampled CPU on one logical core |
| Optional Tray with Flyout | 10.86 MiB | 0% sampled CPU |
| Dashboard alone | 91.61–109.54 MiB total, 27.47–40.69 MiB private | 986 ms fresh runtime. Warm 808, 780, 745 ms, median 780 ms. All four samples measured 0% CPU and zero read/write bytes. |
| Transient Core Bridge | 33.21 MiB sampled peak | 288 ms lifetime for a local snapshot |
| Dashboard plus Tray | 145.20 MiB combined | Populated fixture with the bridge between requests |
| Flyout across 25 open and close cycles | 11.14 to 11.19 MiB | Mean 31.92 ms and maximum 41 ms to a visible window using the immediate Shell callback |

The Dashboard used an empty runtime on the first of four runs, five seconds of settling and five seconds of idle sampling. It reached the one-second fresh-runtime goal in this sample. The 30 MB working-set and 300 ms warm-start goals remain open. The resident Tray met its 10 MB goal. [Dashboard measurements](../../.tooling/benchmark/d1c679bf0f064d00959061ae5e0f0548/results.json) · [Tray measurements from the Alpha.5 `112026100Z` candidate](../../artifacts/visual/0.2.0-alpha.5/verified-112026/en/native-measurements.json)

The final ZIP extraction's two Brave fixture jobs used 756.90 MiB of summed process working sets, which can count shared pages in multiple processes. The reviewed single-seat close and Hibernate Fleet checks drained separate seven-process jobs from 218.78 MiB and 313.72 MiB to zero owned processes. An unmanaged fixture remained active. [Final Launcher Only observations](../../artifacts/visual/0.2.0-alpha.5/final-113629/taskbar/taskbar-observations.json)

## v0.2.0-alpha.4 native Windows experience

Production executables from `0.2.0-alpha.4-20261212T102909770Z` were measured on Windows 10 x64 build 19045 at 125%, with Desktop Runtime 10.0.2. The Dashboard used an empty fixture, a five-second settling period and four five-second idle samples. The native suite used synthetic seats and a 1.8-second CPU sample after settling. Working sets include shared pages and received no trimming.

| Production scope | Working set | Timing and CPU |
|---|---:|---|
| Tray resident | 8.48 MiB | Registered in 70 ms in the measured run. 0% idle CPU per logical core |
| Tray with flyout | 12.51 MiB | 0% sampled CPU |
| Dashboard alone | 90.66–108.39 MiB | 1,327 ms fresh runtime. Warm 824, 987, 756 ms, median 824 ms. 0% sampled CPU and zero read/write bytes |
| Dashboard plus Tray | 143.75 MiB combined | Dashboard 131.08 MiB and 0% CPU after the populated fixture settled |
| Core Bridge | 32.12 MiB sampled | Exited after 308 ms for one resource snapshot. Eight 100-seat process-plus-snapshot runs took 297–624 ms |
| Launcher Mode | 31.41–31.73 MiB sampled peak | Two new Brave seats, 232 and 408 ms through Launcher exit |
| Flyout, 25 open/close cycles | 12.66 to 12.68 MiB | Mean 33.48 ms and maximum 45 ms to a visible window using the immediate keyboard Shell callback. The subsequent data snapshot is asynchronous |

Mouse single-click adds the system double-click interval so a double-click can activate the Dashboard without a flyout flash. The resident Tray met its 10 MB budget in this sample. Dashboard exceeded the 30 MB, one-second fresh, and 300 ms warm targets. Alpha.3 measured 766 ms fresh and 755 ms warm on this workstation. The final UI run verified that close-to-Tray released the Dashboard process. A separate owned fixture remained active after Tray exit.

The browser lifecycle checks drained one seven-process job measured at 199.9 MiB and then a separate seven-process fleet at 306.5 MiB to zero owned processes. One external fixture process stayed running. These are summed process working sets. The Dashboard plus Tray figure covers the MORPHFLEX manager processes while the bridge is between requests. Browser jobs were sampled separately.

Raw data is retained in `.tooling/benchmark/1c85f0f8bd8f4be3a3a7c2d66891a01f/results.json` and `artifacts/visual/0.2.0-alpha.4/verified-102909`. The visual QA archive includes the native and launcher measurements, plus the separate focused Taskbar and activation run.

## v0.2.0-alpha.3 dashboard

Windows 10 x64 build 19045, Desktop Runtime 10.0.2 and 125% scaling. The archived alpha.2 executable and the final alpha.3 ZIP extraction each ran four times with an empty local fixture runtime on the first run, a five-second settling period and five seconds of idle sampling. The Windows cache was left intact.

| Metric | Alpha.2 baseline rerun | Alpha.3 final |
|---|---:|---:|
| Fresh-runtime startup | 888 ms | 766 ms |
| Warm startup samples | 738, 750, 769 ms | 755, 731, 819 ms |
| Warm median | 750 ms | 755 ms |
| Working set | 105.2–109.8 MiB | 91.6–91.8 MiB |
| Idle CPU per logical core | 0%, 0%, 4.676%, 12.173% | 0% in four samples |
| Process read and write bytes in idle samples | 0 | 0 |

These are individual workstation samples. Alpha.3 reached the fresh-runtime target in this run. Its working set and warm startup still exceed the 30 MB and 300 ms targets. The five-millisecond warm median increase is within the observed sample spread. The dashboard uses the existing row virtualization, allocates asset detail only for the selected category, and has no resident provider polling. Displayed quota countdowns advance locally.

Raw JSON is retained under `.tooling/benchmark/dc513dadaec54df79643219c93a69eb6` for alpha.2 and `.tooling/benchmark/7a72834b8b4d48b7a21db505b55035e5` for the final alpha.3. Both used `scripts/Measure-Morphflex.ps1`.

## v0.2.0-alpha.2 dashboard

The production WPF packages were run on Windows 10 x64 build 19045 with Desktop Runtime 10.0.2. Each configuration used an empty fixture runtime on the first of four runs, a five-second settling period, and five seconds of idle sampling. The OS cache was left intact. Measured working sets include shared pages.

| Metric | Archived 0.1.0 | Alpha.2 shipped settings | Alpha.2 experiment without tiered compilation |
|---|---:|---:|---:|
| Fresh-runtime startup | 1,680 ms | 816 ms | 988 ms |
| Warm startup samples | 833, 768, 850 ms | 769, 869, 775 ms | 904, 965, 1,450 ms |
| Warm median | 833 ms | 775 ms | 965 ms |
| Working set | 87.6–107.7 MiB | 95.8–111.2 MiB | 88.5–88.9 MiB |
| Idle CPU per logical core | 0–9.685% | 0–10.291% | 0% in four samples |
| Read and write bytes in the sampled intervals | 0 | 0 | 0 |

Alpha.2 avoids a schema write transaction on an initialized registry, loads adapter definitions with the catalog off the UI thread, caches account duplication results across filter changes, and retains virtualized seat rows. Instrumentation recorded 562–610 ms from managed application startup through catalog loading and 593–639 ms through the idle dispatcher marker with shipped settings. The difference between those phase markers was 29–34 ms. The catalog phase also includes WPF initialization, so the timings do not attribute the full phase to SQLite.

Retain default tiered compilation for this package. Disabling it reduced idle memory and sampled CPU, with a slower warm median. No tested WPF configuration reached the 30 MB working-set and 300 ms warm-start targets. The shipped package has no resident manager helper and issues provider requests on demand. The native and managed Win32 probes below remain the comparison points for a feature-equivalent presentation layer.

The live Brave tests measured 202.4 MiB across seven owned processes before individual close and 314.5 MiB across seven before Fleet hibernation. Both closed jobs reached zero processes. A checked process outside the session job kept running. Summed working set can double-count shared pages. Whole-machine memory reclamation and authenticated workloads were outside the fixture.

Raw JSON under `.tooling/benchmark` is retained in `7a7873d6d5ee40b5bbc775a21b1aed2f`, `e8e60cfa1c1f468bad91a52dd08dc915`, and `c38a45b4238d4b1497542aa7c1028245` respectively. Each run measured readiness with `scripts/Measure-Morphflex.ps1`. The experiment added `-DisableTiering`.

## v0.1.0 baseline history

Measured on Windows 10 x64 build 19045 with .NET Desktop Runtime 10.0.2. Toolchain SDK 10.0.405. Runs used synthetic fixtures with zero signed-in accounts. Byte fields below are divided by 1,048,576 for MiB. No working-set trimming was applied.

| Dashboard metric | Result | Target |
|---|---|---|
| First launch into a new runtime | 1,489 ms | Under 1,000 ms. Missed in this sample |
| Subsequent launches | 722, 745, 764, 794, 899 ms. Median 764 ms | Under 300 ms. Missed |
| Steady working set | 92.0–109.2 MiB | Under 30 MB. Missed |
| Private working set | 27.1–40.3 MiB | Report separately |
| Private bytes | 32.3–45.6 MiB | Report separately |
| Idle CPU | Five of six five-second samples at 0.0% of one logical core. One measured 14.354% | Intermittent CPU activity observed |
| Process read and write counters | Zero bytes during those idle windows | Report separately |
| Manager/helper processes | One dashboard and zero helpers with no sessions | No mandatory helpers |
| Dedicated GPU memory | Unavailable from the Windows performance counter in the test environment | Not tested |
| 100-seat registry | 885 ms parallel inserts and 2 ms catalog read in the final system suite | Supports 100 |

Startup measures process dispatch through local catalog initialization and the first idle dispatcher marker. The first measurement uses a fresh runtime folder. The Windows cache was not flushed. The idle sample starts after a six-second wait from readiness. Working set includes shareable pages, private working set counts private pages, and private bytes measure committed private storage. The reported process read and write counters are not a physical-disk trace.

The minimal Win32/.NET baseline used about 22.5 MiB working set, 3.7 MiB private working set, and 6.3 MiB private bytes. Its first window rendered in 112 ms and later samples were 90–116 ms. The baseline displays a window and label. It does not represent a feature-equivalent dashboard. It supports an investigation of a native Win32 list/table rewrite for the working-set and startup targets.

In the final Brave fixture, one session moved from 167.6 MiB summed working set across seven processes to zero owned processes after graceful close. The other Brave job remained live and later closed independently. Summed working set can count a shared page in more than one process. Actual machine-wide memory reclamation for authenticated workloads was not measured.

Reproduce with `scripts/Measure-Morphflex.ps1 -Executable <Morphflex.exe>`. For the comparison, build `tests/Morphflex.Win32Probe` and pass its executable with `-Probe`. Raw JSON is written beneath the ignored `.tooling/benchmark` directory.
