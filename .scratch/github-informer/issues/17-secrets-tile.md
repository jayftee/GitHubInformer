# 17: Secrets tile

Spec: [GitHub Informer spec](../spec.md)

**What to build:** open Secret Scanning Alerts, both default and generic secret types, flow to a **Secrets** tile as one count with no Severity.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] Adapter makes the default call (`state=open`, `hide_secret=true`, paged) and a second call for the generic secret types; the type names are taken from GitHub's supported-patterns documentation and recorded in the code with a source link.
- [x] Both results merge into one count per Watched Repo, without duplicates; items are stored without the secret value.
- [x] Seam 2 test asserts `hide_secret=true` on both calls and the generic `secret_type` list on the second.
