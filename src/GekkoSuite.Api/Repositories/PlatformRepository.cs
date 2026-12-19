using Dapper;
using Npgsql;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class PlatformRepository : BaseRepository, IPlatformRepository
{
    // The built-in Org Admin role (1_0_31): the owner's role in every new organization.
    private static readonly Guid OrgAdminRoleId = Guid.Parse("40000000-0000-0000-0000-000000000003");

    private const string AdminColumns = """
        platform_admin_id AS PlatformAdminId,
        email AS Email,
        name AS Name,
        password_hash AS PasswordHash,
        is_active AS IsActive,
        failed_login_attempts AS FailedLoginAttempts,
        locked_until AS LockedUntil,
        last_login_at AS LastLoginAt
        """;

    public PlatformRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<PlatformAdminEntity?> GetAdminByEmailAsync(string email)
    {
        string sql = $"SELECT {AdminColumns} FROM platform_admin WHERE email = @email";

        return QuerySingleOrDefaultPlatformAsync<PlatformAdminEntity>(sql, new { email });
    }

    /// <inheritdoc />
    public Task<PlatformAdminEntity?> GetAdminByIdAsync(Guid platformAdminId)
    {
        string sql = $"SELECT {AdminColumns} FROM platform_admin WHERE platform_admin_id = @platformAdminId";

        return QuerySingleOrDefaultPlatformAsync<PlatformAdminEntity>(sql, new { platformAdminId });
    }

    /// <inheritdoc />
    public Task RecordFailedLoginAsync(Guid platformAdminId, int threshold, DateTimeOffset lockUntil)
    {
        // A lock restarts the count, so the next lock needs another full run of wrong passwords.
        const string sql = """
            UPDATE platform_admin
            SET failed_login_attempts = CASE WHEN failed_login_attempts + 1 >= @threshold THEN 0 ELSE failed_login_attempts + 1 END,
                locked_until = CASE WHEN failed_login_attempts + 1 >= @threshold THEN @lockUntil ELSE locked_until END,
                updated_at = now()
            WHERE platform_admin_id = @platformAdminId
            """;

        return ExecutePlatformAsync(sql, new { platformAdminId, threshold, lockUntil });
    }

    /// <inheritdoc />
    public Task RecordSuccessfulLoginAsync(Guid platformAdminId)
    {
        const string sql = """
            UPDATE platform_admin
            SET failed_login_attempts = 0, locked_until = NULL, last_login_at = now()
            WHERE platform_admin_id = @platformAdminId
            """;

        return ExecutePlatformAsync(sql, new { platformAdminId });
    }

    /// <inheritdoc />
    public Task<PlatformAdminEntity?> GetAdminBySetupTokenAsync(string tokenHash, DateTimeOffset now)
    {
        string sql = $"""
            SELECT {AdminColumns}
            FROM platform_admin
            WHERE setup_token_hash = @tokenHash
              AND setup_token_expires_at > @now
              AND is_active
            """;

        return QuerySingleOrDefaultPlatformAsync<PlatformAdminEntity>(sql, new { tokenHash, now });
    }

    /// <inheritdoc />
    public async Task<bool> CompleteSetupAsync(Guid platformAdminId, string tokenHash, string passwordHash, DateTimeOffset now)
    {
        // Re-checks the link in the same statement, so two submits of one link can't both set a password.
        const string sql = """
            UPDATE platform_admin
            SET password_hash = @passwordHash,
                setup_token_hash = NULL,
                setup_token_expires_at = NULL,
                failed_login_attempts = 0,
                locked_until = NULL,
                updated_at = @now
            WHERE platform_admin_id = @platformAdminId
              AND setup_token_hash = @tokenHash
              AND setup_token_expires_at > @now
              AND is_active
            """;

        return await ExecutePlatformAsync(sql, new { platformAdminId, tokenHash, passwordHash, now }) == 1;
    }

    /// <inheritdoc />
    public Task<IEnumerable<PlatformOrganizationRefEntity>> GetOrganizationsAsync()
    {
        const string sql = """
            SELECT organization_id AS OrganizationId, name AS Name
            FROM organization
            WHERE NOT is_deleted
            ORDER BY created_at DESC
            """;

        return QueryUnscopedAsync<PlatformOrganizationRefEntity>(sql);
    }

    /// <inheritdoc />
    public Task<PlatformOrganizationRefEntity?> GetOrganizationAsync(Guid organizationId)
    {
        const string sql = """
            SELECT organization_id AS OrganizationId, name AS Name
            FROM organization
            WHERE organization_id = @organizationId
              AND NOT is_deleted
            """;

        return QuerySingleOrDefaultUnscopedAsync<PlatformOrganizationRefEntity>(sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<TenantSummaryEntity?> GetTenantSummaryAsync(Guid organizationId, DateTimeOffset since, DateTimeOffset previousSince)
    {
        // Every table here is under RLS with this organization stamped, so the subqueries need no org filter of
        // their own; the WHERE on organization is only to return null for a wrong id.
        const string sql = """
            SELECT
                o.organization_id AS OrganizationId,
                o.name AS Name,
                o.description AS Description,
                o.billing_status::text AS BillingStatus,
                o.created_at AS CreatedAt,
                (SELECT count(*) FROM store s WHERE NOT s.is_deleted)::int AS StoreCount,
                (SELECT count(*) FROM user_account u WHERE NOT u.is_deleted AND u.is_active)::int AS UserCount,
                (SELECT count(*) FROM user_account u WHERE NOT u.is_deleted AND u.last_login_at >= @since)::int AS ActiveUserCount,
                (SELECT max(u.last_login_at) FROM user_account u) AS LastStaffLoginAt,
                (SELECT count(*) FROM customer c WHERE c.customer_type = 'BUSINESS' AND NOT c.is_deleted)::int AS DealerCount,
                (SELECT max(cc.last_login_at) FROM customer_contact cc) AS LastDealerLoginAt,
                (SELECT count(*) FROM store_product p WHERE NOT p.is_deleted)::int AS ProductCount,
                (SELECT count(*) FROM sales_order so WHERE so.status <> 'VOIDED' AND so.created_at >= @since)::int AS OrderCount,
                (SELECT count(*) FROM sales_order so WHERE so.status <> 'VOIDED' AND so.created_at >= @since AND so.channel = 'DEALER_PORTAL')::int AS DealerOrderCount,
                (SELECT coalesce(sum(so.total), 0) FROM sales_order so WHERE so.status <> 'VOIDED' AND so.created_at >= @since) AS Sales,
                (SELECT coalesce(sum(so.total), 0) FROM sales_order so WHERE so.status <> 'VOIDED' AND so.created_at >= @previousSince AND so.created_at < @since) AS PreviousSales,
                (SELECT coalesce(sum(so.total), 0) FROM sales_order so WHERE so.status <> 'VOIDED') AS LifetimeSales,
                (SELECT max(so.created_at) FROM sales_order so) AS LastOrderAt,
                EXISTS (SELECT 1 FROM organization_payment_account pa WHERE pa.charges_enabled) AS StripeConnected,
                EXISTS (SELECT 1 FROM organization_shipping_account sa) AS EasyPostConnected,
                owner.user_id AS OwnerUserId,
                owner.first_name || ' ' || owner.last_name AS OwnerName,
                owner.email AS OwnerEmail,
                coalesce(owner.password LIKE '%:%', FALSE) AS OwnerHasPassword
            FROM organization o
            LEFT JOIN user_account owner ON owner.is_org_owner AND NOT owner.is_deleted
            WHERE o.organization_id = @organizationId
            """;

        return QuerySingleOrDefaultAsync<TenantSummaryEntity>(organizationId, sql, new { organizationId, since, previousSince });
    }

    /// <inheritdoc />
    public Task<IEnumerable<TenantSubscriptionEntity>> GetSubscriptionsAsync(Guid organizationId)
    {
        const string sql = """
            SELECT
                o.offering_id AS OfferingId,
                o.name AS Name,
                o.type::text AS Type,
                s.status::text AS Status,
                s.trial_ends_at AS TrialEndsAt,
                s.current_period_end AS CurrentPeriodEnd,
                o.price_per_store AS PricePerStore
            FROM subscription s
            JOIN offering o ON o.offering_id = s.offering_id
            WHERE s.ended_at IS NULL
            ORDER BY o.type, o.name
            """;

        return QueryAsync<TenantSubscriptionEntity>(organizationId, sql);
    }

    /// <inheritdoc />
    public Task<IEnumerable<TenantSalesDayEntity>> GetSalesTrendAsync(Guid organizationId, DateOnly firstDay, DateOnly lastDay)
    {
        const string sql = """
            SELECT
                d.day::timestamp AS Day,
                coalesce(sum(so.total) FILTER (WHERE so.channel = 'POS'), 0) AS PosSales,
                coalesce(sum(so.total) FILTER (WHERE so.channel = 'DEALER_PORTAL'), 0) AS DealerSales,
                count(so.order_id)::int AS Orders
            FROM generate_series(@firstDay::date, @lastDay::date, interval '1 day') AS d(day)
            LEFT JOIN sales_order so
                ON so.status <> 'VOIDED'
               AND so.created_at >= (d.day::date)::timestamp AT TIME ZONE 'UTC'
               AND so.created_at < (d.day::date + 1)::timestamp AT TIME ZONE 'UTC'
            GROUP BY d.day
            ORDER BY d.day
            """;

        var parameters = new { firstDay = firstDay.ToDateTime(TimeOnly.MinValue), lastDay = lastDay.ToDateTime(TimeOnly.MinValue) };
        return QueryAsync<TenantSalesDayEntity>(organizationId, sql, parameters);
    }

    /// <inheritdoc />
    public Task<IEnumerable<TenantStoreEntity>> GetStoresAsync(Guid organizationId, DateTimeOffset since)
    {
        const string sql = """
            SELECT
                s.store_id AS StoreId,
                s.name AS Name,
                s.type::text AS Type,
                s.city AS City,
                s.country AS Country,
                s.currency AS Currency,
                (SELECT count(*) FROM store_product p WHERE p.store_id = s.store_id AND NOT p.is_deleted)::int AS ProductCount,
                (SELECT count(*) FROM sales_order so WHERE so.store_id = s.store_id AND so.status <> 'VOIDED' AND so.created_at >= @since)::int AS OrderCount,
                (SELECT coalesce(sum(so.total), 0) FROM sales_order so WHERE so.store_id = s.store_id AND so.status <> 'VOIDED' AND so.created_at >= @since) AS Sales
            FROM store s
            WHERE NOT s.is_deleted
            ORDER BY s.is_default DESC, s.name
            """;

        return QueryAsync<TenantStoreEntity>(organizationId, sql, new { since });
    }

    /// <inheritdoc />
    public Task<IEnumerable<TenantUserEntity>> GetUsersAsync(Guid organizationId)
    {
        const string sql = """
            SELECT
                u.user_id AS UserId,
                u.first_name || ' ' || u.last_name AS Name,
                u.email AS Email,
                u.is_org_owner AS IsOwner,
                u.is_active AS IsActive,
                u.password LIKE '%:%' AS HasPassword,
                (SELECT string_agg(DISTINCT r.name, ', ')
                 FROM membership m
                 JOIN membership_assignment ma ON ma.membership_id = m.membership_id
                 JOIN role r ON r.role_id = ma.role_id
                 WHERE m.user_id = u.user_id AND NOT m.is_deleted) AS Roles,
                u.last_login_at AS LastLoginAt,
                u.created_at AS CreatedAt
            FROM user_account u
            WHERE NOT u.is_deleted
            ORDER BY u.is_org_owner DESC, u.created_at
            """;

        return QueryAsync<TenantUserEntity>(organizationId, sql);
    }

    /// <inheritdoc />
    public Task<IEnumerable<PlatformAuditEntity>> GetActivityAsync(Guid organizationId, int limit)
    {
        const string sql = """
            SELECT
                l.created_at AS CreatedAt,
                a.name AS AdminName,
                l.action AS Action,
                l.organization_id AS OrganizationId,
                l.details::text AS Details
            FROM platform_audit_log l
            JOIN platform_admin a ON a.platform_admin_id = l.platform_admin_id
            WHERE l.organization_id = @organizationId
            ORDER BY l.created_at DESC
            LIMIT @limit
            """;

        return QueryPlatformAsync<PlatformAuditEntity>(sql, new { organizationId, limit });
    }

    /// <inheritdoc />
    public Task<IEnumerable<PlatformOfferingDto>> GetActiveOfferingsAsync()
    {
        const string sql = """
            SELECT
                offering_id AS OfferingId,
                type::text AS Type,
                name AS Name,
                description AS Description,
                price_per_store AS PricePerStore
            FROM offering
            WHERE is_active
            ORDER BY type, price_per_store, name
            """;

        return QueryPlatformAsync<PlatformOfferingDto>(sql);
    }

    /// <inheritdoc />
    public async Task<bool> IsStaffEmailTakenAsync(string email)
    {
        const string sql = "SELECT user_id FROM user_account WHERE email = @email";

        return await QuerySingleOrDefaultUnscopedAsync<Guid?>(sql, new { email }) is not null;
    }

    /// <inheritdoc />
    public async Task CreateOrganizationAsync(OnboardOrganizationRequest request, Guid organizationId, Guid ownerUserId, IReadOnlyList<Guid> offeringIds, DateTimeOffset now)
    {
        const string organizationSql = """
            INSERT INTO organization (organization_id, name, description, billing_status, created_at, updated_at, is_deleted)
            VALUES (@organizationId, @organizationName, @description, 'ACTIVE', @now, @now, FALSE)
            """;

        const string storeSql = """
            INSERT INTO store (store_id, organization_id, name, type, country, currency, is_default, created_at, updated_at, is_deleted)
            VALUES (@storeId, @organizationId, @storeName, @storeType::store_type, @country, @currency, TRUE, @now, @now, FALSE)
            """;

        // '!' never verifies (PasswordHasher expects salt:hash): the owner gets in only through the set-password link.
        const string ownerSql = """
            INSERT INTO user_account (user_id, organization_id, email, password, first_name, last_name, phone, is_active, is_org_owner, created_at, updated_at, is_deleted)
            VALUES (@ownerUserId, @organizationId, @ownerEmail, '!', @ownerFirstName, @ownerLastName, @ownerPhone, TRUE, TRUE, @now, @now, FALSE)
            """;

        const string membershipSql = """
            INSERT INTO membership (membership_id, user_id, scope, organization_id, store_id, is_active, created_at, updated_at, is_deleted)
            VALUES (@membershipId, @ownerUserId, 'ORGANIZATION', @organizationId, NULL, TRUE, @now, @now, FALSE)
            """;

        // The bootstrap owner has no earlier admin to have granted the role, so the assignment records itself.
        const string assignmentSql = """
            INSERT INTO membership_assignment (assignment_id, membership_id, role_id, assigned_at, assigned_by_user_id, expires_at)
            VALUES (@assignmentId, @membershipId, @roleId, @now, @ownerUserId, NULL)
            """;

        const string subscriptionSql = """
            INSERT INTO subscription (subscription_id, organization_id, offering_id, status, trial_ends_at, current_period_end, created_at, ended_at)
            VALUES (@subscriptionId, @organizationId, @offeringId, @status::offering_status, @trialEndsAt, @currentPeriodEnd, @now, NULL)
            """;

        bool isTrial = request.TrialDays > 0;
        DateTimeOffset? trialEndsAt = isTrial ? now.AddDays(request.TrialDays) : null;
        DateTimeOffset currentPeriodEnd = trialEndsAt ?? now.AddMonths(1);

        var parameters = new
        {
            organizationId,
            organizationName = request.OrganizationName,
            description = request.Description,
            storeId = Guid.NewGuid(),
            storeName = request.StoreName,
            storeType = request.StoreType,
            country = request.Country,
            currency = request.Currency,
            ownerUserId,
            ownerEmail = request.OwnerEmail,
            ownerFirstName = request.OwnerFirstName,
            ownerLastName = request.OwnerLastName,
            ownerPhone = request.OwnerPhone,
            membershipId = Guid.NewGuid(),
            assignmentId = Guid.NewGuid(),
            roleId = OrgAdminRoleId,
            now,
        };

        // Stamped with the NEW organization's id, so every row passes the ordinary tenant WITH CHECK.
        await RunInTransactionAsync(organizationId, async connection =>
        {
            await connection.ExecuteAsync(organizationSql, parameters);
            await connection.ExecuteAsync(storeSql, parameters);
            await connection.ExecuteAsync(ownerSql, parameters);
            await connection.ExecuteAsync(membershipSql, parameters);
            await connection.ExecuteAsync(assignmentSql, parameters);

            foreach (Guid offeringId in offeringIds)
            {
                await connection.ExecuteAsync(subscriptionSql, new { subscriptionId = Guid.NewGuid(), organizationId, offeringId, status = isTrial ? "TRIALING" : "ACTIVE", trialEndsAt, currentPeriodEnd, now });
            }

            return 0;
        });
    }

    /// <inheritdoc />
    public Task AddAuditAsync(Guid platformAdminId, string action, Guid? organizationId, string? detailsJson)
    {
        const string sql = """
            INSERT INTO platform_audit_log (platform_audit_log_id, platform_admin_id, action, organization_id, details, created_at)
            VALUES (@id, @platformAdminId, @action, @organizationId, @detailsJson::jsonb, now())
            """;

        return ExecutePlatformAsync(sql, new { id = Guid.NewGuid(), platformAdminId, action, organizationId, detailsJson });
    }
}
