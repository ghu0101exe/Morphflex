# Security audit

The release scope includes app-owned filesystem paths, SQLite inputs, process creation and graceful closure, provider identity and quota protocol parsing, Shell Links, and shared asset deployment.

- Argument tests use spaces, quotes, a trailing backslash and shell metacharacters and verify what the fixture child actually receives.
- Path tests reject local traversal, drive-relative paths, alternate data streams, UNC paths and unsafe URLs. Managed runtime code checks reparse attributes before operating. String checks and ACLs provide protection from accidental conflicts. A same-user process retains write access and can race path checks.
- A trusted executable receives the current user's permissions. The launch plan never invokes a shell on an imported command. A fixture confirms inherited OpenAI API-key variables are withheld.
- Sessions never search for targets by executable name. Tests verify ownership continuity, skipped shutdown, lifecycle cleanup, and independence from other jobs.
- Asset writers refuse unmanaged files, verify content and backup hashes, and roll back the latest deployment. Imported MCP and skills text is untrusted until reviewed. User-entered asset text and custom argument values must be treated as local sensitive input even though they are excluded from metadata backups.
- Logs accept controlled event-code shapes and do not contain exception messages, command lines, provider responses, or account details. Codex may write its own logs or history inside its home according to provider settings.
- This is a local source and runtime review. No independent penetration test, signing, or authenticated provider credential test was performed.

The alpha.2 evaluation used only disposable, ACL-scoped runtime directories. The credential signature scan covered tracked source and the Developer A checkpoint. Ignore rules covered the runtime, credential files, browser profiles under the runtime, SQLite, tooling fixtures, and package outputs. The ZIP inventory and hashes matched the application-only manifest. The original logo hash after packaging matched the tracked source. The Hibernate Fleet fixture left a live process running after a reviewed request found no kernel job ownership. The quota fixture verified that unavailable data left cached readings in place and that a structured authorization failure was recorded as a controlled local event.
