# First launch and manual authentication checklist

## Open a local Codex project

In Accounts, open the menu on the intended authenticated Codex CLI card and choose **Open Codex in a project**. Pick the local project folder and enter prompts in the Codex terminal. Read and respond to any approval prompts inside Codex. The session uses that seat's account and the selected folder. The seat's saved default project stays available for its shortcut.

To continue a conversation after closing its terminal, open the same seat's menu, choose **Resume a Codex conversation**, and select the project folder again. Codex opens its native conversation picker using the same account and local history. Use **Activate window** for a session that is already running. [Official Codex CLI commands](https://learn.chatgpt.com/docs/developer-commands?surface=cli)

Install the Windows x64 .NET 10 Desktop Runtime, then open `D:\Morphflex_App\Morphflex.exe` or the executable in an extracted portable ZIP. The installed runtime defaults to `D:\Morphflex_Data\runtime`. Choose **Add AI account**, pick a provider and application, and enter a display name. MORPHFLEX creates an isolated environment and shortcut for supported apps. Local labels remain unverified until the provider reports identity. The separate **New account** and **New seat** forms support links between existing records.

Use **Accounts** for profiles and quotas and **Sessions** to measure jobs or review **Close All Sessions**. Use **Security** to inspect isolation and sign-in evidence. **Settings** contains language, metadata backups, web-manifest import, About, and DNS diagnostics.

## Operating modes and seat appearance

Open **Settings → Windows Tray → Operating mode**. **Launcher Only** is the default and lets you start seats from their shortcuts with the Dashboard closed. **Dashboard Only** keeps management in the Dashboard when opened. Saving either mode disables the Tray and closes the running Tray instance for that package and runtime. Independent AI jobs continue running.

Choose **Lightweight Tray** and select **Start Tray Agent** to use the native notification icon. Single-click the icon for Quick Fleet, double-click for the Dashboard, or right-click for the native menu. Windows may place it under the hidden-icons arrow. Choose **Keep Tray running** to release the Dashboard when its window closes. **Start Tray at Windows sign-in** is opt-in. **Stop Tray Agent** exits the resident Tray and keeps the mode available for a later start.

Quick Fleet shows live seats first. Choose **Show all seats** for standby and other states. Select a seat to see its cached quota and timestamp, or use the review action to inspect exact sessions before closing. Privacy mode uses aliases.

Open a seat's action menu and choose **Seat appearance** for a live preview, badge, border, accent, or PNG/ICO import. **Shortcut** creates or repairs the generated Shell Link. For a Chromium seat, run it before repairing the shortcut so MORPHFLEX can read the owned window identity when exposed. Pin supported windows or shortcuts through Windows.

## Two Codex Business seats

1. Create seat **CB1** with adapter **Codex · CLI** and a distinct account record. Use **Browse** for the native `codex.exe` when automatic discovery is unavailable. Choose the first project directory. Leave the field empty to let MORPHFLEX create a private workspace.
2. Repeat for **CB2**, selecting its own account and a different project directory. Each seat owns a separate `CODEX_HOME` and uses the provider's file credential store inside that home.
3. Select only **CB1** and choose **Sign in to Codex → Browser sign-in**. Copy the link into your preferred browser or open the default browser. Select the intended Business account and workspace on the provider page. Keep the dialog open during authorization. Use **Restart sign-in** if the link expires or **Cancel** to end that attempt. Device-code sign-in is available when allowed by the provider and workspace.
4. Repeat for **CB2** with the other Business account. The official browser flow verifies each seat afterward if it has a linked account. Codex writes each seat's own credentials.
5. Launch both seats with **CLI**. Confirm each is in its intended project and both can run at once. Select each seat and choose **Refresh quota**. Verify account identity, subscription if returned, and quota/reset against the provider. A missing meter remains unknown.
6. Close one CLI from its own terminal and verify the other remains active. Close and reopen MORPHFLEX and reload sessions to confirm the remaining owned seat is recovered.

## Gemini Ultra and ChatGPT Plus

- Create **GM1** using **Gemini · Web** and **GP1** using **ChatGPT · Web**, each with its own account record. MORPHFLEX prefers Brave when installed. Browse to a supported Chromium browser executable if needed.
- Launch each with **Web**. In each independent window, sign in interactively and verify the intended subscription on the provider page. Browser sessions remain inside their seat data directories. App-side account identity and quota can remain unverified. Use **Manual quota** when there is a value you want to record.
- With both open, select one and use **Activate window**. Save work in both providers before trying **Close sessions** or **Close All Sessions**. Review the specific affected seats. Confirm an unrelated personal browser or terminal remains running.

Use **Reload** to update local state. **Remove** removes the seat record but leaves its profile files. **Delete local profile** is the separate confirmed action for deleting files. Use **Sessions** to see managed resource samples and MORPHFLEX memory. A confirmed graceful close reports measured before/after process working sets when available.

Device-code login is subject to provider/workspace policy. Use the native browser sign-in option if device-code sign-in is unavailable. [Official Codex sign-in methods](https://developers.openai.com/codex/auth)
