namespace GekkoSuite.Api.Entities;

public class ReturnProductEntity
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
}
