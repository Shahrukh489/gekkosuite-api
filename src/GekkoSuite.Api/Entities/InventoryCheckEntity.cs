using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

public class InventoryCheckEntity
{
    /// <summary>The check's id.</summary>
    public Guid InventoryCheckId { get; set; }

    /// <summary>The store this stocktake belongs to.</summary>
    public Guid StoreId { get; set; }

    /// <summary>The organization that owns the store (the tenant).</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>OPEN | COMPLETED | VOIDED.</summary>
    public InventoryCheckStatus Status { get; set; }

    /// <summary>Optional label, e.g. "Beverages aisle recount".</summary>
    public string? Name { get; set; }

    /// <summary>The user who started the count.</summary>
    public Guid StartedByUserId { get; set; }

    /// <summary>The user who completed it; null until status = COMPLETED.</summary>
    public Guid? CompletedByUserId { get; set; }

    /// <summary>When the check was started (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When it was completed (stored UTC); null until status = COMPLETED.</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>How many products have a counted line on this check; 0 on a fresh check.</summary>
    public int LineCount { get; set; }

    /// <summary>How many of those lines have counted_qty different from expected_qty.</summary>
    public int DiscrepancyCount { get; set; }

    /// <summary>The check's counted lines (folded from json_agg); only populated on a single-check read.</summary>
    public List<InventoryCheckProductEntity> Lines { get; set; } = [];
}
