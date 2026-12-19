using System.Net;
using System.Net.Mail;
using System.Net.Mime;

using GekkoSuite.Api.Configurations;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Sends email over SMTP with the built-in System.Net.Mail client (STARTTLS on 587 — what every common
/// provider offers), or writes it to a pickup folder in development. See EmailOptions for the modes.
/// </summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(EmailOptions options, ILogger<SmtpEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> SendAsync(string toAddress, string toName, string subject, string htmlBody, string textBody, IReadOnlyList<EmailAttachment>? attachments = null, string? fromAddress = null)
    {
        var isPickup = string.Equals(_options.Mode, "PickupDirectory", StringComparison.OrdinalIgnoreCase);
        var isSmtp = string.Equals(_options.Mode, "Smtp", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(_options.SmtpHost);

        if ((!isPickup && !isSmtp) || string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            _logger.LogWarning("Email not sent to {Recipient}: email sending isn't configured (Email:Mode, Email:FromAddress, Email:SmtpHost).", toAddress);
            return false;
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(string.IsNullOrWhiteSpace(fromAddress) ? _options.FromAddress : fromAddress, _options.FromName),
                Subject = subject,
                Body = textBody,
                IsBodyHtml = false,
            };
            message.To.Add(new MailAddress(toAddress, toName));
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, null, MediaTypeNames.Text.Html));

            // The MailMessage disposes these streams with itself.
            foreach (EmailAttachment attachment in attachments ?? [])
            {
                message.Attachments.Add(new Attachment(new MemoryStream(attachment.Content), attachment.FileName, attachment.ContentType));
            }

            using var client = isPickup ? PickupClient() : SmtpClient();
            await client.SendMailAsync(message);

            _logger.LogInformation("Email '{Subject}' sent to {Recipient} ({Mode}).", subject, toAddress, isPickup ? "pickup directory" : "SMTP");
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException or IOException)
        {
            _logger.LogError(ex, "Email '{Subject}' to {Recipient} failed.", subject, toAddress);
            return false;
        }
    }

    /// <summary>
    /// A client that writes .eml files to the pickup folder instead of sending.
    /// </summary>
    /// <returns>The client.</returns>
    private SmtpClient PickupClient()
    {
        var directory = Path.GetFullPath(_options.PickupDirectory);
        Directory.CreateDirectory(directory);

        return new SmtpClient
        {
            DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
            PickupDirectoryLocation = directory,
        };
    }

    /// <summary>
    /// A client for the configured SMTP server. The password comes from EMAIL_SMTP_PASSWORD when set.
    /// </summary>
    /// <returns>The client.</returns>
    private SmtpClient SmtpClient()
    {
        var password = Environment.GetEnvironmentVariable("EMAIL_SMTP_PASSWORD") ?? _options.SmtpPassword;

        var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
        {
            EnableSsl = _options.SmtpEnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000,
        };

        if (!string.IsNullOrEmpty(_options.SmtpUsername))
        {
            client.Credentials = new NetworkCredential(_options.SmtpUsername, password);
        }

        return client;
    }
}
