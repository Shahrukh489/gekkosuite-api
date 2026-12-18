namespace GekkoSuite.Api.Dtos;

public class CreateOrderRequest
{
    /// <summary>The customer this sale is attached to; unset for a walk-in sale.</summary>
    public Guid? CustomerId { get; set; }

    /// <summary>How the sale was paid — one entry for a plain cash or card sale, two (one CASH, one
    /// CARD) for a split sale. Amounts must sum to the order's server-computed total.</summary>
    public List<CreateOrderPaymentRequest> Payments { get; set; } = [];

    /// <summary>The cart's lines. Only the product and quantity are taken from the client — price,
    /// tax, and totals are always computed server-side from the current store_product row, so a
    /// tampered request can't check out at a price the store never set.</summary>
    public List<CreateOrderLineRequest> Lines { get; set; } = [];
}

public class CreateOrderPaymentRequest
{
    /// <summary>CASH or CARD — never SPLIT, that's only ever a summary of two of these.</summary>
    public string Method { get; set; } = string.Empty;

    /// <summary>How much of the order total this tender covers.</summary>
    public decimal Amount { get; set; }

    /// <summary>Cash only: what was physically handed over, for change-due. Unset for card.</summary>
    public decimal? Tendered { get; set; }
}

public class CreateOrderLineRequest
{
    /// <summary>The store_product being sold.</summary>
    public Guid ProductId { get; set; }

    /// <summary>How many units.</summary>
    public int Quantity { get; set; }
}
