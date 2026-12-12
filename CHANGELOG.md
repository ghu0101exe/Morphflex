# Changelog

## 0.2.0-alpha.8

Codex CLI cards can open a selected local project or launch Codex's native conversation picker for that project. Both actions use the seat's existing provider home and the same Windows job ownership as normal launches. Choosing a project for a session preserves the saved default working folder.

## 0.2.0-alpha.7

Retains the approved Alpha.5 design, navigation for Accounts, Sessions, Security, and Settings, and the optional native Tray. Removes the retired asset workspace and management service. Previous asset records and provider configuration stay in private storage. Close All Sessions retains exact-session confirmation and Windows job ownership checks.

## 0.2.0-alpha.6

Adds verified local source snapshots, explicit release identifiers, and a stable Windows installation with a separate private runtime. The Dashboard applies its independent Windows identity before initialization and to its main window. Codex browser sign-in can copy the official link to a preferred browser, open the default browser, cancel, and restart a pending flow.

## 0.2.0-alpha.5

Launcher Only is the default for new runtimes. Settings adds Lightweight Tray and Dashboard Only, with explicit Tray start and stop controls and optional Windows sign-in startup. Existing opt-in and close preferences migrate from Alpha.4. Add AI account creates a local account, isolated environment, and its launch shortcut in one workflow. The Dashboard and Quick Fleet use shared state calculations, including unavailable, sign-in required, failed, and unknown states.

The Windows launcher remains transient. Supported seats can outlive all MORPHFLEX manager processes and recover their Windows job ownership when the Dashboard is reopened. Codex Desktop and Antigravity remain unavailable for independently authenticated desktop seats.

## 0.2.0-alpha.4

Adds the native notification-area agent, Quick Fleet Flyout, opt-in sign-in startup, Dashboard close-to-Tray, reviewed fleet actions, and a seat appearance editor. Portable release includes the native agent and transient Core Bridge. Generated seat shortcuts can use an observed Windows browser window identity when the browser exposes one.

## 0.2.0-alpha.3

Redesigned the WPF dashboard around Accounts, Sessions, AI Assets, Security, and Settings. Added a shared graphite theme, native dark captions, visible keyboard focus, responsive seat cards and compact list, in-page job resource measurements, and a four-category asset list with deployment review. Settings also houses web-manifest import, DNS diagnostics, and About.

## 0.2.0-alpha.2

Developer A daily-use evaluation for Windows 10 x64. Preserves cached Codex quota when a refresh returns no buckets, marks affected readings stale, and updates reset countdowns locally while quota details are open. Flags possible duplicate account emails, shows session state in close reviews, and verifies the portable archive against the complete payload inventory. The production Tray Agent remains part of the Windows integration release.

## 0.2.0-alpha.1

Developer A daily-use evaluation for Windows 10 x64. Adds independent account creation, seat-scoped Codex sign-in, a graphical runtime chooser, owned-window activation, exact-session close review, and explicit HTTPS MCP deployment to a local Codex seat. Separates dashboard and AI process measurements. Preserves the independently published Core Bridge contract. See QUICK_START.md for manual provider checks and KNOWN_LIMITATIONS.md for system and integration boundaries.

## 0.1.0

Initial unsigned Windows x64 evaluation release. Includes a native Windows dashboard, seat registry, independent Chromium profiles, supported CLI configuration roots, isolated VS Code directories, owned process sessions, a lightweight shortcut launcher, manual quota observations, Codex App Server quota and identity integration, versioned assets, and English and Vietnamese resources. See the acceptance report for the limits of this release.
