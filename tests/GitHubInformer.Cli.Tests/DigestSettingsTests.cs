using GitHubInformer.Core;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Cli.Tests;

/// <summary>
/// <c>digest send</c> validates its Digest and SMTP settings before composing, so a bad address or port fails with a clear reason.
/// </summary>
public sealed class DigestSettingsTests
{
    private readonly SharedSettings _shared = new()
    {
        DashboardBaseUrl = new Uri("https://informer.example.com/"),
        Email = { Sender = "github-informer@example.com" },
    };

    [Fact]
    public void CompleteSettings_AreValid()
    {
        Assert.True(ValidateDigest(new DigestSettings { Recipients = { "team@example.com" } }).Succeeded);
        Assert.True(ValidateSmtp(new SmtpSettings()).Succeeded);
    }

    [Fact]
    public void NoRecipients_Fails() =>
        AssertFails(ValidateDigest(new DigestSettings()), "Digest:Recipients");

    [Fact]
    public void MalformedRecipient_Fails() =>
        AssertFails(ValidateDigest(new DigestSettings { Recipients = { "not an address" } }), "not an address");

    [Fact]
    public void MissingSenderAndDashboardBaseUrl_Fail()
    {
        _shared.Email.Sender = string.Empty;
        _shared.DashboardBaseUrl = null;

        var result = ValidateDigest(new DigestSettings { Recipients = { "team@example.com" } });

        AssertFails(result, "Email:Sender");
        AssertFails(result, "DashboardBaseUrl");
    }

    [Fact]
    public void RelativeDashboardBaseUrlOrMalformedReplyTo_Fail()
    {
        _shared.DashboardBaseUrl = new Uri("informer", UriKind.Relative);
        _shared.Email.ReplyTo = "nobody";

        var result = ValidateDigest(new DigestSettings { Recipients = { "team@example.com" } });

        AssertFails(result, "DashboardBaseUrl");
        AssertFails(result, "Email:ReplyTo");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public void SmtpPortOutOfRange_Fails(int port) =>
        AssertFails(ValidateSmtp(new SmtpSettings { Port = port }), "Smtp:Port");

    [Fact]
    public void SmtpUserNameWithoutPassword_Fails() =>
        AssertFails(ValidateSmtp(new SmtpSettings { UserName = "svc-githubinformer" }), "Smtp:Password");

    [Fact]
    public void NoSmtpHost_FailsUnlessMailGoesToAPickupDirectory()
    {
        AssertFails(ValidateSmtp(new SmtpSettings { Host = " " }), "Smtp:Host");
        Assert.True(ValidateSmtp(new SmtpSettings { Host = string.Empty, PickupDirectory = "digests" }).Succeeded);
    }

    [Fact]
    public void SmtpSecurity_DefaultsToPlainConnection()
    {
        var settings = new SmtpSettings();

        Assert.Equal("None", settings.Security);
        Assert.Equal(MailKit.Security.SecureSocketOptions.None, settings.SecureSocketOptions);
    }

    [Theory]
    [InlineData("None", MailKit.Security.SecureSocketOptions.None)]
    [InlineData("StartTlsWhenAvailable", MailKit.Security.SecureSocketOptions.StartTlsWhenAvailable)]
    [InlineData("starttls", MailKit.Security.SecureSocketOptions.StartTls)]
    [InlineData("SslOnConnect", MailKit.Security.SecureSocketOptions.SslOnConnect)]
    public void SmtpSecurity_KnownValuesAreValidAndMapToMailKit(string value, MailKit.Security.SecureSocketOptions expected)
    {
        var settings = new SmtpSettings { Security = value };

        Assert.True(ValidateSmtp(settings).Succeeded);
        Assert.Equal(expected, settings.SecureSocketOptions);
    }

    [Theory]
    [InlineData("Tls")]
    [InlineData("Auto")]
    [InlineData("")]
    [InlineData("1")]
    public void SmtpSecurity_UnknownValue_FailsNamingTheAllowedValues(string value) =>
        AssertFails(ValidateSmtp(new SmtpSettings { Security = value }), "Smtp:Security must be one of None, StartTlsWhenAvailable, StartTls, SslOnConnect");

    private static ValidateOptionsResult ValidateSmtp(SmtpSettings settings) =>
        new SmtpSettingsValidator().Validate(Options.DefaultName, settings);

    private static void AssertFails(ValidateOptionsResult result, string expectedInMessage)
    {
        Assert.True(result.Failed);
        Assert.Contains(expectedInMessage, result.FailureMessage, StringComparison.Ordinal);
    }

    private ValidateOptionsResult ValidateDigest(DigestSettings settings) =>
        new DigestSettingsValidator(Options.Create(_shared)).Validate(Options.DefaultName, settings);
}
