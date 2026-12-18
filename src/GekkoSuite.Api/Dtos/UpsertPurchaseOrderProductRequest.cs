namespace GekkoSuite.Api.Dtos;

public class UpsertPurchaseOrderProductRequest
{
    /// <summary>How many units arrived.</summary>
    public int Quantity { get; set; }

    /// <summary>Cost per unit paid to the supplier.</summary>
    public decimal UnitCost { get; set; }
}
