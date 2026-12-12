# Provider capability matrix

Supported means the application implements the launch or workflow. It does not indicate authenticated end-to-end verification. Shortcut IDs and badge icons are assigned by MORPHFLEX. Live window grouping and manual pinning require separate verification.

| Adapter | Web | CLI | Desktop | Auth isolation | Parallel | Taskbar | Quota | Identity | Restore | Graceful close |
|---|---|---|---|---|---|---|---|---|---|---|
| ChatGPT / Codex Web | Yes | — | — | Chromium data directory | Yes | Shortcut only | Manual | Local record | Native browser profile | Owned windows |
| Gemini Web | Yes | — | — | Chromium data directory | Yes | Shortcut only | Manual | Local record | Native browser profile | Owned windows |
| Claude Web | Yes | — | — | Chromium data directory | Yes | Shortcut only | Manual | Local record | Native browser profile | Owned windows |
| Grok Web | Yes | — | — | Chromium data directory | Yes | Shortcut only | Manual | Local record | Native browser profile | Owned windows |
| Custom / declarative web | Yes | — | — | Chromium data directory | Yes | Shortcut only | Manual | Local record | Native browser profile | Owned windows |
| Codex CLI | — | Yes | — | CODEX_HOME and file credential store | Yes | Shortcut only | App Server or manual | App Server | Provider UI and CLI | Close terminal manually |
| Claude Code | — | Native EXE | — | Separate config and state. Login needs verification | Config-level | Shortcut only | Manual | Local record | Provider-native | Close terminal manually |
| Gemini CLI | — | Native EXE | — | Separate CLI home. Login needs verification | Config-level | Shortcut only | Manual | Local record | Provider-native | Close terminal manually |
| VS Code | — | — | Yes | Separate user data and extensions. System or extension sign-in may remain shared | Yes | Shortcut only | Manual | Local record | Provider-native | Owned windows |
| Custom executable | — | Yes | Yes | Application-dependent | Application-dependent | Shortcut only | Manual | Local record | Application-dependent | Desktop owned windows when available |
| Codex Desktop | — | — | Unavailable | Unavailable | Unavailable | Unavailable | Manual | Local record | Unavailable | Unavailable |
| Antigravity | — | — | Unavailable | Unavailable | Unavailable | Unavailable | Manual | Local record | Unavailable | Unavailable |

- Codex uses `account/read` and `account/rateLimits/read` through its installed App Server. Values and reset windows depend on the account. The CLI credential file is isolated under CODEX_HOME. The Dashboard can start official browser or device-code sign-in in that seat. Manual quota is available for other adapters. [App Server protocol](https://developers.openai.com/codex/app-server) · [Codex authentication](https://developers.openai.com/codex/auth)
- Alpha.2 retains the last official observation when a refresh returns no quota data. The dashboard and Core Bridge mark retained observations stale after a later unsuccessful account check. Quota Details shows the last seat check and updates reset countdowns locally while open. The installed CLI schema and signed-out exchange passed. Authorized account identity and live quotas remain operator checks. [Evaluation acceptance](../testing/ACCEPTANCE_REPORT.md#v020-alpha2-developer-a-evaluation)
- The Codex CLI asset workflow can write a confirmed credential-free HTTPS MCP endpoint to the seat's own `config.toml`. Other MCP types stay available for review or export. [Codex MCP configuration](https://developers.openai.com/codex/mcp)
- Claude Code documents `CLAUDE_CONFIG_DIR` and Gemini CLI documents `GEMINI_CLI_HOME`. The documented paths describe configuration and state. Other OS-level authentication behavior remains environment-specific. [Claude Code settings](https://code.claude.com/docs/en/settings) · [Gemini CLI configuration](https://geminicli.com/docs/reference/configuration/)
- VS Code documents separate instances and the built-in Portable mode override. MORPHFLEX blocks Portable installations from this mode. [VS Code CLI](https://code.visualstudio.com/docs/configure/command-line) · [VS Code Portable](https://code.visualstudio.com/docs/setup/portable)
- Windows assigns Taskbar identity at the shortcut, window, and process levels. MORPHFLEX does not change existing third-party windows' AppUserModelIDs. [Microsoft AppUserModelIDs](https://learn.microsoft.com/en-us/windows/win32/shell/appids)
- Antigravity documents its own in-app browser sign-in profiles and applications, but those do not establish a MORPHFLEX-controlled multi-instance desktop configuration. [Antigravity browser profiles](https://antigravity.google/docs/separate-chrome-profile)
