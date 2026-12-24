# 29: Collector service, logging, publish and runbooks

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the system can be built locally and deployed and operated by hand on a Windows server by someone other than the original developer.

**Blocked by:** 14 (Walking skeleton), 27 (Cli `snapshot` command)

**Status:** resolved

- [x] The Collector runs as the "GitHub Informer Collector" Windows Service (and still runs from the console for development).
- [x] Serilog rolling daily compact-JSON files per host under the configured logs folder, retained 30 days; Collector start/stop/fatal events also go to the Windows Event Log.
- [x] `publish.ps1` publishes Web, Collector and Cli (Release, framework-dependent, `win-x64`) into the git-ignored `artifacts` folder and never touches a server.
- [x] Operations documentation contains the spec's four runbooks (first install, update, adding a Watched Repo, rotating the PAT), the prerequisites checklist and the accounts table.
