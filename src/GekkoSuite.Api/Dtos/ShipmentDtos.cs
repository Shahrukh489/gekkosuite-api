using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>A shipment of a dealer order, as staff and the dealer see it (docs/shipments.md).</summary>
public class ShipmentDto
{
    /// <summary>The shipment.</summary>
    public Guid ShipmentId { get; set; }

    /// <summary>USPS, UPS, FEDEX, DHL or OTHER.</summary>
    public string Carrier { get; set; } = string.Empty;

    /// <summary>How the carrier is shown, e.g. "FedEx", "Local delivery / other".</summary>
    public string CarrierLabel { get; set; } = string.Empty;

    /// <summary>The tracking number, if any.</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>The carrier's public tracking page for it; null when there's no number or the carrier is OTHER.</summary>
    public string? TrackingUrl { get; set; }

    /// <summary>The day it went out (yyyy-MM-dd).</summary>
    public DateOnly ShippedOn { get; set; }

    /// <summary>A note for the dealer.</summary>
    public string? Note { get; set; }

    /// <summary>Its photos.</summary>
    public List<ShipmentPhotoDto> Photos { get; set; } = [];

    /// <summary>Who recorded it (staff only; null for the dealer).</summary>
    public string? CreatedByName { get; set; }

    /// <summary>MANUAL or EASYPOST (staff only).</summary>
    public string? Source { get; set; }

    /// <summary>The label bought, e.g. "USPS GroundAdvantage" (staff only).</summary>
    public string? LabelService { get; set; }

    /// <summary>What the label cost (staff only).</summary>
    public decimal? PostageAmount { get; set; }

    /// <summary>The 4x6 label file to print (staff only).</summary>
    public string? LabelUrl { get; set; }

    /// <summary>When it was recorded.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A shipment photo: a short-lived signed address usable as an image source.</summary>
public class ShipmentPhotoDto
{
    /// <summary>The photo.</summary>
    public Guid PhotoId { get; set; }

    /// <summary>Path relative to the API's base URL, signed and valid for a few hours.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Width in pixels.</summary>
    public int Width { get; set; }

    /// <summary>Height in pixels.</summary>
    public int Height { get; set; }
}

/// <summary>POST or PUT a shipment.</summary>
public class SaveShipmentRequest
{
    /// <summary>USPS, UPS, FEDEX, DHL or OTHER.</summary>
    public string Carrier { get; set; } = string.Empty;

    /// <summary>The tracking number (optional for OTHER).</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>The day it went out; defaults to today.</summary>
    public DateOnly? ShippedOn { get; set; }

    /// <summary>A note for the dealer, up to 1,000 characters.</summary>
    public string? Note { get; set; }

    /// <summary>On a new shipment: email the dealer (default true).</summary>
    public bool NotifyDealer { get; set; } = true;
}

/// <summary>GET organization/shipping/summary: what's waiting, for the sidebar badge.</summary>
public class ShippingSummaryDto
{
    /// <summary>Confirmed dealer orders with nothing shipped yet.</summary>
    public int ToShip { get; set; }
}

/// <summary>A dealer order on the staff Shipping page.</summary>
public class StaffDealerOrderDto
{
    /// <summary>The order.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Its number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>The dealer business.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>Its name.</summary>
    public string DealerName { get; set; } = string.Empty;

    /// <summary>The store it ships from.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>Who placed it.</summary>
    public string PlacedByName { get; set; } = string.Empty;

    /// <summary>OPEN, COMPLETED or VOIDED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Credit-limit approval state, if any.</summary>
    public string? ApprovalStatus { get; set; }

    /// <summary>Pay-first state, if any.</summary>
    public string? PrepaymentStatus { get; set; }

    /// <summary>Whether it can be shipped: placed and confirmed (not awaiting approval or payment, not cancelled).</summary>
    public bool CanShip { get; set; }

    /// <summary>The dealer's PO number.</summary>
    public string? PurchaseOrderNumber { get; set; }

    /// <summary>The dealer's note.</summary>
    public string? DealerNote { get; set; }

    /// <summary>Order total.</summary>
    public decimal Total { get; set; }

    /// <summary>Units in it.</summary>
    public int ItemCount { get; set; }

    /// <summary>When it was placed.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Shipments recorded.</summary>
    public int ShipmentCount { get; set; }

    /// <summary>The latest shipment's date.</summary>
    public DateOnly? LastShippedOn { get; set; }

    /// <summary>Where it goes, or null when no ship-to was chosen.</summary>
    public ShipToDto? ShipTo { get; set; }

    /// <summary>SHIP or PICKUP.</summary>
    public string? FulfillmentMethod { get; set; }

    /// <summary>The order's lines (detail only).</summary>
    public List<OrderProductDto>? Lines { get; set; }

    /// <summary>Its shipments (detail only).</summary>
    public List<ShipmentDto>? Shipments { get; set; }

    /// <summary>Map from the entity (no lines or shipments).</summary>
    /// <param name="entity">The order.</param>
    /// <returns>The DTO.</returns>
    public static StaffDealerOrderDto FromEntity(StaffDealerOrderEntity entity)
    {
        return new StaffDealerOrderDto
        {
            OrderId = entity.OrderId,
            OrderNumber = entity.OrderNumber,
            CustomerId = entity.CustomerId,
            DealerName = entity.DealerName,
            StoreName = entity.StoreName,
            PlacedByName = entity.PlacedByName,
            Status = entity.Status,
            ApprovalStatus = entity.ApprovalStatus,
            PrepaymentStatus = entity.PrepaymentStatus,
            CanShip = IsShippable(entity),
            PurchaseOrderNumber = entity.PurchaseOrderNumber,
            DealerNote = entity.DealerNote,
            Total = entity.Total,
            ItemCount = entity.ItemCount,
            CreatedAt = entity.CreatedAt,
            ShipmentCount = entity.ShipmentCount,
            LastShippedOn = entity.LastShippedOn,
            ShipTo = ShipToDto.From(entity),
            FulfillmentMethod = entity.FulfillmentMethod,
        };
    }

    /// <summary>Placed and confirmed: billed to the account or paid, not awaiting approval or payment, not cancelled.</summary>
    /// <param name="entity">The order.</param>
    /// <returns>Whether shipments can be recorded on it.</returns>
    public static bool IsShippable(StaffDealerOrderEntity entity)
    {
        return entity.Status == "COMPLETED";
    }
}
