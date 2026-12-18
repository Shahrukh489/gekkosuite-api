namespace GekkoSuite.Api.Dtos;

/// <summary>
/// Everything printed on one invoice (docs/invoices.md), already resolved to display text and numbers so the
/// renderer only lays it out. Built by InvoiceService from an order and its parties.
/// </summary>
public class InvoiceDocumentDto
{
    /// <summary>The seller's logo (PNG), or null to print the name alone.</summary>
    public byte[]? SellerLogo { get; set; }

    /// <summary>The seller's name (the organization).</summary>
    public string SellerName { get; set; } = string.Empty;

    /// <summary>Address and contact lines under the seller's name; blank ones already dropped.</summary>
    public List<string> SellerLines { get; set; } = [];

    /// <summary>The invoice number (the order number).</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>The invoice date as printed.</summary>
    public string InvoiceDate { get; set; } = string.Empty;

    /// <summary>The due date as printed; empty when the order isn't billed on account.</summary>
    public string DueDate { get; set; } = string.Empty;

    /// <summary>"Account Balance As Of …: $…", printed under the totals; empty when not billed on account.</summary>
    public string AccountBalanceLine { get; set; } = string.Empty;

    /// <summary>The billed business and address lines; blank ones already dropped.</summary>
    public List<string> BillToLines { get; set; } = [];

    /// <summary>The buyer's phone, or empty.</summary>
    public string CustomerPhone { get; set; } = string.Empty;

    /// <summary>The payment terms as printed, e.g. "Net 30", or empty.</summary>
    public string TermsLabel { get; set; } = string.Empty;

    /// <summary>Who placed the order.</summary>
    public string PlacedBy { get; set; } = string.Empty;

    /// <summary>The dealer's purchase-order number; empty if none.</summary>
    public string PurchaseOrderNumber { get; set; } = string.Empty;

    /// <summary>The line items.</summary>
    public List<InvoiceLineDto> Lines { get; set; } = [];

    /// <summary>Sum of the lines.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Tax charged.</summary>
    public decimal Tax { get; set; }

    /// <summary>Shipping charged (always 0 today: shipping isn't modelled).</summary>
    public decimal Shipping { get; set; }

    /// <summary>Subtotal + tax + shipping.</summary>
    public decimal Total { get; set; }

    /// <summary>Paid against this invoice (0 for orders billed on account).</summary>
    public decimal Paid { get; set; }

    /// <summary>What is still owed.</summary>
    public decimal Balance { get; set; }

    /// <summary>The payment-terms sentence printed at the foot, or empty.</summary>
    public string TermsNote { get; set; } = string.Empty;

    /// <summary>True when the order was voided: the invoice is stamped VOID.</summary>
    public bool IsVoid { get; set; }
}

/// <summary>One printed invoice line.</summary>
public class InvoiceLineDto
{
    /// <summary>The product's SKU (stock code), or empty.</summary>
    public string StockCode { get; set; } = string.Empty;

    /// <summary>The product's name.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Units ordered.</summary>
    public int Quantity { get; set; }

    /// <summary>Price per unit.</summary>
    public decimal Price { get; set; }

    /// <summary>Quantity × price.</summary>
    public decimal Extended { get; set; }
}

/// <summary>A rendered invoice, ready to download or attach.</summary>
public class InvoicePdfDto
{
    /// <summary>Suggested file name, e.g. Invoice-1061.pdf.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>The PDF bytes.</summary>
    public byte[] Content { get; set; } = [];
}
