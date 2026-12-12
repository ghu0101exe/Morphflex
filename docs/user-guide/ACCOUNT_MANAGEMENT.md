# Seats, identities, and quota

A seat is a local execution setup with its own UUID and storage. An account is a provider identity record. Seats can reference the same account explicitly. A matching observed provider subject or verified provider email can flag separate records as potential duplicates. A manually entered display name or email is unverified.

Once a profile exists, create a fresh seat when the account or adapter changes. To keep a previously created browser profile, launch it with the same browser installation. Keep credential stores in the provider's native location within the seat when supported.

For manual quota, select one seat with a linked account and enter a product, window, used percentage and optional reset date including offset. The default display shows remaining percentage. For Codex CLI, explicitly refresh from an already signed-in seat. Unsupported providers and incomplete responses display unknown data. Cards show the latest two observations and expose source, observation, and reset details in the tooltip.

Use **Remove** to remove a seat's registry record and recorded sessions while keeping provider files. Use **Delete local profile** to retain the registry record and permanently delete its managed folder, including the default workspace, credentials, browser data, and shortcuts. Review the confirmation and close provider applications first. A separately configured project directory is outside the managed profile. Remove obsolete copies of generated shortcuts manually, including ones pinned to Taskbar.
