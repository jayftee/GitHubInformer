using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Core;

/// <summary>
/// One column of the <see cref="Heatmap"/>: a Signal at one of its Levels.
/// </summary>
public sealed class HeatmapColumn
{
    // The heading's first line and the key's prefix per multi-Level Signal; single-Level Signals use their label and key.
    private static readonly Dictionary<Signal, (string Heading, string KeyPrefix)> _multiLevel = new()
    {
        [Signal.Dependabot] = ("Vulnerability", "vuln"),
        [Signal.CodeQuality] = ("Code quality", "code-quality"),
        [Signal.OpenPrs] = ("Open PRs", "open-prs"),
    };

    // Level names that stay capitalized inside a sentence-case heading.
    private static readonly HashSet<string> _properNouns = new(StringComparer.Ordinal) { nameof(PrGroup.Dependabot), nameof(PrGroup.AiGarage) };

    // The columns whose colour deepens with the count; every other column shows one colour for any non-zero count.
    private static readonly HashSet<(Signal Signal, string Level)> _scaled =
    [
        (Signal.Dependabot, nameof(Severity.High)),
        (Signal.Dependabot, nameof(Severity.Medium)),
        (Signal.Dependabot, nameof(Severity.Low)),
        (Signal.CodeQuality, nameof(CodeQualityLevel.High)),
        (Signal.CodeQuality, nameof(CodeQualityLevel.Medium)),
        (Signal.CodeQuality, nameof(CodeQualityLevel.Low)),
        (Signal.CodeQuality, nameof(CodeQualityLevel.Error)),
    ];

    private HeatmapColumn(string key, string label, Signal family, IReadOnlyList<string> levels)
    {
        Key = key;
        Label = label;
        Family = family;
        Levels = levels;
        IsScaled = levels.All(l => _scaled.Contains((family, l)));
    }

    /// <summary>Gets every column, in display order: each Level of each Signal, in <see cref="Signal.All"/> and Level order.</summary>
    public static IReadOnlyList<HeatmapColumn> All { get; } = [.. Signal.All.SelectMany(s => s.Levels.Select(l => Create(s, l)))];

    /// <summary>Gets the column's key, e.g. <c>vuln-critical</c>; the page picks the column's colour by it.</summary>
    public string Key { get; }

    /// <summary>Gets the column heading; a <c>\n</c> marks where the heading breaks onto a second line.</summary>
    public string Label { get; }

    /// <summary>Gets the Signal the column counts and its cells drill into.</summary>
    public Signal Family { get; }

    /// <summary>Gets the Levels whose counts the column sums.</summary>
    public IReadOnlyList<string> Levels { get; }

    /// <summary>
    /// Gets a value indicating whether the column's colour deepens with the count, relative to the column's maximum
    /// (Vulnerability High, Medium, Low; Code Quality High, Medium, Low, Error). The other columns show one colour for any non-zero count.
    /// </summary>
    public bool IsScaled { get; }

    /// <summary>Gets the drill-down Levels its cells link to: the column's own Levels, or none (every Level) for a single-Level Signal.</summary>
    public IReadOnlyList<string> LinkLevels => Family.Levels.Count > 1 ? Levels : [];

    /// <summary>
    /// Builds the heading of a Signal at one Level, as the heatmap shows it: e.g. <c>Vulnerability\ncritical</c>, or the
    /// Signal's label for a single-Level Signal. Other tables reuse it so their headings read the same.
    /// </summary>
    /// <param name="signal">The Signal.</param>
    /// <param name="level">One of the Signal's Levels.</param>
    /// <returns>The heading; a <c>\n</c> marks where it breaks onto a second line.</returns>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lower case is the heading's display form, not a comparison key.")]
    public static string HeadingOf(Signal signal, string level)
    {
        ArgumentNullException.ThrowIfNull(signal);
        if (!_multiLevel.TryGetValue(signal, out var multi))
        {
            return signal.Label;
        }

        var levelLabel = signal.LevelLabel(level);
        return $"{multi.Heading}\n{(_properNouns.Contains(level) ? levelLabel : levelLabel.ToLowerInvariant())}";
    }

    /// <summary>Counts the column for one repo.</summary>
    /// <param name="repo">The repo's counts.</param>
    /// <returns>The count, or <see langword="null"/> when the Alert Family is Not enabled on the repo.</returns>
    internal int? CountOf(RepoCounts repo) =>
        repo.NotEnabledFamilies.Contains(Family.CountFamily, StringComparer.Ordinal)
            ? null
            : repo.Counts.Where(c => c.Family == Family.CountFamily && Levels.Contains(c.Level, StringComparer.Ordinal)).Sum(c => c.Count);

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lower case is the CSS key's form, not a comparison key.")]
    private static HeatmapColumn Create(Signal signal, string level) =>
        _multiLevel.TryGetValue(signal, out var multi)
            ? new($"{multi.KeyPrefix}-{level.ToLowerInvariant()}", HeadingOf(signal, level), signal, [level])
            : new(signal.Key, signal.Label, signal, [level]);
}
