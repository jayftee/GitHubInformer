# 20: Daily Counts, deltas and purge

Spec: [GitHub Informer spec](../spec.md)

**What to build:** every tile shows its change since yesterday, backed by Daily Counts that are kept for `HistoryRetentionDays` and never lost to a failing Collector.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] Each successful Harvest overwrites **today's** Daily Count rows (per Watched Repo, Alert Family and level); past days stay frozen.
- [x] Each tile shows the delta versus yesterday: red ▲ worse and green ▼ better for alert tiles, grey for Open PRs, "● 0" when unchanged.
- [x] After a **successful** Harvest, Daily Counts older than `HistoryRetentionDays` (default 30) are purged; a failed Harvest never purges.
- [x] Seam 1 tests drive the clock (`TimeProvider`) across a date change: overwrite-today, delta, and purge only on success.
