# First launch and manual authentication checklist

Install the Windows x64 .NET 10 Desktop Runtime, extract the ZIP, then open `Morphflex.exe`. In **Settings**, choose **Change data folder** if you want a different private runtime. The default is `D:\Morphflex\runtime`. The dashboard can change data folders without closing AI sessions. Use **New account** to create a local record, or create one while editing a seat. Local labels remain unverified until the provider reports identity.

## Two Codex Business seats

1. Create seat **CB1** with adapter **Codex · CLI** and a distinct account record. Use **Browse** for the native `codex.exe` when automatic discovery is unavailable. Choose the first project directory. Leave the field empty to let MORPHFLEX create a private workspace.
2. Repeat for **CB2**, selecting its own account and a different project directory. Each seat owns a separate `CODEX_HOME` and uses the provider's file credential store inside that home.
3. Select only **CB1** and choose **Sign in to Codex**. Select **Yes** for the official browser flow or **No** for device-code sign-in if your workspace permits it. Use the intended Business account. In a browser with existing sessions, check which account is selected before approving the provider page. Complete the flow in the browser and return to the terminal.
4. Repeat for **CB2** with the other Business account. If the vendor's sign-in process is still open, close its terminal when done and select **Reload**. Keep the personal Codex environment separate and let Codex write each seat's credentials.
5. Launch both seats with **CLI**. Confirm each is in its intended project and both can run at once. Select each seat and choose **Refresh quota**. Verify account identity, subscription if returned, and quota/reset against the provider. A missing meter remains unknown.
6. Close one CLI from its own terminal and verify the other remains active. Close and reopen MORPHFLEX and reload sessions to confirm the remaining owned seat is recovered.

## Gemini Ultra and ChatGPT Plus

- Create **GM1** using **Gemini · Web** and **GP1** using **ChatGPT · Web**, each with its own account record. MORPHFLEX prefers Brave when installed. Browse to a supported Chromium browser executable if needed.
- Launch each with **Web**. In each independent window, sign in interactively and verify the intended subscription on the provider page. Browser sessions remain inside their seat data directories. App-side account identity and quota can remain unverified. Use **Manual quota** when there is a value you want to record.
- With both open, select one and use **Activate window**. Save work in both providers before trying **Close sessions** or **Hibernate Fleet**. Review the specific affected seats. Confirm an unrelated personal browser or terminal remains running.

Use **Reload** to update local state. **Remove** removes the seat record but leaves its profile files. **Delete local profile** is the separate confirmed action for deleting files. Use **Sessions** to see managed resource samples and MORPHFLEX memory. A confirmed graceful close reports measured before/after process working sets when available.

Device-code login is subject to provider/workspace policy. Use the native browser sign-in option if device-code sign-in is unavailable. [Official Codex sign-in methods](https://developers.openai.com/codex/auth)
