using Microsoft.AspNetCore.Mvc;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Dealer-order invoices for staff (docs/invoices.md): the same PDF the dealer downloads from the portal, opened
/// from a dealer's Account tab or from Receipts. Needs business_customer:read; another org's order is a 404.
/// </summary>
[ApiController]
[Route("organization/dealer-orders")]
public class DealerInvoiceController : BaseController
{
    private readonly ILogger<DealerInvoiceController> _logger;
    private readonly IInvoiceService _invoiceService;

    public DealerInvoiceController(ILogger<DealerInvoiceController> logger, IInvoiceService invoiceService) : base(logger)
    {
        _logger = logger;
        _invoiceService = invoiceService;
    }

    /// <summary>
    /// The invoice for a dealer order, as a PDF. Rendered on request, so it always matches the order and the
    /// dealer's account (a voided order's invoice is stamped VOID).
    /// </summary>
    /// <param name="orderId">The dealer-portal order.</param>
    /// <returns>The PDF, or 404 if it isn't a dealer order in this org (or is still awaiting approval).</returns>
    [HttpGet("{orderId:guid}/invoice")]
    [EndpointName("GetStaffDealerOrderInvoice")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> GetInvoiceAsync(Guid orderId)
    {
        try
        {
            InvoicePdfDto? invoice = await _invoiceService.GetStaffInvoiceAsync(User.GetOrganizationId(), orderId);
            if (invoice is null)
            {
                // No body: the endpoint only produces PDFs, so a JSON message would be a 406.
                return NotFound();
            }

            // Invoices show prices and account details: never keep a copy in shared caches.
            Response.Headers.CacheControl = "private, no-store";

            return File(invoice.Content, "application/pdf", invoice.FileName);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
