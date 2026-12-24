namespace GitHubInformer.Core.Tests;

public sealed class PrAuthorSettingsTests
{
    [Theory]
    [InlineData("dependabot[bot]", true, PrGroup.Dependabot)]
    [InlineData("evergreen-for-dependabot[bot]", true, PrGroup.Dependabot)]
    [InlineData("security-vulnerability-review[bot]", true, PrGroup.AiGarage)]
    [InlineData("Security-Vulnerability-Review[bot]", true, PrGroup.AiGarage)]
    [InlineData("repo-governance-scanner[bot]", true, PrGroup.OtherAutomation)]
    [InlineData("Copilot", true, PrGroup.OtherAutomation)]
    [InlineData("a-person", false, PrGroup.Human)]
    [InlineData(null, false, PrGroup.Human)]
    public void Classify_WithNothingConfigured_UsesTheObservedLoginsThenBotThenHuman(string? login, bool isBot, PrGroup expected) =>
        Assert.Equal(expected, new PrAuthorSettings().Classify(login, isBot));

    [Fact]
    public void Classify_ConfiguredLogins_ReplaceTheDefaults()
    {
        var settings = new PrAuthorSettings();
        settings.AiGarage.Add("ai-garage-v2[bot]");

        Assert.Equal(PrGroup.AiGarage, settings.Classify("ai-garage-v2[bot]", isBot: true));
        Assert.Equal(PrGroup.OtherAutomation, settings.Classify("security-vulnerability-review[bot]", isBot: true));
        Assert.Equal(PrGroup.Dependabot, settings.Classify("dependabot[bot]", isBot: true));
    }

    [Fact]
    public void Classify_AConfiguredLoginThatIsNotABot_StillGoesToItsGroup() =>
        Assert.Equal(PrGroup.Dependabot, new PrAuthorSettings().Classify("dependabot[bot]", isBot: false));
}
