namespace GekkoSuite.Api.Entities;

/// <summary>One shipment of a dealer order (shipment, 1_0_26) with its photos' details (not their bytes).</summary>
public class ShipmentEntity
{
    /// <summary>The shipment.</summary>
    public Guid ShipmentId { get; set; }

    /// <summary>The order it ships.</summary>
    public Guid OrderId { get; set; }

    /// <summary>USPS, UPS, FEDEX, DHL or OTHER.</summary>
    public string Carrier { get; set; } = string.Empty;

    /// <summary>The carrier's tracking number; null for a local delivery or pickup.</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>The day it went out.</summary>
    public DateOnly ShippedOn { get; set; }

    /// <summary>A note for the dealer.</summary>
    public string? Note { get; set; }

    /// <summary>Who recorded it.</summary>
    public string? CreatedByName { get; set; }

    /// <summary>When it was recorded.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>MANUAL (typed in) or EASYPOST (label bought in GekkoSuite, 1_0_29).</summary>
    public string Source { get; set; } = "MANUAL";

    /// <summary>EasyPost's shipment id (shp_...), for EASYPOST shipments.</summary>
    public string? EasyPostShipmentId { get; set; }

    /// <summary>What was bought, e.g. "USPS GroundAdvantage".</summary>
    public string? LabelService { get; set; }

    /// <summary>What the label cost the org.</summary>
    public decimal? PostageAmount { get; set; }

    /// <summary>EasyPost's hosted label file.</summary>
    public string? LabelUrl { get; set; }

    /// <summary>Its photos, oldest first (folded from json_agg).</summary>
    public List<ShipmentPhotoInfoEntity> Photos { get; set; } = [];
}

/// <summary>A shipment photo's details.</summary>
public class ShipmentPhotoInfoEntity
{
    /// <summary>The photo.</summary>
    public Guid PhotoId { get; set; }

    /// <summary>Width in pixels.</summary>
    public int Width { get; set; }

    /// <summary>Height in pixels.</summary>
    public int Height { get; set; }
}

/// <summary>A stored shipment photo, for serving it.</summary>
public class ShipmentPhotoFileEntity
{
    /// <summary>The JPEG.</summary>
    public byte[] Image { get; set; } = [];

    /// <summary>image/jpeg.</summary>
    public string ContentType { get; set; } = string.Empty;
}

/// <summary>A dealer order as staff see it on the Shipping page.</summary>
public class StaffDealerOrderEntity : IShipToFields
{
    /// <summary>SHIP or PICKUP (1_0_30); null on orders that aren't dealer orders.</summary>
    public string? FulfillmentMethod { get; set; }

    /// <inheritdoc />
    public string? ShipToRecipientName { get; set; }

    /// <inheritdoc />
    public string? ShipToCompany { get; set; }

    /// <inheritdoc />
    public string? ShipToLine1 { get; set; }

    /// <inheritdoc />
    public string? ShipToLine2 { get; set; }

    /// <inheritdoc />
    public string? ShipToCity { get; set; }

    /// <inheritdoc />
    public string? ShipToState { get; set; }

    /// <inheritdoc />
    public string? ShipToPostalCode { get; set; }

    /// <inheritdoc />
    public string? ShipToCountry { get; set; }

    /// <inheritdoc />
    public string? ShipToPhone { get; set; }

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

    /// <summary>The contact who placed it.</summary>
    public string PlacedByName { get; set; } = string.Empty;

    /// <summary>Their email (for the shipped email).</summary>
    public string PlacedByEmail { get; set; } = string.Empty;

    /// <summary>The supplier (org) name.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>OPEN, COMPLETED or VOIDED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Credit-limit approval state, if it needed one.</summary>
    public string? ApprovalStatus { get; set; }

    /// <summary>Pay-first state, if it was pay-first.</summary>
    public string? PrepaymentStatus { get; set; }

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

    /// <summary>Shipments recorded so far.</summary>
    public int ShipmentCount { get; set; }

    /// <summary>The latest shipment's date, if any.</summary>
    public DateOnly? LastShippedOn { get; set; }
}
