namespace GitHubInformer.Core;

/// <summary>
/// A trend: one total per calendar day, oldest first, from the Daily Counts.
/// </summary>
/// <param name="Days">The consecutive calendar days, oldest first.</param>
/// <param name="Values">The total of each day, or <see langword="null"/> for a day with no successful Harvest.</param>
public sealed record DailySeries(IReadOnlyList<DateOnly> Days, IReadOnlyList<int?> Values);
