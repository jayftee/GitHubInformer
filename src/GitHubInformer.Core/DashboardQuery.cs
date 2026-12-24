using System.Text;

namespace GitHubInformer.Core;

/// <summary>
/// The dashboard state a URL carries, so every internal link and Digest link keeps the current view.
/// Query string: <c>repos</c>, repeated per selected Watched Repo and absent for all; then the drill-down's
/// <c>family</c> (the <see cref="Signal.Key"/>), when set, and <c>level</c>, repeated per selected Level; the Activity page's
/// <c>period</c> (a Period Selector value), when set; <c>display=tv</c> for the wall-TV layout, absent otherwise.
/// </summary>
/// <param name="Repos">The repo filter.</param>
/// <param name="Tv">Whether the dashboard shows for a wall TV.</param>
public sealed record DashboardQuery(RepoFilter Repos, bool Tv = false)
{
    /// <summary>The query-string key of the repo filter.</summary>
    public const string ReposKey = "repos";

    /// <summary>The query-string key of the display mode.</summary>
    public const string DisplayKey = "display";

    /// <summary>The <see cref="DisplayKey"/> value that selects TV mode.</summary>
    public const string TvDisplay = "tv";

    /// <summary>The query-string key of the drill-down family.</summary>
    public const string FamilyKey = "family";

    /// <summary>The query-string key of the drill-down Levels, repeated per Level.</summary>
    public const string LevelKey = "level";

    /// <summary>The drill-down page's path relative to the app base.</summary>
    public const string DrillDownPath = "alerts";

    /// <summary>The query-string key of the Activity page's period, a Period Selector value.</summary>
    public const string PeriodKey = "period";

    /// <summary>The query-string key of the Activity feed's repo filter, a Watched Repo name.</summary>
    public const string FeedRepoKey = "feed-repo";

    /// <summary>The query-string key of the Activity feed's column filter, an <see cref="ActivityColumn.Key"/>.</summary>
    public const string FeedColumnKey = "feed-column";

    /// <summary>The Activity page's path relative to the app base.</summary>
    public const string ActivityPath = "activity";

    /// <summary>The Open Items Export's download path relative to the app base.</summary>
    public const string OpenExportPath = "export/open";

    /// <summary>The Activity Export's download path relative to the app base.</summary>
    public const string ActivityExportPath = "export/activity";

    // "./" rather than empty: an empty href resolves to the current page, not the app base.
    private const string OverviewPath = "./";

    // The app's default page: the breadcrumb's Home. It is the overview today, but Home links here rather than to the overview by name.
    private const string HomePath = "./";

    /// <summary>Gets the drill-down Signal, or <see langword="null"/> outside the drill-down.</summary>
    public Signal? Family { get; init; }

    /// <summary>Gets the Levels the drill-down's item list is narrowed to, in the Signal's Level order; empty for every Level.</summary>
    public IReadOnlyList<string> Levels { get; init; } = [];

    /// <summary>Gets the Activity page's period, or <see langword="null"/> for its default (Today) or outside the Activity page.</summary>
    public PeriodKind? ActivityPeriod { get; init; }

    /// <summary>Reads the dashboard state from a URL's query-string values; unknown repos, Signals and Levels are ignored.</summary>
    /// <param name="repos">The <see cref="ReposKey"/> values.</param>
    /// <param name="watchedRepos">The Watched Repos, in configuration order.</param>
    /// <param name="family">The <see cref="FamilyKey"/> value.</param>
    /// <param name="levels">The <see cref="LevelKey"/> values; kept only with a known Signal.</param>
    /// <param name="display">The <see cref="DisplayKey"/> value.</param>
    /// <param name="period">The <see cref="PeriodKey"/> value; an unknown one is ignored, so the Activity page falls back to Today.</param>
    /// <returns>The dashboard state.</returns>
    public static DashboardQuery Parse(
        IEnumerable<string>? repos,
        IEnumerable<WatchedRepo> watchedRepos,
        string? family,
        IEnumerable<string>? levels,
        string? display,
        string? period = null)
    {
        var signal = Signal.Find(family);
        return new(RepoFilter.Parse(repos, watchedRepos), IsTvDisplay(display))
        {
            Family = signal,
            Levels = signal?.FindLevels(levels ?? []) ?? [],
            ActivityPeriod = Period.TryParse(period, out var kind) ? kind : null,
        };
    }

    /// <summary>Tells whether a <see cref="DisplayKey"/> query-string value asks for TV mode.</summary>
    /// <param name="display">The value, or <see langword="null"/> when absent.</param>
    /// <returns><see langword="true"/> for <c>tv</c> (any case).</returns>
    public static bool IsTvDisplay(string? display) => string.Equals(display, TvDisplay, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets the query-string pairs, in URL order.</summary>
    /// <returns>Each key and value, unescaped.</returns>
    public IEnumerable<KeyValuePair<string, string>> ToQuery()
    {
        foreach (var repo in Repos.Selected)
        {
            yield return new(ReposKey, repo.Name);
        }

        if (Family is not null)
        {
            yield return new(FamilyKey, Family.Key);
        }

        foreach (var level in Levels)
        {
            yield return new(LevelKey, level);
        }

        if (ActivityPeriod is { } period)
        {
            yield return new(PeriodKey, Period.KeyOf(period));
        }

        if (Tv)
        {
            yield return new(DisplayKey, TvDisplay);
        }
    }

    /// <summary>Builds a link to a dashboard page that carries this state.</summary>
    /// <param name="path">The page path relative to the app base, e.g. <c>alerts</c>, or empty for the overview.</param>
    /// <returns>The path followed by the query string, if any.</returns>
    public string Href(string path) => Href(path, []);

    /// <summary>Builds a link to a Signal's drill-down page (<c>/alerts</c>) that keeps the rest of this state.</summary>
    /// <param name="family">The Signal to drill into.</param>
    /// <param name="level">The Level to narrow the item list to, or <see langword="null"/> for every Level.</param>
    /// <returns>The drill-down link, relative to the app base.</returns>
    public string DrillDownHref(Signal family, string? level = null) =>
        DrillDownHref(family, level is null ? Array.Empty<string>() : new[] { level });

    /// <summary>Builds a link to a Signal's drill-down page (<c>/alerts</c>) narrowed to several Levels, keeping the rest of this state.</summary>
    /// <param name="family">The Signal to drill into.</param>
    /// <param name="levels">The Levels to narrow the item list to; empty for every Level.</param>
    /// <returns>The drill-down link, relative to the app base.</returns>
    public string DrillDownHref(Signal family, IReadOnlyList<string> levels)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(levels);
        return (this with { Family = family, Levels = levels, ActivityPeriod = null }).Href(DrillDownPath);
    }

    /// <summary>Builds a link to the overview that keeps the rest of this state but drops the drill-down's Signal and Levels and the Activity page's state.</summary>
    /// <returns>The overview link, relative to the app base.</returns>
    public string OverviewHref() => WithoutPageState().Href(OverviewPath);

    /// <summary>Builds a link to the app's default page (the breadcrumb's Home) that keeps the repo filter and TV mode but drops page-specific state.</summary>
    /// <returns>The Home link, relative to the app base.</returns>
    public string HomeHref() => WithoutPageState().Href(HomePath);

    /// <summary>
    /// Builds a link to the Activity page (<c>/activity</c>) that keeps the repo filter, period and TV mode but drops the
    /// drill-down's Signal and Levels; optionally narrows its feed to a repo and a column, and then jumps to the feed.
    /// </summary>
    /// <param name="feedRepo">The Watched Repo name the feed is narrowed to, or <see langword="null"/>.</param>
    /// <param name="feedColumn">The <see cref="ActivityColumn.Key"/> the feed is narrowed to, or <see langword="null"/>.</param>
    /// <returns>The Activity link, relative to the app base.</returns>
    public string ActivityHref(string? feedRepo = null, string? feedColumn = null)
    {
        var feed = new[] { (Key: FeedRepoKey, Value: feedRepo), (Key: FeedColumnKey, Value: feedColumn) }
            .Where(p => p.Value is not null)
            .Select(p => new KeyValuePair<string, string>(p.Key, p.Value!))
            .ToList();
        var url = (this with { Family = null, Levels = [] }).Href(ActivityPath, feed);
        return feed.Count == 0 ? url : $"{url}#feed";
    }

    /// <summary>Builds the Open Items Export's download link (<c>/export/open</c>) for this repo filter; the drill-down and TV mode are dropped.</summary>
    /// <returns>The download link, relative to the app base.</returns>
    public string OpenExportHref() => new DashboardQuery(Repos).Href(OpenExportPath);

    /// <summary>Builds the Activity Export's download link (<c>/export/activity</c>) for this repo filter and period; TV mode is dropped.</summary>
    /// <returns>The download link, relative to the app base.</returns>
    public string ActivityExportHref() => new DashboardQuery(Repos) { ActivityPeriod = ActivityPeriod }.Href(ActivityExportPath);

    /// <summary>Builds a link to the same page with TV mode switched on or off, keeping the rest of this state.</summary>
    /// <param name="path">The current page path relative to the app base, e.g. <c>alerts</c>, or empty for the overview.</param>
    /// <returns>The link, relative to the app base.</returns>
    public string TvToggleHref(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return (this with { Tv = !Tv }).Href(path.Length == 0 ? OverviewPath : path);
    }

    // This state with the drill-down's Signal and Levels and the Activity page's state dropped.
    private DashboardQuery WithoutPageState() => this with { Family = null, Levels = [], ActivityPeriod = null };

    // The path, then this state's query string, then the extra pairs.
    private string Href(string path, IEnumerable<KeyValuePair<string, string>> extra)
    {
        ArgumentNullException.ThrowIfNull(path);
        var url = new StringBuilder(path);
        var separator = '?';
        foreach (var (key, value) in ToQuery().Concat(extra))
        {
            url.Append(separator).Append(Uri.EscapeDataString(key)).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        return url.ToString();
    }
}
