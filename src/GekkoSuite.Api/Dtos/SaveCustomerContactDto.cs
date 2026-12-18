namespace GekkoSuite.Api.Dtos;

/// <summary>
/// A contact's editable fields as the service consumes them: trimmed, blanks as null, email lower-cased.
/// </summary>
public class SaveCustomerContactDto
{
    /// <summary>The contact's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Job title.</summary>
    public string? Title { get; set; }

    /// <summary>The contact's email, lower-cased.</summary>
    public string? Email { get; set; }

    /// <summary>The contact's phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Whether this is the account's primary contact.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Whether the contact is active.</summary>
    public bool IsActive { get; set; }
}
