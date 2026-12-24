# 33: Components table models to CRAP ≤ 15

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the shared count-table models used by the drill-down and the Digest are fully specified by tests, so Components stays ≥ 80% and no method exceeds CRAP 15.

**Blocked by:** 30 (Coverage and CRAP quality gate)

**Status:** resolved

- [x] `CountTableModel.ForDrillDown` is tested across families (single-level and multi-level), selected levels, Not enabled rows, No data yet / failed repos, and totals.
- [x] Any other Components model method the gate flags is tested.
- [x] The quality gate shows Components ≥ 80% and no Components method above 15.