using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class DealerAuthRepository : BaseRepository, IDealerAuthRepository
{
    // A login is live only while every link is: contact active with a credential, customer an active
    // BUSINESS, neither soft-deleted.
    private const string LivePortalLoginSelect = """
        SELECT
            cc.customer_contact_id AS CustomerContactId,
            cc.name AS ContactName,
            cc.email AS Email,
            cc.organization_id AS OrganizationId,
            o.name AS OrganizationName,
            (SELECT l.updated_at FROM organization_logo l WHERE l.organization_id = o.organization_id AND l.variant = 'LIGHT') AS OrganizationLogoUpdatedAt,
            (SELECT l.updated_at FROM organization_logo l WHERE l.organization_id = o.organization_id AND l.variant = 'DARK') AS OrganizationDarkLogoUpdatedAt,
            c.customer_id AS CustomerId,
            c.name AS BusinessName,
            c.home_store_id AS HomeStoreId,
            s.name AS HomeStoreName,
            c.price_tier_id AS PriceTierId,
            cc.password_hash AS PasswordHash,
            cc.failed_login_attempts AS FailedLoginAttempts,
            cc.locked_until AS LockedUntil
        FROM customer_contact cc
        JOIN customer c ON c.customer_id = cc.customer_id
        JOIN organization o ON o.organization_id = cc.organization_id AND NOT o.is_deleted
        LEFT JOIN store s ON s.store_id = c.home_store_id AND NOT s.is_deleted
        WHERE cc.password_hash IS NOT NULL
          AND cc.is_active
          AND NOT cc.is_deleted
          AND c.customer_type = 'BUSINESS'
          AND c.is_active
          AND NOT c.is_deleted
        """;

    public DealerAuthRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<DealerContactAuthEntity>> GetPortalLoginsByEmailAsync(string email)
    {
        const string sql = $"""
            {LivePortalLoginSelect}
              AND lower(cc.email) = @email
            ORDER BY o.name
            """;

        return QueryUnscopedAsync<DealerContactAuthEntity>(sql, new { email });
    }

    /// <inheritdoc />
    public Task<DealerContactAuthEntity?> GetPortalLoginByIdAsync(Guid contactId)
    {
        const string sql = $"""
            {LivePortalLoginSelect}
              AND cc.customer_contact_id = @contactId
            """;

        return QuerySingleOrDefaultUnscopedAsync<DealerContactAuthEntity>(sql, new { contactId });
    }

    /// <inheritdoc />
    public Task RecordFailedLoginAsync(Guid organizationId, Guid contactId, int threshold, DateTimeOffset lockedUntil)
    {
        // One statement, so concurrent wrong guesses can't each read a stale count and skip the lock.
        const string sql = """
            UPDATE customer_contact
            SET failed_login_attempts = failed_login_attempts + 1,
                locked_until = CASE WHEN failed_login_attempts + 1 >= @threshold THEN @lockedUntil ELSE locked_until END
            WHERE customer_contact_id = @contactId
              AND organization_id = @organizationId
            """;

        return ExecuteAsync(organizationId, sql, new { threshold, lockedUntil, contactId, organizationId });
    }

    /// <inheritdoc />
    public async Task RecordSuccessfulLoginAsync(Guid organizationId, Guid contactId)
    {
        const string sql = """
            UPDATE customer_contact
            SET failed_login_attempts = 0,
                locked_until = NULL
            WHERE customer_contact_id = @contactId
              AND organization_id = @organizationId
              AND (failed_login_attempts <> 0 OR locked_until IS NOT NULL)
            """;

        // Usage insight only (platform console), in its own statement so it can never stop a sign-in.
        const string lastLoginSql = """
            UPDATE customer_contact SET last_login_at = now()
            WHERE customer_contact_id = @contactId AND organization_id = @organizationId
            """;

        await ExecuteAsync(organizationId, sql, new { contactId, organizationId });
        try
        {
            await ExecuteAsync(organizationId, lastLoginSql, new { contactId, organizationId });
        }
        catch (Exception)
        {
        }
    }
}
