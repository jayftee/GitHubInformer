# GitHub Informer operations

How to build, install, update and run GitHub Informer on its Windows server by hand. There is no deploy script and no
pipeline: `publish.ps1` builds the three hosts on a developer machine, and an operator copies them to the server by
following the runbooks below.

The three hosts:

| Host | Runs as | Does |
|---|---|---|
| **Web** (`GitHubInformer.Web`) | IIS site, app pool `GitHubInformer` | Shows the dashboard to Authorized Users. Never calls GitHub. |
| **Collector** (`GitHubInformer.Collector`) | Windows Service "GitHub Informer Collector" | Runs a Harvest of every Watched Repo every `HarvestIntervalMinutes` and keeps the Snapshot, the Daily Counts and the Activity (items closed during the retention period). The only host holding the PAT. |
| **Cli** (`GitHubInformer.Cli`) | Task Scheduler, and by hand | `digest send [--period <value>] [--open]` emails the Digest with the chosen exports attached; `snapshot` prints the stored Snapshot. Never calls GitHub. |

## Topology

- One production server runs Web, Collector and Cli. There is no test or staging server.
- The SQLite database is on a **local disk** of that server, never on a share (SQLite locking is unsafe over SMB).
- The install root is configurable; the default is `D:\GitHubInformer`. This document writes it as `<root>`.

## Folder layout

| Path under `<root>` | Contents | Replaced by an update? |
|---|---|---|
| `app\Web`, `app\Collector`, `app\Cli` | Published hosts (from `artifacts\`) | Yes |
| `app\<host>\appsettings.Production.json` | This server's overrides of a host's own settings (optional) | **Never** |
| `app\Collector\appsettings.Secrets.json` | The PAT (Collector only) | **Never** |
| `app\Cli\appsettings.Secrets.json` | Optional SMTP credentials (only if the relay ever requires them) | **Never** |
| `config\githubinformer.shared.json` | Shared settings read by every host | **Never** |
| `data\githubinformer.db` | SQLite database | **Never** |
| `logs\web`, `logs\collector`, `logs\cli` | Rolling daily log files | **Never** |

Each host finds the shared settings through `SharedSettingsPath` (`..\..\config\githubinformer.shared.json`) and its
logs folder through `Logs:Folder` (`..\..\logs\<host>`), both relative to its own `app\<host>` folder, so the layout
works under any install root.

The hosts run in the `Production` environment, so each reads `appsettings.json` and then, if present,
`appsettings.Production.json`. Put every server-specific host setting (for example Web's `Dashboard:AuthorizedGroup`)
in `appsettings.Production.json`: `publish.ps1` never produces that file, so an update cannot overwrite it.

## Accounts

| Account | Runs | Access |
|---|---|---|
| One dedicated domain service account (gMSA if available), written `DOMAIN\svc-githubinformer` below | Collector service and the Cli `digest send` scheduled tasks | Read `config\` and `app\`; read `app\Collector\appsettings.Secrets.json`; read/write `data\`, `logs\collector` and `logs\cli`; "Log on as a service" and "Log on as a batch job" rights; sends mail through the relay |
| `IIS AppPool\GitHubInformer` (ApplicationPoolIdentity) | Web | **Read-only** on `config\`, `data\` and `app\Web`; write `logs\web`; **no** access to the secrets file |
| A dedicated AD kiosk account, member of the authorized group | TV PC browser | The dashboard only |

The secrets file is readable only by the service account and administrators.

## Prerequisites checklist

- [ ] Server chosen; name, OS version and install drive recorded (open facts below).
- [ ] ASP.NET Core **Hosting Bundle 10.x** installed. It contains both runtimes the hosts need (they are
      framework-dependent): the **.NET Runtime** (Collector and Cli) and the **ASP.NET Core Runtime** (Web). On a
      server without IIS, the .NET Runtime 10.x alone is enough for the Collector and the Cli. Check with `dotnet --list-runtimes`: it must list both
      `Microsoft.NETCore.App 10.x` and `Microsoft.AspNetCore.App 10.x`.
- [ ] IIS installed with the **Windows Authentication** feature.
- [ ] Outbound HTTPS from the server to `api.github.com`.
- [ ] SMTP from the server to the relay `xmail.gov.ab.ca` on port 25.
- [ ] The service account exists (gMSA installed on the server with `Install-ADServiceAccount`, or a regular account
      with a password that is managed and does not expire unnoticed).
- [ ] The kiosk account exists and is a member of the authorized group.
- [ ] The fine-grained PAT exists: resource owner OrgRootName, repository access = the Watched Repos, read-only
      **Dependabot alerts, Code scanning alerts, Secret scanning alerts, Pull requests** (Metadata is automatic).

## Logging

- Every host writes **Serilog** rolling daily files in **compact JSON** (one event per line, `@t` timestamps in UTC)
  to `logs\<host>\<host>-yyyyMMdd.log`, kept **30 days** (older files are deleted at the daily roll).
- Settings, in each host's `appsettings.json` (override in `appsettings.Production.json`):

  | Setting | Meaning |
  |---|---|
  | `Logs:Folder` | The host's logs folder; relative to `app\<host>`. |
  | `Logs:RetentionDays` | Daily files kept (default 30). |
  | `Logs:EventLogSource` | Collector only: the Windows Event Log source (`GitHub Informer Collector`); empty turns the Event Log off. |
  | `Logging:LogLevel` | Minimum level per category, as usual for .NET. |

- The Collector also writes **start, stop and fatal** events to the Windows **Application** Event Log under the source
  `GitHub Informer Collector`. The source must be registered once (below). If it is not, those Event Log writes are
  dropped and the Collector keeps running; the events are still in the log files.
- Harvest failures (an expired PAT, a missing permission, GitHub unreachable) are logged as errors in
  `logs\collector`, and show as the stale warning on the dashboard and as `/health/ready` returning 503.

### Register the Event Log source

`install-collector-service.ps1` (first-install step 6) registers it for you. To do it by hand instead, once per
server, in an elevated PowerShell (Windows PowerShell 5.1 or PowerShell 7):

```powershell
if (-not [System.Diagnostics.EventLog]::SourceExists('GitHub Informer Collector')) {
    [System.Diagnostics.EventLog]::CreateEventSource('GitHub Informer Collector', 'Application')
}
```

Check: `Get-EventLog -LogName Application -Source 'GitHub Informer Collector' -Newest 5` (Windows PowerShell) or
`Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'GitHub Informer Collector' } -MaxEvents 5`.

## Building the artifacts

On a developer machine with the .NET 10 SDK, from the repository root:

```powershell
.\publish.ps1          # folders + deployable zip (default)
.\publish.ps1 -NoZip   # folders only
```

It empties and refills the git-ignored `artifacts\Web`, `artifacts\Collector` and `artifacts\Cli` with a Release,
framework-dependent, `win-x64` publish of each host. It never touches a server, and fails, before packaging, if a
secrets file, an `appsettings.Production.json` or a database ever appears in the output.

By default it then packages them as **`artifacts\GitHubInformer-<version>-<commit>.zip`** (top level `Web\`,
`Collector\`, `Cli\`, so it extracts straight into `<root>\app\`) and writes **`<zip name>.sha256`** next to it, and
prints the zip path and its SHA-256. `<version>` is the Web project's `Version`; `<commit>` is the short git commit,
suffixed `-dirty` when the working tree had uncommitted changes. **Deploy only a zip without `-dirty`**: it is then
exactly that commit. Carry the zip and its `.sha256` file to the server together.

To verify a copied zip on the server (the result must be `True`):

```powershell
$zip = 'C:\Deploy\GitHubInformer-<version>-<commit>.zip'
(Get-FileHash $zip -Algorithm SHA256).Hash -eq (Get-Content "$zip.sha256").Split(' ')[0]
```

## Runbook: first install

Run every step in an elevated PowerShell on the server unless it says otherwise. Replace `D:\GitHubInformer` and
`DOMAIN\svc-githubinformer` with the real install root and service account.

1. **Install the prerequisites and create the folder layout.** Work through the prerequisites checklist, then:

   ```powershell
   $root = 'D:\GitHubInformer'
   'app\Web', 'app\Collector', 'app\Cli', 'config', 'data', 'logs\web', 'logs\collector', 'logs\cli' |
       ForEach-Object { New-Item -ItemType Directory -Path (Join-Path $root $_) -Force | Out-Null }
   ```

   Register the Event Log source: `install-collector-service.ps1` does it in step 6 (manual alternative:
   [Register the Event Log source](#register-the-event-log-source)).

2. **Prove GitHub access from the server.** Run the access-check script
   (`.scratch\github-informer\assets\prove-api-access.ps1` in the repository) **on the server, as the service account**
   (for example from `runas /user:DOMAIN\svc-githubinformer powershell`), and paste the production PAT when prompted.
   All four endpoints must return 200. A 401 means a bad or expired PAT; a 403 names the missing permission in
   `X-Accepted-GitHub-Permissions`; a timeout means a proxy or firewall rule. Do not continue until it passes.

3. **Deploy the package.** On the developer machine run `.\publish.ps1`. Copy the zip and its `.sha256` file to the
   server, verify the hash (see [Building the artifacts](#building-the-artifacts)), then extract it into `app\`:

   ```powershell
   Expand-Archive -Path 'C:\Deploy\GitHubInformer-<version>-<commit>.zip' -DestinationPath 'D:\GitHubInformer\app' -Force
   ```

   This fills `app\Web`, `app\Collector` and `app\Cli`.

4. **Create the settings and secrets files, and set the ACLs.**
   - `config\githubinformer.shared.json`: start from the repository's `config\githubinformer.shared.json`; set
     `GitHub:OrganizationUrl`, `GitHub:WatchedRepos`, `GitHub:PrAuthors` (see below), `HarvestIntervalMinutes` (at least 5;
     the repository's 10 keeps the Harvest, which also reads the closed items behind the Activity page, well inside
     GitHub's 5,000 requests an hour), `StaleWarningAfterMinutes` (the repository's 25 lets one slow Harvest pass
     without a stale warning), `HistoryRetentionDays` (at least 31, the longest Activity period; Daily Counts and
     Activity older than that are purged after each successful Harvest) and `DatabasePath` (`..\data\githubinformer.db`, relative to
     the `config` folder). For the Digest also set `DashboardBaseUrl` (the dashboard's absolute URL, e.g.
     `https://<server host name>/`; the Digest's Overview and Activity page links start with it), `Email:Sender` and the optional `Email:ReplyTo`
     (empty for none). The repository's values for these three are local-development placeholders.
   - `app\Collector\appsettings.Secrets.json`: the package ships `app\Collector\appsettings.Secrets.sample.json`;
     rename it to `appsettings.Secrets.json` and replace the placeholder in `GitHub:Token` with the PAT
     (`Rename-Item D:\GitHubInformer\app\Collector\appsettings.Secrets.sample.json appsettings.Secrets.json`). Updates
     re-extract the sample but never touch the real file.
   - `app\Web\appsettings.Production.json`: at least `{ "Dashboard": { "AuthorizedGroup": "<the Windows group>" } }`.
     **Required:** the shipped `appsettings.json` leaves the group empty, and an empty group leaves the dashboard open
     to anyone with no Windows sign-in (handy in development). The Web logs a warning at startup when it runs open.
   - `app\Cli\appsettings.Production.json`: at least `{ "Digest": { "Recipients": [ "<address or distribution list>" ] } }`.
     The relay defaults to `Smtp:Host` `xmail.gov.ab.ca`, `Smtp:Port` 25 and `Smtp:Security` `None`: a plain,
     anonymous connection with no TLS and no authentication, which is how the internal relay is used. Override them
     here if needed. `Smtp:Security` also accepts `StartTlsWhenAvailable`, `StartTls` or `SslOnConnect`, but only use
     one if the relay ever requires TLS: the server must then be able to check the relay certificate's revocation,
     or sending fails with an SSL handshake error. The Cli needs **no** `appsettings.Secrets.json` for an anonymous
     relay; do not rename its sample, or its placeholder credentials would be used. Only if the relay ever requires
     authentication, put `Smtp:UserName`
     and `Smtp:Password` in `app\Cli\appsettings.Secrets.json` (rename the shipped `app\Cli\appsettings.Secrets.sample.json`) with the
     same ACL as the Collector's secrets file. `digest send` validates all of these before composing and exits with
     code 1 and the reason when one is missing or malformed; `snapshot` does not need them. Check once configured by
     sending a Digest by hand (`GitHubInformer.Cli.exe digest send --period yesterday --open`).
     `Smtp:PickupDirectory` is **development-only**: a folder (relative to `app\Cli`) that receives each Digest as an
     `.eml` file instead of sending it, for checking the Digest locally in a mail client. Only
     `appsettings.Development.json` sets it; the shipped `appsettings.json` leaves it empty, and production must keep
     it empty (never set it in `appsettings.Production.json`), or no Digest reaches the recipients.
   - ACLs (the app pool identity exists once step 5 has created the pool; run that line after step 5 if needed):

   ```powershell
   $root = 'D:\GitHubInformer'; $svc = 'DOMAIN\svc-githubinformer'; $pool = 'IIS AppPool\GitHubInformer'
   icacls "$root\app"    /grant "${svc}:(OI)(CI)RX"  "${pool}:(OI)(CI)RX"
   icacls "$root\config" /grant "${svc}:(OI)(CI)RX"  "${pool}:(OI)(CI)RX"
   icacls "$root\data"   /grant "${svc}:(OI)(CI)M"   "${pool}:(OI)(CI)RX"
   icacls "$root\logs\collector" /grant "${svc}:(OI)(CI)M"
   icacls "$root\logs\cli"       /grant "${svc}:(OI)(CI)M"
   icacls "$root\logs\web"       /grant "${pool}:(OI)(CI)M"
   # The secrets file: no inheritance, the service account and administrators only.
   $secrets = "$root\app\Collector\appsettings.Secrets.json"
   icacls $secrets /inheritance:r /grant:r "${svc}:R" "BUILTIN\Administrators:F" "NT AUTHORITY\SYSTEM:F"
   ```

5. **Create the IIS app pool and site** (Windows Authentication on, Anonymous off):

   ```powershell
   Import-Module WebAdministration
   $root = 'D:\GitHubInformer'
   New-WebAppPool -Name 'GitHubInformer'
   Set-ItemProperty 'IIS:\AppPools\GitHubInformer' -Name managedRuntimeVersion -Value ''    # No Managed Code
   Set-ItemProperty 'IIS:\AppPools\GitHubInformer' -Name startMode -Value 'AlwaysRunning'
   Set-ItemProperty 'IIS:\AppPools\GitHubInformer' -Name processModel.idleTimeout -Value ([TimeSpan]::Zero)
   New-Website -Name 'GitHubInformer' -PhysicalPath "$root\app\Web" -ApplicationPool 'GitHubInformer' -Port 443 -Ssl -HostHeader '<server host name>'
   Set-WebConfigurationProperty -PSPath 'IIS:\' -Location 'GitHubInformer' -Filter 'system.webServer/security/authentication/windowsAuthentication' -Name enabled -Value $true
   Set-WebConfigurationProperty -PSPath 'IIS:\' -Location 'GitHubInformer' -Filter 'system.webServer/security/authentication/anonymousAuthentication' -Name enabled -Value $false
   ```

   Bind the site's certificate (IIS Manager → Bindings), or use an HTTP binding if the server has no certificate.
   On the TV PC, put the site in the browser's **Intranet zone** so the kiosk account signs in silently.
   Open the dashboard in TV mode (no header or breadcrumb, larger text) with `?display=tv`, or the TV button next to
   the theme button. The "Exit TV mode" button at the right of the footer (scroll to the end of the page), or Esc, leaves TV mode.

6. **Install the Collector service** with the script that ships next to the executable (`app\Collector`). It registers
   the Event Log source if needed, creates the service (or updates an existing one), sets the account, start mode
   Automatic (Delayed Start), recovery (restart after 1 minute on the first and second failure, failure counter reset
   daily, failure flag on so a fatal exit also counts), then starts it and waits until it is Running:

   ```powershell
   cd D:\GitHubInformer\app\Collector
   .\install-collector-service.ps1 -Credential (Get-Credential 'DOMAIN\svc-githubinformer')
   # or, for a gMSA:
   .\install-collector-service.ps1 -GmsaAccount 'DOMAIN\gmsa-githubinformer$'
   ```

   - Add `-WhatIf` first to preview every change; `-NoStart` registers without starting. The password is set through
     WMI, never on a command line. Running it again is safe (it updates in place), and `-Uninstall`
     (`-RemoveEventLogSource`) removes the service.
   - The service account needs the "Log on as a service" right. If the start fails with error 1069, the script says
     so: grant it in Local Security Policy (User Rights Assignment) or the domain GPO, then run the script again.
   - Check: `Get-Service 'GitHub Informer Collector'` is Running; the Application Event Log has "GitHub Informer
     Collector started."; `logs\collector` has today's file with no "Harvest failed" error after the first Harvest.

   Manual fallback (what the script does):

   ```powershell
   $name = 'GitHub Informer Collector'
   $exe  = 'D:\GitHubInformer\app\Collector\GitHubInformer.Collector.exe'
   New-Service -Name $name -DisplayName $name -BinaryPathName "`"$exe`"" -StartupType Automatic `
       -Description 'Harvests the Watched Repos from GitHub for GitHub Informer.' `
       -Credential (Get-Credential 'DOMAIN\svc-githubinformer')
   sc.exe config $name start= delayed-auto
   sc.exe failure $name reset= 86400 actions= restart/60000/restart/60000//
   sc.exe failureflag $name 1
   Start-Service $name
   ```

   For a **gMSA**, leave out `-Credential` and run `sc.exe config $name obj= 'DOMAIN\gmsa-githubinformer$' password= ''`
   before starting it.

7. **Create the scheduled tasks for `digest send`** (under the service account).
   `digest send [--period <value>] [--open]` emails a short plain-text Digest carrying the exports chosen on its
   command line, the same workbooks (and file names) as the dashboard's download buttons:

   - `--period <value>` attaches the **Activity Export** for that period. The values are the Activity page's Period
     Selector: `today`, `yesterday`, `this-week`, `last-week` (the Sunday-to-Saturday week before this one),
     `this-month`, `last-30-days` (today plus the 29 days before), in the server's time zone.
   - `--open` attaches the **Open Items Export** (what is open now).
   - Give at least one. Neither, an unknown value or an unknown option prints the usage on standard error and exits
     with code **2**; nothing is sent.

   The subject names what is attached, e.g. `GitHub Informer: activity yesterday (2026-12-22) + open items`. The body
   gives the period's headline numbers (Remediated, Dismissed, PRs merged, New alerts, Net change) and/or the open
   totals per Signal, the last-harvested time and time zone, a stale warning when the data is old, and links to the
   Overview and the Activity page. A Digest is sent even when everything is zero.

   Create one scheduled task per wanted Digest. The teams work weekends, so this example set runs every day; pick the
   ones you need:

   | Task | When | Arguments |
   |---|---|---|
   | GitHub Informer Digest (daily) | every day 07:00 | `digest send --period yesterday --open` |
   | GitHub Informer Digest (weekly) | Sundays 07:00 | `digest send --period last-week` |
   | GitHub Informer Digest (monthly) | the 1st of the month 07:00 | `digest send --period last-30-days` |

   ```powershell
   $cli = 'D:\GitHubInformer\app\Cli'
   $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Minutes 30)
   function Register-Digest($name, $arguments, $trigger) {
       $action = New-ScheduledTaskAction -Execute "$cli\GitHubInformer.Cli.exe" -Argument $arguments -WorkingDirectory $cli
       Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Settings $settings `
           -User 'DOMAIN\svc-githubinformer' -Password '<password>' -RunLevel Limited
   }

   Register-Digest 'GitHub Informer Digest (daily)' 'digest send --period yesterday --open' (New-ScheduledTaskTrigger -Daily -At 07:00)
   Register-Digest 'GitHub Informer Digest (weekly)' 'digest send --period last-week' (New-ScheduledTaskTrigger -Weekly -DaysOfWeek Sunday -At 07:00)

   # New-ScheduledTaskTrigger has no monthly trigger: schtasks.exe creates this one. No working folder is needed (the Cli
   # finds its settings next to its executable), and the install path has no spaces to quote.
   schtasks.exe /Create /TN 'GitHub Informer Digest (monthly)' /SC MONTHLY /D 1 /ST 07:00 `
       /TR "$cli\GitHubInformer.Cli.exe digest send --period last-30-days" `
       /RU 'DOMAIN\svc-githubinformer' /RP '<password>'
   ```

   For a **gMSA**, register with `-Principal (New-ScheduledTaskPrincipal -UserId 'DOMAIN\gmsa-githubinformer$' -LogonType Password)`
   instead of `-User`/`-Password`; for the monthly task, register it with `Register-Digest` and any trigger, then
   change its trigger in the Task Scheduler UI to *Monthly*, *Days: 1*, 07:00. Test each once with
   `Start-ScheduledTask '<task name>'` and check `logs\cli` and the recipients' mailboxes.

   When a Digest cannot be sent (relay unreachable, TLS refused, database unreadable), `digest send` prints one line,
   `Digest not sent: <reason> Details are in the Cli log.`, exits with code **1** (Task Scheduler's *Last Run Result*
   shows `0x1`), and writes the full error with its stack trace to `logs\cli` at Error level. A successful send exits
   with 0. Invalid Digest/SMTP settings also exit with 1 and name the setting.

8. **Confirm the system is healthy.** After the first Harvest, `/health/ready` on the site must return 200
   (`Invoke-WebRequest https://<server host name>/health/ready -UseDefaultCredentials`). A 503 means the last Harvest
   is older than `StaleWarningAfterMinutes`: read `logs\collector`.

## Runbook: update

1. On the developer machine, run `.\publish.ps1`. Copy the zip (without `-dirty` in its name) and its `.sha256` file
   to the server, and verify the hash (see [Building the artifacts](#building-the-artifacts)). Do not continue if it
   is not `True`.
2. On the server, stop the Collector service and the app pool:

   ```powershell
   Stop-Service 'GitHub Informer Collector'
   Stop-WebAppPool -Name 'GitHubInformer'
   ```

3. Extract the zip over `app\`. The zip never contains `appsettings.Secrets.json`, `appsettings.Production.json` or a
   database, and `config\`, `data\` and `logs\` sit outside `app\`, so extracting only replaces the application
   files. Never delete `app\` before extracting:

   ```powershell
   Expand-Archive -Path 'C:\Deploy\GitHubInformer-<version>-<commit>.zip' -DestinationPath 'D:\GitHubInformer\app' -Force
   ```

   (`-Force` overwrites the files that are in the zip and leaves every other file in `app\` alone, including the
   server-owned settings and secrets.)
4. Start both:

   ```powershell
   Start-WebAppPool -Name 'GitHubInformer'
   Start-Service 'GitHub Informer Collector'
   ```

5. Confirm `/health/ready` returns 200 after the next Harvest.

## Runbook: adding a Watched Repo

1. Add the repo name to `GitHub:WatchedRepos` in `config\githubinformer.shared.json`.
2. Add the repo to the PAT's selected repositories (GitHub → Settings → Developer settings → Fine-grained tokens → the
   token → Repository access).
3. Restart the Collector (`Restart-Service 'GitHub Informer Collector'`) and the app pool so they read the new list. The
   next Harvest picks the repo up. If it shows **No data yet**, read the error it displays (usually the repo is
   missing from the PAT's repository list).

## Runbook: PR groups (Dependabot, AI Garage)

Open PRs are grouped by who opened them: **Dependabot**, **AI Garage**, **Other automation** (any other bot) and
**Human** (any person's account). The Collector groups each PR at Harvest from its author's GitHub login, using
`GitHub:PrAuthors` in `config\githubinformer.shared.json`:

```json
"PrAuthors": {
  "Dependabot": [ "dependabot[bot]", "evergreen-for-dependabot[bot]" ],
  "AiGarage": [ "security-vulnerability-review[bot]" ]
}
```

Logins are case-insensitive and belong to one group only. An empty or missing list falls back to the logins above. If
the AI Garage (or Dependabot) starts opening PRs under a new bot, add its login and restart the Collector; its PRs move
to the right group at the next Harvest. Only the Collector reads this setting.

## Runbook: rotating the PAT

Before the PAT expires (it lasts at most 366 days), or after any 401 in `logs\collector`:

1. Create a new fine-grained PAT with the same five permissions (Dependabot alerts, Code scanning alerts, Secret
   scanning alerts, Pull requests, all read-only, plus Metadata) and the same repositories. Renewal needs the owner's MFA.
2. Replace the token in `app\Collector\appsettings.Secrets.json` (`GitHub:Token`). Keep the file's ACL.
3. Restart the Collector (`Restart-Service 'GitHub Informer Collector'`) and confirm the next Harvest: no
   "Harvest of <repo> failed" warning or "Harvest failed" error in `logs\collector`, and `/health/ready` returns 200.
4. Revoke the old PAT.

## Open facts to fill in at deployment

- Production server name, OS version and drive.
- The service account (gMSA or regular).
- The Windows group name for Authorized Users: initially `SOME_AD_GROUP`, to be replaced by a dedicated group
  through `Dashboard:AuthorizedGroup` only.
- Digest recipients.
- The sender address.
