# Developer B handoff

Track `origin/feat/windows-integration`. Own MF-017 through MF-021, and co-own MF-026. Keep Windows Shell, appearance editor, tray UI, and dashboard lifecycle changes on this branch. Start Windows feasibility and UI with controlled fixtures using the [wire contract](../architecture/TRAY_PROTOCOL.md). Use the core bridge as a short-lived, installed sibling process once available.

Use a hidden **top-level** window for TaskbarCreated and Shell callbacks. Re-register with `NIM_ADD` and `NIM_SETVERSION` after shell recreation and track the version-4 callback encoding. Cancel the delayed single-click action on a double click using the Windows double-click interval. Use the Shell icon rectangle, monitor work area, and per-monitor DPI for placement. Ensure keyboard selection, dismissal by Escape, and focus restoration. Document Windows' supported overflow settings and opt-in startup workflow.

Scope the tray instance to the Windows user and normalized runtime root. Use current-user permissions for its synchronization object. Launch the bridge with an explicit handle list and no console window. The dashboard can stay available if the resident agent fails to start or register the icon.

Retain stable seat IDs while editing appearance. Verify running-window grouping, activation, pinning, and relaunch by adapter through real controlled windows. Record unsupported behavior instead of substituting another Taskbar window. For Hibernate, show reviewed session identities and invoke the shared guarded operation. Never target an unverified process.

Run the [25 acceptance checks](../testing/V0.2-TRAY-ACCEPTANCE.md) against the integrated release on both target OS versions. Report observations by OS and adapter.

The core branch contains the measured native fixture, bridge executable project, and [verification instructions](../testing/V0.2-TRAY-CORE-REPORT.md). Use `activationTarget` on demand to obtain a scoped window candidate. Then apply the immediate owner and creation-time checks in the protocol before trying to activate it. Paint cached rows while the bridge starts asynchronously. The native probe demonstrates icon registration and re-add on Windows 10 with a synthetic message, and leaves real Explorer restart and Taskbar behavior for the integrated tests.
