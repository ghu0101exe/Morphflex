# Tray bridge protocol v1

Developer A owns the bridge and wire compatibility. Developer B owns the resident client and click, focus, preference application, and actual window activation. The client may use recorded synthetic frames before the bridge lands.

## Transport

Launch the installed sibling `Morphflex.TrayBridge.exe` with no shell and an optional `--root <absolute local path>` argument. Standard input and output are private inherited anonymous pipes. The parent opens only the necessary handles, restricts child inheritance to the explicit handle list, closes its copies of the child pipe ends, and uses a watchdog. Keep binary framing off the UI thread. The child accepts one request and emits one response before exiting. Keep credentials, provider reply bodies, path details, and raw exception messages out of the wire, logs, and tooltips.

Each frame starts with a 4-byte unsigned little-endian payload length, followed by exactly that many bytes of UTF-8 JSON. Limit requests to 16 KiB and responses to 2 MiB. Property names and string enum values use camelCase. Frame reads must tolerate fragmented data. Protocol version is the integer `1`. Success returns `{"version":1,"ok":true,"result":{...}}`. Failure returns `{"version":1,"ok":false,"error":"code"}`. The literal error is appropriate for localization by the client, and the exit code is zero for a structured exchange.

## Operations

| Operation | Request fields after `version` and `operation` | Result |
|---|---|---|
| `snapshot` | `includeResources` optional boolean, defaults false | `capturedAt`, fleet counts, `seats`, `preferences`, and optional `resources` |
| `refresh` | None. Invoke only after explicit user action | `results` containing affected seat IDs and safe status codes. Refreshes supported active accounts in a bounded batch |
| `previewHibernate` | None | `sessions` with seat ID, session ID, alias and state. Show these exact sessions for review |
| `hibernate` | `reviewed` array of `seatId` and `sessionId` pairs selected in the explicit review | `results` containing seat ID, session ID, and status. A replacement session is skipped |
| `setPreferences` | `preferences` object with any of `privacyMode`, `closeBehavior`, and `startAtSignIn` | Updated preferences. Default privacy is on, close behavior is `close`, startup is off. Close variants are `close`, `tray`, and `ask` |

Examples:

```json
{"version":1,"operation":"snapshot","includeResources":true}
{"version":1,"operation":"setPreferences","preferences":{"privacyMode":true,"closeBehavior":"ask"}}
```

A seat includes its immutable `seatId`, alias, badge and color, display name, provider, optional subscription, lifecycle state, and quota buckets. Use `state=standby` when the registry has no active session. An unknown lifecycle is not standby. Buckets contain product/window, nullable `remaining`, `resetAt`, `observedAt`, `source` and `stale`. Compute the visible countdown from `resetAt` locally. The summary exposes `knownQuotaSeats` and nullable `lowQuotaSeats`. Stale or missing readings do not enter the low-quota count. A fresh remaining reading at or below 20% is low. Optional resource samples separate the bridge's own working set from the measured sum for owned jobs. Partial or absent values require explicit labels. The resident client owns measurement of its own process. Dashboard measurement remains separate.

The client uses seat aliases by default. The wire never exports account email, provider subject, raw account ID, credential material, or provider filesystem paths. Preference writes change runtime configuration only. Applying the opt-in startup setting or dashboard close behavior is part of the client lifecycle. A stale or inapplicable hibernation request is skipped using the central ownership service. No operation forces a stop or impersonates an interactive confirmation.
