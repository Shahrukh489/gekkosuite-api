namespace GekkoSuite.Api.Configurations;

/// <summary>
/// Invoice settings (the "Invoices" config section; docs/invoices.md).
/// </summary>
public class InvoiceOptions
{
    /// <summary>
    /// IANA time zone the invoice date is printed in (e.g. America/Chicago). Stores have no time zone of their
    /// own yet, so one setting covers the deployment; without it an evening order would print tomorrow's UTC
    /// date.
    /// </summary>
    public string TimeZone { get; set; } = "UTC";

    /// <summary>Email the invoice to the contact who placed a dealer order, as soon as it's placed.</summary>
    public bool EmailDealerInvoices { get; set; } = true;
}
