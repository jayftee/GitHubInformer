# Deployment & operations

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

How are the three deployables (Web on IIS, the Collector Windows Service, the Cli under Task Scheduler) installed, run, and operated on the target server(s)?

Decide:

- **Topology**: one server for all three, or Web separate from Collector/Cli? The SQLite file must be reachable by all three (local path vs share).
- **Accounts**:
  - IIS app pool identity.
  - Collector service account.
  - Task Scheduler account for `digest send`.
  - Which needs read vs write on the SQLite file and read on `appsettings.Secrets.json` (Collector only), per [GitHub service identity](./05-github-service-identity.md).
- **Server prerequisites**:
  - ASP.NET Core Hosting Bundle (.NET 10).
  - App pool `AlwaysRunning` / idle timeout (still relevant for Web start-up; the Collector is now a service).
  - Windows Authentication feature enabled.
- **Collector service**: installation (`sc.exe` / PowerShell `New-Service`), recovery options on failure, start mode, logging location.
- **Logging & health**: where each host logs (e.g. Serilog to file, as in the visual reference app), and whether Web exposes a health endpoint that reports Collector staleness.
- **TV/kiosk authentication**: how a TV display signs in under Windows Integrated auth (dedicated kiosk account in the authorized group?).
- **Network check**: re-run [prove-api-access.ps1](../assets/prove-api-access.ps1) **from the server** with the production credential, to rule out proxy or firewall rules.
- **Interim PAT → GitHub App switch**: when to request the App from the org owners (questions in [GitHub authentication under 2FA/SSO and org token policies](./10-github-auth-policies.md)), and the cut-over steps.
- **Runbook**: "adding a Watched Repo" (config + PAT/App repository access) and "rotating the PAT".
- **Release & update**: how new versions are built and deployed (manual publish/copy vs pipeline), given the repo has no remote yet.

## Answer

Resolved by grilling; the user accepted every recommendation.

**Environments & topology**
- **Server**: not yet chosen. Install root is configurable, default `D:\GitHubInformer`. Name, OS version and drive are filled in at first deployment.
- **Environments**: the developer machine plus **one production server**. No test or staging server.
- **Topology**: Web, Collector and Cli all on that **one server**, with the SQLite file on a **local disk**. SQLite over SMB is unsafe for locking; splitting hosts would require a different store.

**Folder layout** (under the install root)

| Path | Contents |
|---|---|
| `app\Web`, `app\Collector`, `app\Cli` | Published hosts |
| `config\githubinformer.shared.json` | Shared settings |
| `data\githubinformer.db` | SQLite database |
| `logs\web`, `logs\collector`, `logs\cli` | Rolling log files |
| `app\Collector\appsettings.Secrets.json` | GitHub credential (Collector only) |

**Accounts & access**

| Account | Runs | Access |
|---|---|---|
| Dedicated domain service account (gMSA if available) | Collector service and the Cli `digest send` scheduled task | Read `config` and secrets; read/write `data` and `logs`; sends mail |
| `IIS AppPool\GitHubInformer` (ApplicationPoolIdentity) | Web | **Read-only** on `config` and `data`; write `logs\web` |
| Dedicated AD **kiosk account** (member of the authorized group) | TV PC browser | Dashboard only |

**Server prerequisites** (spec checklist)
- ASP.NET Core **Hosting Bundle 10.x**.
- IIS **Windows Authentication** on, Anonymous off.
- App pool: *No Managed Code*, `AlwaysRunning`, idle timeout 0.
- Outbound HTTPS to `api.github.com`; SMTP to `xmail.gov.ab.ca:25`.

**Collector service**
- Installed with `New-Service`, start mode **Automatic (Delayed Start)**.
- Recovery: restart after 1 min on the 1st and 2nd failure; failure counter resets daily.

**Logging & health**
- Serilog to rolling daily files (compact JSON, as in the visual reference app) under `logs\<host>`, retained **30 days**.
- The Collector also writes start/stop/fatal events to the **Windows Event Log**.
- Web endpoints:
  - `/health/live`: anonymous, process up.
  - `/health/ready`: **503** when the last Harvest is older than `StaleWarningAfterMinutes`.

**TV / kiosk**
- The kiosk account auto-logs on to the TV PC.
- The browser opens `…/?display=tv` in kiosk mode, with the site in the **Intranet zone** so Windows auth is silent.

**Release**
- No pipeline yet (no remote). A repo script `deploy.ps1`:
  1. Runs `dotnet publish` (framework-dependent, `win-x64`) for the three hosts.
  2. Stops the Collector service and the app pool.
  3. Copies the published files.
  4. Restarts both.
- The script **never** overwrites `config\`, `data\`, `logs\` or `appsettings.Secrets.json`.
- A CI pipeline comes once the repo has a remote.

**First deployment step**: run [prove-api-access.ps1](../assets/prove-api-access.ps1) **on the server under the service account**, before installing anything.

**GitHub App**: request it from the org owners **now, in parallel**, using the questions in [GitHub authentication under 2FA/SSO and org token policies](./10-github-auth-policies.md).

**Runbooks** (in the spec, later kept as `docs/operations.md`)
- *Adding a Watched Repo*: add the name to `GitHub:WatchedRepos`; add the repo to the PAT's selected repositories (or the App installation). The next Harvest picks it up. If it shows **No data yet**, read the GitHub error shown.
- *Rotating the PAT*:
  1. Create the new fine-grained PAT with the five read-only permissions.
  2. Replace the token in `appsettings.Secrets.json`.
  3. Restart the Collector and confirm the next Harvest.
  4. Revoke the old PAT.
- *Switching to the GitHub App*:
  1. Write the App ID, installation ID and `.pem` path into `appsettings.Secrets.json`; restrict the `.pem` to the service account.
  2. Set `GitHub:AuthMode=App`.
  3. Restart the Collector and confirm the next Harvest.
  4. Revoke the PAT.

_Amended (2026-12-19, user decision)_:

- **No `deploy.ps1`**. A repo script **`publish.ps1`** runs `dotnet publish` (Release, framework-dependent, `win-x64`) for Web, Collector and Cli into a local `artifacts\{Web,Collector,Cli}` folder. It never touches a server. `artifacts/` is git-ignored.
- **Manual deployment by the user**, following two runbooks in the spec:
  - **First install**:
    1. Install the prerequisites and create the folder layout.
    2. Run `prove-api-access.ps1` on the server under the service account.
    3. Copy `artifacts\*` into `app\`.
    4. Create `config\githubinformer.shared.json` and `app\Collector\appsettings.Secrets.json`; set ACLs per the accounts table.
    5. Create the IIS site and app pool (Windows auth on, Anonymous off).
    6. Install the Collector service with `New-Service` (Automatic (Delayed Start), recovery options).
    7. Create the Task Scheduler entry for `GitHubInformer.Cli digest send` (weekdays 07:00) under the service account.
    8. Check `/health/ready`.
  - **Update**:
    1. Stop the Collector service and the app pool.
    2. Copy the new `artifacts\*` over `app\`, never overwriting `config\`, `data\`, `logs\` or `appsettings.Secrets.json`.
    3. Start both.
    4. Check `/health/ready`.
- **GitHub App request and the *switching to the GitHub App* runbook are removed**: the App is out of scope (see [GitHub service identity](./05-github-service-identity.md)). The remaining runbooks: *adding a Watched Repo*, *rotating the PAT*, *first install*, *update*.
- The production server is still unknown. The install root stays configurable (default `D:\GitHubInformer`).
