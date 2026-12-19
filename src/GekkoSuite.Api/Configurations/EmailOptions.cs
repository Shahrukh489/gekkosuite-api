namespace GekkoSuite.Api.Configurations;

/// <summary>
/// Outgoing email settings (the "Email" config section). Mode decides where mail goes:
///   - Smtp: a real SMTP server (Google Workspace, Microsoft 365, SendGrid, Mailgun, SES, Postmark...).
///   - PickupDirectory: written as .eml files to a folder instead of sent — local development, so no real
///     inbox is ever reached; open the files with any mail client.
///   - Disabled (or Smtp with no host): nothing is sent; callers fall back to handing the link over by hand.
/// The SMTP password is read from the EMAIL_SMTP_PASSWORD environment variable when set, so it never has to
/// sit in a settings file.
/// </summary>
public class EmailOptions
{
    /// <summary>Smtp, PickupDirectory or Disabled.</summary>
    public string Mode { get; set; } = "Disabled";

    /// <summary>The From address, e.g. no-reply@yourcompany.com — must be one your SMTP provider lets you send as.</summary>
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>
    /// The From address for onboarding emails from GekkoSuite itself (a new client's owner invite), e.g.
    /// no-reply@yourcompany.com. Empty = FromAddress. Must also be one your SMTP provider lets you send as.
    /// </summary>
    public string OnboardingFromAddress { get; set; } = string.Empty;

    /// <summary>The From display name.</summary>
    public string FromName { get; set; } = "GekkoSuite";

    /// <summary>Folder for PickupDirectory mode (relative paths are from the API's working directory).</summary>
    public string PickupDirectory { get; set; } = "mail-outbox";

    /// <summary>SMTP server host.</summary>
    public string SmtpHost { get; set; } = string.Empty;

    /// <summary>SMTP port — 587 for STARTTLS (the usual choice).</summary>
    public int SmtpPort { get; set; } = 587;

    /// <summary>Upgrade the connection with STARTTLS. Leave on for any real provider.</summary>
    public bool SmtpEnableSsl { get; set; } = true;

    /// <summary>SMTP username (often the API-key name, e.g. "apikey" for SendGrid).</summary>
    public string SmtpUsername { get; set; } = string.Empty;

    /// <summary>SMTP password or API key. Prefer the EMAIL_SMTP_PASSWORD environment variable.</summary>
    public string SmtpPassword { get; set; } = string.Empty;

    /// <summary>The staff app's public base URL, used to build set-password links (e.g. https://app.yourcompany.com).</summary>
    public string StaffAppUrl { get; set; } = string.Empty;

    /// <summary>The dealer portal's public base URL, used to build dealer set-password links.</summary>
    public string DealerPortalUrl { get; set; } = string.Empty;

    /// <summary>
    /// The API's own public base URL (e.g. https://api.yourcompany.com), so emails can show an organization's uploaded
    /// logo from /branding/{id}/logo. Empty = emails show the organization's name instead.
    /// </summary>
    public string ApiPublicUrl { get; set; } = string.Empty;
}
