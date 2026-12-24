# 40: Collector service install script

Spec: [GitHub Informer spec](../spec.md)

**What to build:** an operator registers, updates or removes the GitHub Informer Collector Windows Service with one command on the server, instead of copying `New-Service` / `sc.exe` commands from the runbook.

**Blocked by:** None (can start immediately)

**Status:** resolved

- [x] `install-collector-service.ps1` ships inside the Collector's publish output (so it is in the zip at `Collector\` and lands in `app\Collector\` on the server); by default it registers the `GitHubInformer.Collector.exe` next to it.
- [x] Install is idempotent: it creates the service when missing and updates an existing one (binary path, account, start mode, recovery) instead of failing.
- [x] Account: a regular service account via `-Credential`, or a gMSA via `-GmsaAccount` (name ending in `$`, no password). The password is never passed on a command line.
- [x] It applies the decided settings: start mode Automatic (Delayed Start); recovery = restart after 1 minute on the first and second failure, failure counter reset daily, failure flag on (a fatal exit counts as a failure).
- [x] It registers the Event Log source `GitHub Informer Collector` in the Application log when missing.
- [x] It starts the service and confirms it is Running (unless `-NoStart`); on the "logon failure"/"Log on as a service" error it explains the fix.
- [x] `-Uninstall` stops and deletes the service (`-RemoveEventLogSource` also removes the source).
- [x] `-WhatIf` shows every change without making it; without elevation (and without `-WhatIf`) it stops with a clear "run as administrator" message.
- [x] Works on Windows PowerShell 5.1 and PowerShell 7; no extra modules.
- [x] `docs/operations.md` first-install step 6 and the Event Log section use the script (the manual commands stay as a fallback); TOOLSET.md mentions it.

**Verification (2026-12-19, non-elevated developer machine):**

- Verified: the script is in publish output (`artifacts\Collector`) and in the zip at `Collector/install-collector-service.ps1`, not in build output. It parses cleanly. On both Windows PowerShell 5.1 and PowerShell 7, `-WhatIf` previews the five steps (register the Event Log source, create the service, run as the account, start mode/description/recovery, start) for both `-Credential` and `-GmsaAccount`. A gMSA name without a trailing `$` is rejected, a missing executable is reported, `-Uninstall -WhatIf` reports `not installed`, and running without elevation and without `-WhatIf` stops with the administrator message. On 5.1, the CimCmdlets `What if: Set Alias` noise was removed by importing the module with `-WhatIf` off.
- **Not exercisable here (needs elevation), to confirm on the first real install:** actual service creation, the update-in-place path for an existing service, the `Win32_Service.Change` account change, the `sc.exe` start-mode and recovery settings, and the error-1069 guidance.
