namespace GekkoSuite.Api.Dtos;

public class CreateReturnRequest
{
    /// <summary>A fixed reason code from the UI's dropdown (e.g. "defective", "changedMind").</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>CASH | CARD | STORE_CREDIT — independent of how the original sale was paid.</summary>
    public string RefundMethod { get; set; } = string.Empty;

    /// <summary>The lines coming back. Only the product, quantity, and restock choice are taken from
    /// the client — price and refund amounts are always computed server-side from the original order's
    /// own line snapshot, so a tampered request can't refund more than what was actually sold.</summary>
    public List<CreateReturnLineRequest> Lines { get; set; } = [];
}

public class CreateReturnLineRequest
{
    /// <summary>The store_product being returned — must be a line on the order being returned against.</summary>
    public Guid ProductId { get; set; }

    /// <summary>How many units are coming back.</summary>
    public int Quantity { get; set; }

    /// <summary>Whether this line's units go back into store_product.stock.</summary>
    public bool Restock { get; set; }
}
