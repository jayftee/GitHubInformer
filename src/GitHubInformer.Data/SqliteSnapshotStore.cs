using System.Globalization;
using Dapper;
using GitHubInformer.Core;
using Microsoft.Data.Sqlite;

namespace GitHubInformer.Data;

/// <summary>
/// SQLite implementation of the Snapshot store, in a single local database file.
/// </summary>
public sealed class SqliteSnapshotStore : ISnapshotStore, IETagStore
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS harvest (
            id INTEGER PRIMARY KEY,
            harvested_at TEXT NOT NULL,
            rate_limit_remaining INTEGER);
        CREATE TABLE IF NOT EXISTS etag (
            url TEXT PRIMARY KEY,
            etag TEXT NOT NULL,
            body TEXT NOT NULL,
            link TEXT);
        CREATE TABLE IF NOT EXISTS repo_state (
            repo TEXT PRIMARY KEY,
            last_harvested_at TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS open_pr (
            repo TEXT NOT NULL,
            number INTEGER NOT NULL,
            title TEXT NOT NULL,
            html_url TEXT NOT NULL,
            opened_at TEXT NOT NULL,
            author TEXT,
            pr_group TEXT,
            PRIMARY KEY (repo, number));
        CREATE TABLE IF NOT EXISTS dependabot_alert (
            repo TEXT NOT NULL,
            number INTEGER NOT NULL,
            title TEXT NOT NULL,
            level TEXT NOT NULL,
            html_url TEXT NOT NULL,
            opened_at TEXT NOT NULL,
            PRIMARY KEY (repo, number));
        CREATE TABLE IF NOT EXISTS code_quality_alert (
            repo TEXT NOT NULL,
            number INTEGER NOT NULL,
            title TEXT NOT NULL,
            level TEXT NOT NULL,
            html_url TEXT NOT NULL,
            opened_at TEXT NOT NULL,
            PRIMARY KEY (repo, number));
        CREATE TABLE IF NOT EXISTS secret_scanning_alert (
            repo TEXT NOT NULL,
            number INTEGER NOT NULL,
            title TEXT NOT NULL,
            html_url TEXT NOT NULL,
            opened_at TEXT NOT NULL,
            PRIMARY KEY (repo, number));
        CREATE TABLE IF NOT EXISTS daily_count (
            day TEXT NOT NULL,
            repo TEXT NOT NULL,
            family TEXT NOT NULL,
            level TEXT NOT NULL,
            count INTEGER NOT NULL,
            PRIMARY KEY (day, repo, family, level));
        CREATE TABLE IF NOT EXISTS repo_not_enabled (
            repo TEXT NOT NULL,
            family TEXT NOT NULL,
            PRIMARY KEY (repo, family));
        CREATE TABLE IF NOT EXISTS repo_failure (
            repo TEXT PRIMARY KEY,
            failed_at TEXT NOT NULL,
            error TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS activity (
            repo TEXT NOT NULL,
            signal TEXT NOT NULL,
            number INTEGER NOT NULL,
            outcome TEXT NOT NULL,
            closed_at TEXT NOT NULL,
            actor TEXT,
            reason TEXT,
            comment TEXT,
            level TEXT NOT NULL,
            title TEXT NOT NULL,
            html_url TEXT NOT NULL,
            opened_at TEXT NOT NULL,
            PRIMARY KEY (repo, signal, number));
        CREATE INDEX IF NOT EXISTS activity_closed_at ON activity (closed_at);
        """;

    private const string MalwareLevel = "Malware";

    private const string UpsertActivity = """
        INSERT INTO activity (repo, signal, number, outcome, closed_at, actor, reason, comment, level, title, html_url, opened_at)
        VALUES (@repo, @signal, @number, @outcome, @closedAt, @actor, @reason, @comment, @level, @title, @htmlUrl, @openedAt)
        ON CONFLICT (repo, signal, number) DO UPDATE SET
            outcome = excluded.outcome, closed_at = excluded.closed_at, actor = excluded.actor, reason = excluded.reason, comment = excluded.comment,
            level = excluded.level, title = excluded.title, html_url = excluded.html_url, opened_at = excluded.opened_at;
        """;

    private readonly string _databasePath;

    /// <summary>Initializes a new instance of the <see cref="SqliteSnapshotStore"/> class.</summary>
    /// <param name="databasePath">The database file; created, with its folder and schema, on the first write.</param>
    public SqliteSnapshotStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = databasePath;
    }

    /// <inheritdoc />
    public async Task SaveHarvestAsync(HarvestResult harvest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(harvest);
        var harvestedAt = Format(harvest.HarvestedAt);
        var day = Format(harvest.Day);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_databasePath))!);

        var connection = Open(SqliteOpenMode.ReadWriteCreate);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                await EnsureSchemaAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
                foreach (var repoHarvest in harvest.Repos)
                {
                    var repo = repoHarvest.Repo.Name;
                    if (!repoHarvest.Succeeded)
                    {
                        // The repo keeps its last good data; only its error is recorded.
                        await ExecuteAsync(
                            connection,
                            transaction,
                            "INSERT INTO repo_failure (repo, failed_at, error) VALUES (@repo, @harvestedAt, @error) ON CONFLICT (repo) DO UPDATE SET failed_at = excluded.failed_at, error = excluded.error;",
                            new { repo, harvestedAt, error = repoHarvest.Error },
                            cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    await ExecuteAsync(connection, transaction, "DELETE FROM repo_failure WHERE repo = @repo;", new { repo }, cancellationToken).ConfigureAwait(false);
                    await ExecuteAsync(connection, transaction, "DELETE FROM open_pr WHERE repo = @repo;", new { repo }, cancellationToken).ConfigureAwait(false);
                    var rows = repoHarvest.Signals.OpenPrs.Select(pr => new
                    {
                        repo,
                        number = pr.Number,
                        title = pr.Title,
                        htmlUrl = pr.HtmlUrl.ToString(),
                        openedAt = Format(pr.OpenedAt),
                        author = pr.Author,
                        prGroup = pr.Group.ToString(),
                    });
                    await ExecuteAsync(
                        connection,
                        transaction,
                        "INSERT INTO open_pr (repo, number, title, html_url, opened_at, author, pr_group) VALUES (@repo, @number, @title, @htmlUrl, @openedAt, @author, @prGroup);",
                        rows,
                        cancellationToken).ConfigureAwait(false);
                    await SaveDependabotAlertsAsync(connection, transaction, repo, repoHarvest.Signals, cancellationToken).ConfigureAwait(false);
                    await SaveCodeQualityAlertsAsync(connection, transaction, repo, repoHarvest.Signals, cancellationToken).ConfigureAwait(false);
                    await SaveSecretScanningAlertsAsync(connection, transaction, repo, repoHarvest.Signals, cancellationToken).ConfigureAwait(false);
                    await SaveActivityAsync(connection, transaction, repoHarvest, harvest.HarvestedAt, cancellationToken).ConfigureAwait(false);
                    await ExecuteAsync(connection, transaction, "DELETE FROM repo_not_enabled WHERE repo = @repo;", new { repo }, cancellationToken).ConfigureAwait(false);
                    await ExecuteAsync(
                        connection,
                        transaction,
                        "INSERT INTO repo_not_enabled (repo, family) VALUES (@repo, @family);",
                        repoHarvest.Signals.NotEnabledFamilies.Distinct(StringComparer.Ordinal).Select(family => new { repo, family }),
                        cancellationToken).ConfigureAwait(false);
                    await ExecuteAsync(
                        connection,
                        transaction,
                        "INSERT INTO repo_state (repo, last_harvested_at) VALUES (@repo, @harvestedAt) ON CONFLICT (repo) DO UPDATE SET last_harvested_at = excluded.last_harvested_at;",
                        new { repo, harvestedAt },
                        cancellationToken).ConfigureAwait(false);
                    await ExecuteAsync(connection, transaction, "DELETE FROM daily_count WHERE day = @day AND repo = @repo;", new { day, repo }, cancellationToken).ConfigureAwait(false);
                    var counts = repoHarvest.Signals.Counts.Select(c => new { day, repo, family = c.Family, level = c.Level, count = c.Count });
                    await ExecuteAsync(
                        connection,
                        transaction,
                        "INSERT INTO daily_count (day, repo, family, level, count) VALUES (@day, @repo, @family, @level, @count);",
                        counts,
                        cancellationToken).ConfigureAwait(false);
                }

                if (harvest.Succeeded)
                {
                    await ExecuteAsync(
                        connection,
                        transaction,
                        "INSERT INTO harvest (harvested_at, rate_limit_remaining) VALUES (@harvestedAt, @rateLimitRemaining);",
                        new { harvestedAt, rateLimitRemaining = harvest.RateLimitRemaining },
                        cancellationToken).ConfigureAwait(false);
                }

                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public async Task<Snapshot> GetLatestSnapshotAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_databasePath))
        {
            return new Snapshot(null, []);
        }

        var connection = Open(SqliteOpenMode.ReadOnly);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var lastHarvestedAt = await connection.ExecuteScalarAsync<string?>(
                new CommandDefinition("SELECT MAX(harvested_at) FROM harvest;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            var repoRows = await connection.QueryAsync<RepoStateRow>(
                new CommandDefinition("SELECT repo AS Repo, last_harvested_at AS LastHarvestedAt FROM repo_state ORDER BY repo;", cancellationToken: cancellationToken)).ConfigureAwait(false);

            // The read side opens the database read-only, so it cannot add the PR group columns; until the Collector's
            // next Harvest adds them, an upgraded database reads its PRs without author or group. Empty strings, not NULL:
            // a computed NULL column has no type, which Dapper cannot map to the row's string parameters.
            var hasPrGroup = await HasColumnAsync(connection, "open_pr", "pr_group", cancellationToken).ConfigureAwait(false);
            var prColumns = hasPrGroup ? "author AS Author, pr_group AS PrGroup" : "'' AS Author, '' AS PrGroup";
            var prRows = await connection.QueryAsync<OpenPrRow>(
                new CommandDefinition($"SELECT repo AS Repo, number AS Number, title AS Title, html_url AS HtmlUrl, opened_at AS OpenedAt, {prColumns} FROM open_pr ORDER BY repo, number;", cancellationToken: cancellationToken)).ConfigureAwait(false);

            var prsByRepo = prRows.ToLookup(r => r.Repo, StringComparer.Ordinal);
            var dependabotRows = await connection.QueryAsync<DependabotAlertRow>(
                new CommandDefinition("SELECT repo AS Repo, number AS Number, title AS Title, level AS Level, html_url AS HtmlUrl, opened_at AS OpenedAt FROM dependabot_alert ORDER BY repo, number;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            var dependabotByRepo = dependabotRows.ToLookup(r => r.Repo, StringComparer.Ordinal);
            var codeQualityRows = await connection.QueryAsync<CodeQualityAlertRow>(
                new CommandDefinition("SELECT repo AS Repo, number AS Number, title AS Title, level AS Level, html_url AS HtmlUrl, opened_at AS OpenedAt FROM code_quality_alert ORDER BY repo, number;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            var codeQualityByRepo = codeQualityRows.ToLookup(r => r.Repo, StringComparer.Ordinal);
            var secretScanningRows = await connection.QueryAsync<SecretScanningAlertRow>(
                new CommandDefinition("SELECT repo AS Repo, number AS Number, title AS Title, html_url AS HtmlUrl, opened_at AS OpenedAt FROM secret_scanning_alert ORDER BY repo, number;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            var secretScanningByRepo = secretScanningRows.ToLookup(r => r.Repo, StringComparer.Ordinal);
            var notEnabledRows = await connection.QueryAsync<RepoFamilyRow>(
                new CommandDefinition("SELECT repo AS Repo, family AS Family FROM repo_not_enabled ORDER BY repo, family;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            var notEnabledByRepo = notEnabledRows.ToLookup(r => r.Repo, StringComparer.Ordinal);
            var failureRows = await connection.QueryAsync<RepoFailureRow>(
                new CommandDefinition("SELECT repo AS Repo, failed_at AS FailedAt, error AS Error FROM repo_failure ORDER BY repo;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            var failures = failureRows.ToDictionary(r => r.Repo, r => new RepoFailure(Parse(r.FailedAt), r.Error), StringComparer.OrdinalIgnoreCase);
            var repos = repoRows
                .Select(r => new RepoSnapshot(
                    new WatchedRepo(r.Repo),
                    Parse(r.LastHarvestedAt),
                    prsByRepo[r.Repo].Select(p => new OpenPr((int)p.Number, p.Title, new Uri(p.HtmlUrl), Parse(p.OpenedAt))
                    {
                        Author = string.IsNullOrEmpty(p.Author) ? null : p.Author,
                        Group = Enum.TryParse<PrGroup>(p.PrGroup, out var group) ? group : PrGroup.Human,
                    }).ToList())
                {
                    DependabotAlerts = dependabotByRepo[r.Repo]
                        .Where(a => a.Level != MalwareLevel)
                        .Select(a => new DependabotAlert((int)a.Number, a.Title, Enum.Parse<Severity>(a.Level), new Uri(a.HtmlUrl), Parse(a.OpenedAt)))
                        .ToList(),
                    MalwareAlerts = dependabotByRepo[r.Repo]
                        .Where(a => a.Level == MalwareLevel)
                        .Select(a => new MalwareAlert((int)a.Number, a.Title, new Uri(a.HtmlUrl), Parse(a.OpenedAt)))
                        .ToList(),
                    CodeQualityAlerts = codeQualityByRepo[r.Repo]
                        .Select(a => new CodeQualityAlert((int)a.Number, a.Title, Enum.Parse<CodeQualityLevel>(a.Level), new Uri(a.HtmlUrl), Parse(a.OpenedAt)))
                        .ToList(),
                    SecretScanningAlerts = secretScanningByRepo[r.Repo]
                        .Select(a => new SecretScanningAlert((int)a.Number, a.Title, new Uri(a.HtmlUrl), Parse(a.OpenedAt)))
                        .ToList(),
                    NotEnabledFamilies = notEnabledByRepo[r.Repo].Select(n => n.Family).ToList(),
                })
                .ToList();
            var rateLimitRemaining = await connection.ExecuteScalarAsync<long?>(
                new CommandDefinition("SELECT rate_limit_remaining FROM harvest ORDER BY harvested_at DESC, id DESC LIMIT 1;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            return new Snapshot(lastHarvestedAt is null ? null : Parse(lastHarvestedAt), repos)
            {
                RateLimitRemaining = (int?)rateLimitRemaining,
                Failures = failures,
            };
        }
    }

    /// <inheritdoc />
    public async Task<ETaggedResponse?> GetETaggedResponseAsync(Uri url, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!File.Exists(_databasePath))
        {
            return null;
        }

        var connection = Open(SqliteOpenMode.ReadOnly);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var hasTable = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'etag';", cancellationToken: cancellationToken)).ConfigureAwait(false);
            if (hasTable == 0)
            {
                return null;
            }

            var row = await connection.QuerySingleOrDefaultAsync<ETagRow>(
                new CommandDefinition("SELECT etag AS ETag, body AS Body, link AS Link FROM etag WHERE url = @url;", new { url = url.AbsoluteUri }, cancellationToken: cancellationToken)).ConfigureAwait(false);
            return row is null ? null : new ETaggedResponse(row.ETag, row.Body, row.Link);
        }
    }

    /// <inheritdoc />
    public async Task SaveETaggedResponseAsync(Uri url, ETaggedResponse response, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(response);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_databasePath))!);

        var connection = Open(SqliteOpenMode.ReadWriteCreate);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                await EnsureSchemaAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
                await ExecuteAsync(
                    connection,
                    transaction,
                    "INSERT INTO etag (url, etag, body, link) VALUES (@url, @etag, @body, @link) ON CONFLICT (url) DO UPDATE SET etag = excluded.etag, body = excluded.body, link = excluded.link;",
                    new { url = url.AbsoluteUri, etag = response.ETag, body = response.Body, link = response.Link },
                    cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public async Task PurgeDailyCountsBeforeAsync(DateOnly firstKeptDay, CancellationToken cancellationToken)
    {
        var connection = Open(SqliteOpenMode.ReadWrite);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await connection.ExecuteAsync(
                new CommandDefinition("DELETE FROM daily_count WHERE day < @firstKeptDay;", new { firstKeptDay = Format(firstKeptDay) }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task PurgeActivityBeforeAsync(DateTimeOffset firstKept, CancellationToken cancellationToken)
    {
        var connection = Open(SqliteOpenMode.ReadWrite);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await connection.ExecuteAsync(
                new CommandDefinition("DELETE FROM activity WHERE closed_at < @firstKept;", new { firstKept = Format(firstKept) }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<ActivityLog> GetActivityAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        if (!File.Exists(_databasePath))
        {
            return new ActivityLog([]);
        }

        var connection = Open(SqliteOpenMode.ReadOnly);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            // The read side opens the database read-only: until the Collector's first Harvest after an upgrade creates the table, there is no Activity.
            var hasTable = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'activity';", cancellationToken: cancellationToken)).ConfigureAwait(false);
            if (hasTable == 0)
            {
                return new ActivityLog([]);
            }

            var rows = await connection.QueryAsync<ActivityRow>(new CommandDefinition(
                """
                SELECT repo AS Repo, signal AS Signal, number AS Number, outcome AS Outcome, closed_at AS ClosedAt, actor AS Actor, reason AS Reason,
                       comment AS Comment, level AS Level, title AS Title, html_url AS HtmlUrl, opened_at AS OpenedAt
                FROM activity WHERE closed_at >= @since ORDER BY closed_at DESC, repo, signal, number;
                """,
                new { since = Format(since) },
                cancellationToken: cancellationToken)).ConfigureAwait(false);
            var items = rows
                .Select(r => (Row: r, Signal: Signal.Find(r.Signal), Outcome: Enum.TryParse<ActivityOutcome>(r.Outcome, out var outcome) ? outcome : (ActivityOutcome?)null))
                .Where(r => r.Signal is not null && r.Outcome is not null)
                .Select(r => new Activity(new WatchedRepo(r.Row.Repo), r.Signal!, (int)r.Row.Number, r.Outcome!.Value, Parse(r.Row.ClosedAt), r.Row.Title, new Uri(r.Row.HtmlUrl), Parse(r.Row.OpenedAt))
                {
                    Level = r.Row.Level,
                    Actor = r.Row.Actor,
                    Reason = r.Row.Reason,
                    Comment = r.Row.Comment,
                })
                .ToList();
            return new ActivityLog(items);
        }
    }

    /// <inheritdoc />
    public async Task<DailyCountHistory> GetDailyCountsAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_databasePath))
        {
            return new DailyCountHistory([]);
        }

        var connection = Open(SqliteOpenMode.ReadOnly);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var rows = await connection.QueryAsync<DailyCountRow>(
                new CommandDefinition("SELECT day AS Day, repo AS Repo, family AS Family, level AS Level, count AS Count FROM daily_count ORDER BY day, repo, family, level;", cancellationToken: cancellationToken)).ConfigureAwait(false);
            return new DailyCountHistory(rows
                .Select(r => new DailyCount(new WatchedRepo(r.Repo), ParseDay(r.Day), r.Family, r.Level, (int)r.Count))
                .ToList());
        }
    }

    private static async Task SaveDependabotAlertsAsync(SqliteConnection connection, SqliteTransaction transaction, string repo, RepoSignals signals, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, "DELETE FROM dependabot_alert WHERE repo = @repo;", new { repo }, cancellationToken).ConfigureAwait(false);
        var rows = (signals.IsEnabled(CountFamily.Dependabot) ? signals.DependabotAlerts : [])
            .Select(a => (a.Number, a.Title, Level: a.Severity.ToString(), a.HtmlUrl, a.OpenedAt))
            .Concat((signals.IsEnabled(CountFamily.Malware) ? signals.MalwareAlerts : []).Select(a => (a.Number, a.Title, Level: MalwareLevel, a.HtmlUrl, a.OpenedAt)))
            .Select(a => new
            {
                repo,
                number = a.Number,
                title = a.Title,
                level = a.Level,
                htmlUrl = a.HtmlUrl.ToString(),
                openedAt = Format(a.OpenedAt),
            });
        await ExecuteAsync(
            connection,
            transaction,
            "INSERT INTO dependabot_alert (repo, number, title, level, html_url, opened_at) VALUES (@repo, @number, @title, @level, @htmlUrl, @openedAt);",
            rows,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task SaveCodeQualityAlertsAsync(SqliteConnection connection, SqliteTransaction transaction, string repo, RepoSignals signals, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, "DELETE FROM code_quality_alert WHERE repo = @repo;", new { repo }, cancellationToken).ConfigureAwait(false);
        var rows = (signals.IsEnabled(CountFamily.CodeQuality) ? signals.CodeQualityAlerts : []).Select(a => new
        {
            repo,
            number = a.Number,
            title = a.Title,
            level = a.Level.ToString(),
            htmlUrl = a.HtmlUrl.ToString(),
            openedAt = Format(a.OpenedAt),
        });
        await ExecuteAsync(
            connection,
            transaction,
            "INSERT INTO code_quality_alert (repo, number, title, level, html_url, opened_at) VALUES (@repo, @number, @title, @level, @htmlUrl, @openedAt);",
            rows,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task SaveSecretScanningAlertsAsync(SqliteConnection connection, SqliteTransaction transaction, string repo, RepoSignals signals, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, "DELETE FROM secret_scanning_alert WHERE repo = @repo;", new { repo }, cancellationToken).ConfigureAwait(false);
        var rows = (signals.IsEnabled(CountFamily.SecretScanning) ? signals.SecretScanningAlerts : []).Select(a => new
        {
            repo,
            number = a.Number,
            title = a.Title,
            htmlUrl = a.HtmlUrl.ToString(),
            openedAt = Format(a.OpenedAt),
        });
        await ExecuteAsync(
            connection,
            transaction,
            "INSERT INTO secret_scanning_alert (repo, number, title, html_url, opened_at) VALUES (@repo, @number, @title, @htmlUrl, @openedAt);",
            rows,
            cancellationToken).ConfigureAwait(false);
    }

    // Upserts the repo's closed items, then drops the Activity of items open again (reopened), so they count once when they close again.
    private static async Task SaveActivityAsync(SqliteConnection connection, SqliteTransaction transaction, RepoHarvest repoHarvest, DateTimeOffset harvestedAt, CancellationToken cancellationToken)
    {
        var repo = repoHarvest.Repo.Name;
        var signals = repoHarvest.Signals!;
        var rows = signals.Activity.Select(a => new
        {
            repo,
            signal = a.Signal.Key,
            number = a.Number,
            outcome = a.Outcome.ToString(),
            closedAt = Format(a.ClosedAt),
            actor = a.Actor,
            reason = a.Reason,
            comment = a.Comment,
            level = a.Level,
            title = a.Title,
            htmlUrl = a.HtmlUrl.ToString(),
            openedAt = Format(a.OpenedAt),
        });
        await ExecuteAsync(
            connection,
            transaction,
            UpsertActivity,
            rows,
            cancellationToken).ConfigureAwait(false);

        var snapshot = signals.ToSnapshot(repoHarvest.Repo, harvestedAt);
        var open = Signal.All
            .SelectMany(s => s.ItemsOf(snapshot).Select(i => new { repo, signal = s.Key, number = i.Number }));
        await ExecuteAsync(
            connection,
            transaction,
            "DELETE FROM activity WHERE repo = @repo AND signal = @signal AND number = @number;",
            open,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureSchemaAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, transaction, Schema, null, cancellationToken).ConfigureAwait(false);

        // Columns added after a release: CREATE TABLE IF NOT EXISTS does not add them to an existing database.
        // Rows written before PR groups existed read as Human until the next Harvest rewrites them.
        await AddColumnIfMissingAsync(connection, transaction, "harvest", "rate_limit_remaining", "INTEGER", cancellationToken).ConfigureAwait(false);
        await AddColumnIfMissingAsync(connection, transaction, "open_pr", "author", "TEXT", cancellationToken).ConfigureAwait(false);
        await AddColumnIfMissingAsync(connection, transaction, "open_pr", "pr_group", "TEXT", cancellationToken).ConfigureAwait(false);
    }

    private static async Task AddColumnIfMissingAsync(SqliteConnection connection, SqliteTransaction transaction, string table, string column, string type, CancellationToken cancellationToken)
    {
        if (!await HasColumnAsync(connection, table, column, cancellationToken, transaction).ConfigureAwait(false))
        {
            await ExecuteAsync(connection, transaction, $"ALTER TABLE {table} ADD COLUMN {column} {type};", null, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<bool> HasColumnAsync(SqliteConnection connection, string table, string column, CancellationToken cancellationToken, SqliteTransaction? transaction = null) =>
        await connection.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT COUNT(*) FROM pragma_table_info(@table) WHERE name = @column;", new { table, column }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false) > 0;

    private static Task<int> ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, object? parameters, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));

    private static string Format(DateTimeOffset value) => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static string Format(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly ParseDay(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.None);

    private SqliteConnection Open(SqliteOpenMode mode) => new(new SqliteConnectionStringBuilder
    {
        DataSource = _databasePath,
        Mode = mode,
    }.ToString());
}
