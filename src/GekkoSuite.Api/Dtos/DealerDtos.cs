using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Services;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// One orderable item in the dealer's home-store catalog (GET /dealer/catalog). Client-safe: price and
/// availability only — never cost, tax setup or another store's data.
/// </summary>
public class DealerCatalogItemDto
{
    /// <summary>The store_product's id; what an order line names.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>Category; null if unset.</summary>
    public string? Category { get; set; }

    /// <summary>Brand; null if unset.</summary>
    public string? Brand { get; set; }

    /// <summary>The home store's price per unit.</summary>
    public decimal Price { get; set; }

    /// <summary>Units the dealer can order; null when the store doesn't count this item's stock.</summary>
    public int? Stock { get; set; }

    /// <summary>Map from DealerCatalogItemEntity, dropping the tax fields.</summary>
    /// <param name="entity">The catalog row.</param>
    /// <returns>The client-safe item.</returns>
    public static DealerCatalogItemDto FromEntity(DealerCatalogItemEntity entity)
    {
        return new DealerCatalogItemDto()
        {
            StoreProductId = entity.StoreProductId,
            Name = entity.Name,
            Sku = entity.Sku,
            Category = entity.Category,
            Brand = entity.Brand,
            Price = entity.Price,
            Stock = entity.TrackInventory ? entity.Stock : null,
        };
    }
}

/// <summary>A dealer's own order (GET /dealer/orders, GET /dealer/orders/{orderId}, POST /dealer/orders).</summary>
public class DealerOrderDto
{
    /// <summary>The order's id.</summary>
    public Guid OrderId { get; set; }

    /// <summary>The store's order number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>OPEN | COMPLETED | VOIDED.</summary>
    public OrderStatus Status { get; set; }

    /// <summary>ACCOUNT: billed under the dealer's terms.</summary>
    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>The store that fulfils it.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>The contact who placed it.</summary>
    public string PlacedByName { get; set; } = string.Empty;

    /// <summary>Total units across every line.</summary>
    public int ItemCount { get; set; }

    /// <summary>Before tax.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Tax charged; 0 for a tax-exempt dealer.</summary>
    public decimal TaxTotal { get; set; }

    /// <summary>What the dealer owes for it.</summary>
    public decimal Total { get; set; }

    /// <summary>When it was placed.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The lines; empty on the list view.</summary>
    /// <summary>PENDING while awaiting the supplier's approval, APPROVED or REJECTED after; null if it never needed approval.</summary>
    public string? ApprovalStatus { get; set; }

    /// <summary>Why the supplier declined it; null unless REJECTED.</summary>
    public string? DeclineReason { get; set; }

    /// <summary>Pay-first orders: AWAITING card payment, PAID or CANCELLED (not paid in time); null when billed on account.</summary>
    public string? PrepaymentStatus { get; set; }

    /// <summary>The dealer's purchase-order number; null if none was given.</summary>
    public string? PurchaseOrderNumber { get; set; }

    /// <summary>The dealer's note to the supplier; null if none.</summary>
    public string? DealerNote { get; set; }

    /// <summary>Shipments recorded on the order so far.</summary>
    public int ShipmentCount { get; set; }

    /// <summary>Where it's going, or null when no ship-to was chosen.</summary>
    public ShipToDto? ShipTo { get; set; }

    /// <summary>SHIP or PICKUP.</summary>
    public string? FulfillmentMethod { get; set; }

    /// <summary>For a pickup order: the store's address, one line (null when the store has none).</summary>
    public string? PickupAddress { get; set; }

    /// <summary>The most recent shipment's carrier and tracking, for the order list; null until something ships.</summary>
    public DealerLatestShipmentDto? LatestShipment { get; set; }

    /// <summary>The shipments with tracking and photos (single order only; empty on the list).</summary>
    public List<ShipmentDto> Shipments { get; set; } = [];

    /// <summary>Set only in the response to placing a pay-first order: Stripe's page where the dealer pays for it now.</summary>
    public string? CheckoutUrl { get; set; }

    public List<OrderProductDto> Lines { get; set; } = [];

    /// <summary>Map from DealerOrderEntity.</summary>
    /// <param name="entity">The order row.</param>
    /// <returns>The order.</returns>
    public static DealerOrderDto FromEntity(DealerOrderEntity entity)
    {
        return new DealerOrderDto()
        {
            OrderId = entity.OrderId,
            OrderNumber = entity.OrderNumber,
            Status = entity.Status,
            PaymentMethod = entity.PaymentMethod,
            StoreName = entity.StoreName,
            PlacedByName = entity.PlacedByName,
            ItemCount = entity.ItemCount,
            Subtotal = entity.Subtotal,
            TaxTotal = entity.TaxTotal,
            Total = entity.Total,
            CreatedAt = entity.CreatedAt,
            ApprovalStatus = entity.ApprovalStatus,
            DeclineReason = entity.DeclineReason,
            PrepaymentStatus = entity.PrepaymentStatus,
            PurchaseOrderNumber = entity.PurchaseOrderNumber,
            DealerNote = entity.DealerNote,
            ShipmentCount = entity.ShipmentCount,
            ShipTo = ShipToDto.From(entity),
            FulfillmentMethod = entity.FulfillmentMethod,
            PickupAddress = entity.FulfillmentMethod == "PICKUP" ? PickupAddressFormat.Line(entity.StoreAddress, entity.StoreCity, entity.StoreState, entity.StorePostalCode) : null,
            LatestShipment = entity.LatestCarrier is null || entity.LatestShippedOn is null ? null : new DealerLatestShipmentDto
            {
                CarrierLabel = ShipmentService.CarrierLabel(entity.LatestCarrier),
                TrackingNumber = entity.LatestTrackingNumber,
                TrackingUrl = ShipmentService.TrackingUrl(entity.LatestCarrier, entity.LatestTrackingNumber),
                ShippedOn = entity.LatestShippedOn.Value,
            },
            Lines = entity.Lines.Select(OrderProductDto.FromEntity).ToList(),
        };
    }
}

/// <summary>Formats a store address for pickup.</summary>
public static class PickupAddressFormat
{
    /// <summary>"1 Main St, Austin, TX 78701", or null when the store has no street address.</summary>
    /// <param name="address">Street.</param>
    /// <param name="city">City.</param>
    /// <param name="state">State.</param>
    /// <param name="postalCode">ZIP.</param>
    /// <returns>The line.</returns>
    public static string? Line(string? address, string? city, string? state, string? postalCode)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        string cityLine = string.Join(" ", new[] { string.IsNullOrWhiteSpace(city) ? null : $"{city},", state, postalCode }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return cityLine.Length == 0 ? address : $"{address}, {cityLine}";
    }
}

/// <summary>POST /dealer/orders: the cart. Only products and quantities come from the client.</summary>
public class CreateDealerOrderRequest
{
    /// <summary>The cart's lines.</summary>
    public List<CreateDealerOrderLineRequest> Lines { get; set; } = [];

    /// <summary>The dealer's own purchase-order number, up to 50 characters; required when the supplier asks for one.</summary>
    public string? PurchaseOrderNumber { get; set; }

    /// <summary>A note to the supplier, up to 1,000 characters.</summary>
    public string? Note { get; set; }

    /// <summary>One of the dealer's saved shipping addresses (required when the dealer has any; the default is preselected).</summary>
    public Guid? ShippingAddressId { get; set; }

    /// <summary>SHIP (default; needs a shipping address) or PICKUP (collected at the store).</summary>
    public string? FulfillmentMethod { get; set; }
}

/// <summary>
/// POST /dealer/orders/preview: what placing the cart would come to, priced and checked exactly as placing it is,
/// but nothing is saved and no stock is taken.
/// </summary>
public class DealerOrderPreviewDto
{
    /// <summary>The lines, repriced from the catalog now.</summary>
    public List<DealerOrderPreviewLineDto> Lines { get; set; } = [];

    /// <summary>Before tax.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Tax (0 for a tax-exempt dealer).</summary>
    public decimal TaxTotal { get; set; }

    /// <summary>What the order comes to.</summary>
    public decimal Total { get; set; }

    /// <summary>The dealer is tax exempt.</summary>
    public bool TaxExempt { get; set; }

    /// <summary>The dealer pays by card when ordering (no net terms) instead of being billed on account.</summary>
    public bool PayAtCheckout { get; set; }

    /// <summary>The order takes the dealer over its credit limit, so the supplier must approve it before it's billed.</summary>
    public bool RequiresApproval { get; set; }

    /// <summary>The dealer's terms, e.g. "Net 30" (empty = due on receipt).</summary>
    public string TermsLabel { get; set; } = string.Empty;

    /// <summary>The supplier requires a purchase-order number on this dealer's orders.</summary>
    public bool PurchaseOrderRequired { get; set; }

    /// <summary>The store a pickup order is collected from.</summary>
    public string? PickupStoreName { get; set; }

    /// <summary>Its address, one line (null when the store has none).</summary>
    public string? PickupAddress { get; set; }
}

/// <summary>One priced line of a preview.</summary>
public class DealerOrderPreviewLineDto
{
    /// <summary>The product.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Its stock code.</summary>
    public string? Sku { get; set; }

    /// <summary>How many.</summary>
    public int Quantity { get; set; }

    /// <summary>Price each, at the dealer's tier.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Quantity × price.</summary>
    public decimal LineTotal { get; set; }
}

/// <summary>One cart line.</summary>
public class CreateDealerOrderLineRequest
{
    /// <summary>A store_product from the dealer's home-store catalog.</summary>
    public Guid StoreProductId { get; set; }

    /// <summary>How many units.</summary>
    public int Quantity { get; set; }
}

/// <summary>An order's most recent shipment, as the order list shows it.</summary>
public class DealerLatestShipmentDto
{
    /// <summary>e.g. "UPS".</summary>
    public string CarrierLabel { get; set; } = string.Empty;

    /// <summary>The tracking number, if any.</summary>
    public string? TrackingNumber { get; set; }

    /// <summary>The carrier's tracking page, if any.</summary>
    public string? TrackingUrl { get; set; }

    /// <summary>The day it went out.</summary>
    public DateOnly ShippedOn { get; set; }
}
