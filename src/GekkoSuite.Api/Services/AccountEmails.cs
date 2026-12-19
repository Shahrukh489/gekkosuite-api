namespace GekkoSuite.Api.Services;

/// <summary>
/// The text of account emails, laid out by EmailLayout (which HTML-encodes every value, so a name like
/// "&lt;script&gt;" can't inject markup into someone's inbox). Staff emails come from GekkoSuite; dealer emails
/// carry the supplier's name, since that's who the dealer knows.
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
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static Message StaffInvite(string recipientName, string organizationName, string link, int expiresInHours, EmailLayout.Logo? logo = null)
    {
        var subject = $"You've been invited to {organizationName} on GekkoSuite";
        var intro = $"{organizationName} has created a GekkoSuite account for you. Choose a password to start using it.";

        return Build(subject, recipientName, $"Join {organizationName} on GekkoSuite", intro, "Set your password", link, expiresInHours, "GekkoSuite", true, $"Sent by GekkoSuite on behalf of {organizationName}", logo);
    }

    /// <summary>
    /// GekkoSuite's welcome to the owner of a newly onboarded organization, sent from the platform console.
    /// Always GekkoSuite-branded: it's GekkoSuite, not the organization, that's writing to them.
    /// </summary>
    /// <param name="recipientName">The owner's first name or full name.</param>
    /// <param name="organizationName">The organization that was set up for them.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <returns>The email.</returns>
    public static Message OrganizationWelcome(string recipientName, string organizationName, string link, int expiresInHours)
    {
        var subject = $"Welcome to GekkoSuite: {organizationName} is ready";
        var intro = $"We've set up {organizationName} on GekkoSuite, with you as its administrator. Choose a password to sign in and get started.";

        return Build(subject, recipientName, "Welcome to GekkoSuite", intro, "Set your password", link, expiresInHours, "GekkoSuite", true, "Sent by GekkoSuite", null);
    }

    /// <summary>
    /// Invitation to a business's dealer portal (also sent when staff reset a dealer's password).
    /// </summary>
    /// <param name="recipientName">The dealer contact's name.</param>
    /// <param name="organizationName">The supplier whose portal it is.</param>
    /// <param name="businessName">The dealer business the contact buys for.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static Message DealerInvite(string recipientName, string organizationName, string businessName, string link, int expiresInHours, EmailLayout.Logo? logo = null)
    {
        var subject = $"Your {organizationName} dealer portal login";
        var intro = $"{organizationName} has given you access to its dealer portal to order for {businessName}. Choose a password to sign in.";

        return Build(subject, recipientName, "Your dealer portal is ready", intro, "Set your password", link, expiresInHours, organizationName, false, $"Sent by {organizationName} through GekkoSuite", logo);
    }

    /// <summary>
    /// A staff member's own "Forgot password?" request.
    /// </summary>
    /// <param name="recipientName">The person's first name or full name.</param>
    /// <param name="organizationName">The business the account belongs to.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static Message StaffPasswordReset(string recipientName, string organizationName, string link, int expiresInHours, EmailLayout.Logo? logo = null)
    {
        var subject = "Reset your GekkoSuite password";
        var intro = $"Someone asked to reset the password for your {organizationName} account on GekkoSuite. If it was you, choose a new password.";

        return Build(subject, recipientName, "Reset your password", intro, "Choose a new password", link, expiresInHours, "GekkoSuite", true, $"Sent by GekkoSuite on behalf of {organizationName}", logo);
    }

    /// <summary>
    /// A dealer contact's own "Forgot password?" request.
    /// </summary>
    /// <param name="recipientName">The dealer contact's name.</param>
    /// <param name="organizationName">The supplier whose portal it is.</param>
    /// <param name="businessName">The dealer business the contact buys for.</param>
    /// <param name="link">The one-time set-password link.</param>
    /// <param name="expiresInHours">How long the link works.</param>
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static Message DealerPasswordReset(string recipientName, string organizationName, string businessName, string link, int expiresInHours, EmailLayout.Logo? logo = null)
    {
        var subject = $"Reset your {organizationName} dealer portal password";
        var intro = $"Someone asked to reset the password you use to order from {organizationName} for {businessName}. If it was you, choose a new password.";

        return Build(subject, recipientName, "Reset your password", intro, "Choose a new password", link, expiresInHours, organizationName, false, $"Sent by {organizationName} through GekkoSuite", logo);
    }

    /// <summary>
    /// Lays out a short, single-button account email in both HTML and text.
    /// </summary>
    /// <param name="subject">Subject line.</param>
    /// <param name="recipientName">Greeting name.</param>
    /// <param name="title">The heading.</param>
    /// <param name="intro">The one-paragraph explanation.</param>
    /// <param name="buttonLabel">The call-to-action text.</param>
    /// <param name="link">The call-to-action URL.</param>
    /// <param name="expiresInHours">Link lifetime, for the footnote.</param>
    /// <param name="brandName">Who it's from, shown in the header.</param>
    /// <param name="showGekkoIcon">Show the GekkoSuite icon in the header.</param>
    /// <param name="footerLine">The line under the card.</param>
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    private static Message Build(string subject, string recipientName, string title, string intro, string buttonLabel, string link, int expiresInHours, string brandName, bool showGekkoIcon, string footerLine, EmailLayout.Logo? logo)
    {
        var lifetime = expiresInHours == 1 ? "1 hour" : $"{expiresInHours} hours";
        var footnote = $"This link works once and expires in {lifetime}. If you weren't expecting this email, you can ignore it. Nothing changes until the link is used.";

        var text = $"""
            Hi {recipientName},

            {intro}

            {buttonLabel}: {link}

            {footnote}

            {footerLine}
            """;

        var html = EmailLayout.Render(new EmailLayout.Content
        {
            Preheader = $"{buttonLabel}. The link expires in {lifetime}.",
            BrandName = brandName,
            ShowGekkoIcon = showGekkoIcon,
            Logo = logo,
            RecipientName = recipientName,
            Title = title,
            Paragraphs = [intro],
            PrimaryButton = new EmailLayout.Button(buttonLabel, link, ShowLinkBelow: true),
            Footnote = footnote,
            FooterLine = footerLine,
        });

        return new Message(subject, html, text);
    }
}
