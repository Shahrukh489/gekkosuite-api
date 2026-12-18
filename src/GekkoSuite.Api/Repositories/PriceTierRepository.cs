using Npgsql;

using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;

namespace GekkoSuite.Api.Repositories;

public class PriceTierRepository : BaseRepository, IPriceTierRepository
{
    private const string TierColumns = """
        pt.price_tier_id AS PriceTierId,
        pt.name AS Name,
        pt.markup_percent AS MarkupPercent,
        (SELECT count(*) FROM customer c WHERE c.price_tier_id = pt.price_tier_id AND NOT c.is_deleted)::int AS DealerCount,
        (SELECT count(*) FROM price_tier_product ptp WHERE ptp.price_tier_id = pt.price_tier_id)::int AS OverrideCount,
        pt.created_at AS CreatedAt,
        pt.updated_at AS UpdatedAt
        """;

    public PriceTierRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<PriceTierEntity>> GetPriceTiersAsync(Guid organizationId)
    {
        const string sql = $"""
            SELECT {TierColumns}
            FROM price_tier pt
            WHERE pt.organization_id = @organizationId
              AND NOT pt.is_deleted
            ORDER BY pt.markup_percent, pt.name
            """;

        return QueryAsync<PriceTierEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<PriceTierEntity?> GetPriceTierByIdAsync(Guid organizationId, Guid priceTierId)
    {
        const string sql = $"""
            SELECT {TierColumns}
            FROM price_tier pt
            WHERE pt.price_tier_id = @priceTierId
              AND pt.organization_id = @organizationId
              AND NOT pt.is_deleted
            """;

        return QuerySingleOrDefaultAsync<PriceTierEntity>(organizationId, sql, new { priceTierId, organizationId });
    }

    /// <inheritdoc />
    public async Task CreatePriceTierAsync(Guid organizationId, Guid priceTierId, string name, decimal markupPercent, DateTimeOffset now)
    {
        const string sql = """
            INSERT INTO price_tier (price_tier_id, organization_id, name, markup_percent, created_at, updated_at)
            VALUES (@priceTierId, @organizationId, @name, @markupPercent, @now, @now)
            """;

        try
        {
            await ExecuteAsync(organizationId, sql, new { priceTierId, organizationId, name, markupPercent, now });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Another price tier already has this name.");
        }
    }

    /// <inheritdoc />
    public async Task<bool> UpdatePriceTierAsync(Guid organizationId, Guid priceTierId, string name, decimal markupPercent, DateTimeOffset now)
    {
        const string sql = """
            UPDATE price_tier
            SET name = @name, markup_percent = @markupPercent, updated_at = @now
            WHERE price_tier_id = @priceTierId
              AND organization_id = @organizationId
              AND NOT is_deleted
            """;

        try
        {
            return await ExecuteAsync(organizationId, sql, new { priceTierId, organizationId, name, markupPercent, now }) > 0;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Another price tier already has this name.");
        }
    }

    /// <inheritdoc />
    public async Task<bool> DeletePriceTierAsync(Guid organizationId, Guid priceTierId, DateTimeOffset now)
    {
        // The dealer check is in the same statement, so a dealer put on the tier a moment earlier still blocks it.
        const string sql = """
            UPDATE price_tier pt
            SET is_deleted = TRUE, deleted_at = @now, updated_at = @now
            WHERE pt.price_tier_id = @priceTierId
              AND pt.organization_id = @organizationId
              AND NOT pt.is_deleted
              AND NOT EXISTS (SELECT 1 FROM customer c WHERE c.price_tier_id = pt.price_tier_id AND NOT c.is_deleted)
            """;

        return await ExecuteAsync(organizationId, sql, new { priceTierId, organizationId, now }) > 0;
    }

    /// <inheritdoc />
    public Task<IEnumerable<PriceTierProductEntity>> GetPriceTierProductsAsync(Guid organizationId, Guid priceTierId, Guid storeId)
    {
        // Same resolution as DealerRepository's PricedProducts, so staff see exactly what a dealer would pay.
        const string sql = """
            SELECT
                sp.store_product_id AS StoreProductId,
                COALESCE(sp.name, concat_ws(' - ', spg.name, NULLIF(concat_ws(' / ', sp.variant_option_one_value, sp.variant_option_two_value, sp.variant_option_three_value), ''))) AS Name,
                sp.sku AS Sku,
                sp.cost AS Cost,
                sp.price AS StorePrice,
                ptp.price AS OverridePrice,
                COALESCE(
                    ptp.price,
                    CASE WHEN sp.cost > 0 THEN round(sp.cost * (1 + pt.markup_percent / 100), 2) END,
                    sp.price
                ) AS TierPrice,
                sp.stock AS Stock,
                sp.is_active AS IsActive
            FROM price_tier pt
            JOIN store_product sp ON sp.organization_id = pt.organization_id
            LEFT JOIN store_product_group spg ON spg.group_id = sp.group_id
            LEFT JOIN price_tier_product ptp ON ptp.price_tier_id = pt.price_tier_id AND ptp.store_product_id = sp.store_product_id
            WHERE pt.price_tier_id = @priceTierId
              AND pt.organization_id = @organizationId
              AND NOT pt.is_deleted
              AND sp.store_id = @storeId
              AND NOT sp.is_deleted
            ORDER BY 2, sp.sku
            """;

        return QueryAsync<PriceTierProductEntity>(organizationId, storeId, sql, new { priceTierId, organizationId, storeId });
    }

    /// <inheritdoc />
    public async Task<bool> SetProductOverrideAsync(Guid organizationId, Guid priceTierId, Guid storeProductId, decimal? price, DateTimeOffset now)
    {
        const string productExistsSql = """
            SELECT 1 FROM store_product
            WHERE store_product_id = @storeProductId AND organization_id = @organizationId AND NOT is_deleted
            """;

        if (await QuerySingleOrDefaultAsync<int?>(organizationId, productExistsSql, new { storeProductId, organizationId }) is null)
        {
            return false;
        }

        const string upsertSql = """
            INSERT INTO price_tier_product (price_tier_id, store_product_id, price, updated_at)
            VALUES (@priceTierId, @storeProductId, @price, @now)
            ON CONFLICT (price_tier_id, store_product_id) DO UPDATE SET price = EXCLUDED.price, updated_at = EXCLUDED.updated_at
            """;

        const string deleteSql = """
            DELETE FROM price_tier_product
            WHERE price_tier_id = @priceTierId AND store_product_id = @storeProductId
            """;

        await ExecuteAsync(organizationId, price is null ? deleteSql : upsertSql, new { priceTierId, storeProductId, price, now });
        return true;
    }
}
