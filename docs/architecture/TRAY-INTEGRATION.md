# Integrating the production Tray Agent with Core Bridge

The consumer contract is [Tray bridge protocol v1](TRAY_PROTOCOL.md). This implementation guide pins the producer to `45752d934c717d75a6d7d2f573946a546abaebc0` on Developer A's branch. The Windows branch carries the contract, documentation, and a transport smoke fixture. Build the bridge from the pinned Core checkout as a separate dependency. Keep Core changes on `feat/core-performance`. See the [Developer B handoff](../handoff/DEVELOPER-B-ONBOARDING.md).

## Source map

| Responsibility | Implemented source |
|---|---|
| Request, preference and result models | [TrayContracts.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Core/TrayContracts.cs) |
| Framing, bounds, and JSON rules | [TrayWire.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Core/TrayWire.cs) |
| CLI argument handling, request validation, operation dispatch and deadlines | [Morphflex.TrayBridge/Program.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.TrayBridge/Program.cs) |
| Snapshot, preference patch, hibernation preview and account refresh | [TrayFleetService.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Platform/TrayFleetService.cs) |
| Shared runtime path and ownership requirements, SQLite and quota coordination | [RuntimePaths.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Platform/RuntimePaths.cs), [RegistryStore.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Platform/RegistryStore.cs), [QuotaRefreshGate.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Platform/QuotaRefreshGate.cs) |
| Session recovery, guarded close and owned-window target | [SessionService.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Platform/SessionService.cs), [NativeJob.cs](https://github.com/ghu0101exe/Morphflex/blob/45752d934c717d75a6d7d2f573946a546abaebc0/src/Morphflex.Platform/NativeJob.cs) |

## Runtime and transport

Resolve the bridge from the trusted application directory. Ship `Morphflex.TrayBridge.exe` with its published dependencies and runtime metadata. Start it by absolute path with `CreateProcessW`, `CREATE_NO_WINDOW`, redirected binary stdin/stdout, and the explicit inherited handle list. Keep the request writer and response reader asynchronous relative to the flyout, and close the unused pipe ends in the parent. Activate this helper from user interaction. It has no listening endpoint and exits after one request.

Pass the same `--root <absolute path>` used for the dashboard and Launcher. The bridge chooses the explicit argument, then `MORPHFLEX_ROOT`, then `D:\Morphflex\runtime`. The parent directory must already exist for a new runtime. `RuntimePaths` enforces a fixed local Windows drive, normalized path, reparse checks, and permissions limited to the user, SYSTEM and Administrators. Use a private fixture root for automated tests. Keep the production Tray instance scoped to both the current Windows user and runtime.

Send a four-byte little-endian unsigned payload length and that many UTF-8 JSON bytes with no BOM. Read the four-byte header and then the exact payload, allowing for partial reads. The v1 request cap is 16 KiB and the response cap is 2 MiB. Reject unsupported versions or out-of-bounds responses. JSON uses case-sensitive camelCase fields and enum strings. Core refuses duplicate and unmapped request properties. The single response is either `{ "version": 1, "ok": true, "result": {} }` with operation-specific data, or `{ "version": 1, "ok": false, "error": "code" }`. A successful exchange, including a structured error, exits with code 0.

The operation deadline is 65 seconds, then the response write has up to 5 seconds. Use a bounded parent watchdog and surface missing/truncated frames or a nonzero process exit as an unavailable bridge. Invalid argv exits with 64 and write failure can exit with 1. Keep the child alive while reading the response; cleaning up a hung bridge applies only to the child process the caller launched. Do not terminate managed AI providers from the Tray client. On a timeout, query a new snapshot before retrying an action because a batch may already have applied some entries.

## Native Tray client

The x64 project in `src/Morphflex.TrayAgent` builds a static library for the Tray host. Add a project reference when creating the host and link `runtimeobject.lib` and `ole32.lib`. Build the native targets with Visual Studio MSBuild. The managed solution uses `dotnet build Morphflex.sln -c Release`.

- Construct `morphflex::tray::BridgeClient` with the dashboard's absolute runtime root. Use the typed request structs in `BridgeClient.h` for all six operations. `Submit` accepts one request at a time and returns immediately. Move the reply to the UI thread through the host message loop. Keep completion callbacks short and release the client outside its callback.
- `ReadCache` returns the last validated UTF-8 snapshot and its stale flag. On a successful preference change that enables privacy, or a timeout while applying it, the client discards the cache so older account labels cannot reappear.
- The client uses a 72-second parent watchdog by default. On timeout or shutdown it cancels local pipe I/O and stops only the launched Bridge process after checking job membership. A timed-out refresh, hibernate or preference update returns `SnapshotRequired` on subsequent mutations until a valid snapshot is fetched. The host owns the decision to retry.

Run the native smoke suite with PowerShell 7, MSVC x64 and the Windows SDK after [publishing the pinned bridge](../handoff/DEVELOPER-B-ONBOARDING.md#use-the-pinned-bridge).

```powershell
.\scripts\Test-NativeTrayClient.ps1 -BridgeExecutable .\.tooling\tray-bridge-v1\Morphflex.TrayBridge.exe
```

The script stages the test host beside the real Bridge, a synthetic Bridge and an empty application directory in separate fixture folders. It verifies all six operations, cached snapshot behavior, malformed and fragmented frames, explicit handle inheritance, the watchdog and cancellation on shutdown.

## Snapshot and preferences

```json
{"version":1,"operation":"snapshot","includeResources":true}
```

- Load a cached snapshot immediately when the flyout opens and request an updated one in the background. `TrayFleetService.Snapshot` rechecks sessions and reads SQLite. A snapshot makes no provider request. Compute reset countdowns on the client and avoid spawning processes on every hover or tick.
- `registeredSeats` excludes archived seats. Use the bridge's separate `runningSeats` and `standbySeats` counts. Launching, stopping, and unknown rows prevent the formula registered minus running from yielding standby. Each row has immutable `seatId`, nullable `sessionId` and one of `standby`, `launching`, `running`, `stopping`, or `unknown`.
- The row supplies `alias`, `badge`, `badgeColor`, `displayName`, `provider`, nullable `subscription`, `identityWarning`, and `refreshPending`. Use `seatId` to map to B's appearance store. The v1 wire carries no icon path, image bytes or executable path.
- `quota` contains up to 16 newest provider-specific buckets and `omittedQuotaBuckets` counts older entries. The bucket carries `product`, `window`, nullable percentage `remaining`, nullable offset-bearing `resetAt`, offset-bearing `observedAt`, `source` and `stale`. Missing data is unknown. Mark a value stale if Core marks it stale or it passes the one-hour observation window or reset time while visible. `knownQuotaSeats` counts fresh numeric observations and `lowQuotaSeats` is null when nothing fresh is known, otherwise it counts seats with a fresh percentage at or below 20.
- When requested, `resources` supplies `bridgeWorkingSetBytes`, nullable `managedWorkingSetBytes`, `measuredJobs`, `activeJobs` and `complete`. An active fleet with no measurable job yields null for managed memory. An empty job set yields zero. A partial sum needs a partial label. Sample resident Tray and dashboard separately and label shared pages when summing process working sets.
- Defaults are `privacyMode: true`, `closeBehavior: "close"` and `startAtSignIn: false`. `setPreferences` is a patch. It atomically persists only the runtime preference. B is responsible for lifecycle and application of opt-in startup through documented Windows mechanisms. The 0.1.0 dashboard does not consume the new Tray close preference yet.

```json
{"version":1,"operation":"setPreferences","preferences":{"privacyMode":true,"closeBehavior":"tray","startAtSignIn":false}}
```

## Refresh, activation, and Hibernate Fleet

Each JSON line below is a separate child invocation. The IDs are synthetic. In production copy both identifiers from the same current snapshot or review response.

```json
{"version":1,"operation":"refresh"}
{"version":1,"operation":"activationTarget","target":{"seatId":"10000000-0000-4000-8000-000000000001","sessionId":"20000000-0000-4000-8000-000000000001"}}
{"version":1,"operation":"previewHibernate"}
{"version":1,"operation":"hibernate","reviewed":[{"seatId":"10000000-0000-4000-8000-000000000001","sessionId":"20000000-0000-4000-8000-000000000001"}]}
```

- **Refresh.** Invoke only on an explicit action. Core handles eligible active Codex CLI accounts, deduplicates by account, and shares two refresh slots across processes in one runtime. `QuotaRefreshGate` keeps the leases under private runtime permissions. An empty `results` array means there is no eligible account. Render per-seat results, including `quota-refreshed`, `quota-unavailable`, `provider-signed-out`, `identity-changed`, `refresh-busy`, and `session-changed`. Load a fresh snapshot afterwards. Unsupported providers keep their cached or unknown display.
- **Activation.** Ask only for the row's live session on user click. Under an `available` result, parse decimal-string `windowHandle` and `processStartFileTime` as pointer-width and 64-bit values. Verify the current HWND PID and process creation FILETIME immediately before activating. Discard stale values and respect Windows foreground rules. `session-changed`, `ownership-unavailable` and `no-owned-window` provide safe fallbacks. The response identifies a verified candidate window. It does not set foreground, Taskbar grouping or AppUserModelID.
- **Hibernate.** Call preview, show the exact `seatId` and `sessionId` candidates by alias, and warn that `activity: "unknown"` can mean unsaved work. Use `supportsGracefulClose` to identify unsupported candidates. Only send the pairs confirmed by the user. The bridge accepts 1–100 unique seats, rechecks live session ownership, and issues no forced-close operation. `already-stopped`, `session-changed`, `session-busy`, `ownership-unavailable`, `close-in-provider`, `already-stopping`, `no-owned-window`, `closed-gracefully`, `close-pending` and per-seat `operation-unavailable` all require clear UI. A replacement session requires a new preview and review.
- **Errors.** Render safe, local messages for `bad-frame`, `unsupported-version`, `bad-request`, `runtime-unavailable`, `operation-unavailable`, `operation-failed`, `operation-timeout` and `response-too-large`. Treat unknown codes and transport errors conservatively. Avoid putting reply bodies, paths or account data into logs or notifications. Preserve the last usable snapshot with a stale or service-unavailable indicator.

Privacy mode uses the seat alias. Even with privacy disabled, the bridge exports a filtered display name and optional subscription. Raw email, account ID, provider subject, secrets, and provider paths stay outside the contract. Local private pipes and ACLs prevent an exposed service. Applications running under the same Windows user remain inside the same trust boundary.
