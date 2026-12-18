using System.Globalization;

using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Lays an invoice out as a US Letter PDF (docs/invoices.md). The layout follows the supplier's own paper
/// invoice: seller block and invoice box at the top, Ship To / Bill To boxes, a details bar with the column
/// headings, the lines, then totals and the payment terms on the last page. Long orders run onto more pages;
/// every page repeats the header and says "Page x of y". Drawing goes through PdfBuilder (built-in Helvetica,
/// no embedded fonts).
/// </summary>
public static class InvoicePdfRenderer
{
    private const float PageWidth = 612f;
    private const float PageHeight = 792f;
    private const float Margin = 36f;
    private const float Right = PageWidth - Margin;
    private const float Shadow = 3f;

    private const float TableTop = 252f;
    private const float RowHeight = 13f;
    private const float TotalsHeight = 128f;
    private const float FooterHeight = 40f;

    private const int Left = -1;
    private const int Centre = 0;
    private const int RightAlign = 1;

    private static readonly CultureInfo Money = CultureInfo.GetCultureInfo("en-US");

    /// <summary>Renders the invoice.</summary>
    /// <param name="invoice">What to print.</param>
    /// <returns>The PDF bytes.</returns>
    public static byte[] Render(InvoiceDocumentDto invoice)
    {
        var pdf = new PdfBuilder(PageWidth, PageHeight);
        bool hasLogo = invoice.SellerLogo is not null && pdf.SetImage(invoice.SellerLogo);

        List<(int Start, int Count)> pages = Paginate(invoice.Lines.Count);
        for (int pageIndex = 0; pageIndex < pages.Count; pageIndex++)
        {
            pdf.AddPage();

            DrawHeader(pdf, invoice, hasLogo, pageIndex + 1, pages.Count);
            DrawLines(pdf, invoice.Lines, pages[pageIndex].Start, pages[pageIndex].Count);

            if (pageIndex == pages.Count - 1)
            {
                DrawTotals(pdf, invoice);
            }
            else
            {
                pdf.Text("Continued on next page", PageWidth / 2, PageHeight - Margin - 4, 8, Centre);
            }

            if (invoice.IsVoid)
            {
                pdf.StampText("VOID", PageWidth / 2, PageHeight / 2, 150, 30, 0.86f, 0.15f, 0.15f);
            }
        }

        return pdf.Build($"Invoice {invoice.InvoiceNumber}", invoice.SellerName);
    }

    /// <summary>
    /// Splits the lines into pages: full pages run to the footer, the last one must also leave room for the
    /// totals box. An order whose last page can't fit the totals gets one more page holding only them.
    /// </summary>
    /// <param name="lineCount">How many lines the invoice has.</param>
    /// <returns>Each page's first line and line count.</returns>
    private static List<(int Start, int Count)> Paginate(int lineCount)
    {
        int rowsPerPage = (int)((PageHeight - Margin - FooterHeight - TableTop) / RowHeight);
        int rowsOnLastPage = (int)((PageHeight - Margin - FooterHeight - TotalsHeight - TableTop) / RowHeight);

        var pages = new List<(int Start, int Count)>();
        int start = 0;
        while (lineCount - start > rowsOnLastPage)
        {
            int count = Math.Min(rowsPerPage, lineCount - start);
            pages.Add((start, count));
            start += count;
        }

        pages.Add((start, lineCount - start));
        return pages;
    }

    /// <summary>The seller block, the invoice box, Ship To / Bill To, and the details bar with column headings.</summary>
    /// <param name="pdf">The document.</param>
    /// <param name="invoice">The invoice.</param>
    /// <param name="hasLogo">Whether the seller's logo is loaded.</param>
    /// <param name="pageNumber">This page, from 1.</param>
    /// <param name="pageCount">Total pages.</param>
    private static void DrawHeader(PdfBuilder pdf, InvoiceDocumentDto invoice, bool hasLogo, int pageNumber, int pageCount)
    {
        // Seller: logo on the left (if any), name and address centred in the space before the invoice box.
        float sellerCentre = 220f;
        if (hasLogo)
        {
            (int width, int height) = pdf.ImageSize();
            float scale = Math.Min(110f / width, 52f / height);
            pdf.DrawImage(Margin, Margin, width * scale, height * scale);
            sellerCentre = 260f;
        }

        pdf.Text(invoice.SellerName, sellerCentre, Margin + 10, 12, Centre, bold: true);
        float y = Margin + 23;
        foreach (string line in invoice.SellerLines)
        {
            pdf.Text(line, sellerCentre, y, 9, Centre);
            y += 11;
        }

        // Invoice box, top right.
        ShadowBox(pdf, 432, Margin, Right - 432, 60);
        pdf.Text("Invoice #:", 440, Margin + 12, 9, bold: true);
        pdf.Text(Fit(invoice.InvoiceNumber, 70, 9, bold: true), Right - 5, Margin + 12, 9, RightAlign, bold: true);
        pdf.Line(432, Margin + 16, Right, Margin + 16);
        pdf.Text("Invoice Date:", 440, Margin + 28, 9);
        pdf.Text(invoice.InvoiceDate, Right - 5, Margin + 28, 9, RightAlign);
        pdf.Text("Due Date:", 440, Margin + 41, 9);
        pdf.Text(invoice.DueDate.Length > 0 ? invoice.DueDate : invoice.InvoiceDate, Right - 5, Margin + 41, 9, RightAlign);
        pdf.Text("Page:", 440, Margin + 54, 9);
        pdf.Text($"{pageNumber} of {pageCount}", Right - 5, Margin + 54, 9, RightAlign);

        // Ship To / Bill To: the same address until shipping addresses exist.
        DrawAddressBox(pdf, "Ship To:", invoice.BillToLines, 48, 118);
        DrawAddressBox(pdf, "Bill To:", invoice.BillToLines, 318, 118);

        // Details bar; its second row holds the column headings.
        ShadowBox(pdf, Margin, 216, Right - Margin, 32);
        pdf.Text(Fit($"Phone: {invoice.CustomerPhone}", 125, 9), 48, 228, 9);
        pdf.Text(Fit($"Placed by: {invoice.PlacedBy}", 135, 9), 178, 228, 9);
        // The dealer's own PO number, so its accounts team can match the bill to its order.
        pdf.Text(Fit(invoice.PurchaseOrderNumber.Length > 0 ? $"PO #: {invoice.PurchaseOrderNumber}" : string.Empty, 110, 9), 318, 228, 9);
        pdf.Text(Fit($"Terms: {invoice.TermsLabel}", 140, 9), 430, 228, 9);
        pdf.Line(Margin, 232, Right, 232);

        pdf.Text("Stock Code", 40, 244, 9, bold: true);
        pdf.Text("Description", 160, 244, 9, bold: true);
        pdf.Text("Quantity", 440, 244, 9, RightAlign, bold: true);
        pdf.Text("Price", 505, 244, 9, RightAlign, bold: true);
        pdf.Text("Extended", Right - 4, 244, 9, RightAlign, bold: true);
        pdf.Line(155, 232, 155, 248);
        pdf.Line(392, 232, 392, 248);
        pdf.Line(446, 232, 446, 248);
        pdf.Line(511, 232, 511, 248);
    }

    /// <summary>A titled, shadowed address box (245 × 84).</summary>
    /// <param name="pdf">The document.</param>
    /// <param name="title">Its heading.</param>
    /// <param name="lines">The address lines.</param>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    private static void DrawAddressBox(PdfBuilder pdf, string title, List<string> lines, float x, float y)
    {
        const float width = 245f;
        ShadowBox(pdf, x, y, width, 84);
        pdf.Text(title, x + 4, y + 11, 9);
        pdf.Line(x, y + 14, x + width, y + 14);

        float lineY = y + 26;
        foreach (string line in lines.Take(5))
        {
            pdf.Text(Fit(line, width - 8, 9), x + 4, lineY, 9);
            lineY += 11;
        }
    }

    /// <summary>One page's slice of the line items.</summary>
    /// <param name="pdf">The document.</param>
    /// <param name="lines">All the lines.</param>
    /// <param name="start">First line on this page.</param>
    /// <param name="count">How many go on it.</param>
    private static void DrawLines(PdfBuilder pdf, List<InvoiceLineDto> lines, int start, int count)
    {
        float y = TableTop + 12;
        for (int i = start; i < start + count; i++)
        {
            InvoiceLineDto line = lines[i];
            pdf.Text(Fit(line.StockCode, 112, 9), 40, y, 9);
            pdf.Text(Fit(line.Description, 228, 9), 160, y, 9);
            pdf.Text(line.Quantity.ToString("N2", Money), 440, y, 9, RightAlign);
            pdf.Text(line.Price.ToString("N2", Money), 505, y, 9, RightAlign);
            pdf.Text(line.Extended.ToString("N2", Money), Right - 4, y, 9, RightAlign);
            y += RowHeight;
        }
    }

    /// <summary>The totals box, the balance line and the terms note, anchored to the foot of the last page.</summary>
    /// <param name="pdf">The document.</param>
    /// <param name="invoice">The invoice.</param>
    private static void DrawTotals(PdfBuilder pdf, InvoiceDocumentDto invoice)
    {
        float top = PageHeight - Margin - FooterHeight - TotalsHeight + 10;
        ShadowBox(pdf, Margin, top, Right - Margin, 86);

        (string Label, decimal Amount)[] rows =
        [
            ("SubTotal:", invoice.Subtotal),
            ("Tax:", invoice.Tax),
            ("Shipping:", invoice.Shipping),
            ("Total:", invoice.Total),
            ("Paid:", invoice.Paid),
        ];

        float y = top + 14;
        foreach ((string label, decimal amount) in rows)
        {
            pdf.Text(label, 492, y, 9, RightAlign);
            pdf.Text(amount.ToString("N2", Money), Right - 4, y, 9, RightAlign);
            y += 15;
        }

        float balanceTop = top + 86 + 4;
        ShadowBox(pdf, 372, balanceTop, Right - 372, 15);
        pdf.Text("Balance:", 492, balanceTop + 11, 9, RightAlign, bold: true);
        pdf.Text(invoice.Balance.ToString("N2", Money), Right - 4, balanceTop + 11, 9, RightAlign, bold: true);

        // The dealer's whole account, as the paper invoice prints it beside the balance box.
        pdf.Text(invoice.AccountBalanceLine, Margin + 2, balanceTop + 11, 9, bold: true);

        float noteY = balanceTop + 31;
        foreach (string line in Wrap(invoice.TermsNote, Right - Margin - 20, 7.5f))
        {
            pdf.Text(line, PageWidth / 2, noteY, 7.5f, Centre);
            noteY += 9;
        }
    }

    /// <summary>An outlined box with the solid drop shadow (right and bottom) of the paper invoice.</summary>
    /// <param name="pdf">The document.</param>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    private static void ShadowBox(PdfBuilder pdf, float x, float y, float width, float height)
    {
        pdf.FillRect(x + width, y + Shadow, Shadow, height);
        pdf.FillRect(x + Shadow, y + height, width, Shadow);
        pdf.StrokeRect(x, y, width, height);
    }

    /// <summary>Cuts text to fit a width, as the paper invoice does (no ellipsis).</summary>
    /// <param name="text">The text.</param>
    /// <param name="maxWidth">Available width.</param>
    /// <param name="size">Point size.</param>
    /// <param name="bold">Bold or regular.</param>
    /// <returns>The longest prefix that fits.</returns>
    private static string Fit(string text, float maxWidth, float size, bool bold = false)
    {
        int length = text.Length;
        while (length > 0 && PdfBuilder.MeasureText(text[..length], size, bold) > maxWidth)
        {
            length--;
        }

        return text[..length];
    }

    /// <summary>Breaks text into lines no wider than maxWidth, at spaces.</summary>
    /// <param name="text">The text.</param>
    /// <param name="maxWidth">Available width.</param>
    /// <param name="size">Point size.</param>
    /// <returns>The lines.</returns>
    private static List<string> Wrap(string text, float maxWidth, float size)
    {
        var lines = new List<string>();
        string current = string.Empty;
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = current.Length == 0 ? word : $"{current} {word}";
            if (current.Length > 0 && PdfBuilder.MeasureText(candidate, size, bold: false) > maxWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }
}
