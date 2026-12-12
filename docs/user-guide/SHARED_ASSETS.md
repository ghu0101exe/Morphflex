# Shared assets

Use **Prompts & rules** or **MCP / Skills** to create or import a text asset. Assign optional tags and adapter identifiers for compatibility. Saving adds a version. View previous content in the editor, then save it as a new version if needed.

Prompts deploy to the selected seat's workspace-state directory. Codex CLI rules deploy as a managed AGENTS.md. Codex Skills deploy as a managed SKILL.md in its own seat home subfolder. Deploy previews show the target and SHA-256. Confirm after reviewing the content. Close the seat before applying changes. A target with independent changes is treated as a conflict. Rollback uses the previous saved bytes and verifies their checksum.

To deploy an MCP asset to a Codex CLI seat, import or create a JSON object such as `{"mcpServers":{"example":{"url":"https://example.invalid/mcp"}}}`. The preview names the HTTPS endpoint, target configuration file, and resulting SHA-256. Confirm the explicit connection disclosure. MORPHFLEX writes one managed section to the seat's private Codex TOML, with tool approval set to prompt. Codex can contact that endpoint on a later launch. Deployment does not start Codex, an MCP executable, or a network request.

Managed deployment accepts one credential-free HTTPS server per seat. Existing independently managed MCP entries, unrelated edits to the last deployed version, and complex multiline TOML cause a conflict. Restore the backed-up bytes with **Roll back** when the deployed file is unchanged. Imported commands, headers, and other configurations remain available for review and export. Keep credentials within your provider configuration.
