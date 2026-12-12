# Troubleshooting

- **Executable unavailable.** Browse to an installed native EXE by its absolute path. Select an ordinary installation of VS Code for isolated mode. Package-manager CMD shims are outside this release's launch support.
- **Runtime access denied.** Use a unique folder on a fixed local drive with an existing parent. If the folder is pre-existing and has broader permissions, choose a different path so MORPHFLEX initializes it with a private ACL.
- **Quota unknown.** Use manual entry or explicitly refresh from a signed-in Codex CLI seat with a compatible App Server version. The displayed timestamp is the actual last observation.
- **Session activity unknown.** Use Reload and check the provider UI. Close terminal sessions manually. MORPHFLEX refuses unverified processes and leaves provider prompts visible when the app needs to confirm closure.
- **Taskbar group or shortcut changed.** Recreate the shortcut after moving the portable folder. Per-seat icon and identity apply to the generated shortcut. The provider owns its running-window grouping.
- **Asset conflict.** Review the target displayed in Deploy. The registry refuses to overwrite an unmanaged target.
