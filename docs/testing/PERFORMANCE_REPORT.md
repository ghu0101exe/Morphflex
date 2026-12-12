# Performance report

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
