# 26: Alarm state, TV mode and auto-reload

Spec: [GitHub Informer spec](../spec.md)

**What to build:** act-today signals are impossible to miss, and a wall TV shows a readable, always-current dashboard.

**Blocked by:** 15 (Vulnerability and Malware tiles), 17 (Secrets tile), 19 (Page shell, Organization theme, light/dark and banner)

**Status:** resolved

- [x] The Malware and Secrets tiles turn full alarm red with a pulsing border when their count is above 0; a static outline replaces the pulse under `prefers-reduced-motion`.
- [x] `display=tv` hides header controls, enlarges text, and follows the current theme; links keep it.
- [x] The page reloads itself every `AutoReloadIntervalMinutes` (Web settings).
