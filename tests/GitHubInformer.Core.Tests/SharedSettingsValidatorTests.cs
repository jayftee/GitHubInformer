using GitHubInformer.Core;

namespace GitHubInformer.Core.Tests;

public sealed class SharedSettingsValidatorTests
{
    private readonly SharedSettingsValidator _validator = new();

    [Fact]
    public void Validate_ValidSettings_Succeeds()
    {
        var result = _validator.Validate(null, ValidSettings());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("OrgRootName")]
    [InlineData("http://github.com/OrgRootName")]
    [InlineData("https://gitlab.com/OrgRootName")]
    [InlineData("https://github.com/")]
    [InlineData("https://github.com/OrgRootName/repo13")]
    public void Validate_OrganizationUrlNotAGitHubOrganization_Fails(string? organization)
    {
        var settings = ValidSettings();
        settings.GitHub.OrganizationUrl = organization is null ? null : new Uri(organization, UriKind.RelativeOrAbsolute);

        AssertSingleFailure(settings, "GitHub:OrganizationUrl");
    }

    [Fact]
    public void Validate_OrganizationUrlHostInAnyCase_Succeeds()
    {
        var settings = ValidSettings();
        settings.GitHub.OrganizationUrl = new Uri("https://GitHub.com/OrgRootName/");

        Assert.True(_validator.Validate(null, settings).Succeeded);
    }

    [Fact]
    public void Validate_NoWatchedRepos_Fails()
    {
        var settings = ValidSettings();
        settings.GitHub.WatchedRepos.Clear();

        AssertSingleFailure(settings, "GitHub:WatchedRepos must list at least one");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankWatchedRepo_Fails(string name)
    {
        var settings = ValidSettings();
        settings.GitHub.WatchedRepos.Add(name);

        AssertSingleFailure(settings, "GitHub:WatchedRepos must not contain blank names");
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Validate_HarvestIntervalMinutes_MustBeAtLeastFive(int minutes, bool valid)
    {
        var settings = ValidSettings();
        settings.HarvestIntervalMinutes = minutes;

        AssertValidOrSingleFailure(settings, valid, "HarvestIntervalMinutes must be at least 5; it is 4.");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Validate_StaleWarningAfterMinutes_MustBeAtLeastOne(int minutes, bool valid)
    {
        var settings = ValidSettings();
        settings.StaleWarningAfterMinutes = minutes;

        AssertValidOrSingleFailure(settings, valid, "StaleWarningAfterMinutes must be at least 1.");
    }

    [Theory]
    [InlineData(30, false)]
    [InlineData(31, true)]
    public void Validate_HistoryRetentionDays_MustBeAtLeast31(int days, bool valid)
    {
        var settings = ValidSettings();
        settings.HistoryRetentionDays = days;

        AssertValidOrSingleFailure(settings, valid, "HistoryRetentionDays must be at least 31; it is 30.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Validate_MissingDatabasePath_Fails(string path)
    {
        var settings = ValidSettings();
        settings.DatabasePath = path;

        AssertSingleFailure(settings, "DatabasePath must name the SQLite database file.");
    }

    [Fact]
    public void Validate_PrAuthorLoginInBothGroups_Fails()
    {
        var settings = ValidSettings();
        settings.GitHub.PrAuthors.Dependabot.Add("dependabot[bot]");
        settings.GitHub.PrAuthors.AiGarage.Add("Dependabot[bot]");

        AssertSingleFailure(settings, "GitHub:PrAuthors lists dependabot[bot] under both Dependabot and AiGarage");
    }

    [Fact]
    public void Validate_BlankPrAuthorLogin_Fails()
    {
        var settings = ValidSettings();
        settings.GitHub.PrAuthors.AiGarage.Add(" ");

        AssertSingleFailure(settings, "GitHub:PrAuthors must not contain blank logins.");
    }

    [Fact]
    public void Validate_SeveralInvalidFields_ReportsEachOne()
    {
        var settings = new SharedSettings { HarvestIntervalMinutes = 1, StaleWarningAfterMinutes = 0, HistoryRetentionDays = 0 };

        var result = _validator.Validate(null, settings);

        Assert.True(result.Failed);
        Assert.Equal(6, result.Failures!.Count());
    }

    [Fact]
    public void Validate_NullSettings_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.Validate(null, null!));
    }

    private static SharedSettings ValidSettings()
    {
        var settings = new SharedSettings
        {
            HarvestIntervalMinutes = 5,
            StaleWarningAfterMinutes = 15,
            HistoryRetentionDays = 31,
            DatabasePath = "githubinformer.db",
        };
        settings.GitHub.OrganizationUrl = new Uri("https://github.com/OrgRootName");
        settings.GitHub.WatchedRepos.Add("repo13");
        return settings;
    }

    private void AssertSingleFailure(SharedSettings settings, string expectedStart)
    {
        var result = _validator.Validate(null, settings);

        Assert.True(result.Failed);
        Assert.StartsWith(expectedStart, Assert.Single(result.Failures!), StringComparison.Ordinal);
    }

    private void AssertValidOrSingleFailure(SharedSettings settings, bool valid, string expectedFailure)
    {
        if (valid)
        {
            Assert.True(_validator.Validate(null, settings).Succeeded);
        }
        else
        {
            AssertSingleFailure(settings, expectedFailure);
        }
    }
}
