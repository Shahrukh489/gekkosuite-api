using System.Net;

namespace GekkoSuite.Api.Services;

/// <summary>
/// The text of account emails. Every value from the database or a request is HTML-encoded in the HTML body,
/// so a name like "&lt;script&gt;" can't inject markup into someone's inbox.
/// </summary>
public static class AccountEmails
{
    /// <summary>
    /// A rendered email: subject plus HTML and plain-text bodies.
    /// </summary>
    /// <param name="Subject">Subject line.</param>
    /// <param name="Html">HTML body.</param>
    /// <param name="Text">Plain-text body.</param>
    public record Message(string Subject, string Html, string Text);

    /// <summary>
    /// Invitation for a new staff account (or an admin-sent "set a new password" link).
    /// </summary>
    /// <param name="recipientName">The person's first name or full name.</param>
    /// <param name="organizationName">The business that invited them.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <returns>The email.</returns>
    public static Message StaffInvite(string recipientName, string organizationName, string link, int expiresInHours)
    {
        var subject = $"You've been invited to {organizationName} on GekkoSuite";
        var intro = $"{organizationName} has created a GekkoSuite account for you. Choose a password to start using it.";

        return Build(subject, recipientName, intro, "Set your password", link, expiresInHours);
    }

    /// <summary>
    /// Invitation to a business's dealer portal (also sent when staff reset a dealer's password).
    /// </summary>
    /// <param name="recipientName">The dealer contact's name.</param>
    /// <param name="organizationName">The supplier whose portal it is.</param>
    /// <param name="businessName">The dealer business the contact buys for.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <returns>The email.</returns>
    public static Message DealerInvite(string recipientName, string organizationName, string businessName, string link, int expiresInHours)
    {
        var subject = $"Your {organizationName} dealer portal login";
        var intro = $"{organizationName} has given you access to its dealer portal to order for {businessName}. Choose a password to sign in.";

        return Build(subject, recipientName, intro, "Set your password", link, expiresInHours);
    }

    /// <summary>
    /// A staff member's own "Forgot password?" request.
    /// </summary>
    /// <param name="recipientName">The person's first name or full name.</param>
    /// <param name="organizationName">The business the account belongs to.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <returns>The email.</returns>
    public static Message StaffPasswordReset(string recipientName, string organizationName, string link, int expiresInHours)
    {
        var subject = "Reset your GekkoSuite password";
        var intro = $"Someone asked to reset the password for your {organizationName} account on GekkoSuite. If it was you, choose a new password.";

        return Build(subject, recipientName, intro, "Choose a new password", link, expiresInHours);
    }

    /// <summary>
    /// A dealer contact's own "Forgot password?" request.
    /// </summary>
    /// <param name="recipientName">The dealer contact's name.</param>
    /// <param name="organizationName">The supplier whose portal it is.</param>
    /// <param name="businessName">The dealer business the contact buys for.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <returns>The email.</returns>
    public static Message DealerPasswordReset(string recipientName, string organizationName, string businessName, string link, int expiresInHours)
    {
        var subject = $"Reset your {organizationName} dealer portal password";
        var intro = $"Someone asked to reset the password you use to order from {organizationName} for {businessName}. If it was you, choose a new password.";

        return Build(subject, recipientName, intro, "Choose a new password", link, expiresInHours);
    }

    /// <summary>
    /// Lays out a short, single-button email in both HTML and text.
    /// </summary>
    /// <param name="subject">Subject line.</param>
    /// <param name="recipientName">Greeting name.</param>
    /// <param name="intro">The one-paragraph explanation.</param>
    /// <param name="buttonLabel">The call-to-action text.</param>
    /// <param name="link">The call-to-action URL.</param>
    /// <param name="expiresInHours">Link lifetime, for the footnote.</param>
    /// <returns>The email.</returns>
    private static Message Build(string subject, string recipientName, string intro, string buttonLabel, string link, int expiresInHours)
    {
        var lifetime = expiresInHours == 1 ? "1 hour" : $"{expiresInHours} hours";
        var footnote = $"This link works once and expires in {lifetime}. If you weren't expecting this email, you can ignore it — no account changes until the link is used.";

        var text = $"""
            Hi {recipientName},

            {intro}

            {buttonLabel}: {link}

            {footnote}
            """;

        string e(string value)
        {
            return WebUtility.HtmlEncode(value);
        }

        var html = $"""
            <!DOCTYPE html>
            <html>
            <body style="margin:0;padding:24px;background:#f4f4f5;font-family:Arial,Helvetica,sans-serif;color:#18181b;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:520px;margin:0 auto;background:#ffffff;border-radius:8px;">
                <tr><td style="padding:32px;">
                  <p style="margin:0 0 16px;font-size:16px;">Hi {e(recipientName)},</p>
                  <p style="margin:0 0 24px;font-size:15px;line-height:1.5;">{e(intro)}</p>
                  <p style="margin:0 0 24px;">
                    <a href="{e(link)}" style="display:inline-block;background:#16a34a;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:bold;">{e(buttonLabel)}</a>
                  </p>
                  <p style="margin:0 0 8px;font-size:13px;color:#52525b;">Or paste this link into your browser:</p>
                  <p style="margin:0 0 24px;font-size:13px;word-break:break-all;"><a href="{e(link)}" style="color:#16a34a;">{e(link)}</a></p>
                  <p style="margin:0;font-size:12px;color:#71717a;line-height:1.5;">{e(footnote)}</p>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        return new Message(subject, html, text);
    }
}
