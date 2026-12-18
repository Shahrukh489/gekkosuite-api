using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface IBusinessCustomerService
{
    /// <summary>
    /// Lists the org's live business (dealer) customers, by name. Contacts are not included.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <returns>The business customers.</returns>
    Task<List<BusinessCustomerDto>> GetBusinessCustomersAsync(Guid organizationId);

    /// <summary>
    /// Returns one live business customer with its contacts, or null if not found in the org.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The customer to read.</param>
    /// <returns>The customer, or null.</returns>
    Task<BusinessCustomerDto?> GetBusinessCustomerByIdAsync(Guid organizationId, Guid customerId);

    /// <summary>
    /// Creates a business customer. Throws BadRequestException for invalid fields (blank names, bad
    /// email, unknown billing terms, negative credit limit, a home store outside the org) and
    /// ConflictException for an email another customer in the org already uses.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="request">The fields to save.</param>
    /// <returns>The created customer.</returns>
    Task<BusinessCustomerDto> CreateBusinessCustomerAsync(Guid organizationId, SaveBusinessCustomerRequest request);

    /// <summary>
    /// Replaces a business customer's editable fields (same validation as create). Deactivating the
    /// account revokes every contact's portal login.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The customer to update.</param>
    /// <param name="request">The fields to save.</param>
    /// <returns>The updated customer, or null if not found in the org.</returns>
    Task<BusinessCustomerDto?> UpdateBusinessCustomerAsync(Guid organizationId, Guid customerId, SaveBusinessCustomerRequest request);

    /// <summary>
    /// Adds a contact to a business customer. Throws BadRequestException for a blank name or bad email.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="request">The contact's fields.</param>
    /// <returns>The created contact, or null if the customer isn't found in the org.</returns>
    Task<CustomerContactDto?> CreateContactAsync(Guid organizationId, Guid customerId, SaveCustomerContactRequest request);

    /// <summary>
    /// Replaces a contact's editable fields. Deactivating a contact revokes their portal login. Throws
    /// BadRequestException for invalid fields, or for removing the email of a contact who has portal
    /// access, and ConflictException if the email is already another contact's portal login.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact to update.</param>
    /// <param name="request">The contact's fields.</param>
    /// <returns>The updated contact, or null if not found.</returns>
    Task<CustomerContactDto?> UpdateContactAsync(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactRequest request);

    /// <summary>
    /// Grants a contact a dealer-portal login, or resets an existing one (ending its sessions), and emails
    /// them a one-time set-password link. Only an active contact with an email, on an active business
    /// customer, can get one (BadRequestException otherwise); ConflictException if the email is already
    /// another contact's portal login.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <param name="sentByUserId">The staff member granting it.</param>
    /// <returns>The contact and how the invite email went, or null if not found.</returns>
    Task<(CustomerContactDto Contact, InviteResultDto Invite)?> GrantPortalAccessAsync(Guid organizationId, Guid customerId, Guid contactId, Guid sentByUserId);

    /// <summary>
    /// Revokes a contact's dealer-portal login. Revoking a contact without one is a no-op.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <returns>The contact, or null if not found.</returns>
    Task<CustomerContactDto?> RevokePortalAccessAsync(Guid organizationId, Guid customerId, Guid contactId);
}
