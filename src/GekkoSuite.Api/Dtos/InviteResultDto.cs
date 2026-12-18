namespace GekkoSuite.Api.Dtos;

/// <summary>
/// The outcome of sending a set-password link, returned to the staff member who triggered it.
/// </summary>
public class InviteResultDto
{
    /// <summary>Whether the email was handed to the mail server.</summary>
    public bool EmailSent { get; set; }

    /// <summary>The address it was sent (or meant to be sent) to.</summary>
    public string SentTo { get; set; } = string.Empty;

    /// <summary>When the link stops working.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>
    /// The one-time link itself — only when the email could NOT be sent, so staff can pass it on by hand.
    /// Null whenever the email went out: then the recipient's inbox is the only place it exists.
    /// </summary>
    public string? SetupLink { get; set; }
}
