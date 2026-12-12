# Shared assets

Use **Prompts & rules** or **MCP / Skills** to create or import a text asset. Assign optional tags and adapter identifiers for compatibility. Saving adds a version. View previous content in the editor, then save it as a new version if needed.

Prompts deploy to the selected seat's workspace-state directory. Codex CLI rules deploy as a managed AGENTS.md. Codex Skills deploy as a managed SKILL.md in its own seat home subfolder. Deploy previews show the target and SHA-256. Confirm after reviewing the content. Close the seat before applying changes. A target with independent changes is treated as a conflict. Rollback uses the previous saved bytes and verifies their checksum.

MCP files can be reviewed and exported as text. The application does not run MCP commands or enable integrations. Review each executable command and the provider's configuration before enabling an imported MCP server elsewhere. MCP environment values, headers, and recognized credential fields must use placeholders such as `${TEST_TOKEN}`. Keep credentials in your native provider configuration.
