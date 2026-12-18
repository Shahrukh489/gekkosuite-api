using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class InventoryCheckDto
{
    /// <summary>The check's id.</summary>
    public Guid InventoryCheckId { get; set; }

    /// <summary>The store this stocktake belongs to.</summary>
    public Guid StoreId { get; set; }

    /// <summary>OPEN | COMPLETED | VOIDED.</summary>
    public InventoryCheckStatus Status { get; set; }

    /// <summary>Optional label, e.g. "Beverages aisle recount".</summary>
    public string? Name { get; set; }

    /// <summary>The user who started the count.</summary>
    public Guid StartedByUserId { get; set; }

    /// <summary>The user who completed it; null until status = COMPLETED.</summary>
    public Guid? CompletedByUserId { get; set; }

    /// <summary>When the check was started.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When it was completed; null until status = COMPLETED.</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>How many products have a counted line on this check.</summary>
    public int LineCount { get; set; }

    /// <summary>How many of those lines have counted_qty different from expected_qty.</summary>
    public int DiscrepancyCount { get; set; }

    /// <summary>The check's counted lines; only populated on a single-check read (empty on the list view).</summary>
    public List<InventoryCheckProductDto> Lines { get; set; } = [];

    /// <summary>Map from InventoryCheckEntity to InventoryCheckDto.</summary>
    public static InventoryCheckDto FromEntity(InventoryCheckEntity entity)
    {
        return new InventoryCheckDto()
        {
            InventoryCheckId = entity.InventoryCheckId,
            StoreId = entity.StoreId,
            Status = entity.Status,
            Name = entity.Name,
            StartedByUserId = entity.StartedByUserId,
            CompletedByUserId = entity.CompletedByUserId,
            CreatedAt = entity.CreatedAt,
            CompletedAt = entity.CompletedAt,
            LineCount = entity.LineCount,
            DiscrepancyCount = entity.DiscrepancyCount,
            Lines = entity.Lines.Select(InventoryCheckProductDto.FromEntity).ToList(),
        };
    }
}
