using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

/// <summary>
/// One store_product as the dealer portal reads it: what a dealer sees plus what pricing needs (tax).
/// Deliberately has no cost column, so margin can't leak through it (docs/dealer-portal.md, Security notes).
/// </summary>
public class DealerCatalogItemEntity
{
    /// <summary>The store_product's id.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>Display name; a variant's is its group name plus its option values.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>Free-text category; null if unset.</summary>
    public string? Category { get; set; }

    /// <summary>Free-text brand; null if unset.</summary>
    public string? Brand { get; set; }

    /// <summary>The store's selling price.</summary>
    public decimal Price { get; set; }

    /// <summary>Units on hand at the store.</summary>
    public int Stock { get; set; }

    /// <summary>False for an item whose stock isn't counted (e.g. a service); it's never out of stock.</summary>
    public bool TrackInventory { get; set; }

    /// <summary>Whether a sale of this item is taxed.</summary>
    public bool IsTaxable { get; set; }

    /// <summary>Tax percentage applied when IsTaxable (e.g. 8.25 = 8.25%).</summary>
    public decimal TaxRate { get; set; }
}

/// <summary>A dealer-portal order as its dealer reads it.</summary>
public class DealerOrderEntity : IShipToFields
{
    /// <summary>SHIP or PICKUP (1_0_30); null on orders that aren't dealer orders.</summary>
    public string? FulfillmentMethod { get; set; }

    /// <summary>The store's street (where a pickup order is collected).</summary>
    public string? StoreAddress { get; set; }

    /// <summary>The store's city.</summary>
    public string? StoreCity { get; set; }

    /// <summary>The store's state.</summary>
    public string? StoreState { get; set; }

    /// <summary>The store's ZIP.</summary>
    public string? StorePostalCode { get; set; }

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

    /// <summary>The dealer's own purchase-order number (1_0_25); null if none was given.</summary>
    public string? PurchaseOrderNumber { get; set; }

    /// <summary>The dealer's note to the supplier; null if none.</summary>
    public string? DealerNote { get; set; }

    /// <summary>Shipments recorded on the order (1_0_26).</summary>
    public int ShipmentCount { get; set; }

    /// <summary>The latest shipment's carrier; null if nothing has shipped.</summary>
    public string? LatestCarrier { get; set; }

    /// <summary>The latest shipment's tracking number.</summary>
    public string? LatestTrackingNumber { get; set; }

    /// <summary>The latest shipment's ship date.</summary>
    public DateOnly? LatestShippedOn { get; set; }

    /// <summary>The order's id.</summary>
    public Guid OrderId { get; set; }

    /// <summary>The store's order number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>OPEN | COMPLETED | VOIDED.</summary>
    public OrderStatus Status { get; set; }

    /// <summary>How it's paid; ACCOUNT for every dealer-portal order.</summary>
    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>The store that fulfils it.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>The contact who placed it.</summary>
    public string PlacedByName { get; set; } = string.Empty;

    /// <summary>Total units across every line.</summary>
    public int ItemCount { get; set; }

    /// <summary>Sum of line (unit price × quantity).</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Tax charged.</summary>
    public decimal TaxTotal { get; set; }

    /// <summary>Subtotal - discount + tax.</summary>
    public decimal Total { get; set; }

    /// <summary>When it was placed (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The lines (folded from json_agg); only populated on a single-order read.</summary>
    /// <summary>PENDING while awaiting staff approval (over the credit limit), APPROVED or REJECTED after; null if it never needed approval.</summary>
    public string? ApprovalStatus { get; set; }

    /// <summary>Why staff declined it; null unless REJECTED.</summary>
    public string? DeclineReason { get; set; }

    /// <summary>Pay-first orders (1_0_23): AWAITING card payment, PAID or CANCELLED (not paid in time); null for on-account orders.</summary>
    public string? PrepaymentStatus { get; set; }

    public List<OrderProductEntity> Lines { get; set; } = [];
}
