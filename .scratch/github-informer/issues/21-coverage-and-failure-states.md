# 21: Coverage and failure states

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the numbers are trustworthy. Missing scanning, failing repos and a stalled Collector are visible instead of showing up as false zeros.

**Blocked by:** 15 (Vulnerability and Malware tiles), 16 (Code Quality tile), 17 (Secrets tile)

**Status:** resolved

- [x] GitHub's documented "disabled / not set up" responses per endpoint map to **Not enabled** for that repo × Alert Family; it shows as "—" and is excluded from totals.
- [x] A missing permission (`403` naming one in `X-Accepted-GitHub-Permissions`), `404`, timeout or rate-limit exhaustion fails that repo's Harvest. The repo keeps its last good data, marked **stale**, with the error recorded.
- [x] A Watched Repo with no successful Harvest yet is **No data yet**, excluded from totals, with its latest error shown.
- [x] Freshness strip: last-harvested time (amber "data may be out of date" past `StaleWarningAfterMinutes`), coverage per family, No data yet repos, stale repos.
- [x] `/health/live` (process up) and `/health/ready` (503 when the last Harvest is stale), both anonymous.
- [x] Seam 1 and Seam 2 tests cover every state above.

## Implementation notes

- **Successful Harvest (for purging and for the last-harvested time)**: a Harvest that completed and in which **at least one Watched Repo succeeded** (`HarvestResult.Succeeded`). Only such a Harvest is recorded in `harvest` (so it moves `LastHarvestedAt`, the stale warning and `/health/ready`) and purges Daily Counts older than `HistoryRetentionDays`. A Harvest where every repo failed records the per-repo errors only and never purges.
- **Per-repo failure**: the Harvester catches any exception from the data source for one repo (caller cancellation excepted); the repo keeps its last good data, is **Stale**, and its error is kept in `repo_failure` until it next succeeds. A repo with no successful Harvest yet is **No data yet**, with its latest error.
- **Deltas**: only repo × family × level combinations with a Daily Count on both days take part, so Not enabled families and failed or No data yet repos never show as a rise or drop.
- **Not enabled matching** (status + case-insensitive message fragment; real bodies not captured, texts partly unverified): Dependabot `403` "Dependabot alerts are disabled" → Dependabot + Malware; code scanning `403` mentioning "Advanced Security" or "Code Security", or `404` "no analysis found" → Code Quality; secret scanning `404` mentioning "secret scanning" and "disabled" → Secrets (generic call skipped). Rate-limited responses (`403`/`429` with `x-ratelimit-remaining: 0` or a "rate limit" message) and everything else fail the repo, naming `X-Accepted-GitHub-Permissions` when present.
- **Acceptance criteria order**: implemented in the listed order, except the Seam 1/Seam 2 tests were written alongside each state (TDD) rather than last.
