namespace GekkoSuite.Api.Services;

/// <summary>
/// The text of order emails to dealers, laid out by EmailLayout (which HTML-encodes every value). They carry the
/// supplier's name in the header, since that's who the dealer buys from.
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
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static AccountEmails.Message DealerInvoice(string recipientName, string sellerName, string invoiceNumber, string total, string termsLabel, EmailLayout.Logo? logo = null)
    {
        var subject = $"Invoice {invoiceNumber} from {sellerName}";
        var intro = $"Thanks for your order. Your invoice {invoiceNumber} for {total} is attached as a PDF.";
        var terms = string.IsNullOrEmpty(termsLabel) ? "It has been billed to your account." : $"It has been billed to your account ({termsLabel}).";
        var footnote = "You can also download it any time from the Orders page of the dealer portal.";
        var footerLine = $"Sent by {sellerName} through GekkoSuite";

        var text = $"""
            Hi {recipientName},

            {intro} {terms}

            {footnote}

            {sellerName}
            """;

        var details = new List<EmailLayout.Detail> { new("Invoice", invoiceNumber), new("Total", total, Strong: true) };
        details.Add(new EmailLayout.Detail("Payment", string.IsNullOrEmpty(termsLabel) ? "Billed to your account" : termsLabel));

        var html = EmailLayout.Render(new EmailLayout.Content
        {
            Preheader = $"{total} billed to your account. The PDF is attached.",
            BrandName = sellerName,
            Logo = logo,
            RecipientName = recipientName,
            Title = $"Invoice {invoiceNumber}",
            Paragraphs = ["Thanks for your order. Your invoice is attached as a PDF and has been billed to your account."],
            Details = details,
            Footnote = footnote,
            FooterLine = footerLine,
        });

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
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static AccountEmails.Message DealerOrderDeclined(string recipientName, string sellerName, string orderNumber, string reason, EmailLayout.Logo? logo = null)
    {
        var subject = $"Order {orderNumber} was not approved by {sellerName}";
        var intro = $"Your order {orderNumber} needed approval because it was over your account's credit limit, and {sellerName} has declined it. Nothing has been billed.";
        var footnote = "Reply to your contact at the supplier if you have questions, or place a new order once your account allows it.";

        var text = $"""
            Hi {recipientName},

            {intro}

            Reason: {reason}

            {footnote}

            {sellerName}
            """;

        var html = EmailLayout.Render(new EmailLayout.Content
        {
            Preheader = $"Nothing has been billed. Reason: {reason}",
            BrandName = sellerName,
            Logo = logo,
            RecipientName = recipientName,
            Title = $"Order {orderNumber} wasn't approved",
            Paragraphs = [intro],
            Note = reason,
            NoteLabel = "Reason",
            NoteIsWarning = true,
            Footnote = footnote,
            FooterLine = $"Sent by {sellerName} through GekkoSuite",
        });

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
    /// <param name="logo">The organization's uploaded logo for the header, or null for its name.</param>
    /// <returns>The email.</returns>
    public static AccountEmails.Message DealerOrderShipped(string recipientName, string sellerName, string orderNumber, string carrierLabel, string? trackingNumber, string? trackingUrl, string shippedOn, string? note, string portalOrderUrl, EmailLayout.Logo? logo = null)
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

        var details = new List<EmailLayout.Detail> { new("Order", orderNumber), new("Shipped", shippedOn), new("Carrier", carrierLabel) };
        if (trackingNumber is not null)
        {
            details.Add(new EmailLayout.Detail("Tracking number", trackingNumber, Strong: true));
        }

        var html = EmailLayout.Render(new EmailLayout.Content
        {
            Preheader = trackingNumber is null ? $"Shipped {shippedOn} by {carrierLabel}." : $"{carrierLabel} tracking number {trackingNumber}.",
            BrandName = sellerName,
            Logo = logo,
            RecipientName = recipientName,
            Title = "Your order is on its way",
            Paragraphs = [$"{sellerName} shipped your order {orderNumber} on {shippedOn}."],
            Details = details,
            Note = note,
            NoteLabel = "Note from " + sellerName,
            PrimaryButton = trackingUrl is null ? null : new EmailLayout.Button($"Track with {carrierLabel}", trackingUrl),
            SecondaryLink = portalOrderUrl.Length == 0 ? null : new EmailLayout.Button($"View order {orderNumber} in your dealer portal", portalOrderUrl),
            Footnote = footnote,
            FooterLine = $"Sent by {sellerName} through GekkoSuite",
        });

        return new AccountEmails.Message(subject, html, text);
    }
}
