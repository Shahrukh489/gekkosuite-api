using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

public class PurchaseOrderEntity
{
    /// <summary>The purchase order's id.</summary>
    public Guid PurchaseOrderId { get; set; }

    /// <summary>The owning org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The store this order's stock lands at.</summary>
    public Guid StoreId { get; set; }

    /// <summary>The supplier bought from.</summary>
    public Guid SupplierId { get; set; }

    /// <summary>The supplier's display name, resolved at read time.</summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>The org user who created it; null if unknown.</summary>
    public Guid? CreatedByUserId { get; set; }

    /// <summary>Why/what this order is for.</summary>
    public string? Description { get; set; }

    /// <summary>DRAFT | RECEIVED | CANCELLED.</summary>
    public PurchaseOrderStatus Status { get; set; }

    /// <summary>Order total (sum of line unit_cost x quantity).</summary>
    public decimal Total { get; set; }

    /// <summary>When the order was created (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Who checked the shipment in; null until status = RECEIVED.</summary>
    public Guid? ReceivedByUserId { get; set; }

    /// <summary>When it was received (stored UTC); null until status = RECEIVED.</summary>
    public DateTimeOffset? ReceivedAt { get; set; }

    /// <summary>The order's line items (folded from json_agg); only populated on a single-order read.</summary>
    public List<PurchaseOrderProductEntity> Lines { get; set; } = [];
}
