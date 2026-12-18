namespace GekkoSuite.Api.Dtos;

public class UpdateSupplierRequest
{
    /// <summary>Vendor display name; unset leaves it unchanged.</summary>
    public string? Name { get; set; }

    /// <summary>Optional notes about the supplier; unset leaves it unchanged.</summary>
    public string? Description { get; set; }

    /// <summary>Vendor contact email; unset leaves it unchanged.</summary>
    public string? Email { get; set; }

    /// <summary>Vendor contact phone; unset leaves it unchanged.</summary>
    public string? Phone { get; set; }
}
