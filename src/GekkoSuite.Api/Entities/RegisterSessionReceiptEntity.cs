using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

/// <summary>One receipt line on a register session's closing summary — lists both cash and card sales
/// so staff can see the composition, not just a total (docs/register.md).</summary>
public class RegisterSessionReceiptEntity
{
    /// <summary>The order's id.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Human-readable receipt number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>When the sale was made (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>How the sale was paid.</summary>
    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>What the customer paid.</summary>
    public decimal Total { get; set; }
}
