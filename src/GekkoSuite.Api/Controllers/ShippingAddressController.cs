using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// A dealer's shipping addresses, managed by staff on the dealer's page (docs/easypost.md, 1_0_28). Reading needs
/// business_customer:read, changing needs business_customer:edit, like contacts. Every change returns the dealer's
/// whole list, since one change can move the default.
/// </summary>
[ApiController]
[Route("organization/business-customers/{customerId:guid}/shipping-addresses")]
public class ShippingAddressController : BaseController
{
    private readonly IShippingAddressService _shippingAddressService;

    public ShippingAddressController(ILogger<ShippingAddressController> logger, IShippingAddressService shippingAddressService) : base(logger)
    {
        _shippingAddressService = shippingAddressService;
    }

    /// <summary>The dealer's addresses, default first.</summary>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The addresses.</returns>
    [HttpGet("")]
    [EndpointName("GetShippingAddresses")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> GetAsync(Guid customerId)
    {
        try
        {
            List<ShippingAddressDto>? addresses = await _shippingAddressService.GetAddressesAsync(User.GetOrganizationId(), customerId);
            return addresses is null ? NotFound(new { message = "Dealer not found." }) : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Adds an address; the dealer's first becomes the default.</summary>
    /// <param name="customerId">The dealer.</param>
    /// <param name="request">The address.</param>
    /// <returns>The dealer's addresses.</returns>
    [HttpPost("")]
    [EndpointName("CreateShippingAddress")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> CreateAsync(Guid customerId, SaveShippingAddressRequest request)
    {
        try
        {
            List<ShippingAddressDto>? addresses = await _shippingAddressService.CreateAddressAsync(User.GetOrganizationId(), customerId, request);
            return addresses is null ? NotFound(new { message = "Dealer not found." }) : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Edits an address (orders already placed keep their copy).</summary>
    /// <param name="customerId">The dealer.</param>
    /// <param name="addressId">The address.</param>
    /// <param name="request">The new values.</param>
    /// <returns>The dealer's addresses.</returns>
    [HttpPut("{addressId:guid}")]
    [EndpointName("UpdateShippingAddress")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> UpdateAsync(Guid customerId, Guid addressId, SaveShippingAddressRequest request)
    {
        try
        {
            List<ShippingAddressDto>? addresses = await _shippingAddressService.UpdateAddressAsync(User.GetOrganizationId(), customerId, addressId, request);
            return addresses is null ? NotFound(new { message = "Address not found." }) : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Deletes an address (orders already placed keep their copy); a deleted default passes to the oldest left.</summary>
    /// <param name="customerId">The dealer.</param>
    /// <param name="addressId">The address.</param>
    /// <returns>The dealer's addresses.</returns>
    [HttpDelete("{addressId:guid}")]
    [EndpointName("DeleteShippingAddress")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> DeleteAsync(Guid customerId, Guid addressId)
    {
        try
        {
            List<ShippingAddressDto>? addresses = await _shippingAddressService.DeleteAddressAsync(User.GetOrganizationId(), customerId, addressId);
            return addresses is null ? NotFound(new { message = "Address not found." }) : Ok(addresses);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
