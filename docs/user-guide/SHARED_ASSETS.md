# Shared assets

Historical guide for releases through Alpha.6. The runtime asset workspace and its management commands were retired in Alpha.7. Existing private data stays in place.

Open **AI Assets** and select **MCP**, **Skills**, **Rules**, or **Prompts**. Use **New asset** or **Import asset** and add optional tags or compatible adapter identifiers. Saving adds a version. Select an asset to read it, edit it, or choose **Review deployment**. View previous versions in the editor and save one as a new version when needed.

Prompts deploy to the selected seat's workspace-state directory. Codex CLI rules deploy as a managed AGENTS.md. Codex Skills deploy as a managed SKILL.md in its own seat home subfolder. Deploy previews show the target and SHA-256. Confirm after reviewing the content. Close the seat before applying changes. A target with independent changes is treated as a conflict. Rollback uses the previous saved bytes and verifies their checksum.

To deploy an MCP asset to a Codex CLI seat, import or create a JSON object such as `{"mcpServers":{"example":{"url":"https://example.invalid/mcp"}}}`. The preview names the HTTPS endpoint, target configuration file, and resulting SHA-256. Confirm the explicit connection disclosure. MORPHFLEX writes one managed section to the seat's private Codex TOML, with tool approval set to prompt. Codex can contact that endpoint on a later launch. Deployment does not start Codex, an MCP executable, or a network request.

Managed deployment accepts one credential-free HTTPS server per seat. Existing independently managed MCP entries, unrelated edits to the last deployed version, and complex multiline TOML cause a conflict. Restore the backed-up bytes with **Roll back** when the deployed file is unchanged. Imported commands, headers, and other configurations remain available for review and export. Keep credentials within your provider configuration.
