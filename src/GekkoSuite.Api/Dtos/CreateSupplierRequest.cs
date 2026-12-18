namespace GekkoSuite.Api.Dtos;

public class CreateSupplierRequest
{
    /// <summary>Vendor display name (required).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional notes about the supplier.</summary>
    public string? Description { get; set; }

    /// <summary>Vendor contact email.</summary>
    public string? Email { get; set; }

    /// <summary>Vendor contact phone.</summary>
    public string? Phone { get; set; }
}
