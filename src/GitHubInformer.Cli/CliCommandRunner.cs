namespace GitHubInformer.Cli;

/// <summary>
/// Picks the registered <see cref="ICliCommand"/> whose words start the command line and runs it.
/// </summary>
public sealed class CliCommandRunner
{
    /// <summary>The exit code for an unknown command or invalid options.</summary>
    public const int UsageExitCode = 2;

    private readonly IReadOnlyList<ICliCommand> _commands;

    /// <summary>Initializes a new instance of the <see cref="CliCommandRunner"/> class.</summary>
    /// <param name="commands">Every registered command.</param>
    public CliCommandRunner(IEnumerable<ICliCommand> commands)
    {
        _commands = [.. commands];
    }

    /// <summary>Runs the command named by <paramref name="args"/>, or writes usage when none matches.</summary>
    /// <param name="args">The process arguments.</param>
    /// <param name="standardOutput">Standard output.</param>
    /// <param name="standardError">Standard error.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The process exit code.</returns>
    public Task<int> RunAsync(IReadOnlyList<string> args, TextWriter standardOutput, TextWriter standardError, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(standardError);

        // Longest match first, so "digest send" wins over a shorter "digest" if both exist.
        var match = _commands
            .Select(c => (Command: c, Words: c.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .Where(c => c.Words.Length <= args.Count
                && c.Words.Select((w, i) => string.Equals(w, args[i], StringComparison.OrdinalIgnoreCase)).All(equal => equal))
            .OrderByDescending(c => c.Words.Length)
            .FirstOrDefault();

        if (match.Command is null)
        {
            WriteUsage(standardError);
            return Task.FromResult(UsageExitCode);
        }

        return match.Command.RunAsync([.. args.Skip(match.Words.Length)], standardOutput, standardError, cancellationToken);
    }

    /// <summary>Writes the usage of every command.</summary>
    /// <param name="writer">Where to write.</param>
    public void WriteUsage(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteLine($"Usage: {AppDomain.CurrentDomain.FriendlyName} <command>");
        foreach (var command in _commands)
        {
            writer.WriteLine($"  {command.Usage}");
        }
    }
}
