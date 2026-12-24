namespace GitHubInformer.Core;

/// <summary>
/// Who opened an Open PR, as the dashboard groups it: Dependabot, the AI Garage, other automation, or a human.
/// The names are the Open PR family's Levels, in display order.
/// </summary>
public enum PrGroup
{
    /// <summary>Opened by Dependabot (or the bot that turns Dependabot on).</summary>
    Dependabot,

    /// <summary>Opened by the AI Garage's remediation bot.</summary>
    AiGarage,

    /// <summary>Opened by any other bot: the governance scanner, the Copilot coding agent, and so on.</summary>
    OtherAutomation,

    /// <summary>Opened by a person's account, with or without an assistant's help.</summary>
    Human,
}
