using System.Text.Json;
using System.Text.Json.Serialization;
using GitHubInformer.Core;

namespace GitHubInformer.Cli;

/// <summary>
/// Formats Snapshot counts as indented JSON.
/// </summary>
public static class SnapshotJson
{
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Formats the counts.</summary>
    /// <param name="counts">The Snapshot counts.</param>
    /// <param name="staleWarningAfterMinutes">The stale threshold, reported alongside the stale flag.</param>
    /// <returns>The JSON document, ending with a new line.</returns>
    public static string Format(SnapshotCounts counts, int staleWarningAfterMinutes)
    {
        ArgumentNullException.ThrowIfNull(counts);
        var document = new
        {
            counts.LastHarvestedAt,
            counts.IsStale,
            StaleWarningAfterMinutes = staleWarningAfterMinutes,
            counts.Totals,
            counts.Coverage,
            Repos = counts.Repos.Select(r => new { Repo = r.Repo.Name, r.State, r.LastHarvestedAt, r.NotEnabledFamilies, r.Failure, r.Counts }),
        };
        return JsonSerializer.Serialize(document, _options) + Environment.NewLine;
    }
}
