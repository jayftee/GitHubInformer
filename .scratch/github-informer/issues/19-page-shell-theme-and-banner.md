# 19: Page shell, Organization theme, light/dark and banner

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the dashboard looks like a sibling of the team's Organization apps, carries the **GitHub Informer banner**, and switches cleanly between light and dark themes.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] Bootstrap 5.3.3, the Organization theme CSS, fonts and the theme-toggle script are copied from the visual reference app (no npm step).
- [x] Shell: header (banner, theme toggle, signed-in user), breadcrumb, scrolling main area, footer (version).
- [x] Banner derivatives produced from the high-resolution asset and committed: header banner (1× and 2×) and a square icon from the left-hand mark, used as favicon and apple-touch icon.
- [x] Light/dark follows `prefers-color-scheme` by default, persists the choice, and survives Blazor enhanced navigation.
- [x] Severity, signal and delta colours are CSS variables defined per theme; banner orange/teal are never reused for them.
- [x] Tiles use the decided style: family-coloured border, big number, breakdown line.
