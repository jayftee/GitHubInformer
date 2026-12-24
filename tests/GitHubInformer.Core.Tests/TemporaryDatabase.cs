using Microsoft.Data.Sqlite;

namespace GitHubInformer.Core.Tests;

/// <summary>
/// A SQLite database file path in a fresh temporary folder, deleted on dispose.
/// </summary>
internal sealed class TemporaryDatabase : IDisposable
{
    private readonly string _folder = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        "GitHubInformer.Tests",
        Guid.NewGuid().ToString("N"));

    /// <summary>Initializes a new instance of the <see cref="TemporaryDatabase"/> class.</summary>
    public TemporaryDatabase()
    {
        Directory.CreateDirectory(_folder);
    }

    /// <summary>Gets the database file path (the file itself is not created).</summary>
    public string Path => System.IO.Path.Combine(_folder, "githubinformer.db");

    /// <inheritdoc />
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
