using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class ReturnDto
{
    /// <summary>The return's id.</summary>
    public Guid ReturnId { get; set; }

    /// <summary>The store the return was processed at.</summary>
    public Guid StoreId { get; set; }

    /// <summary>The original sale this return is against.</summary>
    public Guid OrderId { get; set; }

    /// <summary>The original sale's human-readable receipt number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>The original sale's customer, if attached; null for a walk-in / anonymous sale.</summary>
    public string? CustomerName { get; set; }

    /// <summary>PENDING | COMPLETED | VOIDED — always COMPLETED in v1.</summary>
    public ReturnStatus Status { get; set; }

    /// <summary>Why the item(s) came back.</summary>
    public string? Reason { get; set; }

    /// <summary>How the refund was paid out.</summary>
    public RefundMethod? RefundMethod { get; set; }

    /// <summary>Sum of the returned lines' refund amounts, plus a proportional share of the original
    /// sale's tax.</summary>
    public decimal RefundTotal { get; set; }

    /// <summary>The user who processed the return; null if unknown.</summary>
    public string? ProcessedByName { get; set; }

    /// <summary>When the return was made (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The return's line items.</summary>
    public List<ReturnProductDto> Lines { get; set; } = [];

    /// <summary>Map from ReturnEntity to ReturnDto.</summary>
    public static ReturnDto FromEntity(ReturnEntity entity)
    {
        return new ReturnDto()
        {
            ReturnId = entity.ReturnId,
            StoreId = entity.StoreId,
            OrderId = entity.OrderId,
            OrderNumber = entity.OrderNumber,
            CustomerName = entity.CustomerName,
            Status = entity.Status,
            Reason = entity.Reason,
            RefundMethod = entity.RefundMethod,
            RefundTotal = entity.RefundTotal,
            ProcessedByName = entity.ProcessedByName,
            CreatedAt = entity.CreatedAt,
            Lines = entity.Lines.Select(ReturnProductDto.FromEntity).ToList(),
        };
    }
}

public class ReturnProductDto
{
    /// <summary>The store_product returned.</summary>
    public Guid ProductId { get; set; }

    /// <summary>The product's display name, snapshotted for the return record.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The store's own product code; null if unset.</summary>
    public string? Sku { get; set; }

    /// <summary>How many units were returned on this line.</summary>
    public int Quantity { get; set; }

    /// <summary>Snapshot of the original order line's unit price (pre-tax).</summary>
    public decimal SoldPrice { get; set; }

    /// <summary>SoldPrice * Quantity, pre-tax.</summary>
    public decimal RefundAmount { get; set; }

    /// <summary>Whether this line's units went back into store_product.stock.</summary>
    public bool Restock { get; set; }

    /// <summary>Map from ReturnProductEntity to ReturnProductDto.</summary>
    public static ReturnProductDto FromEntity(ReturnProductEntity entity)
    {
        return new ReturnProductDto()
        {
            ProductId = entity.ProductId,
            Name = entity.Name,
            Sku = entity.Sku,
            Quantity = entity.Quantity,
            SoldPrice = entity.SoldPrice,
            RefundAmount = entity.RefundAmount,
            Restock = entity.Restock,
        };
    }
}
