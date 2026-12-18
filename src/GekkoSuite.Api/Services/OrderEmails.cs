using System.Net;

namespace GekkoSuite.Api.Services;

/// <summary>
/// The text of order emails. As in AccountEmails, every database value is HTML-encoded in the HTML body.
/// </summary>
public static class OrderEmails
{
    /// <summary>
    /// The note sent with a dealer order's invoice PDF attached.
    /// </summary>
    /// <param name="recipientName">The contact who placed the order.</param>
    /// <param name="sellerName">The supplier (organization).</param>
    /// <param name="invoiceNumber">The invoice (order) number.</param>
    /// <param name="total">The invoice total, formatted.</param>
    /// <param name="termsLabel">Payment terms, e.g. "Net 30"; empty if none.</param>
    /// <returns>The email.</returns>
    public static AccountEmails.Message DealerInvoice(string recipientName, string sellerName, string invoiceNumber, string total, string termsLabel)
    {
        var subject = $"Invoice {invoiceNumber} from {sellerName}";
        var intro = $"Thanks for your order. Your invoice {invoiceNumber} for {total} is attached as a PDF.";
        var terms = string.IsNullOrEmpty(termsLabel) ? "It has been billed to your account." : $"It has been billed to your account ({termsLabel}).";
        var footnote = "You can also download it any time from the Orders page of the dealer portal.";

        var text = $"""
            Hi {recipientName},

            {intro} {terms}

            {footnote}

            {sellerName}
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
                  <p style="margin:0 0 16px;font-size:15px;line-height:1.5;">{e(intro)} {e(terms)}</p>
                  <p style="margin:0 0 24px;font-size:13px;color:#52525b;line-height:1.5;">{e(footnote)}</p>
                  <p style="margin:0;font-size:13px;color:#71717a;">{e(sellerName)}</p>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        return new AccountEmails.Message(subject, html, text);
    }

    /// <summary>
    /// Tells a dealer that an order which was over its credit limit was declined, and why. The held stock has
    /// gone back; nothing was billed.
    /// </summary>
    /// <param name="recipientName">The contact who placed the order.</param>
    /// <param name="sellerName">The supplier.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="reason">Staff's reason.</param>
    /// <returns>The email.</returns>
    public static AccountEmails.Message DealerOrderDeclined(string recipientName, string sellerName, string orderNumber, string reason)
    {
        var subject = $"Order {orderNumber} was not approved by {sellerName}";
        var intro = $"Your order {orderNumber} needed approval because it was over your account's credit limit, and {sellerName} has declined it. Nothing has been billed.";
        var because = $"Reason: {reason}";
        var footnote = "Reply to your contact at the supplier if you have questions, or place a new order once your account allows it.";

        var text = $"""
            Hi {recipientName},

            {intro}

            {because}

            {footnote}

            {sellerName}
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
                  <p style="margin:0 0 16px;font-size:15px;line-height:1.5;">{e(intro)}</p>
                  <p style="margin:0 0 16px;font-size:15px;line-height:1.5;"><strong>{e(because)}</strong></p>
                  <p style="margin:0 0 24px;font-size:13px;color:#52525b;line-height:1.5;">{e(footnote)}</p>
                  <p style="margin:0;font-size:13px;color:#71717a;">{e(sellerName)}</p>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        return new AccountEmails.Message(subject, html, text);
    }

    /// <summary>
    /// Tells a dealer that (part of) an order is on its way: carrier, tracking number with a link to the carrier's
    /// tracking page, and a link to the order in the portal, where the shipment's photos are.
    /// </summary>
    /// <param name="recipientName">The contact who placed the order.</param>
    /// <param name="sellerName">The supplier.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="carrierLabel">e.g. "UPS".</param>
    /// <param name="trackingNumber">The tracking number, if any.</param>
    /// <param name="trackingUrl">The carrier's tracking page for it, if any.</param>
    /// <param name="shippedOn">The day it went out, formatted.</param>
    /// <param name="note">Staff's note for the dealer, if any.</param>
    /// <param name="portalOrderUrl">The order in the dealer portal; empty if the portal address isn't configured.</param>
    /// <returns>The email.</returns>
    public static AccountEmails.Message DealerOrderShipped(string recipientName, string sellerName, string orderNumber, string carrierLabel, string? trackingNumber, string? trackingUrl, string shippedOn, string? note, string portalOrderUrl)
    {
        var subject = $"Order {orderNumber} from {sellerName} has shipped";
        var intro = $"Good news: {sellerName} shipped your order {orderNumber} on {shippedOn}.";
        var via = trackingNumber is null ? $"Shipped by: {carrierLabel}" : $"{carrierLabel} tracking number: {trackingNumber}";
        var footnote = portalOrderUrl.Length > 0 ? "Photos of the shipment, and every shipment of this order, are on the order in your dealer portal." : "Reply to your contact at the supplier if you have questions.";

        var textLines = new List<string> { $"Hi {recipientName},", string.Empty, intro, string.Empty, via };
        if (trackingUrl is not null)
        {
            textLines.Add($"Track it: {trackingUrl}");
        }

        if (note is not null)
        {
            textLines.AddRange([string.Empty, $"Note: {note}"]);
        }

        textLines.AddRange([string.Empty, footnote]);
        if (portalOrderUrl.Length > 0)
        {
            textLines.Add(portalOrderUrl);
        }

        textLines.AddRange([string.Empty, sellerName]);
        var text = string.Join("\n", textLines);

        string e(string value)
        {
            return WebUtility.HtmlEncode(value);
        }

        var trackButton = trackingUrl is null ? string.Empty : $"""<p style="margin:0 0 20px;"><a href="{e(trackingUrl)}" style="display:inline-block;background:#18181b;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:6px;font-size:15px;font-weight:bold;">Track with {e(carrierLabel)}</a></p>""";
        var noteHtml = note is null ? string.Empty : $"""<p style="margin:0 0 16px;font-size:14px;line-height:1.5;color:#3f3f46;"><strong>Note:</strong> {e(note)}</p>""";
        var portalLink = portalOrderUrl.Length == 0 ? string.Empty : $"""<p style="margin:0 0 24px;font-size:13px;color:#52525b;line-height:1.5;">{e(footnote)} <a href="{e(portalOrderUrl)}" style="color:#18181b;">View order {e(orderNumber)}</a></p>""";

        var html = $"""
            <!DOCTYPE html>
            <html>
            <body style="margin:0;padding:24px;background:#f4f4f5;font-family:Arial,Helvetica,sans-serif;color:#18181b;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:520px;margin:0 auto;background:#ffffff;border-radius:8px;">
                <tr><td style="padding:32px;">
                  <p style="margin:0 0 16px;font-size:16px;">Hi {e(recipientName)},</p>
                  <p style="margin:0 0 16px;font-size:15px;line-height:1.5;">{e(intro)}</p>
                  <p style="margin:0 0 16px;font-size:15px;line-height:1.5;"><strong>{e(via)}</strong></p>
                  {trackButton}
                  {noteHtml}
                  {portalLink}
                  <p style="margin:0;font-size:13px;color:#71717a;">{e(sellerName)}</p>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        return new AccountEmails.Message(subject, html, text);
    }
}
