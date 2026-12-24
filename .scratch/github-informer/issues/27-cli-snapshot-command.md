# 27: Cli `snapshot` command

Spec: [GitHub Informer spec](../spec.md)

**What to build:** an operator on the server prints the stored Snapshot without a browser.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] A Cli host (Generic Host + DI) reads the shared settings and opens the SQLite store read-only; it never calls GitHub.
- [x] `snapshot` prints counts per Watched Repo per Alert Family and level, the last-harvested time and stale / No data yet states, as a console table.
- [x] `snapshot --json` prints the same data as JSON.
