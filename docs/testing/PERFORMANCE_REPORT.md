# Performance report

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
