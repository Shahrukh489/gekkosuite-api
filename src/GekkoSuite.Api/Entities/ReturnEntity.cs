using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

public class ReturnEntity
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

    /// <summary>Why the item(s) came back; a fixed reason code from the UI's dropdown.</summary>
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

    /// <summary>The return's line items (folded from json_agg); only populated where the query joins them.</summary>
    public List<ReturnProductEntity> Lines { get; set; } = [];
}
