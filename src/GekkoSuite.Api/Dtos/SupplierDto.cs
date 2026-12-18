using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

public class SupplierDto
{
    /// <summary>The supplier's id.</summary>
    public Guid SupplierId { get; set; }

    /// <summary>Vendor display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional notes about the supplier.</summary>
    public string? Description { get; set; }

    /// <summary>Vendor contact email.</summary>
    public string? Email { get; set; }

    /// <summary>Vendor contact phone.</summary>
    public string? Phone { get; set; }

    /// <summary>When the supplier was added.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Map from SupplierEntity to SupplierDto.</summary>
    public static SupplierDto FromEntity(SupplierEntity entity)
    {
        return new SupplierDto()
        {
            SupplierId = entity.SupplierId,
            Name = entity.Name,
            Description = entity.Description,
            Email = entity.Email,
            Phone = entity.Phone,
            CreatedAt = entity.CreatedAt,
        };
    }
}
