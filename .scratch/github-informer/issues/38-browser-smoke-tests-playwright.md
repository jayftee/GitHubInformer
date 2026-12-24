# 38: Browser smoke tests (Playwright)

Spec: [GitHub Informer spec](../spec.md)

**What to build:** a handful of real-browser checks prove the parts only JavaScript can do: charts actually render, the theme toggle works, enhanced navigation keeps charts and theme working, and the page reloads itself.

**Blocked by:** 36 (Web page tests)

**Status:** ready-for-agent

- [ ] A separate browser-test project uses Playwright for .NET (xUnit), with a one-time documented step to install the browsers; it is **not** part of `quality.ps1` and is excluded from the coverage gate.
- [ ] The app runs locally for these tests with the test authentication scheme and seeded data from ticket 35 (no Windows auth, no real GitHub).
- [ ] Checks: ECharts draws every tile sparkline and the 30-day trend; the light/dark toggle switches theme, re-themes the charts and survives a reload; navigating landing → drill-down → landing keeps charts drawn and the toggle working; auto-reload fires when `AutoReloadIntervalMinutes` is set very low.
- [ ] Failures save a screenshot to a git-ignored folder.
- [ ] TOOLSET.md explains how to install browsers and run these tests on demand.