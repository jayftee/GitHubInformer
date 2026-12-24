# 32: Cli to 80% coverage

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the Cli's commands are covered by tests well enough to pass the quality gate: at least 80% line coverage, no Cli method above CRAP 15.

**Blocked by:** 30 (Coverage and CRAP quality gate)

**Status:** resolved

- [x] Uncovered command paths are tested: unknown/missing command, argument errors, `snapshot` table and `--json` output (including stale, No data yet and Not enabled states), `digest send` success and failure paths (fake mailer), settings validation for `digest send` only.
- [x] Tests assert exit codes and output, not internals.
- [x] The quality gate shows Cli ≥ 80% and no Cli method above 15.
_Orchestrator note (from ticket 30's baseline)_: the gate also flags the Cli's top-level `Program.<Main>$` at CRAP 20; bring it to ≤ 15 (test the start-up/dispatch path, or move logic out of the top-level statements into testable code).
