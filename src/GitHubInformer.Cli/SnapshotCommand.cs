using GitHubInformer.Core;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Cli;

/// <summary>
/// <c>snapshot [--json]</c>: prints the stored latest Snapshot as a console table, or as JSON.
/// </summary>
public sealed class SnapshotCommand : ICliCommand
{
    private const string JsonOption = "--json";

    private readonly ISnapshotStore _store;
    private readonly IOptions<SharedSettings> _settings;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="SnapshotCommand"/> class.</summary>
    /// <param name="store">The Snapshot store, only read.</param>
    /// <param name="settings">The shared settings: Watched Repos and stale threshold.</param>
    /// <param name="clock">The clock judging staleness.</param>
    public SnapshotCommand(ISnapshotStore store, IOptions<SharedSettings> settings, TimeProvider clock)
    {
        _store = store;
        _settings = settings;
        _clock = clock;
    }

    /// <inheritdoc />
    public string Name => "snapshot";

    /// <inheritdoc />
    public string Usage => $"snapshot [{JsonOption}]   Print the stored latest Snapshot as a table, or as JSON.";

    /// <inheritdoc />
    public async Task<int> RunAsync(IReadOnlyList<string> options, TextWriter standardOutput, TextWriter standardError, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        var unknown = options.Where(o => !string.Equals(o, JsonOption, StringComparison.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0)
        {
            await standardError.WriteLineAsync($"Unknown option(s): {string.Join(' ', unknown)}. Usage: {Usage}").ConfigureAwait(false);
            return CliCommandRunner.UsageExitCode;
        }

        var snapshot = await _store.GetLatestSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var settings = _settings.Value;
        var counts = SnapshotCounts.From(snapshot, settings, _clock.GetUtcNow());

        var text = options.Count > 0
            ? SnapshotJson.Format(counts, settings.StaleWarningAfterMinutes)
            : SnapshotTable.Format(counts, settings.StaleWarningAfterMinutes);
        await standardOutput.WriteAsync(text).ConfigureAwait(false);
        return 0;
    }
}
