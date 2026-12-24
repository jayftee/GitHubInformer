# Toolset

This project's static-analysis and tooling baseline was applied by the `init-csharp-project` Claude
Code skill. This file exists because a `README.md` here would be the project's own — this one is
scoped purely to "what did the skill drop in, what does each thing depend on, and why." If a step
below doesn't make sense, or a rule fires and you don't know which analyzer layer owns it, start here
before digging into any single file.

Nothing in this file is enforced by tooling — it's documentation only. If you change one of the files
below, update this file's description of it too, or a future reader (human or agent) will be working
from a stale picture.

## The dependency shape, in one paragraph

`Directory.Build.props` is the hub: MSBuild auto-imports it into every `.csproj` at or below this
folder, and it's the only file that actually references the analyzer-settings files (`stylecop.json`)
and pulls in the analyzer packages themselves. `.editorconfig` is independent of that — it's discovered
by IDEs/analyzers via their own upward directory walk — but its diagnostic-severity lines only mean
anything once the matching packages are actually referenced, so the two files are coupled in practice
even though neither literally points at the other.

## Files

### `.editorconfig`

Formatting, naming, and diagnostic-severity rules for the `CA` (OOB Roslyn) and `SA` (StyleCop)
layers. Discovered automatically by MSBuild, Roslyn, and every mainstream IDE via an upward
directory walk from any file being edited/built — no reference to it exists anywhere else, and it
doesn't need a `.csproj` to already exist to take effect once one shows up beneath it.

Depends on nothing. Everything below depends on *it* being tuned correctly once their packages are
referenced — most severities here are inert no-ops until the matching analyzer is actually installed.

Known gaps carried over from setup, not yet resolved by real project use:
- `VSTHRD*` (`Microsoft.VisualStudio.Threading.Analyzers`) has zero severity overrides here — those
  rules fire at whatever the analyzer defaults to.
- `CA1416` (platform compatibility) and `CA1515` (types can be made internal) are suppressed via
  `Directory.Build.props`'s `NoWarn`, not here — bootstrap suppressions pending a real platform/API-
  surface decision for this specific project. Revisit and remove once that decision is made.
- `AnalysisMode=AllEnabledByDefault` (set in `Directory.Build.props`) means this project starts
  maximally noisy on `CA` rules by design — expect a first-build wave of warnings; suppress
  individually here as false positives surface, don't turn the mode back down.

### `Directory.Build.props`

Repo-root MSBuild properties, auto-imported into every project beneath this folder — no `<Import>`
needed anywhere. This is the file that actually wires the three analyzers together:

1. **OOB Roslyn/`NetAnalyzers` (`CA` rules)** — via `EnableNETAnalyzers`/`AnalysisLevel=latest`/
   `AnalysisMode=AllEnabledByDefault`. No package reference; built into the SDK.
2. **`Microsoft.VisualStudio.Threading.Analyzers`** (pinned version — check the `PackageReference` in
   this file for the exact one currently in use) — async/threading rules (`VSTHRDxxx`). Resolves from
   nuget.org normally.
3. **`StyleCop.Analyzers`** (pinned version — see the `PackageReference`) + `AdditionalFiles` link to
   `stylecop.json` next to this file. Resolves from nuget.org normally.

Also sets `Nullable`, `ImplicitUsings`, `LangVersion=latest`, `EnforceCodeStyleInBuild` (without this,
`.editorconfig`'s `IDE0xxx` rules only show as IDE squiggles and never fail `dotnet build`), and
`GenerateDocumentationFile=true` (every public member needs a doc comment, repo-wide, unless a project
opts out locally). A handful of bootstrap `NoWarn`s live here too (`SA0001`, `SA1633`/`SA1636` file
headers, `SA1516`, `SA1101`, `SA1309`, `CA1416`, `CA1515`) — each has a comment explaining why in the
file itself; don't remove one without reading its comment first.

Depends on: nothing (it's the root of the dependency graph below it). Everything else's wiring flows
*from* this file.

### `stylecop.json`

`StyleCop.Analyzers`' own settings — using-directive placement (outside namespace), no Hungarian
prefixes, member ordering, file-header format. Referenced by `Directory.Build.props`'s
`AdditionalFiles` entry; without that reference, `StyleCop.Analyzers` would fall back to its classic
defaults (e.g. usings *inside* the namespace) and silently ignore this file.

Known gap: `documentationRules.companyName` ships as `"Acme"` — a placeholder, currently harmless
because `Directory.Build.props` suppresses the file-header rules (`SA1633`/`SA1636`) that would
otherwise consume it. Set a real value here (or confirm the placeholder is fine) before those rules
ever get turned back on.

### `.gitignore`

Standard .NET ignores — `bin/`/`obj/`/`out/`, IDE junk (`.vs/`, `.idea/`, `.vscode/` except
`extensions.json`), user-specific files (`*.user`, `*.suo`), NuGet packages, test results, and a few
"never commit these" patterns (`*.pfx`, `*.snk`, `secrets.json`, `.env`, `appsettings.*.local.json`).
If this project already had a `.gitignore` before the skill ran, only the missing lines were appended
under a `# from init-csharp-project` header — check there first if something looks duplicated.

GitHub Informer adds its own runtime files at the end, under `# GitHub Informer runtime files`:
`appsettings.Secrets.json` (the Collector's PAT and any Cli SMTP credentials; the committed
`appsettings.Secrets.sample.json` files are the templates), `*.db`, `*.db-shm`, `*.db-wal` and `*.db-journal` (the
SQLite database and its side files), `/data/` (the local database folder) and `logs/` (host log files).

Depends on nothing; nothing depends on it besides `git` itself.

### `.config/dotnet-tools.json` *(present only if a local tool was installed by the skill)*

The standard .NET local-tool manifest — records which CLI tools (and exact versions) this project
expects, restorable via `dotnet tool restore` on any machine/CI runner without a global install. Not
specific to this skill's payload; any `dotnet tool install --local` writes here. Currently lists
`Crap4DotNet` (see below), pinned at whatever version is recorded in the manifest — check there for
the exact version rather than assuming it matches what's written in this doc.

### `Crap4DotNet` (a local tool, not a static file)

A CRAP-score reporter — `complexity(m)² × (1 − coverage(m))³ + complexity(m)` — flagging methods that
are both complex *and* poorly tested. **Not part of the three analyzers above and not wired into
`Directory.Build.props`**: it plays no role in `dotnet build` at all. It's a CLI tool, run on demand:

```
dotnet tool restore
dotnet dotnet-crap analyze --run-tests --threshold 30 --output crap-report.json
```

(`--run-tests` has it execute the test suite itself to produce coverage; alternatively point it at an
existing Cobertura XML file, e.g. from `coverlet`. A `diff` subcommand compares two reports, useful
before/after a refactor.)

Use `dotnet dotnet-crap ...`, not `dotnet tool run dotnet-crap ...` — confirmed that the latter has
`dotnet tool run` itself swallow a trailing `--help` and print its own generic help instead of
forwarding it to the tool. `dotnet dotnet-crap` is the form the tool's own install message recommends
and the one confirmed to work.

It has **no project-level config file** — everything above is CLI flags, re-specified on every
invocation. If a fixed threshold or standard invocation needs to be remembered project-to-project,
that has to live in a wrapper script, a `Makefile`/task-runner target, or a documented command
somewhere in this project — the tool itself has nowhere to persist it.

### `docs/`, `src/`, `tests/`

An empty folder skeleton at the project root, created if not already present. Pure convention, no
tooling depends on it. A `.gitkeep` was added to any of these left empty, so they survive the first
commit; if one already had content, it was left alone.

### `global.json` and `tests/Directory.Build.props`

`global.json` pins the SDK (10.0.405, `latestMinor`) and selects **Microsoft.Testing.Platform** as the
`dotnet test` runner: the test projects use xUnit v3 (`xunit.v3`), whose native runner the .NET 10 SDK
no longer drives through VSTest. Run tests with `dotnet test --solution GitHubInformer.slnx`.

`tests/Directory.Build.props` imports the root props, then turns off `GenerateDocumentationFile`
(test members need no XML docs) and CA2007 (xUnit1030 forbids `ConfigureAwait(false)` in tests). It
also references `Microsoft.Testing.Extensions.CodeCoverage` for every test project, so
`dotnet test --project <tests\X\X.csproj> --coverage --coverage-output-format cobertura` writes
Cobertura coverage on Microsoft.Testing.Platform. The quality gate below depends on it.

### `quality.ps1` (the quality gate)

One command proving the backend meets the quality bar, run from the repo root on Windows PowerShell
5.1 or PowerShell 7:

```
.\quality.ps1                      # all backend projects
.\quality.ps1 -Project Core, Cli   # check/report only these (all test projects still run)
.\quality.ps1 -SkipTests           # re-check the coverage files of the previous run
```

It exits **0** when the gate passes and **1** when it fails (or when a test fails). The thresholds and
project lists are variables at the top of the script:

- **Line coverage ≥ 80% in every backend project**: Core, Data, GitHub, Components, Exports, Cli, Collector. A
  backend project no test project reaches (no coverage lines at all) fails.
- **CRAP ≤ 15 for every backend method**: `complexity² × (1 − coverage)³ + complexity`.
- **Web is excluded** (dashboard testing deferred): its coverage and CRAP are printed, marked
  `excluded`, never checked.

How it measures, and why:

1. Builds the solution, then runs **each test project separately**, each with its own Cobertura file.
   `dotnet test --solution ... --coverage` makes every test project write the *same* file (the last one
   wins), so a solution-wide run loses coverage.
2. **Merges** the files: key = source file + line; a line is covered when *any* test project hits it
   (Cli tests also cover Core, Core tests also cover Data, and so on). Per-project coverage is computed
   from the merged lines, grouped by the `src\GitHubInformer.<Project>\` folder.
3. Runs **Crap4DotNet** (`dotnet dotnet-crap analyze GitHubInformer.slnx --coverage <files>`) only for
   each method's **complexity**, file and start line. Its own coverage figures are not trusted: it
   mis-attributes coverage for async methods (compiler state-machine classes) and records, e.g. it
   reports a 91%-covered `SendAsync` at 0% (CRAP 90 instead of 9).
4. **Recomputes coverage per method** from the merged lines: a method owns the lines from its start line
   up to the line before the next method in the same file; coverage = covered / instrumented lines in
   that span. When no instrumented line falls in the span (e.g. a project with no test project), the
   tool's own value is used (`Source` = `tool` in the output).

Output: a table of line % per project and the offending methods on screen, plus under
`artifacts\quality\` (git-ignored via `artifacts/`): `coverage\*.cobertura.xml` (one per test project),
`merged-coverage.csv`, `crap-report.json` (raw Crap4DotNet), `crap-recomputed.csv` (all methods, highest
CRAP first) and the build/test/tool logs.

### `publish.ps1` (deployable package)

Builds what an operator deploys by hand, from the repo root on Windows PowerShell 5.1 or PowerShell 7:

```
.\publish.ps1          # artifacts\{Web,Collector,Cli} + artifacts\GitHubInformer-<version>-<commit>.zip (+ .sha256)
.\publish.ps1 -NoZip   # the three folders only
```

- `dotnet publish` (Release, framework-dependent, `win-x64`) for the Web, Collector and Cli hosts into the
  git-ignored `artifacts\` folder, which it **empties first** (this also removes a previous `quality.ps1`
  run's `artifacts\quality\`).
- Refuses, before packaging, to publish any server-owned file (`appsettings.Secrets.json`,
  `appsettings.Production.json`, `appsettings.*.local.json`, `secrets.json`, `*.db`).
- The zip's top level is `Web\`, `Collector\`, `Cli\`, so it extracts straight into the server's `app\`
  folder (`Expand-Archive -Force` replaces the application files and leaves server-owned files alone).
  Entries use `/` paths. It is built with .NET's `System.IO.Compression`, no extra tools.
- Name: `<version>` = the Web project's MSBuild `Version` (set by `<Version>` in `Directory.Build.props`, currently
  `1.5.0`; bump it to version a release); `<commit>` = `git rev-parse --short HEAD`,
  suffixed `-dirty` when `git status --porcelain` is not empty. Only deploy zips without `-dirty`.
- `<zip>.sha256` holds `<SHA-256>  <zip name>` (the `sha256sum` layout); the script also prints the hash.

Deployment steps that use the zip are in `docs/operations.md` (first install and update runbooks).

### `src/GitHubInformer.Collector/install-collector-service.ps1` (service registration)

Registers, updates or removes the GitHub Informer Collector Windows Service. It ships in the Collector's
publish output (so it is in the zip and lands in `app\Collector\` next to the executable); the
Collector project copies it to publish output only, not to build output. Run it elevated on the server:

```
.\install-collector-service.ps1 -Credential (Get-Credential 'DOMAIN\svc-githubinformer')
.\install-collector-service.ps1 -GmsaAccount 'DOMAIN\gmsa-githubinformer$'
.\install-collector-service.ps1 -GmsaAccount 'DOMAIN\gmsa-githubinformer$' -WhatIf   # preview only
.\install-collector-service.ps1 -Uninstall [-RemoveEventLogSource]
```

Idempotent (creates or updates in place); registers the Event Log source; start mode Automatic (Delayed
Start); recovery restart/1 min twice, reset daily, failure flag on; starts and waits for Running unless
`-NoStart`. The account is set through `Win32_Service.Change` (WMI), so a password never appears on a
command line. Works on Windows PowerShell 5.1 and PowerShell 7 with built-in modules only. Without
elevation it refuses to run unless `-WhatIf` is given.

### ClosedXML (Excel exports)

[ClosedXML](https://github.com/ClosedXML/ClosedXML) (MIT, pinned in `src/GitHubInformer.Exports/GitHubInformer.Exports.csproj`)
writes the `.xlsx` exports: merged group headings, fills, number formats, hyperlinks, frozen panes and auto-filters.
Chosen 2026-12-23 (Activity page spec) for its readable API. It brings in DocumentFormat.OpenXml, ExcelNumberFormat,
ClosedXML.Parser, RBush (all MIT) and SixLabors.Fonts 1.0 (Apache 2.0).

Only `GitHubInformer.Exports` references it. That project depends on Core alone, so the Web (downloads) and the Cli
(Digest attachments) share one workbook builder (`WorkbookBuilder`) and produce the same bytes. Columns get fixed
widths rather than `AdjustToContents()`, which needs font metrics.