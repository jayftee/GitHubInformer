# 39: Publish a deployable .zip package

Spec: [GitHub Informer spec](../spec.md)

**What to build:** `publish.ps1` produces one versioned, verifiable zip that an operator carries to the server and unzips into the install root's `app\` folder, instead of copying three folders by hand.

**Blocked by:** None (can start immediately)

**Status:** resolved

- [x] By default, after publishing Web, Collector and Cli, `publish.ps1` creates `artifacts\GitHubInformer-<version>-<short commit>.zip`; a `-NoZip` switch skips it. `<version>` comes from the project version; `<short commit>` from git (with a `-dirty` suffix when the working tree has uncommitted changes).
- [x] The zip's top level is `Web\`, `Collector\` and `Cli\`, so it unzips directly into `<root>\app\`.
- [x] The zip never contains server-owned or secret files (`appsettings.Secrets.json`, `appsettings.Production.json`, `appsettings.*.local.json`, `secrets.json`, `*.db`); the script's existing refusal check runs before zipping.
- [x] A `<zip name>.sha256` file is written next to the zip, and the script prints the zip path and its hash.
- [x] Works on Windows PowerShell 5.1 and PowerShell 7, without new tool dependencies.
- [x] `docs/operations.md` first-install and update runbooks use the zip: verify the hash on the server, stop services, extract into `app\` without overwriting `appsettings.Secrets.json` / `appsettings.Production.json`, start services, check `/health/ready`. TOOLSET.md mentions the zip output.

**Verification (2026-12-19):** PowerShell 7 and Windows PowerShell 5.1 both produce the zip (185 entries, top level `Cli`/`Collector`/`Web`, `/` paths, no server-owned files, all three `.exe`), and its `.sha256` matches a recomputed hash. `-NoZip` produces folders only. A planted `appsettings.Production.json` stops the script (exit 1) before any zip exists. A simulated update (`Expand-Archive -Force` over an `app\` holding `appsettings.Secrets.json` and `appsettings.Production.json`) replaces the binaries and keeps both server-owned files. The `-dirty` suffix appears with uncommitted changes and disappears on a clean tree.
