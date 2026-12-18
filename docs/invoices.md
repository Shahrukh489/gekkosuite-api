# Invoices: dealer order PDFs

Every dealer-portal order has an invoice PDF, laid out like the supplier's existing paper invoice (seller
block and invoice box, Ship To / Bill To, details bar, lines, totals, payment terms). Built 2026-12-13.
The example it was modelled on (`gekkosuite-dealer-portal/docs/example_invoice.pdf`) holds a real
customer's details: **don't commit it**.

| Piece | Where |
|---|---|
| Download: `GET /dealer/orders/{orderId}/invoice` (dealer token; another dealer's order is a 404) | `DealerController` |
| Email: sent to the contact who placed the order, PDF attached, right after the order is placed | `DealerService.CreateOrderAsync` → `InvoiceService.EmailDealerInvoiceAsync`, `OrderEmails` |
| Data: order lines/totals (`DealerRepository.GetOrderAsync`) + seller/buyer (`GetInvoicePartiesAsync`) + logo (`docs/branding.md`) | `InvoiceService` |
| Layout | `InvoicePdfRenderer` |
| PDF output | `PdfBuilder` |
| Portal: **View invoice** (in-page viewer with Download PDF / Open in new tab) and **Download** on the order page; a one-click **Invoice** download on every row of the Orders list and the Account page's open invoices (`components/invoice-download-button.tsx`) | `gekkosuite-dealer-portal/src/pages/order-detail.tsx`, `components/invoice-viewer-dialog.tsx`, `dealerClient.fetchInvoiceFile` |
| Staff: `GET /organization/dealer-orders/{orderId}/invoice` (needs `business_customer:read`; not a dealer order, another org's, or awaiting approval/declined → 404). Added 2026-12-14 | `DealerInvoiceController`, `InvoiceService.GetStaffInvoiceAsync` |
| Staff app: **View invoice** on each row of a dealer's Account tab, and on dealer orders in Receipts (hidden without `business_customer:read`) — same viewer, Download PDF / Open in new tab | `gekkosuite-ui/src/components/invoice-viewer-dialog.tsx`, `dealer-account.tsx`, `receipts.tsx` |


## How it's generated

**On request, never stored.** The PDF is rendered from the order each time it's downloaded or emailed, so
it always matches the order (a voided order's invoice is stamped VOID) and there is nothing to keep in sync
or back up. Rendering takes milliseconds.

**No PDF library, no fonts.** `PdfBuilder` is a ~300-line writer that uses the PDF's built-in Helvetica
(every reader has it, so nothing is embedded): a one-page invoice is about 2 KB, text stays selectable, and
no font file is needed on any host. Text is measured with Helvetica's widths (taken from Arial, which shares
them). Alternatives were rejected:

| Option | Why not |
|---|---|
| SkiaSharp's PDF backend | Embeds whole fonts (Arial: ~1.1 MB for a one-page invoice) and needs a font file on Linux |
| PDFsharp 6.5 | Licensed **AGPL-3.0** — would oblige releasing GekkoSuite's source |
| QuestPDF | Free only under $1M annual revenue; a paid licence above that |

The cost of the built-in font: text is WinAnsi (Latin-1). Accented Latin letters print; characters outside
it (e.g. Chinese) print as "?".


## What's printed, and from where

| Invoice field | Source |
|---|---|
| Seller name, logo | Organization name; its logo if uploaded |
| Seller address, phone, email | The **store** the order was placed at |
| Invoice # / date | Order number / order time in `Invoices:TimeZone` (default `America/Chicago`) |
| Ship To = Bill To | Dealer's legal name (else name), "Attn: " the ordering contact, the dealer's address |
| Phone, Terms | Dealer's phone; `billing_terms` (Net 15/30/60, Due on receipt) |
| Placed by | The contact who placed the order |
| Lines | SKU as stock code, product name, quantity, price, extended |
| Paid / Balance | 0 / total for orders billed on account |
| Terms sentence | From the billing terms |

**Not printed, because GekkoSuite doesn't have the data yet:** customer PO and reference (no PO field on
dealer orders), ship via and separate shipping address, salesperson (dealer orders are self-placed), serial
numbers, the account balance across invoices (no ledger, see `docs/next-steps.md` §2), and the paper
invoice's collection-terms paragraph (organization-specific legal text; would need an org setting).


## Settings

```jsonc
"Invoices": {
  "TimeZone": "America/Chicago",   // IANA name; stores have no time zone of their own yet
  "EmailDealerInvoices": true      // false = download only
}
```

The email uses the normal `Email` settings (`EmailOptions`); with email disabled the dealer still downloads
the invoice. The send runs after the order is saved and off the request, so slow or failing mail never
blocks or fails an order — it is logged instead.


## Not done yet

- Staff can't download a dealer order's invoice from Receipts (the same renderer would serve it).
- No resend button; POS (in-store) sales don't get invoices.
- Invoice numbers are order numbers, so a voided order keeps its number (stamped VOID), as on paper.
