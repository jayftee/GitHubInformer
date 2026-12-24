namespace GitHubInformer.Core;

/// <summary>
/// The shared <c>Email</c> settings: the addresses the Digest is sent from.
/// </summary>
public sealed class EmailSettings
{
    /// <summary>Gets or sets the sender address of the Digest.</summary>
    public string Sender { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional Reply-To address of the Digest; empty for none.</summary>
    public string? ReplyTo { get; set; }
}
