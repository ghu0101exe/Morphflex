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

- Codex's supported local App Server protocol documents `account/read`, `account/rateLimits/read`, and the possibility of provider or workspace-specific results. The CLI credential file is isolated under CODEX_HOME. [App Server protocol](https://github.com/openai/codex/blob/main/codex-rs/app-server/README.md) · [Codex config schema](https://github.com/openai/codex/blob/main/codex-rs/core/config.schema.json)
- Claude Code documents `CLAUDE_CONFIG_DIR` and Gemini CLI documents `GEMINI_CLI_HOME`. The documented paths describe configuration and state. Other OS-level authentication behavior remains environment-specific. [Claude Code settings](https://code.claude.com/docs/en/settings) · [Gemini CLI configuration](https://geminicli.com/docs/reference/configuration/)
- VS Code documents separate instances and the built-in Portable mode override. MORPHFLEX blocks Portable installations from this mode. [VS Code CLI](https://code.visualstudio.com/docs/configure/command-line) · [VS Code Portable](https://code.visualstudio.com/docs/setup/portable)
- Windows assigns Taskbar identity at the shortcut, window, and process levels. MORPHFLEX does not change existing third-party windows' AppUserModelIDs. [Microsoft AppUserModelIDs](https://learn.microsoft.com/en-us/windows/win32/shell/appids)
- Antigravity documents its own in-app browser sign-in profiles and applications, but those do not establish a MORPHFLEX-controlled multi-instance desktop configuration. [Antigravity browser profiles](https://antigravity.google/docs/separate-chrome-profile)
