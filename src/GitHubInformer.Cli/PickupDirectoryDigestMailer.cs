using System.Globalization;
using MimeKit;

namespace GitHubInformer.Cli;

/// <summary>
/// Writes the Digest as an <c>.eml</c> file into a folder instead of sending it, for checking it locally in a mail client.
/// </summary>
public sealed class PickupDirectoryDigestMailer : IDigestMailer
{
    private readonly string _folder;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="PickupDirectoryDigestMailer"/> class.</summary>
    /// <param name="folder">The full path of the folder; created when missing.</param>
    /// <param name="clock">The clock naming the files.</param>
    public PickupDirectoryDigestMailer(string folder, TimeProvider clock)
    {
        _folder = folder;
        _clock = clock;
    }

    /// <summary>Gets the path of the last file written, if any.</summary>
    public string? LastPath { get; private set; }

    /// <inheritdoc />
    public async Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, $"digest-{_clock.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{Guid.NewGuid():N}.eml");
        await message.WriteToAsync(path, cancellationToken).ConfigureAwait(false);
        LastPath = path;
    }
}
