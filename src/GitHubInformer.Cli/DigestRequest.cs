using GitHubInformer.Core;

namespace GitHubInformer.Cli;

/// <summary>
/// What one <c>digest send</c> attaches, read from its options: <c>--period &lt;value&gt;</c> for the Activity Export of a
/// Period Selector value, <c>--open</c> for the Open Items Export, or both.
/// </summary>
/// <param name="Period">The period of the Activity Export, or <see langword="null"/> for none.</param>
/// <param name="Open">Whether the Open Items Export is attached.</param>
public sealed record DigestRequest(PeriodKind? Period, bool Open)
{
    /// <summary>The option that attaches the Activity Export.</summary>
    public const string PeriodOption = "--period";

    /// <summary>The option that attaches the Open Items Export.</summary>
    public const string OpenOption = "--open";

    /// <summary>Gets the command's syntax, listing the Period Selector values.</summary>
    public static string Syntax { get; } =
        $"digest send [{PeriodOption} {string.Join('|', Core.Period.Choices.Select(Core.Period.KeyOf))}] [{OpenOption}]";

    /// <summary>Reads the options of <c>digest send</c>.</summary>
    /// <param name="options">The arguments after <c>digest send</c>.</param>
    /// <param name="request">What to attach, when the options are valid.</param>
    /// <param name="error">Why the options are invalid, when they are.</param>
    /// <returns><see langword="true"/> when the options choose at least one export, each once, with a known period.</returns>
    public static bool TryParse(IReadOnlyList<string> options, out DigestRequest request, out string error)
    {
        ArgumentNullException.ThrowIfNull(options);
        request = new DigestRequest(null, false);
        error = string.Empty;
        PeriodKind? period = null;
        var open = false;
        for (var i = 0; i < options.Count; i++)
        {
            var option = options[i];
            if (string.Equals(option, PeriodOption, StringComparison.OrdinalIgnoreCase))
            {
                var value = i + 1 < options.Count ? options[++i] : null;
                if (period is not null)
                {
                    error = $"{PeriodOption} is given twice.";
                    return false;
                }

                if (!Core.Period.TryParse(value, out var kind))
                {
                    error = value is null ? $"{PeriodOption} needs a value." : $"Unknown period '{value}'.";
                    return false;
                }

                period = kind;
            }
            else if (string.Equals(option, OpenOption, StringComparison.OrdinalIgnoreCase))
            {
                if (open)
                {
                    error = $"{OpenOption} is given twice.";
                    return false;
                }

                open = true;
            }
            else
            {
                error = $"Unknown option: {option}.";
                return false;
            }
        }

        if (period is null && !open)
        {
            error = $"Choose what to attach: {PeriodOption} <value>, {OpenOption}, or both.";
            return false;
        }

        request = new DigestRequest(period, open);
        return true;
    }
}
