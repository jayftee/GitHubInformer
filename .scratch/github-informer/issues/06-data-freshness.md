# Data freshness

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)
Blocked by: 01

## Question

How fresh is the data, and where does it live between requests?

Options: fully live (every page load queries GitHub); an in-memory cache with a configurable TTL (≤ 15 minutes) shared by all Authorized Users; a background refresher that keeps the cache warm; or local SQLite + Dapper if in-memory proves insufficient (e.g. cold starts after an app-pool recycle). Ground the choice in the rate budget and latency from [GitHub API coverage, permissions & rate budget per signal](./01-github-api-coverage.md). Also decide whether users can force a refresh, and whether the digest host shares any cache with the web host or fetches fresh.

## Answer

Resolved by grilling with the user. This **redraws scope**: day-over-day history moves into this effort; trend charts stay out.

- **Collector**: a new host, `src/GitHubInformer.Collector` (.NET Worker Service hosted as the **GitHub Informer Collector** Windows Service). It is the **only** component that calls GitHub.
- **Harvest**:
  - The Collector runs a Harvest every `HarvestIntervalMinutes` (default 5, **minimum 5**, no maximum). All time settings carry their unit in their name.
  - A Harvest fetches only the **current** state of every Watched Repo. GitHub is never queried for history.
  - Uses conditional requests (ETag / `If-None-Match`); `304` responses cost no rate limit.
- **Storage**: a new project, `src/GitHubInformer.Data`: SQLite + Dapper, implementing a Snapshot-store interface defined in Core. The Collector is its only writer.
  - The **latest Snapshot**, including the items behind each count, overwritten by each Harvest.
  - **Daily Count** rows: one per day per Watched Repo × Alert Family × Severity, plus Secret Scanning and Bot PR / Human PR counts. Each Harvest overwrites *today's* row, so each past day is frozen at its last successful Harvest.
  - After a **successful** Harvest, the Collector purges Daily Counts older than `HistoryRetentionDays` (default 30). A failing Collector never purges.
  - Database file location: from the shared `githubinformer.shared.json`. Access rights for the service accounts belong to deployment.
- **Last harvested**: recorded per Harvest and per Watched Repo.
  - If one repo fails, it keeps its last good data, marked **stale** with its own last-harvested time; the others update normally.
- **Readers (Web, Cli)**: reference Core + Data only; never call GitHub.
  - They **always display the last-harvested date and time**.
  - They warn "data may be out of date" when the last Harvest is older than `StaleWarningAfterMinutes` (default 15).
  - **Deltas** ("+2 since yesterday") compare today's Daily Count with yesterday's.
- **No "Refresh now"**: rejected, because concurrent requests from several users would need queueing. The displayed last-harvested time is the answer to "how fresh is this".
- **Supersedes**: the earlier "prefer no database" and "query live" constraints, and the in-memory-cache recommendation in [GitHub API coverage, permissions & rate budget per signal](./01-github-api-coverage.md). The [Solution structure](./03-solution-structure.md) and [Email digest](./04-email-digest.md) answers are amended accordingly.

_Amended by [Signal classification edge cases](./09-signal-classification-edge-cases.md)_: "Bot PR / Human PR" is replaced by a single **Open PR** count, and "Code Scanning" by **Code Quality Alert** (security Severity or quality Error/Warning/Note). Alert Families or repos that are Not enabled or have No data yet are excluded from totals and shown as such.
