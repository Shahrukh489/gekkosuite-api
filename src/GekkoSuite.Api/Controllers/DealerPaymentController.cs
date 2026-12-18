using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Auth;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Paying invoices online from the dealer portal (docs/online-payments.md). Acts only for the contact in the
/// token: invoices are checked against that dealer's own open invoices, and another dealer's checkout is a 404.
/// </summary>
[ApiController]
[Route("dealer/payments")]
[DealerAuthenticated]
public class DealerPaymentController : BaseController
{
    private readonly ILogger<DealerPaymentController> _logger;
    private readonly IOnlinePaymentService _onlinePaymentService;

    public DealerPaymentController(ILogger<DealerPaymentController> logger, IOnlinePaymentService onlinePaymentService) : base(logger)
    {
        _logger = logger;
        _onlinePaymentService = onlinePaymentService;
    }

    /// <summary>Whether the dealer can pay online, by which methods, and which invoices are already clearing.</summary>
    /// <returns>The options.</returns>
    [HttpGet("options")]
    [EndpointName("GetDealerPaymentOptions")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerPaymentOptionsDto>> GetOptionsAsync()
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerPaymentOptionsDto? options = await _onlinePaymentService.GetDealerOptionsAsync(contactId);
            return options is null ? Unauthorized() : Ok(options);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Starts paying some (or, with none given, all) open invoices on Stripe's page.</summary>
    /// <param name="request">The invoices.</param>
    /// <returns>Where to send the dealer.</returns>
    [HttpPost("checkout")]
    [EndpointName("CreateDealerCheckout")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerCheckoutDto>> CreateCheckoutAsync([FromBody] CreateDealerCheckoutRequest request)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerCheckoutDto? checkout = await _onlinePaymentService.CreateCheckoutAsync(contactId, request);
            return checkout is null ? Unauthorized() : Ok(checkout);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>How one of the dealer's own checkouts ended, for the page Stripe returns to.</summary>
    /// <param name="paymentId">The checkout.</param>
    /// <returns>Its status.</returns>
    [HttpGet("{paymentId:guid}")]
    [EndpointName("GetDealerOnlinePayment")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerOnlinePaymentDto>> GetPaymentAsync(Guid paymentId)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerOnlinePaymentDto? payment = await _onlinePaymentService.GetDealerPaymentAsync(contactId, paymentId);
            return payment is null ? NotFound() : Ok(payment);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Stripe's page for a pay-first order still awaiting payment (e.g. the dealer closed the tab).</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>Where to send the dealer, or 404 if it can't be paid any more.</returns>
    [HttpPost("orders/{orderId:guid}/resume")]
    [EndpointName("ResumeDealerOrderPayment")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerCheckoutDto>> ResumeOrderPaymentAsync(Guid orderId)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            DealerCheckoutDto? checkout = await _onlinePaymentService.ResumeOrderCheckoutAsync(contactId, orderId);
            return checkout is null ? NotFound(new { message = "This order can't be paid any more. If it was cancelled, place it again." }) : Ok(checkout);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>The dealer gave up paying for a pay-first order: it's cancelled and its stock put back.</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>204 when cancelled, 404 if it was already paid or cancelled.</returns>
    [HttpPost("orders/{orderId:guid}/cancel")]
    [EndpointName("CancelDealerOrderPayment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> CancelOrderPaymentAsync(Guid orderId)
    {
        try
        {
            if (!TryGetContactId(out Guid contactId))
            {
                return Unauthorized();
            }

            return await _onlinePaymentService.CancelOrderCheckoutAsync(contactId, orderId) ? NoContent() : NotFound();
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
