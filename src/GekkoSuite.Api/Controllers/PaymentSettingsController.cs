using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// An org's online-payment setup (docs/online-payments.md): connect or disconnect its own Stripe account and
/// choose how dealers may pay. All of it needs organization:edit, like the logo.
/// </summary>
[ApiController]
[Route("organization/payments/stripe")]
public class PaymentSettingsController : BaseController
{
    private readonly ILogger<PaymentSettingsController> _logger;
    private readonly IOnlinePaymentService _onlinePaymentService;

    public PaymentSettingsController(ILogger<PaymentSettingsController> logger, IOnlinePaymentService onlinePaymentService) : base(logger)
    {
        _logger = logger;
        _onlinePaymentService = onlinePaymentService;
    }

    /// <summary>The org's Stripe connection and dealer payment methods.</summary>
    /// <returns>The settings.</returns>
    [HttpGet("")]
    [EndpointName("GetPaymentSettings")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PaymentSettingsDto>> GetAsync()
    {
        try
        {
            return Ok(await _onlinePaymentService.GetSettingsAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Starts connecting: the Stripe page to send the browser to.</summary>
    /// <returns>The link.</returns>
    [HttpPost("connect")]
    [EndpointName("StartStripeConnect")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StripeConnectLinkDto>> StartConnectAsync()
    {
        try
        {
            return Ok(await _onlinePaymentService.StartConnectAsync(User.GetOrganizationId(), User.GetUserId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Finishes connecting with the code and state Stripe sent back to the settings page.</summary>
    /// <param name="request">Code and state.</param>
    /// <returns>The new settings.</returns>
    [HttpPost("connect/complete")]
    [EndpointName("CompleteStripeConnect")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PaymentSettingsDto>> CompleteConnectAsync(CompleteStripeConnectRequest request)
    {
        try
        {
            return Ok(await _onlinePaymentService.CompleteConnectAsync(User.GetOrganizationId(), User.GetUserId(), request));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Reads the connected account's status from Stripe again.</summary>
    /// <returns>The settings.</returns>
    [HttpPost("refresh")]
    [EndpointName("RefreshStripeAccount")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PaymentSettingsDto>> RefreshAsync()
    {
        try
        {
            return Ok(await _onlinePaymentService.RefreshAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Sets which methods dealers may pay with.</summary>
    /// <param name="request">Card and/or ACH.</param>
    /// <returns>The settings.</returns>
    [HttpPut("settings")]
    [EndpointName("UpdatePaymentSettings")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PaymentSettingsDto>> UpdateAsync(UpdatePaymentSettingsRequest request)
    {
        try
        {
            return Ok(await _onlinePaymentService.UpdateMethodsAsync(User.GetOrganizationId(), request));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Disconnects the Stripe account and turns online payment off.</summary>
    /// <returns>The settings.</returns>
    [HttpDelete("")]
    [EndpointName("DisconnectStripe")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PaymentSettingsDto>> DisconnectAsync()
    {
        try
        {
            return Ok(await _onlinePaymentService.DisconnectAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
