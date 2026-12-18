using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Dealer orders over the credit limit, waiting for staff (docs/accounts-receivable.md, step 2). Listing needs
/// business_customer:read; approving or declining needs business_customer:approve_order. Another org's order
/// is a 404, as is one that has already been decided.
/// </summary>
[ApiController]
[Route("organization/dealer-approvals")]
public class DealerApprovalController : BaseController
{
    private readonly ILogger<DealerApprovalController> _logger;
    private readonly IDealerApprovalService _dealerApprovalService;

    public DealerApprovalController(ILogger<DealerApprovalController> logger, IDealerApprovalService dealerApprovalService) : base(logger)
    {
        _logger = logger;
        _dealerApprovalService = dealerApprovalService;
    }

    /// <summary>Orders awaiting approval, oldest first; optionally one dealer's only.</summary>
    /// <param name="customerId">Only this dealer's.</param>
    /// <returns>The pending orders.</returns>
    [HttpGet("")]
    [EndpointName("GetPendingDealerOrders")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<PendingDealerOrderDto>>> GetPendingOrdersAsync(Guid? customerId)
    {
        try
        {
            return Ok(await _dealerApprovalService.GetPendingOrdersAsync(User.GetOrganizationId(), customerId));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Approves an order: it completes, becomes an invoice and is emailed to the dealer.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">Optional note.</param>
    /// <returns>204, or 404 if it isn't awaiting approval.</returns>
    [HttpPost("{orderId:guid}/approve")]
    [EndpointName("ApproveDealerOrder")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:approve_order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> ApproveAsync(Guid orderId, OrderDecisionRequest? request)
    {
        try
        {
            bool approved = await _dealerApprovalService.ApproveAsync(User.GetOrganizationId(), orderId, User.GetUserId(), request ?? new OrderDecisionRequest());
            return approved ? NoContent() : NotFound(new { message = "That order isn't waiting for approval any more." });
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Declines an order: it's voided, its stock goes back, and the dealer is emailed the reason.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">The reason (required).</param>
    /// <returns>204, or 404 if it isn't awaiting approval.</returns>
    [HttpPost("{orderId:guid}/reject")]
    [EndpointName("RejectDealerOrder")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:approve_order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> RejectAsync(Guid orderId, OrderDecisionRequest request)
    {
        try
        {
            bool rejected = await _dealerApprovalService.RejectAsync(User.GetOrganizationId(), orderId, User.GetUserId(), request);
            return rejected ? NoContent() : NotFound(new { message = "That order isn't waiting for approval any more." });
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
