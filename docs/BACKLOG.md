# v0.2.0 backlog

These work items belong to the local solo workstream. The original A and B assignments are historical.

These work items supplement existing release work and provider limitations.

| ID | Owner | Work | Dependencies and exit evidence |
|---|---|---|---|
| MF-017 | B | Native System Tray integration | One icon, native menu and tooltip on Windows. Use the shared bridge for state |
| MF-018 | B | Quick Fleet Flyout UI | Keyboard, bounds, position, DPI, privacy, stale labels, collapsible standby, and 100 seats |
| MF-019 | B | Tray interactions and lifecycle | Click timing, dashboard close preferences, opt-in startup, single instance, full exit and shell recovery |
| MF-020 | B | Seat Appearance Editor and icon customization | Preview, reset, aliases, validated import, persistent icon variants and immutable identities |
| MF-021 | B | Windows 10/11 Taskbar and Tray compatibility | Evidence by provider for real groups, activation, pins, relaunch, and unsupported cases |
| MF-022 | A | Lightweight Tray architecture feasibility | Reproducible native and managed measurements, ADR and explicit performance limitations |
| MF-023 | A | Shared state and local IPC | Versioned bounded bridge, private transport, consistent reads, settings and reviewed hibernation |
| MF-024 | A | Cached quota and resource telemetry | Provider-specific, nullable, stale-aware cache. Verified job measurement and bounded explicit refresh |
| MF-025 | A | Performance and security hardening | 100-seat fixture, concurrency, protocol validation, privacy, unattended-network checks and baseline regression |
| MF-026 | A + B | Integrated native Windows fleet acceptance | Release test matrix on Windows 10/11. Run published workflows with synthetic profiles |

## Historical source ownership

| Area | Owner |
|---|---|
| `Morphflex.Core` identities and fleet contracts, `Morphflex.Platform` runtime, SQLite, job lifecycle and quota, and `Morphflex.TrayBridge` | A |
| Native Tray Agent, flyout UI, shell activation and per-provider Taskbar behavior, appearance UI and Windows visual fixtures | B |
| `Morphflex.App` dashboard integration at close and activation boundaries and existing `Morphflex.Platform/Shortcuts.cs` | B, coordinating changes to shared contracts with A |
| Shared protocol schema, release packaging and acceptance | Joint review. A owns compatibility and service behavior. B owns the Windows client and UI verification |

Use local behavioral fixtures and source checkpoints for ongoing development. [Local development](COLLABORATION.md)
