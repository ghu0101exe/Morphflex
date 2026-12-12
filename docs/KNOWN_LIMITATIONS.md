# Known limitations

- Chromium and VS Code use separate local profiles. All seats run with the current Windows user's privileges. Claude Code and Gemini CLI use documented configuration roots. Native Microsoft and provider credential stores can have additional behavior.
- Codex Desktop and Antigravity independent launch are unavailable. Custom apps run a chosen trusted executable with no isolation claim. Claude/Gemini currently require a native Windows executable. npm .cmd shims are outside the supported launch mechanism.
- Taskbar shortcuts have badge icons and per-seat AppUserModelIDs. The target window supplies its own shell identity. Per-seat taskbar grouping and pinning require manual verification.
- The manager attempts graceful closure for verified owned windows after review. Terminal sessions are closed from their own terminal. User activity and unsaved work are unknown. Conversation restoration is a provider workflow. No forced fleet termination is implemented.
- Authenticated Codex refresh and identity are manual acceptance tests. Unsupported or missing quota stays unknown. The app shows the latest two windows on a tile. Quotas age from their observation and reset dates.
- Codex CLI can receive one reviewed credential-free HTTPS MCP endpoint per seat. Existing independent MCP entries and unsupported configuration formats require provider-side setup. Executable MCP imports stay in the registry for review or export. Codex CLI also supports direct rules and skill deployment. Prompts deploy as managed text files.
- Backup includes basic seat configuration and display settings. Accounts, provider profiles, credentials, custom argument values, paths, and session history are intentionally excluded.
- The 30 MB working-set and startup budgets are engineering targets. See the performance report for measured results.
- The Developer A alpha includes the dashboard, launcher, and on-demand Core Bridge. Production Tray, Quick Fleet Flyout, Seat Appearance Editor, Taskbar grouping, and Windows 11 validation are part of the Windows integration work.
