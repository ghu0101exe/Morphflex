# Developer B handoff

Use the [canonical onboarding package](DEVELOPER-B-ONBOARDING.md) for the verified checkout, pinned dependency, test commands, and coding-agent prompt.

Track `origin/feat/windows-integration`. Own MF-017 through MF-021, and co-own MF-026. Keep Windows Shell, appearance editor, tray UI, and dashboard lifecycle changes on this branch. Start Windows feasibility and UI with controlled fixtures using the [wire contract](../architecture/TRAY_PROTOCOL.md). Use the core bridge as a short-lived, installed sibling process once available.

Use a hidden **top-level** window for TaskbarCreated and Shell callbacks. Re-register with `NIM_ADD` and `NIM_SETVERSION` after shell recreation and track the version-4 callback encoding. Cancel the delayed single-click action on a double click using the Windows double-click interval. Use the Shell icon rectangle, monitor work area, and per-monitor DPI for placement. Ensure keyboard selection, dismissal by Escape, and focus restoration. Document Windows' supported overflow settings and opt-in startup workflow.

Retain stable seat IDs while editing appearance. Verify running-window grouping, activation, pinning, and relaunch by adapter through real controlled windows. Record unsupported behavior instead of substituting another Taskbar window. For Hibernate, show reviewed session identities and invoke the shared guarded operation. Never target an unverified process.

Run the [25 acceptance checks](../testing/V0.2-TRAY-ACCEPTANCE.md) against the integrated release on both target OS versions. Report observations by OS and adapter.
