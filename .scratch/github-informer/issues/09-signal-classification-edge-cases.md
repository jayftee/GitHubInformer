# Signal classification edge cases

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

How are the signals that don't fit the clean Critical/High/Medium/Low model classified and shown? Findings come from [GitHub API coverage, permissions & rate budget per signal](./01-github-api-coverage.md).

- **Quality-only Code Scanning Alerts** carry no `security_severity_level`, only `rule.severity` (error/warning/note). Options: hide them, map error→High / warning→Medium / note→Low, or show them as a separate "Quality" column outside Severity.
- **Malware Alerts** currently cover npm only and require an org-level setting. Show the column anyway (zero meaning "none" vs "not covered"), or flag repos where it can't apply?
- **Bot PR detection**: `user.type == "Bot"`, plus a configured list of extra bot logins (e.g. self-hosted Renovate running as a user). Confirm, and decide where the list lives.
- **Secret Scanning**: include both default and generic secret types in the one count, or split them?

## Answer

Resolved by grilling with the user.

- **Code Quality Alert** (replaces "Code Scanning Alert"): **all** code scanning (CodeQL) findings form one Alert Family, separate from dependency vulnerabilities and malware.
  - Security findings carry a Severity (Critical/High/Medium/Low); quality-only findings carry Error/Warning/Note.
  - Landing-page figure counts findings rated **Critical or High, or Error**. Tables show every level of both scales.
- **Secret Scanning**: open Secret Scanning Alerts get their **own headline figure** on the landing page (no Severity).
  - The count includes **default and generic** secret types (generic = private keys, AI-detected passwords). This costs one extra call per repo per Harvest (~25 calls).
  - Always fetched with `hide_secret=true`.
- **Malware Alert**: always shown, 0 included, with a fixed note "Malware detection covers npm dependencies only". No per-repo applicability check.
- **PRs**: **a PR is a PR, regardless of who created it.** The Bot PR / Human PR split is **dropped**: one **Open PR** count per Watched Repo. No bot-login configuration.
- **Not enabled**: when GitHub reports an Alert Family as not enabled or not set up on a repo, that repo × family is stored as **Not enabled**.
  - Shown as "—" with an explanation, never 0, and excluded from totals.
  - The dashboard shows coverage, e.g. "Code Quality enabled on 21 of 25 repos".
- **No data yet**: a Watched Repo with no successful Harvest yet (new, misnamed, no access) shows "No data yet" with its latest error. It is excluded from totals and flagged in the Digest.
- **Landing-page input** (passed to [Landing page content & executive visuals](./12-landing-page-content.md)): must show, across all Watched Repos, Open PRs, Malware, vulnerabilities (Critical + High), Code Quality (Critical/High/Error), and Secret Scanning. It is switchable to the selected repo(s), with day-over-day +/− in both views.
