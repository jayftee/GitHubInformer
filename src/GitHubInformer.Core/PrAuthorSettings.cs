namespace GitHubInformer.Core;

/// <summary>
/// The <c>GitHub:PrAuthors</c> shared settings: the bot logins that make an Open PR a Dependabot PR or an AI Garage PR.
/// An empty list falls back to the logins observed in the organization (2026-12-20).
/// </summary>
public sealed class PrAuthorSettings
{
    /// <summary>Gets the Dependabot logins used when <see cref="Dependabot"/> is empty.</summary>
    public static IReadOnlyList<string> DefaultDependabot { get; } = ["dependabot[bot]", "evergreen-for-dependabot[bot]"];

    /// <summary>Gets the AI Garage logins used when <see cref="AiGarage"/> is empty.</summary>
    public static IReadOnlyList<string> DefaultAiGarage { get; } = ["security-vulnerability-review[bot]"];

    // Not pre-filled with the defaults: configuration binding appends to a list that already has items.

    /// <summary>Gets the logins whose PRs count as Dependabot.</summary>
    public IList<string> Dependabot { get; } = new List<string>();

    /// <summary>Gets the logins whose PRs count as AI Garage.</summary>
    public IList<string> AiGarage { get; } = new List<string>();

    /// <summary>Gets the Dependabot logins in effect: <see cref="Dependabot"/>, or <see cref="DefaultDependabot"/> when it is empty.</summary>
    public IReadOnlyList<string> EffectiveDependabot => Dependabot.Count > 0 ? [.. Dependabot] : DefaultDependabot;

    /// <summary>Gets the AI Garage logins in effect: <see cref="AiGarage"/>, or <see cref="DefaultAiGarage"/> when it is empty.</summary>
    public IReadOnlyList<string> EffectiveAiGarage => AiGarage.Count > 0 ? [.. AiGarage] : DefaultAiGarage;

    /// <summary>Checks the logins: none blank, and none in both groups.</summary>
    /// <returns>One message per problem; empty when the settings are valid.</returns>
    public IEnumerable<string> ValidationFailures()
    {
        if (Dependabot.Concat(AiGarage).Any(string.IsNullOrWhiteSpace))
        {
            yield return "GitHub:PrAuthors must not contain blank logins.";
        }

        var inBoth = EffectiveDependabot.Intersect(EffectiveAiGarage, StringComparer.OrdinalIgnoreCase).ToList();
        if (inBoth.Count > 0)
        {
            yield return $"GitHub:PrAuthors lists {string.Join(", ", inBoth)} under both Dependabot and AiGarage; a login belongs to one group.";
        }
    }

    /// <summary>Groups an Open PR by its author: the configured logins first, then any other bot, else a human.</summary>
    /// <param name="login">The author's login, or <see langword="null"/> when unknown.</param>
    /// <param name="isBot">Whether GitHub reports the author as a bot (<c>user.type</c> = <c>Bot</c>).</param>
    /// <returns>The PR group.</returns>
    public PrGroup Classify(string? login, bool isBot)
    {
        if (login is not null && EffectiveDependabot.Contains(login, StringComparer.OrdinalIgnoreCase))
        {
            return PrGroup.Dependabot;
        }

        if (login is not null && EffectiveAiGarage.Contains(login, StringComparer.OrdinalIgnoreCase))
        {
            return PrGroup.AiGarage;
        }

        return isBot ? PrGroup.OtherAutomation : PrGroup.Human;
    }
}
