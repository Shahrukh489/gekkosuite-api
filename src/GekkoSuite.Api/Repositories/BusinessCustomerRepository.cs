using Dapper;
using Npgsql;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;

namespace GekkoSuite.Api.Repositories;

public class BusinessCustomerRepository : BaseRepository, IBusinessCustomerRepository
{
    // Shared SELECT list for a business customer: the customer row, its detail, home store name, and
    // live contact counts. Only ever read with "FROM customer c JOIN customer_business_detail d".
    private const string BusinessCustomerColumns = """
        c.customer_id AS CustomerId,
        c.organization_id AS OrganizationId,
        c.name AS Name,
        d.legal_business_name AS LegalBusinessName,
        c.email AS Email,
        c.phone AS Phone,
        c.address_line1 AS AddressLine1,
        c.address_line2 AS AddressLine2,
        c.city AS City,
        c.state AS State,
        c.postal_code AS PostalCode,
        c.country AS Country,
        d.tax_id AS TaxId,
        d.billing_terms AS BillingTerms,
        d.credit_limit AS CreditLimit,
        d.purchase_order_required AS PurchaseOrderRequired,
        c.home_store_id AS HomeStoreId,
        s.name AS HomeStoreName,
        c.price_tier_id AS PriceTierId,
        pt.name AS PriceTierName,
        c.notes AS Notes,
        c.is_active AS IsActive,
        (SELECT count(*) FROM customer_contact cc WHERE cc.customer_id = c.customer_id AND NOT cc.is_deleted)::int AS ContactCount,
        (SELECT count(*) FROM customer_contact cc WHERE cc.customer_id = c.customer_id AND NOT cc.is_deleted AND cc.password_hash IS NOT NULL)::int AS PortalContactCount,
        c.created_at AS CreatedAt,
        c.updated_at AS UpdatedAt
        """;

    // The password hash itself is never selected — only whether one exists.
    private const string ContactColumns = """
        customer_contact_id AS CustomerContactId,
        customer_id AS CustomerId,
        name AS Name,
        title AS Title,
        email AS Email,
        phone AS Phone,
        is_primary AS IsPrimary,
        is_active AS IsActive,
        (password_hash IS NOT NULL) AS HasPortalAccess,
        created_at AS CreatedAt,
        updated_at AS UpdatedAt
        """;

    public BusinessCustomerRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<BusinessCustomerEntity>> GetBusinessCustomersAsync(Guid organizationId)
    {
        const string sql = $"""
            SELECT {BusinessCustomerColumns}
            FROM customer c
            JOIN customer_business_detail d ON d.customer_id = c.customer_id
            LEFT JOIN store s ON s.store_id = c.home_store_id
            LEFT JOIN price_tier pt ON pt.price_tier_id = c.price_tier_id
            WHERE c.organization_id = @organizationId
              AND c.customer_type = 'BUSINESS'
              AND NOT c.is_deleted
            ORDER BY c.name
            """;

        return QueryAsync<BusinessCustomerEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<BusinessCustomerEntity?> GetBusinessCustomerByIdAsync(Guid organizationId, Guid customerId)
    {
        const string sql = $"""
            SELECT {BusinessCustomerColumns}
            FROM customer c
            JOIN customer_business_detail d ON d.customer_id = c.customer_id
            LEFT JOIN store s ON s.store_id = c.home_store_id
            LEFT JOIN price_tier pt ON pt.price_tier_id = c.price_tier_id
            WHERE c.customer_id = @customerId
              AND c.organization_id = @organizationId
              AND c.customer_type = 'BUSINESS'
              AND NOT c.is_deleted
            """;

        return QuerySingleOrDefaultAsync<BusinessCustomerEntity>(organizationId, sql, new { customerId, organizationId });
    }

    /// <inheritdoc />
    public async Task CreateBusinessCustomerAsync(Guid organizationId, Guid customerId, SaveBusinessCustomerDto dto, DateTimeOffset now)
    {
        const string sql = """
            WITH ins_customer AS (
                INSERT INTO customer (
                    customer_id, organization_id, customer_type, name, email, phone,
                    address_line1, address_line2, city, state, postal_code, country,
                    home_store_id, price_tier_id, notes, is_active, created_at, updated_at, is_deleted
                )
                VALUES (
                    @customerId, @organizationId, 'BUSINESS', @Name, @Email, @Phone,
                    @AddressLine1, @AddressLine2, @City, @State, @PostalCode, @Country,
                    @HomeStoreId, @PriceTierId, @Notes, @IsActive, @now, @now, FALSE
                )
                RETURNING customer_id
            )
            INSERT INTO customer_business_detail (customer_id, legal_business_name, tax_id, billing_terms, credit_limit, purchase_order_required)
            SELECT customer_id, @LegalBusinessName, @TaxId, @billingTermsText, @CreditLimit, @PurchaseOrderRequired
            FROM ins_customer
            """;

        try
        {
            await ExecuteAsync(organizationId, sql, CustomerParameters(organizationId, customerId, dto, now));
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Another customer already uses this email.");
        }
    }

    /// <inheritdoc />
    public async Task<bool> UpdateBusinessCustomerAsync(Guid organizationId, Guid customerId, SaveBusinessCustomerDto dto, DateTimeOffset now)
    {
        const string updateCustomerSql = """
            UPDATE customer
            SET name = @Name,
                email = @Email,
                phone = @Phone,
                address_line1 = @AddressLine1,
                address_line2 = @AddressLine2,
                city = @City,
                state = @State,
                postal_code = @PostalCode,
                country = @Country,
                home_store_id = @HomeStoreId,
                price_tier_id = @PriceTierId,
                notes = @Notes,
                is_active = @IsActive,
                updated_at = @now
            WHERE customer_id = @customerId
              AND organization_id = @organizationId
              AND customer_type = 'BUSINESS'
              AND NOT is_deleted
            """;

        const string updateDetailSql = """
            UPDATE customer_business_detail
            SET legal_business_name = @LegalBusinessName,
                tax_id = @TaxId,
                billing_terms = @billingTermsText,
                credit_limit = @CreditLimit,
                purchase_order_required = @PurchaseOrderRequired
            WHERE customer_id = @customerId
            """;

        // An inactive dealer keeps its contacts (and their order history), but none of them can log in.
        const string revokeAllSql = """
            UPDATE customer_contact
            SET password_hash = NULL, updated_at = @now
            WHERE customer_id = @customerId
              AND organization_id = @organizationId
              AND password_hash IS NOT NULL
            """;

        var parameters = CustomerParameters(organizationId, customerId, dto, now);

        try
        {
            return await RunInTransactionAsync(organizationId, async connection =>
            {
                var updated = await connection.ExecuteAsync(updateCustomerSql, parameters);
                if (updated == 0)
                {
                    return false;
                }

                await connection.ExecuteAsync(updateDetailSql, parameters);

                if (!dto.IsActive)
                {
                    await connection.ExecuteAsync(revokeAllSql, parameters);
                }

                return true;
            });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Another customer already uses this email.");
        }
    }

    /// <inheritdoc />
    public Task<IEnumerable<CustomerContactEntity>> GetContactsAsync(Guid organizationId, Guid customerId)
    {
        const string sql = $"""
            SELECT {ContactColumns}
            FROM customer_contact
            WHERE customer_id = @customerId
              AND organization_id = @organizationId
              AND NOT is_deleted
            ORDER BY is_primary DESC, name
            """;

        return QueryAsync<CustomerContactEntity>(organizationId, sql, new { customerId, organizationId });
    }

    /// <inheritdoc />
    public Task<CustomerContactEntity?> GetContactByIdAsync(Guid organizationId, Guid customerId, Guid contactId)
    {
        const string sql = $"""
            SELECT {ContactColumns}
            FROM customer_contact
            WHERE customer_contact_id = @contactId
              AND customer_id = @customerId
              AND organization_id = @organizationId
              AND NOT is_deleted
            """;

        return QuerySingleOrDefaultAsync<CustomerContactEntity>(organizationId, sql, new { contactId, customerId, organizationId });
    }

    /// <inheritdoc />
    public async Task CreateContactAsync(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactDto dto, DateTimeOffset now)
    {
        const string insertSql = """
            INSERT INTO customer_contact (
                customer_contact_id, customer_id, organization_id, name, title, email, phone,
                is_primary, is_active, created_at, updated_at, is_deleted
            )
            VALUES (
                @contactId, @customerId, @organizationId, @Name, @Title, @Email, @Phone,
                @IsPrimary, @IsActive, @now, @now, FALSE
            )
            """;

        var parameters = ContactParameters(organizationId, customerId, contactId, dto, now);

        await RunInTransactionAsync(organizationId, async connection =>
        {
            if (dto.IsPrimary)
            {
                await DemotePrimaryAsync(connection, parameters);
            }

            return await connection.ExecuteAsync(insertSql, parameters);
        });
    }

    /// <inheritdoc />
    public async Task<bool> UpdateContactAsync(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactDto dto, DateTimeOffset now)
    {
        // Deactivating a contact also revokes their portal login; reactivating does not restore it.
        const string updateSql = """
            UPDATE customer_contact
            SET name = @Name,
                title = @Title,
                email = @Email,
                phone = @Phone,
                is_primary = @IsPrimary,
                is_active = @IsActive,
                password_hash = CASE WHEN @IsActive THEN password_hash ELSE NULL END,
                updated_at = @now
            WHERE customer_contact_id = @contactId
              AND customer_id = @customerId
              AND organization_id = @organizationId
              AND NOT is_deleted
            """;

        var parameters = ContactParameters(organizationId, customerId, contactId, dto, now);

        try
        {
            return await RunInTransactionAsync(organizationId, async connection =>
            {
                if (dto.IsPrimary)
                {
                    await DemotePrimaryAsync(connection, parameters);
                }

                return await connection.ExecuteAsync(updateSql, parameters) > 0;
            });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("This email is already another dealer contact's portal login in your organization.");
        }
    }

    /// <inheritdoc />
    public async Task<bool> SetContactPasswordHashAsync(Guid organizationId, Guid customerId, Guid contactId, string? passwordHash, DateTimeOffset now)
    {
        const string sql = """
            UPDATE customer_contact
            SET password_hash = @passwordHash,
                -- a newly issued (or revoked) credential starts with a clean slate
                failed_login_attempts = 0,
                locked_until = NULL,
                updated_at = @now
            WHERE customer_contact_id = @contactId
              AND customer_id = @customerId
              AND organization_id = @organizationId
              AND NOT is_deleted
            """;

        try
        {
            return await ExecuteAsync(organizationId, sql, new { passwordHash, now, contactId, customerId, organizationId }) > 0;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("This email is already another dealer contact's portal login in your organization.");
        }
    }

    /// <summary>
    /// Clears the primary flag on the customer's other contacts. Runs before a contact is made primary:
    /// the one-primary unique index is checked row by row, so the old primary must go first.
    /// </summary>
    /// <param name="connection">The open connection inside the caller's transaction.</param>
    /// <param name="parameters">Must carry contactId, customerId, organizationId and now.</param>
    private static Task<int> DemotePrimaryAsync(NpgsqlConnection connection, object parameters)
    {
        const string sql = """
            UPDATE customer_contact
            SET is_primary = FALSE, updated_at = @now
            WHERE customer_id = @customerId
              AND organization_id = @organizationId
              AND customer_contact_id <> @contactId
              AND is_primary
            """;

        return connection.ExecuteAsync(sql, parameters);
    }

    /// <summary>
    /// Builds the Dapper parameters for a customer write: the dto's fields plus ids, time and billing terms as text.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The customer being written.</param>
    /// <param name="dto">The validated fields.</param>
    /// <param name="now">Write time (UTC).</param>
    /// <returns>The parameter bag.</returns>
    private static DynamicParameters CustomerParameters(Guid organizationId, Guid customerId, SaveBusinessCustomerDto dto, DateTimeOffset now)
    {
        var parameters = new DynamicParameters(dto);
        parameters.Add("organizationId", organizationId);
        parameters.Add("customerId", customerId);
        parameters.Add("now", now);
        parameters.Add("billingTermsText", dto.BillingTerms.ToString());

        return parameters;
    }

    /// <summary>
    /// Builds the Dapper parameters for a contact write: the dto's fields plus ids and time.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact being written.</param>
    /// <param name="dto">The validated fields.</param>
    /// <param name="now">Write time (UTC).</param>
    /// <returns>The parameter bag.</returns>
    private static DynamicParameters ContactParameters(Guid organizationId, Guid customerId, Guid contactId, SaveCustomerContactDto dto, DateTimeOffset now)
    {
        var parameters = new DynamicParameters(dto);
        parameters.Add("organizationId", organizationId);
        parameters.Add("customerId", customerId);
        parameters.Add("contactId", contactId);
        parameters.Add("now", now);

        return parameters;
    }
}
