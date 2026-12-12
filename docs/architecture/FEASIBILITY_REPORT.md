# Feasibility report

The workspace began on `main` at `8106f73`. The original logo was initially untracked and was retained byte-for-byte. The workstation reported Windows 10 build 19045 x64. It had SDKs 8.0.403 and 9.0.311 and Microsoft.WindowsDesktop.App 10.0.2. The Microsoft .NET 10.0.405 SDK was fetched into the ignored workspace tooling cache and its SHA-512 was checked against Microsoft's release metadata. No machine-wide toolchain installation was needed. The workstation exposes Brave, Edge, VS Code, Codex and a 32-bit MinGW compiler.

The minimal .NET 9 WPF experiment took 1,342 ms to render in its first sampled run. It used 98,611,200 bytes of working set and 79,241,216 bytes of private storage after 500 ms. WPF misses the memory target even at prototype scale. The dashboard uses software rendering, row virtualization and asynchronous registry loading. The repo includes a C# Win32 baseline in tests/Morphflex.Win32Probe. Final dashboard and comparison results are recorded in the [performance report](../testing/PERFORMANCE_REPORT.md).

Microsoft documents application identity for shortcuts, processes and windows separately. MORPHFLEX sets a dashboard identity and an ID in each generated Shell Link. Native third-party window identity follows the provider. No changes are made to Windows pinned items.

The assistant authenticated with no real provider accounts. Human sign-in and provider-specific acceptance remain separate. See the [provider capability matrix](PROVIDER_CAPABILITIES.md).
