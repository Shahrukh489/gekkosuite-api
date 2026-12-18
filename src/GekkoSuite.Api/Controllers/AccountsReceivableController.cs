using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// A dealer's account for staff (docs/accounts-receivable.md): invoices, payments and balance. Viewing needs
/// business_customer:read; recording or voiding a payment needs business_customer:record_payment. Another
/// org's dealer is a 404.
/// </summary>
[ApiController]
[Route("organization/business-customers/{customerId:guid}/account")]
public class AccountsReceivableController : BaseController
{
    private readonly ILogger<AccountsReceivableController> _logger;
    private readonly IAccountsReceivableService _accountsReceivableService;

    public AccountsReceivableController(ILogger<AccountsReceivableController> logger, IAccountsReceivableService accountsReceivableService) : base(logger)
    {
        _logger = logger;
        _accountsReceivableService = accountsReceivableService;
    }

    /// <summary>The dealer's account: balance, aging, invoices and payments.</summary>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The account.</returns>
    [HttpGet("")]
    [EndpointName("GetDealerAccount")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerAccountDto>> GetAccountAsync(Guid customerId)
    {
        try
        {
            DealerAccountDto? account = await _accountsReceivableService.GetAccountAsync(User.GetOrganizationId(), customerId);
            return account is null ? NotFound(new { message = "Dealer not found." }) : Ok(account);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Records a payment received from the dealer; it pays the oldest open invoices first.</summary>
    /// <param name="customerId">The dealer.</param>
    /// <param name="request">The payment.</param>
    /// <returns>The updated account.</returns>
    [HttpPost("payments")]
    [EndpointName("RecordDealerPayment")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:record_payment")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerAccountDto>> RecordPaymentAsync(Guid customerId, RecordPaymentRequest request)
    {
        try
        {
            DealerAccountDto? account = await _accountsReceivableService.RecordPaymentAsync(User.GetOrganizationId(), customerId, User.GetUserId(), request);
            return account is null ? NotFound(new { message = "Dealer not found." }) : Ok(account);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Voids a payment (e.g. a bounced check). It's kept, marked void, and stops counting.</summary>
    /// <param name="customerId">The dealer.</param>
    /// <param name="paymentId">The payment.</param>
    /// <param name="request">Why.</param>
    /// <returns>The updated account.</returns>
    [HttpPost("payments/{paymentId:guid}/void")]
    [EndpointName("VoidDealerPayment")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:record_payment")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerAccountDto>> VoidPaymentAsync(Guid customerId, Guid paymentId, VoidPaymentRequest request)
    {
        try
        {
            DealerAccountDto? account = await _accountsReceivableService.VoidPaymentAsync(User.GetOrganizationId(), customerId, paymentId, User.GetUserId(), request);
            return account is null ? NotFound(new { message = "Payment not found, or already voided." }) : Ok(account);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
