namespace GekkoSuite.Api.Dtos;

public class CreatePurchaseOrderRequest
{
    /// <summary>The supplier being bought from.</summary>
    public Guid SupplierId { get; set; }

    /// <summary>Optional description of what this order is for.</summary>
    public string? Description { get; set; }
}
