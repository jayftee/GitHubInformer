using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace GitHubInformer.Collector.Tests;

/// <summary>
/// A logging provider that keeps every entry in memory, so tests can wait for and inspect what was logged.
/// </summary>
internal sealed class LogCapture : ILoggerProvider
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    /// <summary>Gets the entries logged so far, oldest first.</summary>
    public IReadOnlyList<LogEntry> Entries => [.. _entries];

    /// <summary>Gets the messages logged so far at the given level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The messages, oldest first.</returns>
    public IReadOnlyList<string> MessagesAt(LogLevel level) => [.. _entries.Where(e => e.Level == level).Select(e => e.Message)];

    /// <summary>Waits until the given number of entries match, or fails the test after 10 seconds.</summary>
    /// <param name="match">Which entries count.</param>
    /// <param name="count">How many matching entries to wait for.</param>
    /// <returns>A task that completes when enough entries match.</returns>
    public Task WaitForAsync(Func<LogEntry, bool> match, int count = 1) =>
        Eventually.TrueAsync(() => _entries.Count(match) >= count, $"{count} matching log entries");

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    /// <summary>One captured log entry.</summary>
    /// <param name="Category">The logger category.</param>
    /// <param name="Level">The level.</param>
    /// <param name="Message">The formatted message.</param>
    /// <param name="Exception">The exception logged with it, if any.</param>
    internal sealed record LogEntry(string Category, LogLevel Level, string Message, Exception? Exception);

    private sealed class Logger(LogCapture capture, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            capture._entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception), exception));
    }
}
