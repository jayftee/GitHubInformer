namespace GitHubInformer.Core;

/// <summary>
/// The Activity of a period, time slot by time slot (<see cref="Period.Slots"/>), for the Activity page's charts: one series per KPI tile.
/// </summary>
/// <param name="Slots">Each slot's start, in order, covering the period's whole calendar span.</param>
/// <param name="Labels">Each slot's axis label, e.g. <c>14:00</c> for an hour or <c>Dec 23</c> for a day.</param>
/// <param name="Series">
/// Per tile, by <see cref="ActivityTile.Key"/>: the count in each slot (Net change: the running total of New alerts minus the
/// alerts closed, since the period's start), or <see langword="null"/> for a slot still in the future.
/// </param>
public sealed record ActivityTimeline(IReadOnlyList<DateTimeOffset> Slots, IReadOnlyList<string> Labels, IReadOnlyDictionary<string, IReadOnlyList<int?>> Series);
