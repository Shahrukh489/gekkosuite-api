using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class ShippingAccountRepository : BaseRepository, IShippingAccountRepository
{
    public ShippingAccountRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<ShippingAccountEntity?> GetAccountAsync(Guid organizationId)
    {
        const string sql = """
            SELECT
                a.organization_id AS OrganizationId,
                a.provider AS Provider,
                a.api_key_encrypted AS ApiKeyEncrypted,
                a.api_key_last4 AS ApiKeyLast4,
                a.test_mode AS TestMode,
                a.provider_account_id AS ProviderAccountId,
                a.account_name AS AccountName,
                a.account_email AS AccountEmail,
                a.connected_at AS ConnectedAt,
                NULLIF(trim(concat_ws(' ', u.first_name, u.last_name)), '') AS ConnectedByName
            FROM organization_shipping_account a
            LEFT JOIN user_account u ON u.user_id = a.connected_by_user_id
            WHERE a.organization_id = @organizationId
            """;
        return QuerySingleOrDefaultAsync<ShippingAccountEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task SaveAccountAsync(Guid organizationId, ShippingAccountEntity account, Guid userId)
    {
        const string sql = """
            INSERT INTO organization_shipping_account (organization_id, provider, api_key_encrypted, api_key_last4, test_mode, provider_account_id, account_name, account_email, connected_by_user_id)
            VALUES (@organizationId, @Provider, @ApiKeyEncrypted, @ApiKeyLast4, @TestMode, @ProviderAccountId, @AccountName, @AccountEmail, @userId)
            ON CONFLICT (organization_id) DO UPDATE SET
                provider = EXCLUDED.provider,
                api_key_encrypted = EXCLUDED.api_key_encrypted,
                api_key_last4 = EXCLUDED.api_key_last4,
                test_mode = EXCLUDED.test_mode,
                provider_account_id = EXCLUDED.provider_account_id,
                account_name = EXCLUDED.account_name,
                account_email = EXCLUDED.account_email,
                connected_at = now(),
                connected_by_user_id = EXCLUDED.connected_by_user_id,
                updated_at = now()
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, account.Provider, account.ApiKeyEncrypted, account.ApiKeyLast4, account.TestMode, account.ProviderAccountId, account.AccountName, account.AccountEmail, userId });
    }

    /// <inheritdoc />
    public Task UpdateAccountDetailsAsync(Guid organizationId, string? accountId, string? accountName, string? accountEmail)
    {
        const string sql = """
            UPDATE organization_shipping_account
            SET provider_account_id = COALESCE(@accountId, provider_account_id),
                account_name = COALESCE(@accountName, account_name),
                account_email = COALESCE(@accountEmail, account_email),
                updated_at = now()
            WHERE organization_id = @organizationId
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, accountId, accountName, accountEmail });
    }

    /// <inheritdoc />
    public Task DeleteAccountAsync(Guid organizationId)
    {
        const string sql = "DELETE FROM organization_shipping_account WHERE organization_id = @organizationId";
        return ExecuteAsync(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<StoreAddressEntity>> GetStoreAddressesAsync(Guid organizationId)
    {
        const string sql = """
            SELECT store_id AS StoreId, name AS Name, type::text AS Type, address AS Address, city AS City, state AS State,
                   postal_code AS PostalCode, country AS Country, phone AS Phone
            FROM store
            WHERE organization_id = @organizationId
              AND NOT is_deleted
            ORDER BY name
            """;
        return QueryAsync<StoreAddressEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public async Task<bool> UpdateStoreAddressAsync(Guid organizationId, StoreAddressEntity store)
    {
        const string sql = """
            UPDATE store
            SET address = @Address, city = @City, state = @State, postal_code = @PostalCode, country = @Country, phone = @Phone, updated_at = now()
            WHERE organization_id = @organizationId
              AND store_id = @StoreId
              AND NOT is_deleted
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, store.StoreId, store.Address, store.City, store.State, store.PostalCode, store.Country, store.Phone }) == 1;
    }

    /// <inheritdoc />
    public Task<ShipFromEntity?> GetShipFromAsync(Guid organizationId, Guid orderId)
    {
        const string sql = """
            SELECT
                s.name AS StoreName,
                org.name AS OrganizationName,
                s.address AS Address,
                s.city AS City,
                s.state AS State,
                s.postal_code AS PostalCode,
                s.country AS Country,
                s.phone AS Phone
            FROM sales_order o
            JOIN store s ON s.store_id = o.store_id
            JOIN organization org ON org.organization_id = o.organization_id
            WHERE o.organization_id = @organizationId
              AND o.order_id = @orderId
              AND o.channel = 'DEALER_PORTAL'
            """;
        return QuerySingleOrDefaultAsync<ShipFromEntity>(organizationId, sql, new { organizationId, orderId });
    }
}
