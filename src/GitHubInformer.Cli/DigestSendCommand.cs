using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Cli;

/// <summary>
/// <c>digest send [--period &lt;value&gt;] [--open]</c>: composes one Digest for every Watched Repo from the database, carrying the exports the options ask for, and sends it, even when every count is zero.
/// </summary>
public sealed partial class DigestSendCommand : ICliCommand
{
    private readonly DigestComposer _composer;
    private readonly IDigestMailer _mailer;
    private readonly IOptions<DigestSettings> _digest;
    private readonly IOptions<SmtpSettings> _smtp;
    private readonly ILogger<DigestSendCommand> _logger;

    /// <summary>Initializes a new instance of the <see cref="DigestSendCommand"/> class.</summary>
    /// <param name="composer">Composes the Digest.</param>
    /// <param name="mailer">Delivers it.</param>
    /// <param name="digest">The Digest settings, validated when the command runs.</param>
    /// <param name="smtp">The SMTP settings, validated when the command runs.</param>
    /// <param name="logger">The logger.</param>
    public DigestSendCommand(
        DigestComposer composer,
        IDigestMailer mailer,
        IOptions<DigestSettings> digest,
        IOptions<SmtpSettings> smtp,
        ILogger<DigestSendCommand> logger)
    {
        _composer = composer;
        _mailer = mailer;
        _digest = digest;
        _smtp = smtp;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "digest send";

    /// <inheritdoc />
    public string Usage => $"{DigestRequest.Syntax}   Email the Activity Export for the period and/or the Open Items Export to the configured recipients.";

    /// <inheritdoc />
    public async Task<int> RunAsync(IReadOnlyList<string> options, TextWriter standardOutput, TextWriter standardError, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        if (!DigestRequest.TryParse(options, out var request, out var usageError))
        {
            await standardError.WriteLineAsync($"{usageError} Usage: {DigestRequest.Syntax}").ConfigureAwait(false);
            return CliCommandRunner.UsageExitCode;
        }

        var failures = SettingsFailures();
        if (failures.Count > 0)
        {
            foreach (var failure in failures)
            {
                await standardError.WriteLineAsync(failure).ConfigureAwait(false);
            }

            return 1;
        }

        int recipientCount;
        try
        {
            using var message = await _composer.ComposeAsync(request, cancellationToken).ConfigureAwait(false);
            await _mailer.SendAsync(message, cancellationToken).ConfigureAwait(false);
            recipientCount = message.To.Count;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The command boundary: whatever stopped the Digest (relay, TLS, database), the operator gets one line and
            // an exit code Task Scheduler reports, and the log file gets the full error.
            LogNotSent(ex);
            await standardError.WriteLineAsync($"Digest not sent: {FirstLine(ex.Message)} Details are in the Cli log.").ConfigureAwait(false);
            return 1;
        }

        LogSent(recipientCount);
        await standardOutput.WriteLineAsync($"Digest sent to {recipientCount} recipient(s).").ConfigureAwait(false);
        return 0;
    }

    private static string FirstLine(string text)
    {
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return string.IsNullOrEmpty(line) ? "unknown error." : line;
    }

    private static void Validate<TOptions>(IOptions<TOptions> options, List<string> failures)
        where TOptions : class
    {
        try
        {
            _ = options.Value;
        }
        catch (OptionsValidationException ex)
        {
            failures.AddRange(ex.Failures);
        }
    }

    // The Digest and SMTP settings are checked here rather than at start-up, so other commands run without them.
    private List<string> SettingsFailures()
    {
        var failures = new List<string>();
        Validate(_digest, failures);
        Validate(_smtp, failures);
        return failures;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Digest sent to {RecipientCount} recipient(s).")]
    private partial void LogSent(int recipientCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Digest not sent.")]
    private partial void LogNotSent(Exception exception);
}
