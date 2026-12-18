using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Entities;

public class RegisterSessionEntity
{
    /// <summary>The register session's id.</summary>
    public Guid RegisterSessionId { get; set; }

    /// <summary>The store this register belongs to.</summary>
    public Guid StoreId { get; set; }

    /// <summary>The organization that owns the store (the tenant).</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>OPEN | CLOSED.</summary>
    public RegisterSessionStatus Status { get; set; }

    /// <summary>The counted starting cash.</summary>
    public decimal OpeningFloat { get; set; }

    /// <summary>Denomination -> count that sums to OpeningFloat, e.g. { "penny": 40, "bill_20": 15 }.</summary>
    public Dictionary<string, int> OpeningFloatBreakdown { get; set; } = [];

    /// <summary>Who opened it; null if unknown.</summary>
    public Guid? OpenedByUserId { get; set; }

    /// <summary>When it was opened (stored UTC).</summary>
    public DateTimeOffset OpenedAt { get; set; }

    /// <summary>The counted total at close; null until Status is CLOSED.</summary>
    public decimal? ClosingCountedCash { get; set; }

    /// <summary>Denomination -> count at close; null until Status is CLOSED.</summary>
    public Dictionary<string, int>? ClosingCountedBreakdown { get; set; }

    /// <summary>Who closed it; null until Status is CLOSED.</summary>
    public Guid? ClosedByUserId { get; set; }

    /// <summary>When it was closed; null until Status is CLOSED.</summary>
    public DateTimeOffset? ClosedAt { get; set; }
}
