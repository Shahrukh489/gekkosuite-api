using System.Net.Mail;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Staff-side management of business (dealer) customers, their contacts, and contacts' dealer-portal
/// logins (docs/dealer-portal.md, "Granting and revoking portal access"). Service layer of the
/// defense-in-depth rules — the 1_0_11.sql triggers are the backstop.
/// </summary>
public class BusinessCustomerService : IBusinessCustomerService
{
    private readonly IBusinessCustomerRepository _businessCustomerRepository;
    private readonly IStoreRepository _storeRepository;
    private readonly IPriceTierRepository _priceTierRepository;
    private readonly IAccountSetupService _accountSetupService;

    public BusinessCustomerService(IBusinessCustomerRepository businessCustomerRepository, IStoreRepository storeRepository, IPriceTierRepository priceTierRepository, IAccountSetupService accountSetupService)
    {
        _businessCustomerRepository = businessCustomerRepository;
        _storeRepository = storeRepository;
        _priceTierRepository = priceTierRepository;
        _accountSetupService = accountSetupService;
    }

    /// <inheritdoc />
    public async Task<List<BusinessCustomerDto>> GetBusinessCustomersAsync(Guid organizationId)
    {
        IEnumerable<BusinessCustomerEntity> entities = await _businessCustomerRepository.GetBusinessCustomersAsync(organizationId);
        return entities.Select((entity) => BusinessCustomerDto.FromEntity(entity)).ToList();
    }

    /// <inheritdoc />
    public async Task<BusinessCustomerDto?> GetBusinessCustomerByIdAsync(Guid organizationId, Guid customerId)
    {
        BusinessCustomerEntity? entity = await _businessCustomerRepository.GetBusinessCustomerByIdAsync(organizationId, customerId);
        if (entity is null)
        {
            return null;
        }

        IEnumerable<CustomerContactEntity> contacts = await _businessCustomerRepository.GetContactsAsync(organizationId, customerId);
        return BusinessCustomerDto.FromEntity(entity, contacts);
    }

    /// <inheritdoc />
    public async Task<BusinessCustomerDto> CreateBusinessCustomerAsync(Guid organizationId, SaveBusinessCustomerRequest request)
    {
        SaveBusinessCustomerDto dto = await NormalizeCustomerAsync(organizationId, request);
        var customerId = Guid.NewGuid();

        await _businessCustomerRepository.CreateBusinessCustomerAsync(organizationId, customerId, dto, DateTimeOffset.UtcNow);

        BusinessCustomerDto? created = await GetBusinessCustomerByIdAsync(organizationId, customerId);
        if (created is null)
        {
            throw new InvalidOperationException($"Business customer {customerId} was created but could not be read back.");
        }

        return created;
    }

    /// <inheritdoc />
    public async Task<BusinessCustomerDto?> UpdateBusinessCustomerAsync(Guid organizationId, Guid customerId, SaveBusinessCustomerRequest request)
    {
        SaveBusinessCustomerDto dto = await NormalizeCustomerAsync(organizationId, request);

        var updated = await _businessCustomerRepository.UpdateBusinessCustomerAsync(organizationId, customerId, dto, DateTimeOffset.UtcNow);
        if (!updated)
        {
            return null;
        }

        return await GetBusinessCustomerByIdAsync(organizationId, customerId);
    }

    /// <inheritdoc />
    public async Task<CustomerContactDto?> CreateContactAsync(Guid organizationId, Guid customerId, SaveCustomerContactRequest request)
    {
        SaveCustomerContactDto dto = NormalizeContact(request);

        // Also the IDOR check: a customer outside the caller's org (or not BUSINESS) reads as not found.
        if (await _businessCustomerRepository.GetBusinessCustomerByIdAsync(organizationId, customerId) is null)
        {
            return null;
        }

        var contactId = Guid.NewGuid();
        await _businessCustomerRepository.CreateContactAsync(organizationId, customerId, contactId, dto, DateTimeOffset.UtcNow);

        return await GetContactAsync(organizationId, customerId, contactId);
    }

    /// <inheritdoc />
    public async Task<CustomerContactDto?> UpdateContactAsync(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactRequest request)
    {
        SaveCustomerContactDto dto = NormalizeContact(request);

        CustomerContactEntity? existing = await _businessCustomerRepository.GetContactByIdAsync(organizationId, customerId, contactId);
        if (existing is null)
        {
            return null;
        }

        // The email is the portal login; clearing it would leave a login nobody can sign in with.
        if (existing.HasPortalAccess && dto.IsActive && dto.Email is null)
        {
            throw new BadRequestException("This contact has portal access, so they need an email. Revoke portal access first to remove it.");
        }

        var updated = await _businessCustomerRepository.UpdateContactAsync(organizationId, customerId, contactId, dto, DateTimeOffset.UtcNow);
        if (!updated)
        {
            return null;
        }

        return await GetContactAsync(organizationId, customerId, contactId);
    }

    /// <inheritdoc />
    public async Task<(CustomerContactDto Contact, InviteResultDto Invite)?> GrantPortalAccessAsync(Guid organizationId, Guid customerId, Guid contactId, Guid sentByUserId)
    {
        BusinessCustomerEntity? customer = await _businessCustomerRepository.GetBusinessCustomerByIdAsync(organizationId, customerId);
        if (customer is null)
        {
            return null;
        }

        CustomerContactEntity? contact = await _businessCustomerRepository.GetContactByIdAsync(organizationId, customerId, contactId);
        if (contact is null)
        {
            return null;
        }

        if (!customer.IsActive)
        {
            throw new BadRequestException("This dealer account is inactive. Reactivate it before granting portal access.");
        }

        if (!contact.IsActive)
        {
            throw new BadRequestException("This contact is inactive. Reactivate them before granting portal access.");
        }

        if (string.IsNullOrWhiteSpace(contact.Email))
        {
            throw new BadRequestException("Add an email for this contact first — it's what they sign in with.");
        }

        // Portal access = a password hash on the contact. It starts as the hash of a random password nobody
        // sees; the dealer chooses their own through the emailed set-password link. On a reset this also
        // replaces the old password at once, ending every existing session (DealerAuthService).
        var passwordHash = PasswordHasher.HashPassword(PasswordHasher.GenerateTemporaryPassword());

        var updated = await _businessCustomerRepository.SetContactPasswordHashAsync(organizationId, customerId, contactId, passwordHash, DateTimeOffset.UtcNow);
        if (!updated)
        {
            return null;
        }

        InviteResultDto? invite = await _accountSetupService.SendDealerInviteAsync(organizationId, customerId, contactId, sentByUserId);
        CustomerContactDto? granted = await GetContactAsync(organizationId, customerId, contactId);
        if (granted is null || invite is null)
        {
            return null;
        }

        return (granted, invite);
    }

    /// <inheritdoc />
    public async Task<CustomerContactDto?> RevokePortalAccessAsync(Guid organizationId, Guid customerId, Guid contactId)
    {
        var updated = await _businessCustomerRepository.SetContactPasswordHashAsync(organizationId, customerId, contactId, null, DateTimeOffset.UtcNow);
        if (!updated)
        {
            return null;
        }

        return await GetContactAsync(organizationId, customerId, contactId);
    }

    /// <summary>
    /// Reads one contact back as its client-safe Dto.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <returns>The contact, or null if not found.</returns>
    private async Task<CustomerContactDto?> GetContactAsync(Guid organizationId, Guid customerId, Guid contactId)
    {
        CustomerContactEntity? entity = await _businessCustomerRepository.GetContactByIdAsync(organizationId, customerId, contactId);
        return entity is null ? null : CustomerContactDto.FromEntity(entity);
    }

    /// <summary>
    /// Validates and normalizes a business customer request into the service Dto.
    /// </summary>
    /// <param name="organizationId">The caller's org, which the home store and price tier must belong to.</param>
    /// <param name="request">The incoming fields.</param>
    /// <returns>The validated, normalized fields.</returns>
    private async Task<SaveBusinessCustomerDto> NormalizeCustomerAsync(Guid organizationId, SaveBusinessCustomerRequest request)
    {
        var name = request.Name.Trim();
        var legalBusinessName = request.LegalBusinessName.Trim();

        if (name.Length == 0 || legalBusinessName.Length == 0)
        {
            throw new BadRequestException("A dealer name and legal business name are required.");
        }

        var billingTerms = BillingTerms.DUE_ON_RECEIPT;
        if (!string.IsNullOrWhiteSpace(request.BillingTerms) && !Enum.TryParse(request.BillingTerms.Trim(), ignoreCase: true, out billingTerms))
        {
            throw new BadRequestException($"'{request.BillingTerms}' is not a valid billing term.");
        }

        if (request.CreditLimit is < 0)
        {
            throw new BadRequestException("The credit limit can't be negative.");
        }

        Guid? homeStoreId = request.HomeStoreId == Guid.Empty ? null : request.HomeStoreId;
        if (homeStoreId is not null && await _storeRepository.GetStoreByIdAsync(organizationId, homeStoreId.Value) is null)
        {
            throw new BadRequestException("The selected home store does not belong to this organization.");
        }

        Guid? priceTierId = request.PriceTierId == Guid.Empty ? null : request.PriceTierId;
        if (priceTierId is not null && await _priceTierRepository.GetPriceTierByIdAsync(organizationId, priceTierId.Value) is null)
        {
            throw new BadRequestException("The selected price tier does not belong to this organization.");
        }

        return new SaveBusinessCustomerDto
        {
            Name = name,
            LegalBusinessName = legalBusinessName,
            Email = NormalizeEmail(request.Email),
            Phone = NormalizeOptional(request.Phone),
            AddressLine1 = NormalizeOptional(request.AddressLine1),
            AddressLine2 = NormalizeOptional(request.AddressLine2),
            City = NormalizeOptional(request.City),
            State = NormalizeOptional(request.State),
            PostalCode = NormalizeOptional(request.PostalCode),
            Country = NormalizeOptional(request.Country),
            TaxId = NormalizeOptional(request.TaxId),
            BillingTerms = billingTerms,
            CreditLimit = request.CreditLimit,
            PurchaseOrderRequired = request.PurchaseOrderRequired,
            HomeStoreId = homeStoreId,
            PriceTierId = priceTierId,
            Notes = NormalizeOptional(request.Notes),
            IsActive = request.IsActive,
        };
    }

    /// <summary>
    /// Validates and normalizes a contact request into the service Dto.
    /// </summary>
    /// <param name="request">The incoming fields.</param>
    /// <returns>The validated, normalized fields.</returns>
    private static SaveCustomerContactDto NormalizeContact(SaveCustomerContactRequest request)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            throw new BadRequestException("A contact name is required.");
        }

        return new SaveCustomerContactDto
        {
            Name = name,
            Title = NormalizeOptional(request.Title),
            Email = NormalizeEmail(request.Email),
            Phone = NormalizeOptional(request.Phone),
            IsPrimary = request.IsPrimary,
            IsActive = request.IsActive,
        };
    }

    /// <summary>
    /// Trims and lower-cases an email, turning blank into null. Throws BadRequestException if it isn't a
    /// plain address.
    /// </summary>
    /// <param name="value">The raw email.</param>
    /// <returns>The normalized email, or null.</returns>
    private static string? NormalizeEmail(string? value)
    {
        string? email = NormalizeOptional(value)?.ToLowerInvariant();
        if (email is null)
        {
            return null;
        }

        // MailAddress also accepts "Name <a@b.c>"; requiring the parsed address to equal the input rules that out.
        if (!MailAddress.TryCreate(email, out MailAddress? parsed) || parsed.Address != email)
        {
            throw new BadRequestException($"'{email}' is not a valid email address.");
        }

        return email;
    }

    /// <summary>
    /// Trims a string field and turns blank into null, so an empty form field clears rather than sets
    /// the value to whitespace.
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <returns>The trimmed value, or null.</returns>
    private static string? NormalizeOptional(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim();

        return trimmed.Length == 0 ? null : trimmed;
    }
}
