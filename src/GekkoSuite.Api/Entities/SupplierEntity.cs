namespace GekkoSuite.Api.Entities;

public class SupplierEntity
{
    /// <summary>The supplier's id.</summary>
    public Guid SupplierId { get; set; }

    /// <summary>The owning org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Vendor display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional notes about the supplier.</summary>
    public string? Description { get; set; }

    /// <summary>Vendor contact email.</summary>
    public string? Email { get; set; }

    /// <summary>Vendor contact phone.</summary>
    public string? Phone { get; set; }

    /// <summary>When the supplier was added (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
