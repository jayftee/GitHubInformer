# Solution structure

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

How is the C# solution laid out so that one shared core fetches and aggregates GitHub data, and both the web dashboard and the scheduled email digest reuse it?

Decide: the projects (e.g. core/domain, GitHub infrastructure adapter, web host, digest host, test projects) and their dependency direction; where the GitHub API seam sits so the core is testable without GitHub; where configuration (Watched Repos list, freshness interval, authorized group, email settings) is defined and shared between the two hosts; placement under `src/` and `tests/`.

## Answer

Resolved by grilling with the user.

| Path | Kind | Role |
|---|---|---|
| `GitHubInformer.slnx` | solution | At the repo root. |
| `src/GitHubInformer.Core` | library | Domain terms (Watched Repo, Alert Family, Severity, Bot PR/Human PR); aggregation into a channel-neutral **Snapshot** (counts + items); defines the GitHub data-source interface. No ASP.NET or HTTP dependencies. |
| `src/GitHubInformer.GitHub` | library | `HttpClient` implementation of that interface (see [.NET GitHub client options](./02-dotnet-github-client-options.md)): paging, back-off, GitHub App / PAT auth. References Core. |
| `src/GitHubInformer.Web` | IIS host | Dashboard; renders the Snapshot; Windows Integrated auth plus authorized-group check. |
| `src/GitHubInformer.Cli` | console host | `digest send` (emails the Digest; run by Windows Task Scheduler) and `snapshot` (prints the Snapshot as a console table or JSON). |
| `tests/GitHubInformer.Core.Tests` | xUnit v3 | Core logic, with the GitHub interface faked. |
| `tests/GitHubInformer.GitHub.Tests` | xUnit v3 | Adapter tested against recorded JSON through a fake `HttpMessageHandler`; no live calls. |

- **Dependency direction**: adapters reference Core, never the reverse. The two hosts are the only place everything is assembled.
- **Wiring**: both hosts use the .NET Generic Host and `Microsoft.Extensions.DependencyInjection`, so tests and runtime swap implementations the same way.
- **Configuration**:
  - A shared `githubinformer.shared.json`, at a configured path, holds the Watched Repos, extra bot logins, refresh interval, and GitHub credential settings. Both hosts load it first.
  - Each host's own `appsettings.json` holds only its own settings: the authorized Windows group for Web, SMTP and recipients for Cli.
- **Rendering**: each host renders the Snapshot itself. A separate Reporting project is created only if a later channel needs it.
- **No host test projects** until a host contains logic worth testing.

_Refined by [Email digest](./04-email-digest.md)_: the email **sender address and Reply-To** live in the shared `githubinformer.shared.json`. Only SMTP connection settings and the recipient list stay in the Cli's `appsettings.json`.

_Amended by [Data freshness](./06-data-freshness.md)_: two more projects.

- `src/GitHubInformer.Collector`: Worker Service hosted as the GitHub Informer Collector Windows Service. The only host that references `GitHubInformer.GitHub` and calls GitHub.
- `src/GitHubInformer.Data`: SQLite + Dapper implementation of Core's Snapshot-store interface.

`Web` and `Cli` reference Core + Data only. The Cli `snapshot` command prints the stored latest Snapshot; it does not fetch.

_Refined by [Web UI framework](./07-web-ui-framework.md)_: the count-table Razor components are shared by Web and Cli. Where they live (a Razor class library vs inside Web) is left to the spec. This is the "second channel" case foreseen above.

_Amended by [Signal classification edge cases](./09-signal-classification-edge-cases.md)_: "Bot PR / Human PR" is replaced by a single **Open PR** count, and "Code Scanning" by **Code Quality Alert** (security Severity or quality Error/Warning/Note). Alert Families or repos that are Not enabled or have No data yet are excluded from totals and shown as such.
