using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Shipments of dealer orders (docs/shipments.md): staff record carrier, tracking number and photos; the dealer
/// sees them on the order and is emailed when one is added.
/// </summary>
public interface IShipmentService
{
    /// <summary>Dealer orders for the staff Shipping page.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="filter">"to_ship", "shipped" or "all".</param>
    /// <returns>The orders.</returns>
    Task<List<StaffDealerOrderDto>> GetDealerOrdersAsync(Guid organizationId, string? filter);

    /// <summary>Counts for the staff sidebar: confirmed dealer orders with nothing shipped yet.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The summary.</returns>
    Task<ShippingSummaryDto> GetSummaryAsync(Guid organizationId);

    /// <summary>One dealer order with its lines and shipments, for staff.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The order, or null if it isn't a dealer order of the org.</returns>
    Task<StaffDealerOrderDto?> GetDealerOrderAsync(Guid organizationId, Guid orderId);

    /// <summary>Records a shipment on a confirmed dealer order, and emails the dealer unless told not to.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">The staff member.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="request">Carrier, tracking number, date, note.</param>
    /// <returns>The shipment, or null if the order isn't a dealer order of the org.</returns>
    Task<ShipmentDto?> CreateShipmentAsync(Guid organizationId, Guid userId, Guid orderId, SaveShipmentRequest request);
    /// <summary>Records the shipment for a label just bought through EasyPost (shipped today) and emails the dealer if asked.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">Who bought it.</param>
    /// <param name="orderId">The order (already checked to be shippable).</param>
    /// <param name="shipment">Carrier, tracking number and label fields.</param>
    /// <param name="notifyDealer">Email the dealer.</param>
    /// <returns>The shipment.</returns>
    Task<ShipmentDto> RecordLabelShipmentAsync(Guid organizationId, Guid userId, Guid orderId, ShipmentEntity shipment, bool notifyDealer);


    /// <summary>Corrects a shipment's details (no email).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="request">The new details.</param>
    /// <returns>The shipment, or null if not found.</returns>
    Task<ShipmentDto?> UpdateShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId, SaveShipmentRequest request);

    /// <summary>Deletes a shipment recorded by mistake, with its photos.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <returns>False if not found.</returns>
    Task<bool> DeleteShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId);

    /// <summary>Adds a photo (shrunk and re-encoded) to a shipment; at most 5.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="upload">The uploaded file.</param>
    /// <returns>The shipment with the new photo, or null if not found.</returns>
    Task<ShipmentDto?> AddPhotoAsync(Guid organizationId, Guid orderId, Guid shipmentId, byte[] upload);

    /// <summary>Removes a photo from a shipment.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="photoId">The photo.</param>
    /// <returns>The shipment, or null if not found.</returns>
    Task<ShipmentDto?> DeletePhotoAsync(Guid organizationId, Guid orderId, Guid shipmentId, Guid photoId);

    /// <summary>An order's shipments as the dealer sees them (no staff names).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order (already checked to be the dealer's).</param>
    /// <returns>The shipments.</returns>
    Task<List<ShipmentDto>> GetShipmentsForDealerAsync(Guid organizationId, Guid orderId);

    /// <summary>A photo for its signed address; null if the signature is wrong or expired, or the photo is gone.</summary>
    /// <param name="organizationId">The org in the address.</param>
    /// <param name="photoId">The photo.</param>
    /// <param name="expires">Expiry (unix seconds) in the address.</param>
    /// <param name="signature">Signature in the address.</param>
    /// <returns>The photo.</returns>
    Task<ShipmentPhotoFileEntity?> GetSignedPhotoAsync(Guid organizationId, Guid photoId, long expires, string? signature);
}
