namespace GitHubInformer.Cli;

/// <summary>
/// One Cli command, such as <c>snapshot</c> or <c>digest send</c>. Register each one in DI; <see cref="CliCommandRunner"/> picks it by name.
/// </summary>
public interface ICliCommand
{
    /// <summary>Gets the command's words, space-separated, e.g. <c>snapshot</c> or <c>digest send</c>.</summary>
    string Name { get; }

    /// <summary>Gets the one-line usage shown in help, e.g. <c>snapshot [--json]</c>.</summary>
    string Usage { get; }

    /// <summary>Runs the command.</summary>
    /// <param name="options">The arguments after the command's words.</param>
    /// <param name="standardOutput">Where the command's result goes (standard output).</param>
    /// <param name="standardError">Where usage errors go (standard error).</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The process exit code: 0 on success.</returns>
    Task<int> RunAsync(IReadOnlyList<string> options, TextWriter standardOutput, TextWriter standardError, CancellationToken cancellationToken);
}
