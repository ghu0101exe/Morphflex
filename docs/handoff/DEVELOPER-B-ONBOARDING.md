# Developer B onboarding

The Windows integration branch shares the reviewed documentation baseline on `chore/collaboration-foundation`. The original release checkpoint is `38035cef6b9ec3b73d5c770f2889038ac67ad3c9`. The v0.2 requirements commit `89c677077f09b53cb0531b49a575d1f023ebae31` must be an ancestor of the Windows branch. Developer A's binary bridge dependency is pinned to `45752d934c717d75a6d7d2f573946a546abaebc0`. Keep Developer A's implementation in its own checkout. Foundation [PR #1](https://github.com/ghu0101exe/Morphflex/pull/1) is the shared documentation review.

## Checkout and read

```powershell
git clone https://github.com/ghu0101exe/Morphflex.git
Set-Location Morphflex
git switch --track origin/feat/windows-integration
git merge-base --is-ancestor origin/chore/collaboration-foundation HEAD
git status --short --branch
```

If the ancestry check fails, inspect the remote graph and reconcile with the team before working against a different contract. Existing Windows clones should fetch origin, switch to their existing local branch, and fast-forward from its upstream if they have no local divergence.

Read in this order:

1. [Repository instructions](../../AGENTS.md), [collaboration policy](../COLLABORATION.md), and [backlog and source ownership](../BACKLOG.md).
2. [v0.2 native fleet requirements](../requirements/V0.2-NATIVE-FLEET.md) and [official branding](../requirements/BRANDING.md).
3. [System architecture](../architecture/SYSTEM_ARCHITECTURE.md), [ADR 0002](../adr/0002-optional-tray-and-local-bridge.md), [protocol v1](../architecture/TRAY_PROTOCOL.md), and [actual bridge integration guide](../architecture/TRAY-INTEGRATION.md).
4. [Security model](../security/SECURITY_MODEL.md), [integrated acceptance matrix](../testing/V0.2-TRAY-ACCEPTANCE.md), and [Core evidence](../testing/V0.2-TRAY-CORE-REPORT.md). Run Core report source-based commands in A's pinned checkout.

## Use the pinned bridge

Run from the Windows integration checkout with PowerShell 7 and the x64 .NET 10 SDK installed.

```powershell
$coreSource = Join-Path (Get-Location) '.tooling\core-bridge-source'
$bridgeDir = Join-Path (Get-Location) '.tooling\tray-bridge-v1'
git clone --no-checkout https://github.com/ghu0101exe/Morphflex.git $coreSource
git -C $coreSource switch --detach 45752d934c717d75a6d7d2f573946a546abaebc0
dotnet publish (Join-Path $coreSource 'src\Morphflex.TrayBridge\Morphflex.TrayBridge.csproj') -c Release --self-contained false -o $bridgeDir
.\scripts\Test-TrayBridgeContract.ps1 -BridgeExecutable (Join-Path $bridgeDir 'Morphflex.TrayBridge.exe')
dotnet build Morphflex.sln -c Release
.\tests\Morphflex.Tests\bin\Release\net10.0-windows\Morphflex.Tests.exe
```

For an existing dependency checkout, fetch the Core branch and verify the same pinned SHA before building. The smoke script exercises each operation through real process pipes on a disposable private runtime with no seats. A's branch additionally has a populated 100-seat fixture and running-seat regression tests. Keep build output, shell fixtures and runtime data outside tracked paths. Package the full bridge publish directory alongside the production apps when coordinating MF-026.

## What B owns

| Issue | Deliverable and evidence |
|---|---|
| MF-017 | One optional native notification-area icon with original MORPHFLEX art, safe fleet tooltip, keyboard route, and native menu actions |
| MF-018 | Lightweight flyout with active rows, expandable standby, nullable and stale quota, local countdowns, privacy, measured resources, keyboard focus, and bounded scrolling at 100 seats |
| MF-019 | Use Windows click timing to cancel a pending single-click on double-click. Verify toggle, dashboard activation, dismissal, and fallback when no agent is available. Implement runtime-scoped single instance, close/Tray/ask, optional sign-in startup, full exit, and recovery after actual Explorer restart |
| MF-020 | Seat Appearance Editor with provider defaults, badge/color or border/background, validated PNG/ICO import, preview/reset, stable seat UUID, and persistence. Preserve product branding on MORPHFLEX surfaces |
| MF-021 | Windows 10 and 11 test evidence for the actual Taskbar grouping, pinning, relaunch, and foreground activation of supported provider windows. Record unsupported providers explicitly. Verify Shell icon rectangle, work area, mixed DPI, and multiple monitors |
| MF-026 with A | Integrated build, complete 25-case acceptance and platform matrix, screenshot/video evidence for visible behavior, and measured production performance |

A already owns and implements the transient bridge, SQLite and runtime boundaries, cached quota projection, explicit provider refresh and concurrency, per-runtime privacy preferences, verified owned-window lookup, and session-bound graceful close. B owns the native resident client, interaction, application of preferences, product artwork, window activation and shell identity. Use Core result codes and the exact reviewed seat/session IDs. Leave credentials with Core and leave force-termination logic out of Tray. Coordinate any shared-module changes using the [ownership table](../BACKLOG.md).

### Performance and exit criteria

The 7.9 MB resident and 8.2 MB visible results, 200 reopen cycles, and synthetic `TaskbarCreated` recovery were measured on a native **prototype**. Production targets remain less than 10 MB resident, near-zero idle CPU, responsive flyout for 100 registered seats, and stable working set across repeated use. Record tray-only, flyout, bridge, dashboard-only, and combined process observations. Do not leave the dashboard resident in Tray Mode.

Use fixtures on Windows 10 and Windows 11. Record the OS build, scaling, display configuration and provider per case. Verify real Explorer restart in an isolated Windows test session, shutdown safety with unrelated processes, and the complete acceptance matrix. Do not mark fixture evidence as production validation. Deliver the client code, reproducible test steps and evidence, and documented support/fallbacks in a Windows integration PR. Coordinate the integration order with A and wait for Foundation review before feature merges.

## Prompt for Developer B's coding agent

```text
Implement MF-017 through MF-021 on feat/windows-integration and coordinate MF-026 with Developer A. Read AGENTS.md and docs/handoff/DEVELOPER-B-ONBOARDING.md in order. Consume the protocol-v1 bridge built separately from core commit 45752d934c717d75a6d7d2f573946a546abaebc0. Reuse Core's snapshot, quota, activation lookup, preference and reviewed-close contracts. Use the original MORPHFLEX character logo and provider-aware seat icons. Prove actual OS behavior, lifecycle and production performance on Windows 10 and 11 with isolated fixtures. Keep Core services on A's branch and report blocked or untested acceptance criteria honestly.
```
