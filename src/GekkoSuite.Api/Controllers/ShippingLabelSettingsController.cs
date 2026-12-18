using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// An org's shipping-label setup (docs/easypost.md): connect or disconnect its own EasyPost account by API key.
/// Needs organization:edit, like the Stripe connection. The key goes in and never comes back out.
/// </summary>
[ApiController]
[Route("organization/shipping-labels")]
public class ShippingLabelSettingsController : BaseController
{
    private readonly IShippingLabelService _shippingLabelService;

    public ShippingLabelSettingsController(ILogger<ShippingLabelSettingsController> logger, IShippingLabelService shippingLabelService) : base(logger)
    {
        _shippingLabelService = shippingLabelService;
    }

    /// <summary>The org's EasyPost connection.</summary>
    /// <returns>The settings.</returns>
    [HttpGet("")]
    [EndpointName("GetShippingLabelSettings")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShippingLabelSettingsDto>> GetAsync()
    {
        try
        {
            return Ok(await _shippingLabelService.GetSettingsAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Connects (or replaces) the org's EasyPost account with an API key, after EasyPost accepts it.</summary>
    /// <param name="request">The key.</param>
    /// <returns>The new settings.</returns>
    [HttpPut("easypost")]
    [EndpointName("ConnectEasyPost")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShippingLabelSettingsDto>> ConnectAsync(ConnectEasyPostRequest request)
    {
        try
        {
            return Ok(await _shippingLabelService.ConnectAsync(User.GetOrganizationId(), User.GetUserId(), request.ApiKey));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Checks the saved key with EasyPost again.</summary>
    /// <returns>The settings.</returns>
    [HttpPost("easypost/check")]
    [EndpointName("CheckEasyPost")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShippingLabelSettingsDto>> CheckAsync()
    {
        try
        {
            return Ok(await _shippingLabelService.RefreshAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>The org's stores and their return addresses (labels for a store's orders need one).</summary>
    /// <returns>The stores.</returns>
    [HttpGet("stores")]
    [EndpointName("GetStoreReturnAddresses")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<StoreAddressDto>>> GetStoresAsync()
    {
        try
        {
            return Ok(await _shippingLabelService.GetStoreAddressesAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Sets a store's return address.</summary>
    /// <param name="storeId">The store.</param>
    /// <param name="request">The address.</param>
    /// <returns>The stores.</returns>
    [HttpPut("stores/{storeId:guid}")]
    [EndpointName("UpdateStoreReturnAddress")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<StoreAddressDto>>> UpdateStoreAsync(Guid storeId, SaveStoreAddressRequest request)
    {
        try
        {
            List<StoreAddressDto>? stores = await _shippingLabelService.UpdateStoreAddressAsync(User.GetOrganizationId(), storeId, request);
            return stores is null ? NotFound() : Ok(stores);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Disconnects EasyPost: the saved key is deleted.</summary>
    /// <returns>The settings.</returns>
    [HttpDelete("easypost")]
    [EndpointName("DisconnectEasyPost")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShippingLabelSettingsDto>> DisconnectAsync()
    {
        try
        {
            return Ok(await _shippingLabelService.DisconnectAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
