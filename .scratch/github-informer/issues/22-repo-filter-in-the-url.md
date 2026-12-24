# 22: Repo filter in the URL

Spec: [GitHub Informer spec](../spec.md)

**What to build:** a user narrows the dashboard to one, several, or all Watched Repos, and the selection lives in the URL so it can be bookmarked and shared.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] A "Repos: All n ▾" control opens a GET form of checkboxes with Apply and "All repos"; it works with no JavaScript.
- [x] `repos` (repeated) in the query string narrows every figure on the page; the absence of `repos` means all.
- [x] Every internal link carries the current filter.
