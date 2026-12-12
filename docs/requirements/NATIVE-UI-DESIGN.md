# MORPHFLEX native UI design

Use this contract for the WPF dashboard, native Tray, Quick Fleet Flyout, and Seat Appearance Editor. Core Bridge supplies sanitized local state and reviewed session actions.

## Visual identity and roles

Use the official orange character from `Morphflex-logo.png` with the MORPHFLEX wordmark. Pair provider marks with readable seat identities and use a textual badge when an icon is unavailable. Preserve the seat's chosen accent. The embedded OpenAI, Gemini, and Anthropic glyphs use Simple Icons paths. [Simple Icons 13.21.0 license](https://github.com/simple-icons/simple-icons/blob/13.21.0/LICENSE.md)

| Role | Dark color | Use |
|---|---|---|
| Canvas | `#0D0F13` | Workspace background |
| Sidebar | `#12151B` | Main navigation and secondary shell |
| Surface | `#191D25` | Seat cards, summary, menus |
| Control and hover | `#222833`, `#2D3542` | Inputs, secondary actions, hover |
| Border | `#323A48` | Dividers and surface boundaries |
| Primary, secondary, muted | `#F1F3F5`, `#A8B0BE`, `#959EAD` | Titles and values, supporting text, metadata |
| Brand and readable accent text | `#F97316`, `#FFAB72` | Primary actions and selected navigation |
| Focus | `#FFC199` | Keyboard focus outline |
| Success, warning, critical | `#4ADE80`, `#FBBF46`, `#FF8383` | Labeled operational states |

Use 32 DIP controls, 4 DIP control corners, 6 DIP contained-surface corners, and 16 DIP navigation glyphs. Use Segoe UI Variable Text with Segoe UI fallback. The body uses 13 DIP, metadata 12 DIP, section headings 16 DIP semibold, and page headings 29 DIP semibold. WPF resources live in `src/Morphflex.App/Theme.xaml`. Win32 maps the same roles to DPI-scaled metrics and uses the system font and theme APIs. [Microsoft color](https://learn.microsoft.com/en-us/windows/apps/design/style/color) · [Microsoft typography](https://learn.microsoft.com/en-us/windows/apps/design/style/typography)

## Navigation and behavior

- **Workspace** contains Accounts and Sessions. **System** contains Security and Settings. Place About, web-manifest registration, and DNS diagnostics in Settings.
- Accounts uses a compact fleet summary, primary seat creation, filters, responsive cards, and a compact list. Show three columns at 920 DIP of account content, two at 610 DIP, and one below. Keep lists virtualized and surface quota observation time and reset countdown where available.
- Sessions places Close All Sessions next to inventory and measurement. Display ownership as verified only after job sampling. Keep session duration and project visible, and review the exact sessions before requesting graceful closure.
- Use text as well as semantic color. Loading states name the operation, empty states point to the next available action, and errors provide a recovery action when available. Leave unavailable telemetry unknown.

## Accessibility and visual acceptance

Provide at least 4.5:1 contrast for normal text and 3:1 for large text. Use visible keyboard focus and accessible names for controls that show only icons. Support Vietnamese accents, normal and maximized layouts, scrolling, and ellipsis with access to the full value. Use dynamic brushes for the system High Contrast palette. Keep native window chrome and OS behavior. [Microsoft accessible text guidance](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/accessible-text-requirements)

Capture the actual application with sanitized data via `scripts/Capture-DashboardUi.ps1`. Inspect populated and empty states, menus, dialogs, focus, errors, both languages, and available screen scaling. Record untested configurations. Compare startup, working set, and idle CPU against the archived dashboard. Keep fixture state and screenshots outside the distributable app.

## Development skills and references

Use the repository's `morphflex-native-ui` skill for presentation changes. Anthropic's text-only frontend-design skill is vendored with its Apache-2.0 license as a design critique reference. [Codex skill discovery](https://developers.openai.com/codex/skills) · [Pinned Anthropic skill](https://github.com/anthropics/skills/tree/c82f95bc9d46711013adb11f692bcd915f559ce0/skills/frontend-design)

Reference principles include hierarchy from Linear, compact interactions from Raycast, Windows settings and keyboard conventions from PowerToys, and density from VS Code. OnlyDEVS is the brief's account-card and quota reference. [Linear design process](https://linear.app/now/how-we-redesigned-the-linear-ui) · [Raycast for Windows](https://www.raycast.com/changelog/windows/3) · [PowerToys Run](https://learn.microsoft.com/en-us/windows/powertoys/run) · [VS Code layout](https://code.visualstudio.com/docs/configure/custom-layout)
