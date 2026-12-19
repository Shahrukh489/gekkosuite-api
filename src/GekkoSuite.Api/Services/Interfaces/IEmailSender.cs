namespace GekkoSuite.Api.Services;

public interface IEmailSender
{
    /// <summary>
    /// Sends one email (HTML with a plain-text alternative). Never throws for delivery problems — they are
    /// logged and reported as false, so the caller can fall back (e.g. show the link to staff instead).
    /// </summary>
    /// <param name="toAddress">Recipient email.</param>
    /// <param name="toName">Recipient display name.</param>
    /// <param name="subject">Subject line.</param>
    /// <param name="htmlBody">HTML body.</param>
    /// <param name="textBody">Plain-text body.</param>
    /// <param name="attachments">Files to attach (e.g. an invoice PDF); none by default.</param>
    /// <param name="fromAddress">Send from this address instead of Email:FromAddress; null or empty for the usual one.</param>
    /// <returns>True if the message was handed to the mail server (or written, in PickupDirectory mode).</returns>
    Task<bool> SendAsync(string toAddress, string toName, string subject, string htmlBody, string textBody, IReadOnlyList<EmailAttachment>? attachments = null, string? fromAddress = null);
}

/// <summary>A file attached to an email.</summary>
/// <param name="FileName">The name the recipient sees.</param>
/// <param name="ContentType">Its MIME type, e.g. application/pdf.</param>
/// <param name="Content">The bytes.</param>
public record EmailAttachment(string FileName, string ContentType, byte[] Content);
