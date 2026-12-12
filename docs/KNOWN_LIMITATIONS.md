# Known limitations

- Chromium and VS Code use separate local profiles. All seats run with the current Windows user's privileges. Claude Code and Gemini CLI use documented configuration roots. Native Microsoft and provider credential stores can have additional behavior.
- Codex Desktop and Antigravity independent launch are unavailable. Custom apps run a chosen trusted executable with no isolation claim. Claude/Gemini currently require a native Windows executable. npm .cmd shims are outside the supported launch mechanism.
- Seat shortcuts carry a multi-resolution icon and can reuse the AppUserModelID observed on an owned Chromium window. Running-window identity and icon remain provider-managed. Manual pinning and pinned relaunch depend on how Windows and the provider handle that identity.
- The manager attempts graceful closure for verified owned windows after review. Terminal sessions are closed from their own terminal. User activity and unsaved work are unknown. Conversation restoration is a provider workflow. No forced fleet termination is implemented.
- Authenticated Codex refresh and identity are manual acceptance tests. Unsupported or missing quota stays unknown. The app shows the latest two windows on a tile. Quotas age from their observation and reset dates.
- Earlier asset records and provider configuration remain in private runtime storage. Configure provider-specific extensions using the supported provider workflow.
- Backup includes basic seat configuration and display settings. Accounts, provider profiles, credentials, custom argument values, paths, and session history are intentionally excluded.
- The 30 MB working-set and startup budgets are engineering targets. See the performance report for measured results.
- The native Tray is optional in Alpha.5. Windows 11, mixed-monitor DPI, real Explorer restart, and live pinning remain operator acceptance scenarios. The Tray refreshes its local snapshot on open and runs provider quota refresh only on request.
