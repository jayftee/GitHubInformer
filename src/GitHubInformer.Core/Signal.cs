namespace GitHubInformer.Core;

/// <summary>
/// A Signal the dashboard drills down into: an Alert Family, or Open PRs. Each has a URL key, its Levels in
/// display order, and the items behind its counts. Its tally card counts every Level.
/// </summary>
public sealed class Signal
{
    private readonly Func<RepoSnapshot, IEnumerable<DrillDownItem>> _items;
    private readonly IReadOnlyDictionary<string, string> _levelLabels;

    private Signal(
        string key,
        string label,
        string countFamily,
        IReadOnlyList<string> levels,
        Func<RepoSnapshot, IEnumerable<DrillDownItem>> items,
        IReadOnlyDictionary<string, string>? levelLabels = null)
    {
        Key = key;
        Label = label;
        CountFamily = countFamily;
        Levels = levels;
        _items = items;
        _levelLabels = levelLabels ?? new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>Gets Dependabot: Dependabot Alerts by Severity, displayed as "Vulnerability".</summary>
    public static Signal Dependabot { get; } = new(
        "dependabot",
        "Vulnerability",
        Core.CountFamily.Dependabot,
        [.. Enum.GetNames<Severity>()],
        r => r.DependabotAlerts.Select(a => new DrillDownItem(a.Severity.ToString(), r.Repo, a.Number, a.Title, a.HtmlUrl, a.OpenedAt)));

    /// <summary>Gets Malware.</summary>
    public static Signal Malware { get; } = new(
        "malware",
        "Malware",
        Core.CountFamily.Malware,
        [CountLevel.All],
        r => r.MalwareAlerts.Select(a => new DrillDownItem(CountLevel.All, r.Repo, a.Number, a.Title, a.HtmlUrl, a.OpenedAt)));

    /// <summary>Gets Code Quality: the four Severities, then Error, Warning and Note.</summary>
    public static Signal CodeQuality { get; } = new(
        "code-quality",
        "Code Quality",
        Core.CountFamily.CodeQuality,
        [.. Enum.GetNames<CodeQualityLevel>()],
        r => r.CodeQualityAlerts.Select(a => new DrillDownItem(a.Level.ToString(), r.Repo, a.Number, a.Title, a.HtmlUrl, a.OpenedAt)));

    /// <summary>Gets Secrets: Secret Scanning Alerts.</summary>
    public static Signal Secrets { get; } = new(
        "secrets",
        "Secrets",
        Core.CountFamily.SecretScanning,
        [CountLevel.All],
        r => r.SecretScanningAlerts.Select(a => new DrillDownItem(CountLevel.All, r.Repo, a.Number, a.Title, a.HtmlUrl, a.OpenedAt)));

    /// <summary>Gets Open PRs: one Level per <see cref="PrGroup"/>.</summary>
    public static Signal OpenPrs { get; } = new(
        "open-prs",
        "Open PRs",
        Core.CountFamily.OpenPr,
        [.. Enum.GetNames<PrGroup>()],
        r => r.OpenPrs.Select(p => new DrillDownItem(p.Group.ToString(), r.Repo, p.Number, p.Title, p.HtmlUrl, p.OpenedAt)),
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [nameof(PrGroup.Dependabot)] = "Dependabot",
            [nameof(PrGroup.AiGarage)] = "AI Garage",
            [nameof(PrGroup.OtherAutomation)] = "Other automation",
            [nameof(PrGroup.Human)] = "Human",
        });

    /// <summary>Gets every Signal, in display order: the heatmap's, the tally cards' and the Digest's (act-today signals first).</summary>
    public static IReadOnlyList<Signal> All { get; } = [Malware, Secrets, Dependabot, CodeQuality, OpenPrs];

    /// <summary>Gets the URL key, e.g. <c>code-quality</c>; also the tile's CSS family key.</summary>
    public string Key { get; }

    /// <summary>Gets the display name, e.g. <c>Code Quality</c>.</summary>
    public string Label { get; }

    /// <summary>Gets the <see cref="Core.CountFamily"/> name its counts are stored under.</summary>
    public string CountFamily { get; }

    /// <summary>Gets the Levels in display order: Severities first; single-Level Signals have just <see cref="CountLevel.All"/>.</summary>
    public IReadOnlyList<string> Levels { get; }

    /// <summary>Gets the display name of the Signal whose counts are stored under a <see cref="Core.CountFamily"/> name.</summary>
    /// <param name="countFamily">The <see cref="Core.CountFamily"/> name.</param>
    /// <returns>The display name, e.g. <c>Vulnerability</c> for Dependabot; the name itself when no Signal uses it.</returns>
    public static string LabelOf(string countFamily) =>
        All.FirstOrDefault(s => s.CountFamily == countFamily)?.Label ?? countFamily;

    /// <summary>Finds a Signal by its URL key.</summary>
    /// <param name="key">The URL key, case-insensitive.</param>
    /// <returns>The Signal, or <see langword="null"/> when the key is missing or unknown.</returns>
    public static Signal? Find(string? key) =>
        All.FirstOrDefault(f => string.Equals(f.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets a Level's display name: <c>Open</c> for <see cref="CountLevel.All"/>, e.g. <c>AI Garage</c> for <c>AiGarage</c>, otherwise the Level itself.</summary>
    /// <param name="level">One of the Signal's Levels.</param>
    /// <returns>The display name.</returns>
    public string LevelLabel(string level) =>
        level == CountLevel.All ? "Open" : _levelLabels.GetValueOrDefault(level, level);

    /// <summary>Finds one of this Signal's Levels by name.</summary>
    /// <param name="level">The Level name, case-insensitive.</param>
    /// <returns>The Level as listed in <see cref="Levels"/>, or <see langword="null"/> when missing or unknown.</returns>
    public string? FindLevel(string? level) =>
        Levels.FirstOrDefault(l => string.Equals(l, level?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Tells whether a Daily Count is one of this Signal's, at any Level, e.g. to sum a tile's delta or sparkline.</summary>
    /// <param name="count">The Daily Count.</param>
    /// <returns><see langword="true"/> when the count is stored under this Signal's <see cref="CountFamily"/>.</returns>
    /// <remarks>Open PR Daily Counts from before PR groups (Level <see cref="CountLevel.All"/>) count too, so the PR total keeps its history.</remarks>
    public bool Includes(DailyCount count)
    {
        ArgumentNullException.ThrowIfNull(count);
        return count.Family == CountFamily;
    }

    /// <summary>Finds some of this Signal's Levels by name.</summary>
    /// <param name="levels">The Level names, case-insensitive; unknown ones are ignored.</param>
    /// <returns>The Levels found, once each, in <see cref="Levels"/> order.</returns>
    public IReadOnlyList<string> FindLevels(IEnumerable<string?> levels)
    {
        var found = levels.Select(FindLevel).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return [.. Levels.Where(found.Contains)];
    }

    /// <summary>Gets the items behind this Signal's counts in one repo's Snapshot.</summary>
    /// <param name="repo">The repo's Snapshot.</param>
    /// <returns>The items, unordered.</returns>
    public IEnumerable<DrillDownItem> ItemsOf(RepoSnapshot repo) => _items(repo);
}
