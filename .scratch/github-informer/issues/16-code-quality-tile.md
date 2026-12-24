# 16: Code Quality tile

Spec: [GitHub Informer spec](../spec.md)

**What to build:** code scanning findings flow to a **Code Quality** tile that counts findings rated Critical, High or Error, with a "C n · H n · E n" breakdown.

**Blocked by:** 14 (Walking skeleton)

**Status:** resolved

- [x] Adapter calls the code scanning alerts endpoint (`state=open`, paged).
- [x] When `rule.security_severity_level` is present it gives the Severity and wins over `rule.severity`; otherwise the level is Error/Warning/Note.
- [x] Snapshot stores every level and the items; the tile counts Critical + High + Error only.
- [x] Tests include a finding with `rule.severity=warning` and `security_severity_level=high` counting as High (the shape confirmed against OrgRootName).
