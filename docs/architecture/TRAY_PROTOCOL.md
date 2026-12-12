# Tray bridge protocol v1

The bridge and resident native client share the product workstream. The client owns Windows click handling, focus, startup, and activation. The bridge owns sanitized projections and reviewed session operations.

The Win32 client vendors PicoJSON 1.3.0 under its two-clause BSD license. The upstream header at revision `25fc213cca61ea22b3c2e4db8def9927562ba5f7` has SHA-256 `5ddf7276d04926da7be243e7af49258e78cc27278ee9097ba45b942c7a6b5f9d`. The portable package carries the license beside `Morphflex.Tray.exe`.

## Transport

Launch the installed sibling `Morphflex.TrayBridge.exe` with no shell and an optional `--root <absolute local path>` argument. Standard input and output are private inherited anonymous pipes. The parent opens only the necessary handles, restricts child inheritance to the explicit handle list, closes its copies of the child pipe ends, and uses a watchdog. Keep binary framing off the UI thread. The child accepts one request and emits one response before exiting. Keep credentials, provider reply bodies, path details, and raw exception messages out of the wire, logs, and tooltips.

Each frame starts with a 4-byte unsigned little-endian payload length, followed by exactly that many bytes of UTF-8 JSON. Limit requests to 16 KiB and responses to 2 MiB. Property names and string enum values use camelCase. Frame reads must tolerate fragmented data. Protocol version is the integer `1`. Success returns `{"version":1,"ok":true,"result":{...}}`. Failure returns `{"version":1,"ok":false,"error":"code"}`. The literal error is appropriate for localization by the client, and the exit code is zero for a structured exchange.

## Operations

| Operation | Request fields after `version` and `operation` | Result |
|---|---|---|
| `snapshot` | `includeResources` optional boolean, defaults false | `capturedAt`, fleet counts, `seats`, `preferences`, and optional `resources` |
| `refresh` | None. Invoke only after explicit user action | `results` containing affected seat IDs and safe status codes. Refreshes supported active accounts in a bounded batch |
| `previewHibernate` | None | `sessions` with seat ID, session ID, alias, state, `activity` and `supportsGracefulClose`. Show these exact sessions for review |
| `activationTarget` | `target` object with the current `seatId` and `sessionId` from a row | `status`. When available, `windowHandle` and `processStartFileTime` are decimal strings, and `processId` is an integer |
| `hibernate` | `reviewed` array of `seatId` and `sessionId` pairs selected in the explicit review | `results` containing seat ID, session ID, and status. A replacement session is skipped |
| `setPreferences` | `preferences` object with any of `privacyMode`, `closeBehavior`, `startAtSignIn`, and `mode` | Modes are `launcherOnly`, `lightweightTray`, and `dashboardOnly`. New defaults are Launcher Only, privacy on, close behavior `close`, and startup off. Close variants are `close`, `tray`, and `ask`. The Tray honors close and startup options only in Lightweight Tray. |

Examples:

```json
{"version":1,"operation":"snapshot","includeResources":true}
{"version":1,"operation":"setPreferences","preferences":{"mode":"lightweightTray","privacyMode":true,"closeBehavior":"ask"}}
```

A seat includes its immutable `seatId`, alias, badge and color, display name, provider, optional subscription, operational state, nullable active `sessionId`, `refreshPending`, `identityWarning`, and `quota`. The Core gives active job states precedence. Idle seats can be `standby`, `unavailable` for an unsupported adapter, `failed` after an owned launch failure, or `authenticationRequired` after a verified signed-out observation. A running process stays `running` during provider sign-in. A failed quota request does not change the operational state by itself. `registeredSeats` equals `runningSeats + standbySeats + otherSeats`. `activeSessions` counts active, non-archived rows separately for exact-session actions.

Buckets contain product/window, nullable `remaining`, `resetAt`, `observedAt`, `source`, and `stale`. The response carries up to 16 recent buckets per seat and reports `omittedQuotaBuckets`. Compute the countdown from `resetAt` locally. Stale or missing readings do not enter the nullable `lowQuotaSeats` count. A fresh remaining reading at or below 20% is low.

`resources` contains `bridgeWorkingSetBytes`, nullable `managedWorkingSetBytes`, `measuredJobs`, `activeJobs`, and `complete`. Partial or absent values require explicit labels. The resident client measures its own process and may show a separate dashboard measurement. Owned-job sums can include shared pages more than once. Alpha.4 adds `registeredAccounts` and `language` as optional snapshot fields for the resident display.

The client uses seat aliases by default. The wire never exports account email, provider subject, raw account ID, credential material, or provider filesystem paths. Preference writes change runtime configuration only. Applying the opt-in startup setting or dashboard close behavior is part of the client lifecycle. A stale or inapplicable hibernation request is skipped using the central ownership service. No operation forces a stop or impersonates an interactive confirmation.

The bridge reports hibernation activity as `unknown` because current adapters cannot establish whether the user has unsaved work. The review must make this visible. The service skips unverified ownership, changed sessions, and sessions still launching. Adapters without graceful-close support report `close-in-provider`.

For activation, the bridge returns only a visible window from the matching live Windows job. The client rechecks the HWND owner and process creation time immediately before invoking documented foreground activation on the user click. It should discard a changed or unverified target. HWND delivery does not establish a Taskbar grouping capability.

Close the request pipe after writing a frame and drain the response asynchronously. The bridge operation deadline is 65 seconds and the response write deadline is 5 seconds. The parent should use an independent watchdog. Long batches may have applied some operations before a timeout, so reload a snapshot before retrying. Quota refresh permits two provider operations across processes within the runtime and one operation per account. The gate uses handle lifetime under the private runtime root, so aborted processes release their slots.

For fixture development, use the reproducible [core test and benchmark instructions](../testing/V0.2-TRAY-CORE-REPORT.md).
