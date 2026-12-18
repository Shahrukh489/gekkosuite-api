using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// The staff Shipping page (docs/shipments.md): dealer orders to ship, and their shipments with tracking numbers
/// and photos. Everything needs dealer_order:ship. Another org's order is a 404.
/// </summary>
[ApiController]
[Route("organization/shipping")]
public class ShipmentController : BaseController
{
    // A phone photo plus multipart overhead.
    private const long MaxPhotoRequestBytes = ShipmentPhotoProcessor.MaxUploadBytes + 64 * 1024;

    private readonly ILogger<ShipmentController> _logger;
    private readonly IShipmentService _shipmentService;
    private readonly IShippingAddressService _shippingAddressService;
    private readonly IShippingLabelService _shippingLabelService;

    public ShipmentController(ILogger<ShipmentController> logger, IShipmentService shipmentService, IShippingAddressService shippingAddressService, IShippingLabelService shippingLabelService) : base(logger)
    {
        _logger = logger;
        _shipmentService = shipmentService;
        _shippingAddressService = shippingAddressService;
        _shippingLabelService = shippingLabelService;
    }

    /// <summary>Dealer orders: to_ship (confirmed, nothing shipped, oldest first), shipped, or all.</summary>
    /// <param name="filter">to_ship, shipped or all (default).</param>
    /// <returns>The orders.</returns>
    [HttpGet("")]
    [EndpointName("GetDealerOrdersToShip")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<StaffDealerOrderDto>>> GetOrdersAsync([FromQuery] string? filter)
    {
        try
        {
            return Ok(await _shipmentService.GetDealerOrdersAsync(User.GetOrganizationId(), filter));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>How many confirmed dealer orders are waiting to ship (for the sidebar badge; cheap to poll).</summary>
    /// <returns>The summary.</returns>
    [HttpGet("summary")]
    [EndpointName("GetShippingSummary")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShippingSummaryDto>> GetSummaryAsync()
    {
        try
        {
            return Ok(await _shipmentService.GetSummaryAsync(User.GetOrganizationId()));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>One dealer order with its lines and shipments.</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>The order.</returns>
    [HttpGet("{orderId:guid}")]
    [EndpointName("GetDealerOrderForShipping")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StaffDealerOrderDto>> GetOrderAsync(Guid orderId)
    {
        try
        {
            StaffDealerOrderDto? order = await _shipmentService.GetDealerOrderAsync(User.GetOrganizationId(), orderId);
            return order is null ? NotFound() : Ok(order);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>The order's dealer's saved shipping addresses, to choose the order's ship-to from.</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>The addresses, default first.</returns>
    [HttpGet("{orderId:guid}/ship-to-options")]
    [EndpointName("GetShipToOptions")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ShippingAddressDto>>> GetShipToOptionsAsync(Guid orderId)
    {
        try
        {
            Guid organizationId = User.GetOrganizationId();
            StaffDealerOrderDto? order = await _shipmentService.GetDealerOrderAsync(organizationId, orderId);
            if (order is null)
            {
                return NotFound();
            }

            return Ok(await _shippingAddressService.GetAddressesAsync(organizationId, order.CustomerId) ?? []);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Sets or corrects where the order ships to: a copy of one of the dealer's saved addresses, or an address typed in.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">The address.</param>
    /// <returns>The order.</returns>
    [HttpPut("{orderId:guid}/ship-to")]
    [EndpointName("SetOrderShipTo")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StaffDealerOrderDto>> SetShipToAsync(Guid orderId, SetShipToRequest request)
    {
        try
        {
            Guid organizationId = User.GetOrganizationId();
            StaffDealerOrderDto? order = await _shipmentService.GetDealerOrderAsync(organizationId, orderId);
            if (order is null)
            {
                return NotFound();
            }

            bool saved = request.Address is not null
                ? await _shippingAddressService.SetOrderShipToAddressAsync(organizationId, order.CustomerId, orderId, request.Address)
                : request.AddressId is not null && await _shippingAddressService.SetOrderShipToAsync(organizationId, order.CustomerId, orderId, request.AddressId.Value);
            if (!saved)
            {
                return NotFound();
            }

            return Ok(await _shipmentService.GetDealerOrderAsync(organizationId, orderId));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Label prices for one package, from the org's EasyPost account (nothing is charged).</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">Weight and size.</param>
    /// <returns>The rates.</returns>
    [HttpPost("{orderId:guid}/label-rates")]
    [EndpointName("GetLabelRates")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<LabelRatesDto>> GetLabelRatesAsync(Guid orderId, LabelRatesRequest request)
    {
        try
        {
            LabelRatesDto? rates = await _shippingLabelService.GetRatesAsync(User.GetOrganizationId(), orderId, request);
            return rates is null ? NotFound() : Ok(rates);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Buys a label (charged to the org's EasyPost account) and records the shipment.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">The EasyPost shipment and chosen rate.</param>
    /// <returns>The shipment.</returns>
    [HttpPost("{orderId:guid}/labels")]
    [EndpointName("BuyLabel")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShipmentDto>> BuyLabelAsync(Guid orderId, BuyLabelRequest request)
    {
        try
        {
            ShipmentDto? shipment = await _shippingLabelService.BuyLabelAsync(User.GetOrganizationId(), User.GetUserId(), orderId, request);
            return shipment is null ? NotFound() : Ok(shipment);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Voids an unused label: EasyPost refunds the postage once the carrier confirms; the shipment is removed.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The label's shipment.</param>
    /// <returns>No content.</returns>
    [HttpPost("{orderId:guid}/shipments/{shipmentId:guid}/void-label")]
    [EndpointName("VoidLabel")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> VoidLabelAsync(Guid orderId, Guid shipmentId)
    {
        try
        {
            return await _shippingLabelService.VoidLabelAsync(User.GetOrganizationId(), orderId, shipmentId) ? NoContent() : NotFound();
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Switches the order between shipping and pickup (pickup removes its ship-to).</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">SHIP or PICKUP.</param>
    /// <returns>The order.</returns>
    [HttpPut("{orderId:guid}/fulfillment")]
    [EndpointName("SetFulfillmentMethod")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StaffDealerOrderDto>> SetFulfillmentAsync(Guid orderId, SetFulfillmentRequest request)
    {
        try
        {
            Guid organizationId = User.GetOrganizationId();
            if (!await _shippingAddressService.SetFulfillmentMethodAsync(organizationId, orderId, request.Method))
            {
                return NotFound();
            }

            return Ok(await _shipmentService.GetDealerOrderAsync(organizationId, orderId));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Records a shipment on a confirmed order; emails the dealer unless notifyDealer is false.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">Carrier, tracking number, ship date, note.</param>
    /// <returns>The shipment.</returns>
    [HttpPost("{orderId:guid}/shipments")]
    [EndpointName("CreateShipment")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShipmentDto>> CreateShipmentAsync(Guid orderId, SaveShipmentRequest request)
    {
        try
        {
            ShipmentDto? shipment = await _shipmentService.CreateShipmentAsync(User.GetOrganizationId(), User.GetUserId(), orderId, request);
            return shipment is null ? NotFound() : Ok(shipment);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Corrects a shipment's details (the dealer isn't emailed again).</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="request">The new details.</param>
    /// <returns>The shipment.</returns>
    [HttpPut("{orderId:guid}/shipments/{shipmentId:guid}")]
    [EndpointName("UpdateShipment")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShipmentDto>> UpdateShipmentAsync(Guid orderId, Guid shipmentId, SaveShipmentRequest request)
    {
        try
        {
            ShipmentDto? shipment = await _shipmentService.UpdateShipmentAsync(User.GetOrganizationId(), orderId, shipmentId, request);
            return shipment is null ? NotFound() : Ok(shipment);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Deletes a shipment recorded by mistake, with its photos.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <returns>204, or 404.</returns>
    [HttpDelete("{orderId:guid}/shipments/{shipmentId:guid}")]
    [EndpointName("DeleteShipment")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> DeleteShipmentAsync(Guid orderId, Guid shipmentId)
    {
        try
        {
            return await _shipmentService.DeleteShipmentAsync(User.GetOrganizationId(), orderId, shipmentId) ? NoContent() : NotFound();
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Adds a photo (multipart field "file": JPEG, PNG or WebP, under 15 MB); a shipment holds up to 5.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="file">The photo.</param>
    /// <returns>The shipment with the photo.</returns>
    [HttpPost("{orderId:guid}/shipments/{shipmentId:guid}/photos")]
    [EndpointName("AddShipmentPhoto")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [RequestSizeLimit(MaxPhotoRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPhotoRequestBytes)]
    [Consumes("multipart/form-data")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShipmentDto>> AddPhotoAsync(Guid orderId, Guid shipmentId, IFormFile? file)
    {
        try
        {
            if (file is null || file.Length == 0)
            {
                return BadRequest(new { message = "Choose a photo to upload." });
            }

            if (file.Length > ShipmentPhotoProcessor.MaxUploadBytes)
            {
                return BadRequest(new { message = "That photo is too big. Upload one under 15 MB." });
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer);

            ShipmentDto? shipment = await _shipmentService.AddPhotoAsync(User.GetOrganizationId(), orderId, shipmentId, buffer.ToArray());
            return shipment is null ? NotFound() : Ok(shipment);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Removes a photo from a shipment.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="photoId">The photo.</param>
    /// <returns>The shipment.</returns>
    [HttpDelete("{orderId:guid}/shipments/{shipmentId:guid}/photos/{photoId:guid}")]
    [EndpointName("DeleteShipmentPhoto")]
    [HasPermission(MembershipScope.ORGANIZATION, "dealer_order:ship")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ShipmentDto>> DeletePhotoAsync(Guid orderId, Guid shipmentId, Guid photoId)
    {
        try
        {
            ShipmentDto? shipment = await _shipmentService.DeletePhotoAsync(User.GetOrganizationId(), orderId, shipmentId, photoId);
            return shipment is null ? NotFound() : Ok(shipment);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}

/// <summary>
/// Serves a shipment photo at the signed address the API hands out with each shipment. Anonymous because an
/// &lt;img&gt; can't send a token; the address's signature (org, photo, expiry) is what authorizes it, and it expires.
/// </summary>
[ApiController]
[Route("shipment-photos")]
[AllowAnonymous]
public class ShipmentPhotoController : BaseController
{
    private readonly IShipmentService _shipmentService;

    public ShipmentPhotoController(ILogger<ShipmentPhotoController> logger, IShipmentService shipmentService) : base(logger)
    {
        _shipmentService = shipmentService;
    }

    /// <summary>The photo, or 404 if the signature is wrong or expired.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="photoId">The photo.</param>
    /// <param name="exp">Expiry, unix seconds.</param>
    /// <param name="sig">Signature.</param>
    /// <returns>The JPEG.</returns>
    [HttpGet("{organizationId:guid}/{photoId:guid}")]
    [EndpointName("GetShipmentPhoto")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> GetAsync(Guid organizationId, Guid photoId, [FromQuery] long exp, [FromQuery] string? sig)
    {
        try
        {
            ShipmentPhotoFileEntity? photo = await _shipmentService.GetSignedPhotoAsync(organizationId, photoId, exp, sig);
            if (photo is null)
            {
                return NotFound();
            }

            // An image and nothing else, kept only in the viewer's own browser until the address expires.
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; sandbox";
            Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";
            long secondsLeft = Math.Max(0, exp - DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            Response.Headers[HeaderNames.CacheControl] = $"private, max-age={secondsLeft}";

            return File(photo.Image, photo.ContentType);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
