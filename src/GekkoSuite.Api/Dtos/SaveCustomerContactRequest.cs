namespace GekkoSuite.Api.Dtos;

/// <summary>
/// Adds a contact to a business customer, or replaces all of a contact's editable fields (PUT).
/// Portal access is granted and revoked through its own endpoints, never through this request.
/// </summary>
public class SaveCustomerContactRequest
{
    /// <summary>The contact's name (required).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Job title, e.g. 'Purchasing Manager'.</summary>
    public string? Title { get; set; }

    /// <summary>The contact's email — required before portal access can be granted.</summary>
    public string? Email { get; set; }

    /// <summary>The contact's phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Make this the account's primary contact; the previous primary, if any, stops being primary.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Whether the contact is active; deactivating revokes their portal login. Defaults to true.</summary>
    public bool IsActive { get; set; } = true;
}
