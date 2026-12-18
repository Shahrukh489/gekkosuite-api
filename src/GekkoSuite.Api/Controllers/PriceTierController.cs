using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Staff management of dealer price tiers (docs/dealer-portal.md, "Price tiers"). Uses the dealer
/// permissions: viewing needs business_customer:list / read, changing needs business_customer:edit.
/// Org-scoped: another org's tier is a 404.
/// </summary>
[ApiController]
[Route("organization/price-tiers")]
public class PriceTierController : BaseController
{
    private readonly ILogger<PriceTierController> _logger;
    private readonly IPriceTierService _priceTierService;

    public PriceTierController(ILogger<PriceTierController> logger, IPriceTierService priceTierService) : base(logger)
    {
        _logger = logger;
        _priceTierService = priceTierService;
    }

    /// <summary>Lists the org's price tiers.</summary>
    /// <returns>The tiers.</returns>
    [HttpGet("")]
    [EndpointName("GetPriceTiers")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<PriceTierDto>>> GetPriceTiersAsync()
    {
        try
        {
            return Ok(await _priceTierService.GetPriceTiersAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Returns one tier, or 404.</summary>
    /// <param name="priceTierId">The tier.</param>
    /// <returns>The tier.</returns>
    [HttpGet("{priceTierId:guid}")]
    [EndpointName("GetPriceTier")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PriceTierDto>> GetPriceTierAsync(Guid priceTierId)
    {
        try
        {
            PriceTierDto? tier = await _priceTierService.GetPriceTierByIdAsync(User.GetOrganizationId(), priceTierId);
            return tier is null ? NotFound(new { message = "Price tier not found." }) : Ok(tier);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Creates a tier.</summary>
    /// <param name="request">Name and markup.</param>
    /// <returns>The created tier.</returns>
    [HttpPost("")]
    [EndpointName("CreatePriceTier")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PriceTierDto>> CreatePriceTierAsync(SavePriceTierRequest request)
    {
        try
        {
            return Ok(await _priceTierService.CreatePriceTierAsync(User.GetOrganizationId(), request));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Renames a tier or changes its markup.</summary>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="request">Name and markup.</param>
    /// <returns>The updated tier.</returns>
    [HttpPut("{priceTierId:guid}")]
    [EndpointName("UpdatePriceTier")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PriceTierDto>> UpdatePriceTierAsync(Guid priceTierId, SavePriceTierRequest request)
    {
        try
        {
            PriceTierDto? tier = await _priceTierService.UpdatePriceTierAsync(User.GetOrganizationId(), priceTierId, request);
            return tier is null ? NotFound(new { message = "Price tier not found." }) : Ok(tier);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Deletes a tier. Refused (409) while dealers are on it.</summary>
    /// <param name="priceTierId">The tier.</param>
    /// <returns>No content.</returns>
    [HttpDelete("{priceTierId:guid}")]
    [EndpointName("DeletePriceTier")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> DeletePriceTierAsync(Guid priceTierId)
    {
        try
        {
            return await _priceTierService.DeletePriceTierAsync(User.GetOrganizationId(), priceTierId) ? NoContent() : NotFound(new { message = "Price tier not found." });
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>One store's products as this tier prices them (with cost, store price and any override).</summary>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="storeId">The store whose products to list.</param>
    /// <returns>The products.</returns>
    [HttpGet("{priceTierId:guid}/products")]
    [EndpointName("GetPriceTierProducts")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<PriceTierProductDto>>> GetPriceTierProductsAsync(Guid priceTierId, [FromQuery] Guid storeId)
    {
        try
        {
            List<PriceTierProductDto>? products = await _priceTierService.GetPriceTierProductsAsync(User.GetOrganizationId(), priceTierId, storeId);
            return products is null ? NotFound(new { message = "Price tier not found." }) : Ok(products);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Sets one product's override price on the tier; a null price removes the override.</summary>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="storeProductId">The product.</param>
    /// <param name="request">The price, or null.</param>
    /// <returns>No content.</returns>
    [HttpPut("{priceTierId:guid}/products/{storeProductId:guid}")]
    [EndpointName("SetPriceTierProduct")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> SetPriceTierProductAsync(Guid priceTierId, Guid storeProductId, SetPriceTierProductRequest request)
    {
        try
        {
            return await _priceTierService.SetProductOverrideAsync(User.GetOrganizationId(), priceTierId, storeProductId, request) ? NoContent() : NotFound(new { message = "Price tier or product not found." });
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
