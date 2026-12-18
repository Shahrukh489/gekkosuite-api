using Dapper;
using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class AccountSetupRepository : BaseRepository, IAccountSetupRepository
{
    public AccountSetupRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<AccountSetupTargetEntity?> GetStaffTargetAsync(Guid organizationId, Guid userId)
    {
        const string sql = """
            SELECT
                u.email AS Email,
                u.first_name AS Name,
                o.name AS OrganizationName,
                NULL AS BusinessName
            FROM user_account u
            JOIN organization o ON o.organization_id = u.organization_id
            WHERE u.user_id = @userId
              AND u.organization_id = @organizationId
              AND u.is_active
              AND NOT u.is_deleted
            """;

        return QuerySingleOrDefaultAsync<AccountSetupTargetEntity>(organizationId, sql, new { userId, organizationId });
    }

    /// <inheritdoc />
    public Task<AccountSetupTargetEntity?> GetDealerTargetAsync(Guid organizationId, Guid customerId, Guid contactId)
    {
        const string sql = """
            SELECT
                cc.email AS Email,
                cc.name AS Name,
                o.name AS OrganizationName,
                c.name AS BusinessName
            FROM customer_contact cc
            JOIN customer c ON c.customer_id = cc.customer_id
            JOIN organization o ON o.organization_id = cc.organization_id
            WHERE cc.customer_contact_id = @contactId
              AND cc.customer_id = @customerId
              AND cc.organization_id = @organizationId
              AND cc.email IS NOT NULL
              AND cc.password_hash IS NOT NULL
              AND cc.is_active
              AND NOT cc.is_deleted
              AND c.customer_type = 'BUSINESS'
              AND c.is_active
              AND NOT c.is_deleted
            """;

        return QuerySingleOrDefaultAsync<AccountSetupTargetEntity>(organizationId, sql, new { contactId, customerId, organizationId });
    }

    // Issuing a link voids the account's older unused ones, so only the newest email works.
    private const string VoidOlderTokensSql = """
        UPDATE account_setup_token
        SET used_at = @now
        WHERE used_at IS NULL
          AND organization_id = @organizationId
          AND ((@userId::uuid IS NOT NULL AND user_id = @userId) OR (@contactId::uuid IS NOT NULL AND customer_contact_id = @contactId))
        """;

    private const string InsertTokenSql = """
        INSERT INTO account_setup_token (
            token_hash, purpose, organization_id, user_id, customer_contact_id,
            created_by_user_id, created_at, expires_at
        )
        VALUES (
            @tokenHash, @purpose::account_setup_purpose, @organizationId, @userId, @contactId,
            @createdByUserId, @now, @expiresAt
        )
        """;

    /// <inheritdoc />
    public async Task<bool> TryCreateResetTokenAsync(Guid organizationId, string purpose, Guid? userId, Guid? contactId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt, int maxInLastHour)
    {
        // Locks the account row: a second request for the same account waits here until the first commits.
        const string lockStaffSql = """
            SELECT 1 FROM user_account WHERE user_id = @userId AND organization_id = @organizationId FOR UPDATE
            """;

        const string lockDealerSql = """
            SELECT 1 FROM customer_contact WHERE customer_contact_id = @contactId AND organization_id = @organizationId FOR UPDATE
            """;

        const string countRecentSql = """
            SELECT count(*)::int
            FROM account_setup_token
            WHERE organization_id = @organizationId
              AND purpose IN ('STAFF_RESET', 'DEALER_RESET')
              AND created_at > @since
              AND ((@userId::uuid IS NOT NULL AND user_id = @userId) OR (@contactId::uuid IS NOT NULL AND customer_contact_id = @contactId))
            """;

        var parameters = new { organizationId, purpose, userId, contactId, tokenHash, createdByUserId = (Guid?)null, now, expiresAt, since = now.AddHours(-1) };

        return await RunInTransactionAsync(organizationId, async connection =>
        {
            var locked = (await connection.QueryAsync<int>(userId is not null ? lockStaffSql : lockDealerSql, parameters)).Any();
            if (!locked || await connection.QuerySingleAsync<int>(countRecentSql, parameters) >= maxInLastHour)
            {
                return false;
            }

            await connection.ExecuteAsync(VoidOlderTokensSql, parameters);
            await connection.ExecuteAsync(InsertTokenSql, parameters);
            return true;
        });
    }

    /// <inheritdoc />
    public async Task CreateTokenAsync(Guid organizationId, string purpose, Guid? userId, Guid? contactId, string tokenHash, Guid? createdByUserId, DateTimeOffset now, DateTimeOffset expiresAt)
    {
        var parameters = new { organizationId, purpose, userId, contactId, tokenHash, createdByUserId, now, expiresAt };

        await RunInTransactionAsync(organizationId, async connection =>
        {
            await connection.ExecuteAsync(VoidOlderTokensSql, parameters);
            return await connection.ExecuteAsync(InsertTokenSql, parameters);
        });
    }

    /// <inheritdoc />
    public Task<AccountSetupTokenEntity?> GetLiveTokenAsync(string tokenHash, DateTimeOffset now)
    {
        // The account must still be eligible: a deactivated user, or a dealer contact whose access was
        // revoked after the email went out, can't use an old link.
        const string sql = """
            SELECT
                t.account_setup_token_id AS AccountSetupTokenId,
                t.purpose::text AS Purpose,
                t.organization_id AS OrganizationId,
                COALESCE(u.email, cc.email) AS Email,
                COALESCE(u.first_name, cc.name) AS Name,
                o.name AS OrganizationName
            FROM account_setup_token t
            JOIN organization o ON o.organization_id = t.organization_id
            LEFT JOIN user_account u ON u.user_id = t.user_id AND u.is_active AND NOT u.is_deleted
            LEFT JOIN customer_contact cc ON cc.customer_contact_id = t.customer_contact_id
                AND cc.is_active AND NOT cc.is_deleted AND cc.password_hash IS NOT NULL
            LEFT JOIN customer c ON c.customer_id = cc.customer_id AND c.is_active AND NOT c.is_deleted
            WHERE t.token_hash = @tokenHash
              AND t.used_at IS NULL
              AND t.expires_at > @now
              AND (u.user_id IS NOT NULL OR c.customer_id IS NOT NULL)
            """;

        return QuerySingleOrDefaultUnscopedAsync<AccountSetupTokenEntity>(sql, new { tokenHash, now });
    }

    /// <inheritdoc />
    public async Task<bool> CompleteAsync(Guid organizationId, Guid tokenId, string passwordHash, DateTimeOffset now)
    {
        // Claiming the row first (used_at IS NULL in the WHERE) means two simultaneous submits of the same
        // link can't both set a password — the second claims nothing.
        const string claimSql = """
            UPDATE account_setup_token
            SET used_at = @now
            WHERE account_setup_token_id = @tokenId
              AND organization_id = @organizationId
              AND used_at IS NULL
              AND expires_at > @now
            RETURNING user_id AS UserId, customer_contact_id AS ContactId
            """;

        const string staffSql = """
            UPDATE user_account
            SET password = @passwordHash, updated_at = @now
            WHERE user_id = @userId
              AND organization_id = @organizationId
              AND is_active
              AND NOT is_deleted
            """;

        const string dealerSql = """
            UPDATE customer_contact cc
            SET password_hash = @passwordHash,
                failed_login_attempts = 0,
                locked_until = NULL,
                updated_at = @now
            FROM customer c
            WHERE cc.customer_contact_id = @contactId
              AND cc.organization_id = @organizationId
              AND c.customer_id = cc.customer_id
              AND cc.is_active
              AND NOT cc.is_deleted
              AND cc.password_hash IS NOT NULL
              AND c.is_active
              AND NOT c.is_deleted
            """;

        try
        {
            return await RunInTransactionAsync(organizationId, async connection =>
            {
                ClaimedToken? claimed = await connection.QuerySingleOrDefaultAsync<ClaimedToken>(claimSql, new { tokenId, organizationId, now });
                if (claimed is null)
                {
                    return false;
                }

                var updated = claimed.UserId is Guid userId
                    ? await connection.ExecuteAsync(staffSql, new { passwordHash, now, userId, organizationId })
                    : await connection.ExecuteAsync(dealerSql, new { passwordHash, now, contactId = claimed.ContactId, organizationId });

                // The account stopped being eligible after the link was read. Throwing rolls the claim back
                // with it, so the link isn't burned for nothing.
                if (updated == 0)
                {
                    throw new TargetNoLongerEligibleException();
                }

                return true;
            });
        }
        catch (TargetNoLongerEligibleException)
        {
            return false;
        }
    }

    /// <summary>The account a claimed link points at — exactly one of the two is set.</summary>
    private sealed class ClaimedToken
    {
        /// <summary>The staff user, for STAFF_INVITE.</summary>
        public Guid? UserId { get; set; }

        /// <summary>The dealer contact, for DEALER_INVITE.</summary>
        public Guid? ContactId { get; set; }
    }

    /// <summary>Rolls back a link claim whose account is no longer eligible.</summary>
    private sealed class TargetNoLongerEligibleException : Exception
    {
    }
}
