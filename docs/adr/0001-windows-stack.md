# 0001. Native Windows UI and OS SQLite

Use C# and .NET 10 LTS, WPF for the evaluation dashboard, and a separate UI-independent launcher. Use the Windows SQLite API to avoid third-party package restore and a separately bundled database engine. Ship a framework-dependent x64 package.

The WPF baseline exceeded the aggregate working set and startup budgets. A minimal Win32 window with the same .NET runtime showed that the main framework overhead can plausibly be reduced. WPF remains in this release for its data binding, existing accessibility stack, DPI-aware layout, and row virtualization. The Win32 baseline has only a window and a label. A feature-equivalent native UI and its own acceptance measurements would be needed to change the product's performance status. See the [performance report](../testing/PERFORMANCE_REPORT.md).
