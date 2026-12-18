using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class PurchaseOrderDto
{
    /// <summary>The purchase order's id.</summary>
    public Guid PurchaseOrderId { get; set; }

    /// <summary>The store this order's stock lands at.</summary>
    public Guid StoreId { get; set; }

    /// <summary>The supplier bought from.</summary>
    public Guid SupplierId { get; set; }

    /// <summary>The supplier's display name.</summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>The org user who created it; null if unknown.</summary>
    public Guid? CreatedByUserId { get; set; }

    /// <summary>Why/what this order is for.</summary>
    public string? Description { get; set; }

    /// <summary>DRAFT | RECEIVED | CANCELLED.</summary>
    public PurchaseOrderStatus Status { get; set; }

    /// <summary>Order total (sum of line unit_cost x quantity).</summary>
    public decimal Total { get; set; }

    /// <summary>When the order was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Who checked the shipment in; null until status = RECEIVED.</summary>
    public Guid? ReceivedByUserId { get; set; }

    /// <summary>When it was received; null until status = RECEIVED.</summary>
    public DateTimeOffset? ReceivedAt { get; set; }

    /// <summary>The order's line items; only populated on a single-order read (empty on the list view).</summary>
    public List<PurchaseOrderProductDto> Lines { get; set; } = [];

    /// <summary>Map from PurchaseOrderEntity to PurchaseOrderDto.</summary>
    public static PurchaseOrderDto FromEntity(PurchaseOrderEntity entity)
    {
        return new PurchaseOrderDto()
        {
            PurchaseOrderId = entity.PurchaseOrderId,
            StoreId = entity.StoreId,
            SupplierId = entity.SupplierId,
            SupplierName = entity.SupplierName,
            CreatedByUserId = entity.CreatedByUserId,
            Description = entity.Description,
            Status = entity.Status,
            Total = entity.Total,
            CreatedAt = entity.CreatedAt,
            ReceivedByUserId = entity.ReceivedByUserId,
            ReceivedAt = entity.ReceivedAt,
            Lines = entity.Lines.Select(PurchaseOrderProductDto.FromEntity).ToList(),
        };
    }
}
