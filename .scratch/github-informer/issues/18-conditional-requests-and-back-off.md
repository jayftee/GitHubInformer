# 18: Conditional requests and rate-limit back-off

Spec: [GitHub Informer spec](../spec.md)

**What to build:** Harvests become cheap and polite. Unchanged responses come back as `304` and reuse the stored result without spending rate limit, and the Collector backs off when GitHub says so.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] ETags are stored per Watched Repo per request and sent as `If-None-Match`; a `304` reuses the previous result.
- [x] `Retry-After` / `X-RateLimit-Reset` are honoured with back-off; `X-RateLimit-Remaining` is recorded per Harvest and logged.
- [x] Requests run sequentially or with low concurrency.
- [x] Seam 2 tests cover `304` reuse, the rate-limit wait, and pagination still working with ETags.
