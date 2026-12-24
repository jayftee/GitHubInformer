# 35: Web test harness

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the dashboard can be tested in-process like an API: the real Web host (its real `Program` start-up, DI, middleware and routing) runs in memory, tests sign in as a fake Windows user who is or isn't in the authorized group, read from a seeded SQLite database, and assert on the returned HTML.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] The Web test project hosts the app with `WebApplicationFactory` (Microsoft.AspNetCore.Mvc.Testing). Start-up is reachable for tests without changing production behaviour; if `Program`'s top-level statements get in the way, move composition into a testable entry point (same pattern as `CollectorHost.RunAsync` / `CliApplication.RunAsync`).
- [ ] A **test-only authentication scheme** replaces Negotiate inside tests: a test can choose an anonymous request, a signed-in user in the configured authorized group, or a signed-in user outside it. Nothing test-only ships in the Web assembly.
- [ ] Tests run against a **seeded temporary SQLite database** (built through the real `SqliteSnapshotStore`, never a hand-written schema) and fixed shared settings; a fixed clock (`TimeProvider`) makes freshness and deltas deterministic.
- [ ] An HTML helper (AngleSharp or equivalent) lets tests query the rendered page like a DOM.
- [ ] Tests prove: anonymous requests to pages are challenged (401); a user outside the group is forbidden (403); a user in the group gets the landing page (200); `/health/live` and `/health/ready` are anonymous, and `/health/ready` returns 503 when the last Harvest is older than `StaleWarningAfterMinutes` and 200 when fresh.
- [ ] The harness and its conventions are described briefly in TOOLSET.md (how to write a Web test, how to seed data, how to pick the signed-in user).