# 34: Collector test project

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the Collector host has its own tests, so its Harvest loop and start-up behaviour are proven and the project passes the quality gate (≥ 80%, CRAP ≤ 15).

**Blocked by:** 30 (Coverage and CRAP quality gate)

**Status:** resolved

- [x] A Collector test project exists (xUnit v3, same conventions as the other test projects) and is included in the quality gate.
- [x] `HarvestWorker` is tested with fakes and a controllable `TimeProvider`: runs a Harvest at start and on each `HarvestIntervalMinutes` tick; a failing Harvest is logged and the loop continues; cancellation stops it cleanly.
- [x] Start-up validation is tested (missing PAT, invalid shared settings fail fast).
- [x] The quality gate shows Collector ≥ 80% and no Collector method above 15.