using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class RegisterSessionDto
{
    /// <summary>The register session's id.</summary>
    public Guid RegisterSessionId { get; set; }

    /// <summary>The store this register belongs to.</summary>
    public Guid StoreId { get; set; }

    /// <summary>OPEN | CLOSED.</summary>
    public RegisterSessionStatus Status { get; set; }

    /// <summary>The counted starting cash.</summary>
    public decimal OpeningFloat { get; set; }

    /// <summary>Denomination -> count that sums to OpeningFloat.</summary>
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

    /// <summary>Map from RegisterSessionEntity to RegisterSessionDto.</summary>
    public static RegisterSessionDto FromEntity(RegisterSessionEntity entity)
    {
        return new RegisterSessionDto()
        {
            RegisterSessionId = entity.RegisterSessionId,
            StoreId = entity.StoreId,
            Status = entity.Status,
            OpeningFloat = entity.OpeningFloat,
            OpeningFloatBreakdown = entity.OpeningFloatBreakdown,
            OpenedByUserId = entity.OpenedByUserId,
            OpenedAt = entity.OpenedAt,
            ClosingCountedCash = entity.ClosingCountedCash,
            ClosingCountedBreakdown = entity.ClosingCountedBreakdown,
            ClosedByUserId = entity.ClosedByUserId,
            ClosedAt = entity.ClosedAt,
        };
    }
}
