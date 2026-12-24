using System.Globalization;

namespace GitHubInformer.Exports;

/// <summary>One cell of an exported sheet: a text, a whole number, a date, a link, or nothing.</summary>
public sealed class ExportValue
{
    private ExportValue(object? value, Uri? link = null, bool hasTime = false)
    {
        Value = value;
        Link = link;
        HasTime = hasTime;
    }

    /// <summary>Gets an empty cell.</summary>
    public static ExportValue Empty { get; } = new(null);

    /// <summary>Gets the cell's value: a <see cref="string"/>, an <see cref="int"/>, a <see cref="DateTime"/>, or <see langword="null"/> for an empty cell.</summary>
    public object? Value { get; }

    /// <summary>Gets the address the cell links to, or <see langword="null"/> when it is not a link.</summary>
    public Uri? Link { get; }

    /// <summary>Gets a value indicating whether a date cell also shows its time of day.</summary>
    public bool HasTime { get; }

    /// <summary>Gets a value indicating whether the cell holds a number, which a summary's totals row adds up.</summary>
    public bool IsNumber => Value is int;

    /// <summary>Makes a text cell.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The cell.</returns>
    public static ExportValue Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(text);
    }

    /// <summary>Makes a whole-number cell.</summary>
    /// <param name="number">The number.</param>
    /// <returns>The cell.</returns>
    public static ExportValue Number(int number) => new(number);

    /// <summary>Makes a date cell, shown as <c>yyyy-mm-dd</c>.</summary>
    /// <param name="date">The date, already in the time zone the reader expects.</param>
    /// <returns>The cell.</returns>
    public static ExportValue Date(DateTime date) => new(date.Date);

    /// <summary>Makes a date and time cell, shown as <c>yyyy-mm-dd hh:mm</c>.</summary>
    /// <param name="time">The time, already in the time zone the reader expects.</param>
    /// <returns>The cell.</returns>
    public static ExportValue Timestamp(DateTime time) => new(time, hasTime: true);

    /// <summary>Makes a text cell, or an empty cell for no text.</summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <returns>The cell.</returns>
    public static ExportValue TextOrEmpty(string? text) => text is null ? Empty : Text(text);

    /// <summary>Makes a clickable link cell that shows its address.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The cell.</returns>
    public static ExportValue LinkTo(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new(address.ToString(), address);
    }

    /// <inheritdoc />
    public override string ToString() => Convert.ToString(Value, CultureInfo.InvariantCulture) ?? string.Empty;
}
