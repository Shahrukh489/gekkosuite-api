using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Auth;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// The dealer portal's catalog and orders (docs/dealer-portal.md, Build order step 5). Every endpoint is
/// [DealerAuthenticated] and acts only for the contact in the token: no route or body names a dealer, an
/// org or a store, so there is nothing for a client to swap. Another dealer's order is a 404.
/// </summary>
[ApiController]
[Route("dealer")]
[DealerAuthenticated]
public class DealerController : BaseController
{
    private readonly ILogger<DealerController> _logger;
    private readonly IDealerService _dealerService;
    private readonly IInvoiceService _invoiceService;
    private readonly IAccountsReceivableService _accountsReceivableService;

    public DealerController(ILogger<DealerController> logger, IDealerService dealerService, IInvoiceService invoiceService, IAccountsReceivableService accountsReceivableService) : base(logger)
    {
        _logger = logger;
        _dealerService = dealerService;
        _invoiceService = invoiceService;
        _accountsReceivableService = accountsReceivableService;
    }

    /// <summary>
    /// The dealer's home-store catalog: active items in stock (or not stock-counted), at that store's price.
    /// Empty until staff give the dealer a home store.
    /// </summary>
    /// <returns>The catalog.</returns>
    [HttpGet("catalog")]
    [EndpointName("GetDealerCatalog")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<DealerCatalogItemDto>>> GetCatalogAsync()
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            List<DealerCatalogItemDto>? catalog = await _dealerService.GetCatalogAsync(contactId);
            if (catalog is null)
            {
                return Unauthorized();
            }

            return Ok(catalog);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Places an order at the dealer's home store, billed on account. Only products and quantities are read
    /// from the body; prices, tax and totals are computed here.
    /// </summary>
    /// <param name="request">The cart.</param>
    /// <returns>The placed order.</returns>
    [HttpPost("orders")]
    [EndpointName("CreateDealerOrder")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerOrderDto>> CreateOrderAsync([FromBody] CreateDealerOrderRequest request)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerOrderDto? order = await _dealerService.CreateOrderAsync(contactId, request);
            if (order is null)
            {
                return Unauthorized();
            }

            return CreatedAtAction("GetOrder", new { orderId = order.OrderId }, order);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>The dealer's saved shipping addresses, default first, to manage them and choose one at checkout.</summary>
    /// <returns>The addresses.</returns>
    [HttpGet("shipping-addresses")]
    [EndpointName("GetDealerShippingAddresses")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> GetShippingAddressesAsync()
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            List<ShippingAddressDto>? addresses = await _dealerService.GetShippingAddressesAsync(contactId);
            if (addresses is null)
            {
                return Unauthorized();
            }

            return Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Adds one of the dealer's own shipping addresses; the first becomes the default.</summary>
    /// <returns>The dealer's addresses, default first.</returns>
    [HttpPost("shipping-addresses")]
    [EndpointName("CreateDealerShippingAddress")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> CreateShippingAddressAsync([FromBody] SaveShippingAddressRequest request)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            List<ShippingAddressDto>? addresses = await _dealerService.CreateShippingAddressAsync(contactId, request);
            return addresses is null ? NotFound() : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Edits one of the dealer's addresses (orders already placed keep their copy).</summary>
    /// <returns>The dealer's addresses, default first.</returns>
    [HttpPut("shipping-addresses/{addressId:guid}")]
    [EndpointName("UpdateDealerShippingAddress")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> UpdateShippingAddressAsync(Guid addressId, [FromBody] SaveShippingAddressRequest request)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            List<ShippingAddressDto>? addresses = await _dealerService.UpdateShippingAddressAsync(contactId, addressId, request);
            return addresses is null ? NotFound() : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Deletes one of the dealer's addresses (orders already placed keep their copy).</summary>
    /// <returns>The dealer's addresses, default first.</returns>
    [HttpDelete("shipping-addresses/{addressId:guid}")]
    [EndpointName("DeleteDealerShippingAddress")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> DeleteShippingAddressAsync(Guid addressId)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            List<ShippingAddressDto>? addresses = await _dealerService.DeleteShippingAddressAsync(contactId, addressId);
            return addresses is null ? NotFound() : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// What placing the cart would come to, for the review step: repriced lines, tax and total, and whether it
    /// will be paid by card now, need the supplier's approval, or need a PO number. Nothing is saved.
    /// </summary>
    /// <param name="request">The cart.</param>
    /// <returns>The preview.</returns>
    [HttpPost("orders/preview")]
    [EndpointName("PreviewDealerOrder")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerOrderPreviewDto>> PreviewOrderAsync([FromBody] CreateDealerOrderRequest request)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerOrderPreviewDto? preview = await _dealerService.PreviewOrderAsync(contactId, request);
            return preview is null ? Unauthorized() : Ok(preview);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>The dealer's own orders, newest first.</summary>
    /// <returns>The orders, without lines.</returns>
    [HttpGet("orders")]
    [EndpointName("GetDealerOrders")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<DealerOrderDto>>> GetOrdersAsync()
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            List<DealerOrderDto>? orders = await _dealerService.GetOrdersAsync(contactId);
            if (orders is null)
            {
                return Unauthorized();
            }

            return Ok(orders);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>One of the dealer's own orders, with its lines. Any other order id is a 404.</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>The order.</returns>
    [HttpGet("orders/{orderId:guid}")]
    [ActionName("GetOrder")]
    [EndpointName("GetDealerOrder")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerOrderDto>> GetOrderAsync(Guid orderId)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerOrderDto? order = await _dealerService.GetOrderAsync(contactId, orderId);
            if (order is null)
            {
                return NotFound();
            }

            return Ok(order);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// The dealer's own account: balance, overdue amount, invoices and payments (docs/accounts-receivable.md).
    /// Staff notes on payments are left out.
    /// </summary>
    /// <returns>The account.</returns>
    [HttpGet("account")]
    [EndpointName("GetDealerOwnAccount")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerAccountDto>> GetAccountAsync()
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerAccountDto? account = await _accountsReceivableService.GetPortalAccountAsync(contactId);
            return account is null ? Unauthorized() : Ok(account);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// The invoice for one of the dealer's own orders, as a PDF download (docs/invoices.md). Rendered on
    /// request from the order, so it always matches it (a voided order's invoice is stamped VOID).
    /// </summary>
    /// <param name="orderId">The order.</param>
    /// <returns>The PDF, or 404 if the order isn't this dealer's.</returns>
    [HttpGet("orders/{orderId:guid}/invoice")]
    [EndpointName("GetDealerOrderInvoice")]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> GetOrderInvoiceAsync(Guid orderId)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            InvoicePdfDto? invoice = await _invoiceService.GetDealerInvoiceAsync(contactId, orderId);
            if (invoice is null)
            {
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

    /// <summary>Reads the signed-in contact from the validated dealer token.</summary>
    /// <param name="contactId">The contact, when present.</param>
    /// <returns>False if the token carries no usable contact id.</returns>
    private bool TryGetContactId(out Guid contactId)
    {
        return Guid.TryParse(User.FindFirst(DealerAuth.ContactIdClaim)?.Value, out contactId);
    }
}
