using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface IBusinessCustomerRepository
{
    /// <summary>
    /// Lists the org's live BUSINESS customers, by name, with contact counts and home store name.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <returns>The business customers.</returns>
    Task<IEnumerable<BusinessCustomerEntity>> GetBusinessCustomersAsync(Guid organizationId);

    /// <summary>
    /// Finds one live BUSINESS customer in the org, or null.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The customer to find.</param>
    /// <returns>The customer, or null if none matches.</returns>
    Task<BusinessCustomerEntity?> GetBusinessCustomerByIdAsync(Guid organizationId, Guid customerId);

    /// <summary>
    /// Creates a BUSINESS customer and its business detail row together.
    /// Throws ConflictException if another live customer in the org has the same email.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The new customer's id.</param>
    /// <param name="dto">The validated fields.</param>
    /// <param name="now">Creation time (UTC).</param>
    Task CreateBusinessCustomerAsync(Guid organizationId, Guid customerId, SaveBusinessCustomerDto dto, DateTimeOffset now);

    /// <summary>
    /// Replaces a live BUSINESS customer's editable fields and business detail. Deactivating the account
    /// also revokes every contact's portal login, in the same transaction.
    /// Throws ConflictException if another live customer in the org has the same email.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The customer to update.</param>
    /// <param name="dto">The validated fields.</param>
    /// <param name="now">Update time (UTC).</param>
    /// <returns>True if a live business customer was updated, false if none matched.</returns>
    Task<bool> UpdateBusinessCustomerAsync(Guid organizationId, Guid customerId, SaveBusinessCustomerDto dto, DateTimeOffset now);

    /// <summary>
    /// Lists a customer's live contacts, primary first, then by name.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <returns>The contacts.</returns>
    Task<IEnumerable<CustomerContactEntity>> GetContactsAsync(Guid organizationId, Guid customerId);

    /// <summary>
    /// Finds one live contact on the given customer, or null.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact to find.</param>
    /// <returns>The contact, or null if none matches.</returns>
    Task<CustomerContactEntity?> GetContactByIdAsync(Guid organizationId, Guid customerId, Guid contactId);

    /// <summary>
    /// Adds a contact to a business customer. When the new contact is primary, the previous primary is
    /// demoted in the same transaction.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The new contact's id.</param>
    /// <param name="dto">The validated fields.</param>
    /// <param name="now">Creation time (UTC).</param>
    Task CreateContactAsync(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactDto dto, DateTimeOffset now);

    /// <summary>
    /// Replaces a live contact's editable fields. Making it primary demotes the previous primary, and
    /// deactivating it revokes its portal login, in the same transaction.
    /// Throws ConflictException if the new email is another contact's portal login.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact to update.</param>
    /// <param name="dto">The validated fields.</param>
    /// <param name="now">Update time (UTC).</param>
    /// <returns>True if a live contact was updated, false if none matched.</returns>
    Task<bool> UpdateContactAsync(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactDto dto, DateTimeOffset now);

    /// <summary>
    /// Sets (grant/reset) or clears (revoke) a live contact's portal password hash.
    /// Throws ConflictException if the contact's email is already another contact's portal login.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <param name="passwordHash">The new hash, or null to revoke.</param>
    /// <param name="now">Update time (UTC).</param>
    /// <returns>True if a live contact was updated, false if none matched.</returns>
    Task<bool> SetContactPasswordHashAsync(Guid organizationId, Guid customerId, Guid contactId, string? passwordHash, DateTimeOffset now);
}
