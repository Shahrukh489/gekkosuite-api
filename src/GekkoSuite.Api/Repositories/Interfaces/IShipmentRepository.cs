using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>Shipments of dealer orders and their photos (1_0_26.sql). Every call is scoped to one org.</summary>
public interface IShipmentRepository
{
    /// <summary>Dealer orders for the staff Shipping page, newest first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="filter">"to_ship" (confirmed, nothing shipped yet), "shipped" (at least one shipment) or "all".</param>
    /// <returns>Up to 300 orders.</returns>
    Task<IEnumerable<StaffDealerOrderEntity>> GetDealerOrdersAsync(Guid organizationId, string filter);

    /// <summary>How many confirmed dealer orders have nothing shipped yet (the sidebar badge).</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The count.</returns>
    Task<int> CountToShipAsync(Guid organizationId);

    /// <summary>One dealer order of the org, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The order.</returns>
    Task<StaffDealerOrderEntity?> GetDealerOrderAsync(Guid organizationId, Guid orderId);

    /// <summary>An order's shipments with their photos' details, oldest first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The shipments.</returns>
    Task<IEnumerable<ShipmentEntity>> GetShipmentsAsync(Guid organizationId, Guid orderId);

    /// <summary>One shipment of an order, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <returns>The shipment.</returns>
    Task<ShipmentEntity?> GetShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId);

    /// <summary>Records a shipment.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="shipment">It (ShipmentId, OrderId, Carrier, TrackingNumber, ShippedOn, Note).</param>
    /// <param name="userId">Who recorded it.</param>
    /// <returns>A task.</returns>
    Task CreateShipmentAsync(Guid organizationId, ShipmentEntity shipment, Guid userId);

    /// <summary>Changes a shipment's details.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="shipment">The new details (matched by ShipmentId and OrderId).</param>
    /// <returns>False if it doesn't exist.</returns>
    Task<bool> UpdateShipmentAsync(Guid organizationId, ShipmentEntity shipment);

    /// <summary>Deletes a shipment and its photos.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <returns>False if it didn't exist.</returns>
    Task<bool> DeleteShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId);

    /// <summary>Adds a photo to a shipment, unless it already has the most allowed (checked under a lock, so two uploads at once can't both slip past).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="image">The re-encoded JPEG.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    /// <param name="maxPhotos">Most photos a shipment may have.</param>
    /// <returns>False if the shipment already has maxPhotos.</returns>
    Task<bool> AddPhotoAsync(Guid organizationId, Guid shipmentId, byte[] image, int width, int height, int maxPhotos);

    /// <summary>Deletes one photo of a shipment.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="shipmentId">The shipment.</param>
    /// <param name="photoId">The photo.</param>
    /// <returns>False if it didn't exist.</returns>
    Task<bool> DeletePhotoAsync(Guid organizationId, Guid shipmentId, Guid photoId);

    /// <summary>A photo's bytes, or null.</summary>
    /// <param name="organizationId">The org (from the signed address).</param>
    /// <param name="photoId">The photo.</param>
    /// <returns>The photo.</returns>
    Task<ShipmentPhotoFileEntity?> GetPhotoAsync(Guid organizationId, Guid photoId);
}
