using MimeKit;

namespace GitHubInformer.Cli.Tests;

/// <summary>
/// Keeps a copy of every message, as it would go over the wire, instead of sending it: no test ever sends mail.
/// </summary>
internal sealed class CapturingDigestMailer : IDigestMailer, IDisposable
{
    public List<MimeMessage> Sent { get; } = [];

    public async Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        using var wire = new MemoryStream();
        await message.WriteToAsync(wire, cancellationToken);
        wire.Position = 0;
        Sent.Add(await MimeMessage.LoadAsync(wire, cancellationToken));
    }

    public void Dispose()
    {
        foreach (var message in Sent)
        {
            message.Dispose();
        }
    }
}
