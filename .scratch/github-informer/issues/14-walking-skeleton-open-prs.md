# 14: Walking skeleton: Open PRs from GitHub to the dashboard

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the thinnest end-to-end path through every layer, carrying one signal. The Collector Harvests the **Open PR** count for every Watched Repo from GitHub using the PAT and stores it in SQLite. An Authorized User opens the dashboard and sees an Open PRs tile with the count and the last-harvested time. Everything later widens this path.

**Blocked by:** None (can start immediately)

**Status:** resolved

- [x] Solution in `.slnx` form at the repo root with the Core, GitHub, Data, Collector and Web modules and the two test projects, wired with the dependency directions in the spec; builds clean under the repo's analyzer baseline.
- [x] Shared settings file (organization URL, Watched Repos, `HarvestIntervalMinutes` ≥ 5, `StaleWarningAfterMinutes`, database path) found through each host's own settings; validated at start-up (bad interval or empty repo list fails fast).
- [x] The Collector reads the PAT from its uncommitted secrets file; the API base is derived from the organization URL.
- [x] Core defines the GitHub data-source and Snapshot-store interfaces. A Harvest fetches open PRs per Watched Repo (paged) and stores the latest Snapshot plus a Harvest record with its time.
- [x] Web (Blazor static server rendering) requires Windows auth plus membership of the configured group; the landing page shows the Open PRs total and the last-harvested time, read from SQLite only.
- [x] Seam 1 test: a Harvest with a fake GitHub data source into a temp-file SQLite store yields the expected Open PR counts through the read side.
- [x] Seam 2 test: the adapter pages `/pulls` from recorded JSON through a fake HTTP handler and sends the PAT.

## Initial Watched Repos

Fetched from OrgRootName on 2026-12-19: every non-archived repository whose name contains `repo1`. That is **38 repos**; the archived `repo1-acl` is excluded by user decision and `repo33` is included. Seed `GitHub:WatchedRepos` with:

```json
"WatchedRepos": [
    "repo1",
    "repo2",
    "repo3",
    "repo4",
    "repo5",
    "repo6",
    "repo7",
    "repo8",
    "repo9",
    "repo10",
    "repo11",
    "repo12",
    "repo13",
    "repo14",
    "repo15",
    "repo16",
    "repo17",
    "repo18",
    "repo19",
    "repo20",
    "repo21",
    "repo22",
    "repo23",
    "repo24",
    "repo25",
    "repo26",
    "repo27",
    "repo28",
    "repo29",
    "repo30",
    "repo31",
    "repo32",
    "repo33",
    "repo34",
    "repo35",
    "repo36",
    "repo37",
    "repo38"
]
```

- The PAT's **Repository access** must select all 38 repos, with the five read-only permissions (Dependabot alerts, Code scanning alerts, Secret scanning alerts, Pull requests, Metadata).
- **Internal-repo check**: 9 of these are **internal** (`repo1`, `repo2`, `repo3`, `repo6`, `repo13`, `repo18`, `repo21`, `repo22`, `repo31`). GitHub's docs conflict on fine-grained PAT access to internal repos, and the earlier access test used a private repo only. Before go-live, run the map's `prove-api-access.ps1` with `-Repo OrgRootName/repo13` using the production PAT; all four endpoints must return 200.

## Initial authorized group

- Seed the Web setting for the authorized Windows group with **`SOME_AD_GROUP`**. This is temporary; the user will replace it with a dedicated group. Swapping it must be a **settings-only change** (no code or rebuild).
- The group name contains a leading underscore and spaces. Group membership checks must handle it as-is (no trimming or splitting).

**Production PAT verified (2026-12-19)**: the user created `githubinformer-collector` (fine-grained, OrgRootName, all 38 Watched Repos, five read-only permissions) and ran `prove-api-access.ps1` from the workstation:

| Repo | Visibility | Dependabot | Code Quality | Secret scanning | Open PRs |
|---|---|---|---|---|---|
| repo35 | private | 200 · 4 | 200 · 1 | 200 · 0 | 200 · 0 |
| repo13 | internal | 200 · 0 | 200 · 0 | 200 · 0 | 200 · 1 |

The fine-grained PAT **does** read internal repos in OrgRootName (the doc conflict is resolved in practice). Rate limit 5,000/h, no SSO challenge. Still to do at deployment: the same check **from the server** under the service account.
