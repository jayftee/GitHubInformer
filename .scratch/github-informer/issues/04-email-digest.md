# Email digest

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

What is the scheduled email digest, exactly?

Decide: cadence (daily/weekly, time of day) and whether it's configurable; recipients (fixed config list, distribution list); content (summary table per Watched Repo × Alert Family × Severity, PR counts, links back to the dashboard and/or GitHub; HTML vs plain text); transport (internal SMTP relay, credentials or anonymous relay, sender address); scheduling mechanism (Windows Task Scheduler running a console host, or something else); whether empty or no-change digests are still sent.

## Answer

Resolved by grilling with the user.

- **Schedule**: Windows Task Scheduler owns the cadence (initially weekdays at 07:00) and runs `GitHubInformer.Cli digest send`. The app has no schedule setting; each run sends exactly one Digest.
- **Scope & recipients**: one Digest covering all Watched Repos. The recipient list lives in the Cli's `appsettings.json`; a distribution-list address is fine.
- **Content**: HTML email with a plain-text alternative.
  - A totals row, then one row per Watched Repo, with columns per Alert Family × Severity, plus the Secret Scanning count and Bot PR / Human PR counts.
  - Every count links to the dashboard filtered to that repo and Alert Family, using a dashboard base URL from config. This requires the dashboard filter to be expressible in the URL.
  - No individual items. No deltas since the previous Digest (that needs stored history; trends are out of scope).
- **All clear**: always sent, even when every count is zero. This doubles as proof the job runs.
- **Transport**: MailKit via the SMTP relay `xmail.gov.ab.ca`.
  - Port configurable, default 25. STARTTLS when the relay offers it.
  - No authentication today. Optional credential settings are supported, stored in the secrets file if ever needed.
- **Sender**: sender address and optional Reply-To come from the shared `githubinformer.shared.json`, not from host-specific settings.

_Amended by [Data freshness](./06-data-freshness.md)_:

- `digest send` reads the stored latest Snapshot and Daily Counts from the database; it does not call GitHub.
- The Digest **does** show day-over-day deltas (today's vs yesterday's Daily Count), replacing "no deltas" above.
- The Digest shows the last-harvested date and time. When that is older than `StaleWarningAfterMinutes`, it is still sent, with a "data may be out of date" warning.

_Amended by [Web UI framework](./07-web-ui-framework.md)_: the Digest's count tables are rendered in the Cli with the same Blazor components the dashboard uses (`HtmlRenderer`). The Digest stays tables + deltas, with all four Severities and no chart images.

_Amended by [Signal classification edge cases](./09-signal-classification-edge-cases.md)_: "Bot PR / Human PR" is replaced by a single **Open PR** count, and "Code Scanning" by **Code Quality Alert** (security Severity or quality Error/Warning/Note). Alert Families or repos that are Not enabled or have No data yet are excluded from totals and shown as such.
