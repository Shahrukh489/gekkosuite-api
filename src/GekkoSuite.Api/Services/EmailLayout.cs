using System.Net;
using System.Text;

namespace GekkoSuite.Api.Services;

/// <summary>
/// The one look every GekkoSuite email shares: a brand header, a white card with a heading,
/// paragraphs, an optional details table, note and button, and a footer. Built only from tables and inline styles,
/// which is what Gmail, Outlook and Apple Mail all render the same way; 560px wide, full width on a phone.
/// Every value is HTML-encoded here, so templates pass plain text and can't inject markup into an inbox.
/// </summary>
public static class EmailLayout
{
    // Brand green, dark enough for white button text to stay readable (about 5:1).
    private const string Accent = "#15803d";
    private const string Ink = "#18181b";
    private const string Muted = "#52525b";
    private const string Faint = "#71717a";
    private const string Line = "#e4e4e7";
    private const string Page = "#f4f4f5";
    private const string FontStack = "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    // Where the GekkoSuite icon is served from (the staff app, e.g. https://app.gekko-ai.com); empty = no image.
    private static string _assetBaseUrl = string.Empty;

    /// <summary>
    /// Sets where the brand icon is loaded from. Called once at startup with Email:StaffAppUrl.
    /// </summary>
    /// <param name="assetBaseUrl">The staff app's public base URL, or empty to show the brand as text only.</param>
    public static void Configure(string? assetBaseUrl)
    {
        _assetBaseUrl = (assetBaseUrl ?? string.Empty).TrimEnd('/');
    }

    /// <summary>
    /// An organization's uploaded logo, shown in the header instead of its name.
    /// </summary>
    /// <param name="Url">The logo's public address.</param>
    /// <param name="OnDark">It's the logo made for dark backgrounds (the org has no other), so it sits on a dark tile.</param>
    /// <param name="Width">Display width in pixels (scaled to fit 200 × 48, shape kept).</param>
    /// <param name="Height">Display height in pixels.</param>
    public record Logo(string Url, bool OnDark, int Width, int Height);

    /// <summary>
    /// One row of the details table, e.g. ("Total", "$53.04").
    /// </summary>
    /// <param name="Label">The left-hand label.</param>
    /// <param name="Value">The value.</param>
    /// <param name="Strong">Show the value bold (e.g. the total).</param>
    public record Detail(string Label, string Value, bool Strong = false);

    /// <summary>
    /// A call to action.
    /// </summary>
    /// <param name="Label">Button text.</param>
    /// <param name="Url">Where it goes.</param>
    /// <param name="ShowLinkBelow">Also print the URL under the button, for clients that strip buttons.</param>
    public record Button(string Label, string Url, bool ShowLinkBelow = false);

    /// <summary>
    /// Everything an email can contain; only Title and Paragraphs are required.
    /// </summary>
    public class Content
    {
        /// <summary>Shown in the inbox list after the subject, never in the email itself.</summary>
        public string Preheader { get; init; } = string.Empty;

        /// <summary>Who it's from, shown in the header: the supplier for dealer emails, GekkoSuite for account emails.</summary>
        public string BrandName { get; init; } = "GekkoSuite";

        /// <summary>Show the GekkoSuite icon beside the brand name (account emails). Ignored when Logo is set.</summary>
        public bool ShowGekkoIcon { get; init; }

        /// <summary>The organization's uploaded logo; when set it replaces the name and icon in the header.</summary>
        public Logo? Logo { get; init; }

        /// <summary>The recipient's name for "Hi …,"; empty skips the greeting.</summary>
        public string RecipientName { get; init; } = string.Empty;

        /// <summary>The heading.</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>The body, one entry per paragraph.</summary>
        public IReadOnlyList<string> Paragraphs { get; init; } = [];

        /// <summary>Key facts as a two-column table (order number, total, carrier…).</summary>
        public IReadOnlyList<Detail> Details { get; init; } = [];

        /// <summary>A highlighted box, e.g. a decline reason or staff's note.</summary>
        public string? Note { get; init; }

        /// <summary>The note box's label, e.g. "Reason".</summary>
        public string? NoteLabel { get; init; }

        /// <summary>Tone of the note box.</summary>
        public bool NoteIsWarning { get; init; }

        /// <summary>The main call to action.</summary>
        public Button? PrimaryButton { get; init; }

        /// <summary>A quieter second action, shown as a text link.</summary>
        public Button? SecondaryLink { get; init; }

        /// <summary>Small print under the card's content (link lifetime, why you got this).</summary>
        public string? Footnote { get; init; }

        /// <summary>The line under the card, e.g. "Sent by Acme Supply Co. through GekkoSuite".</summary>
        public string FooterLine { get; init; } = "Sent by GekkoSuite";
    }

    /// <summary>
    /// Renders the HTML body.
    /// </summary>
    /// <param name="content">What to show.</param>
    /// <returns>A complete HTML document.</returns>
    public static string Render(Content content)
    {
        var body = new StringBuilder();

        if (content.RecipientName.Length > 0)
        {
            body.Append($"""<p style="margin:0 0 8px;font-size:15px;color:{Muted};">Hi {E(content.RecipientName)},</p>""");
        }

        body.Append($"""<h1 style="margin:0 0 16px;font-size:22px;line-height:1.3;font-weight:700;color:{Ink};">{E(content.Title)}</h1>""");

        foreach (string paragraph in content.Paragraphs)
        {
            body.Append($"""<p style="margin:0 0 16px;font-size:15px;line-height:1.6;color:{Ink};">{E(paragraph)}</p>""");
        }

        if (content.Details.Count > 0)
        {
            body.Append(RenderDetails(content.Details));
        }

        if (!string.IsNullOrWhiteSpace(content.Note))
        {
            body.Append(RenderNote(content.NoteLabel, content.Note, content.NoteIsWarning));
        }

        if (content.PrimaryButton is not null)
        {
            body.Append(RenderButton(content.PrimaryButton));
        }

        if (content.SecondaryLink is not null)
        {
            body.Append($"""<p style="margin:0 0 16px;font-size:14px;line-height:1.5;"><a href="{E(content.SecondaryLink.Url)}" style="color:{Accent};font-weight:600;text-decoration:none;">{E(content.SecondaryLink.Label)} &rarr;</a></p>""");
        }

        if (!string.IsNullOrWhiteSpace(content.Footnote))
        {
            body.Append($"""<p style="margin:24px 0 0;padding-top:16px;border-top:1px solid {Line};font-size:12px;line-height:1.6;color:{Faint};">{E(content.Footnote)}</p>""");
        }

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="color-scheme" content="light">
            <meta name="supported-color-schemes" content="light">
            <title>{E(content.Title)}</title>
            </head>
            <body style="margin:0;padding:0;background:{Page};-webkit-text-size-adjust:100%;">
            <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;">{E(content.Preheader)}&#8203;&#160;&#8203;&#160;&#8203;&#160;&#8203;&#160;</div>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background:{Page};">
              <tr><td align="center" style="padding:32px 12px;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:560px;font-family:{FontStack};">
                  <tr><td style="padding:0 4px 16px;">{RenderBrand(content.BrandName, content.ShowGekkoIcon, content.Logo)}</td></tr>
                  <tr><td style="background:#ffffff;border:1px solid {Line};border-radius:12px;padding:32px 28px;">
                    {body}
                  </td></tr>
                  <tr><td style="padding:20px 4px 0;font-size:12px;line-height:1.6;color:{Faint};text-align:center;">{E(content.FooterLine)}</td></tr>
                </table>
              </td></tr>
            </table>
            </body>
            </html>
            """;
    }

    /// <summary>
    /// The header: the GekkoSuite icon (when wanted and its address is known) and the brand name.
    /// </summary>
    /// <param name="brandName">Who it's from.</param>
    /// <param name="showIcon">Whether to show the GekkoSuite icon.</param>
    /// <param name="logo">The organization's logo, if it uploaded one.</param>
    /// <returns>The header HTML.</returns>
    private static string RenderBrand(string brandName, bool showIcon, Logo? logo)
    {
        // Exact width and height, not CSS max-sizes: Outlook ignores those and would show the logo at full size. The
        // name is the alt text, so a mail app that blocks images still says who it's from.
        if (logo is not null)
        {
            var image = $"""<img src="{E(logo.Url)}" alt="{E(brandName)}" width="{logo.Width}" height="{logo.Height}" style="display:block;border:0;width:{logo.Width}px;height:{logo.Height}px;max-width:100%;font-size:17px;font-weight:700;color:{Ink};">""";
            return logo.OnDark
                ? $"""<table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr><td bgcolor="{Ink}" style="background:{Ink};border-radius:8px;padding:8px 12px;">{image}</td></tr></table>"""
                : image;
        }

        var icon = showIcon && _assetBaseUrl.Length > 0
            ? $"""<td style="padding-right:10px;vertical-align:middle;"><img src="{E(_assetBaseUrl)}/gekko-icon.png" width="28" height="28" alt="" style="display:block;border:0;border-radius:6px;"></td>"""
            : string.Empty;

        return $"""<table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr>{icon}<td style="vertical-align:middle;font-size:17px;font-weight:700;color:{Ink};letter-spacing:-0.2px;">{E(brandName)}</td></tr></table>""";
    }

    /// <summary>
    /// The details table: labels on the left, values on the right, thin rules between rows.
    /// </summary>
    /// <param name="details">The rows.</param>
    /// <returns>The table HTML.</returns>
    private static string RenderDetails(IReadOnlyList<Detail> details)
    {
        var rows = new StringBuilder();
        for (int i = 0; i < details.Count; i++)
        {
            var border = i == details.Count - 1 ? string.Empty : $"border-bottom:1px solid {Line};";
            var weight = details[i].Strong ? "700" : "600";
            rows.Append($"""<tr><td style="padding:10px 14px;{border}font-size:13px;color:{Muted};white-space:nowrap;">{E(details[i].Label)}</td><td align="right" style="padding:10px 14px;{border}font-size:14px;font-weight:{weight};color:{Ink};word-break:break-word;">{E(details[i].Value)}</td></tr>""");
        }

        return $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:4px 0 20px;background:#fafafa;border:1px solid {Line};border-radius:8px;border-collapse:separate;">{rows}</table>""";
    }

    /// <summary>
    /// A highlighted note box with a coloured left edge.
    /// </summary>
    /// <param name="label">Bold label before the text, if any.</param>
    /// <param name="note">The text.</param>
    /// <param name="isWarning">Amber instead of green.</param>
    /// <returns>The box HTML.</returns>
    private static string RenderNote(string? label, string note, bool isWarning)
    {
        var edge = isWarning ? "#d97706" : Accent;
        var fill = isWarning ? "#fffbeb" : "#f0fdf4";
        var prefix = string.IsNullOrWhiteSpace(label) ? string.Empty : $"<strong>{E(label)}:</strong> ";

        return $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:4px 0 20px;"><tr><td style="background:{fill};border-left:4px solid {edge};border-radius:6px;padding:12px 14px;font-size:14px;line-height:1.6;color:{Ink};">{prefix}{E(note)}</td></tr></table>""";
    }

    /// <summary>
    /// A button built from a table cell, so Outlook keeps its colour and padding.
    /// </summary>
    /// <param name="button">The action.</param>
    /// <returns>The button HTML.</returns>
    private static string RenderButton(Button button)
    {
        var html = $"""<table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0 20px;"><tr><td bgcolor="{Accent}" style="border-radius:8px;"><a href="{E(button.Url)}" style="display:inline-block;padding:13px 24px;font-size:15px;font-weight:700;color:#ffffff;text-decoration:none;border-radius:8px;">{E(button.Label)}</a></td></tr></table>""";

        if (button.ShowLinkBelow)
        {
            html += $"""<p style="margin:0 0 4px;font-size:12px;color:{Faint};">Button not working? Paste this into your browser:</p><p style="margin:0 0 16px;font-size:12px;line-height:1.5;word-break:break-all;"><a href="{E(button.Url)}" style="color:{Accent};">{E(button.Url)}</a></p>""";
        }

        return html;
    }

    /// <summary>
    /// HTML-encodes a value.
    /// </summary>
    /// <param name="value">Plain text.</param>
    /// <returns>Safe HTML text.</returns>
    private static string E(string value)
    {
        return WebUtility.HtmlEncode(value);
    }
}
