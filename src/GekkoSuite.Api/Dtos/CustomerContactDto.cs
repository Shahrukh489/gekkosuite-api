using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// A business customer's contact, client-safe: says whether the contact has portal access, never
/// carries the credential.
/// </summary>
public class CustomerContactDto
{
    /// <summary>The contact's id.</summary>
    public Guid CustomerContactId { get; set; }

    /// <summary>The business customer this contact buys for.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The contact's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Job title, e.g. 'Purchasing Manager'.</summary>
    public string? Title { get; set; }

    /// <summary>The contact's email, which is also their portal login.</summary>
    public string? Email { get; set; }

    /// <summary>The contact's phone.</summary>
    public string? Phone { get; set; }

    /// <summary>Whether this is the account's primary contact.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Whether the contact is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Whether the contact can log in to the dealer portal.</summary>
    public bool HasPortalAccess { get; set; }

    /// <summary>When the contact was added.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Map from CustomerContactEntity to CustomerContactDto.</summary>
    /// <param name="entity">The contact row.</param>
    /// <returns>The client-safe contact.</returns>
    public static CustomerContactDto FromEntity(CustomerContactEntity entity)
    {
        return new CustomerContactDto()
        {
            CustomerContactId = entity.CustomerContactId,
            CustomerId = entity.CustomerId,
            Name = entity.Name,
            Title = entity.Title,
            Email = entity.Email,
            Phone = entity.Phone,
            IsPrimary = entity.IsPrimary,
            IsActive = entity.IsActive,
            HasPortalAccess = entity.HasPortalAccess,
            CreatedAt = entity.CreatedAt,
        };
    }
}
