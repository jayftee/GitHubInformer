# GitHub Informer

A cross-repo overview of security and pull-request activity for the subset of an organization's GitHub repositories a
team is responsible for (the **Watched Repos**).

GitHub shows Dependabot, code scanning and secret scanning alerts one repository at a time. GitHub Informer collects
them for every Watched Repo into one dashboard, keeps a 30-day history, and emails a summary on a schedule. A team can
then see at a glance what is open, what changed, and who closed what.

It reports four **Alert Families** plus open pull requests (together, the **Signals**):

| Signal | What it counts |
|---|---|
| Malware | Dependencies matching a known-malicious package advisory |
| Secrets | Credentials or tokens found by secret scanning |
| Vulnerability | Dependabot alerts, by severity (Critical, High, Medium, Low) |
| Code Quality | Code scanning (CodeQL) findings, by severity or Error/Warning/Note |
| Open PRs | Open pull requests, by who opened them: Dependabot, the AI Garage, other automation, or a human |

The vocabulary used throughout the code and the UI is defined in [GLOSSARY.md](GLOSSARY.md).

## The three components

GitHub Informer is three hosts sharing one SQLite database and one shared settings file
([`config/githubinformer.shared.json`](config/githubinformer.shared.json)):

| Component | Project | Runs as | Does |
|---|---|---|---|
| **Collector** | [`GitHubInformer.Collector`](src/GitHubInformer.Collector) | Windows Service | Runs a **Harvest** of every Watched Repo every `HarvestIntervalMinutes`: reads the open alerts, open PRs and recently closed items from the GitHub REST API and stores them as the latest **Snapshot**, the **Daily Counts** and the **Activity**. It is the only component that calls GitHub and the only one holding the GitHub token (a read-only fine-grained PAT). |
| **Web** | [`GitHubInformer.Web`](src/GitHubInformer.Web) | IIS site (Blazor, Windows authentication) | Shows the dashboard to members of a configured Windows group: the Overview, drill-down lists per Signal, the Activity page, a TV mode for a wall screen, and Excel exports. It only reads the database. |
| **Cli** | [`GitHubInformer.Cli`](src/GitHubInformer.Cli) | Task Scheduler, or by hand | `digest send [--period <value>] [--open]` emails the **Digest** with the chosen Excel exports attached; `snapshot` prints the stored Snapshot. It only reads the database. |

```mermaid
flowchart LR
    GH[(GitHub REST API)] -->|read-only PAT| C[Collector<br/>Windows Service]
    C -->|writes| DB[(SQLite)]
    DB -->|reads| W[Web<br/>IIS dashboard]
    DB -->|reads| L[Cli<br/>scheduled Digest]
    W --> U[Team browsers / wall TV]
    L -->|SMTP| M[Digest recipients]
```

The hosts share these libraries:

| Project | Role |
|---|---|
| [`GitHubInformer.Core`](src/GitHubInformer.Core) | Domain model, settings, the Harvester and the dashboard queries |
| [`GitHubInformer.GitHub`](src/GitHubInformer.GitHub) | GitHub REST client: ETag caching, rate-limit handling, paging |
| [`GitHubInformer.Data`](src/GitHubInformer.Data) | SQLite snapshot store (Dapper) |
| [`GitHubInformer.Components`](src/GitHubInformer.Components) | Count-table models shared by the dashboard views |
| [`GitHubInformer.Exports`](src/GitHubInformer.Exports) | Excel workbooks (ClosedXML), shared by Web downloads and Digest attachments |

## Screenshots

Repository names, the signed-in account and pull-request titles are blurred.

### Overview

KPI tiles with day-over-day change and sparklines, a heatmap of open items per Watched Repo and Signal, the 30-day
trend, and how many repos have each Alert Family enabled.

![Overview](docs/images/overview.png)

### Drill-down

Every count links to the list behind it: counts by repo and level, then each open item with its link to GitHub.

![Vulnerability drill-down](docs/images/alerts.png)

### Activity

What closed in a period (Today, Yesterday, This week, Last week, This month, Last 30 days): items remediated,
dismissed (flagging dismissals without a comment), PRs merged, new alerts and the net change, per repo and as a
feed.

![Activity, this month](docs/images/activity.png)

### TV mode

A large-type view for a wall screen (`?display=tv`). Like every page, it reloads itself every
`Dashboard:AutoReloadIntervalMinutes`.

![TV mode](docs/images/tv.png)

## Building and testing

Requires the .NET 10 SDK (pinned in [global.json](global.json)). From the repository root:

```powershell
dotnet build GitHubInformer.slnx
dotnet test --solution GitHubInformer.slnx   # xUnit v3 on Microsoft.Testing.Platform
.\quality.ps1                                # coverage >= 80% and CRAP <= 15 per backend project
.\publish.ps1                                # deployable zip of the three hosts under artifacts\
```

## Documentation

- [docs/operations.md](docs/operations.md): server layout, accounts, first install, updates, adding a Watched Repo,
  rotating the PAT.
- [GLOSSARY.md](GLOSSARY.md): the domain language.
- [TOOLSET.md](TOOLSET.md): analyzers, the quality gate and the build scripts.
