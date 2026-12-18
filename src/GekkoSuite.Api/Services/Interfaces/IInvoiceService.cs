using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>Invoice PDFs for dealer orders (docs/invoices.md).</summary>
public interface IInvoiceService
{
    /// <summary>
    /// Renders the invoice for one of the signed-in dealer's own orders. Another dealer's order, or a
    /// contact whose login is no longer live, gets null (the controller's 404).
    /// </summary>
    /// <param name="contactId">The signed-in dealer contact.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The PDF, or null.</returns>
    Task<InvoicePdfDto?> GetDealerInvoiceAsync(Guid contactId, Guid orderId);

    /// <summary>
    /// Renders the invoice for a dealer order, for staff of the order's org — the same PDF the dealer gets.
    /// Not a dealer order, another org's, or still awaiting approval: null (the controller's 404).
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The PDF, or null.</returns>
    Task<InvoicePdfDto?> GetStaffInvoiceAsync(Guid organizationId, Guid orderId);

    /// <summary>
    /// Renders a dealer order's invoice and emails it to the contact who placed it. Never throws: the order
    /// already exists, so a failure is only logged (the dealer can still download the invoice).
    /// </summary>
    /// <param name="organizationId">The order's org.</param>
    /// <param name="customerId">The dealer business.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>True if the email went out.</returns>
    Task<bool> EmailDealerInvoiceAsync(Guid organizationId, Guid customerId, Guid orderId);
}
