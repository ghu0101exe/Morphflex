---
name: morphflex-native-ui
description: Design, implement, and visually verify MORPHFLEX Windows presentation in WPF/XAML and native Win32, including shared tokens, accessibility, localization, and dense fleet workflows.
---

Read [the MORPHFLEX design contract](../../../docs/requirements/NATIVE-UI-DESIGN.md) before changing presentation. Use it for dashboard, Tray, Quick Fleet Flyout, and Seat Appearance Editor work. The `frontend-design` skill provides design critique. Apply this repository's Windows requirements and interaction patterns when choosing the implementation.

- Start with the workflow, the information needed to act, and the constrained desktop layout. Keep Core Bridge contracts, process ownership, and explicit review intact. Group actions next to the affected seat or selection.
- In WPF, extend `src/Morphflex.App/Theme.xaml` for reusable styles and bind brushes with DynamicResource. Audit inherited foreground, selected and disabled states, named template parts, popups, and keyboard focus. Keep native System and High Contrast behavior. In Win32, map the same roles to device-independent measurements and use Windows accessibility and theme conventions.
- Use the official Morphflex logo, compact Segoe UI typography, and localized English/Vietnamese labels. Use status text alongside semantic color and provide empty, loading, and recovery states. Preserve unknown telemetry.
- Keep lists virtualized, load page-specific content on demand, and update countdowns locally while relevant. Check samples of normal-text contrast at 4.5:1 and large text at 3:1.
- Capture the actual application with sanitized fixture data using `scripts/Capture-DashboardUi.ps1`. Inspect the images, including native chrome, keyboard focus, menus, dialogs, both languages, normal/maximized layouts, and available DPI. Record coverage and gaps. Run the Windows regressions and compare idle working set, startup, and CPU for dashboard changes.
