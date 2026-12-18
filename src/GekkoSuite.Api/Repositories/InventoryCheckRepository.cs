using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class InventoryCheckRepository : BaseRepository, IInventoryCheckRepository
{
    public InventoryCheckRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<InventoryCheckEntity>> GetStoreInventoryChecksAsync(Guid organizationId, Guid storeId)
    {
        const string sql = """
            SELECT
                ic.inventory_check_id AS InventoryCheckId,
                ic.store_id AS StoreId,
                ic.organization_id AS OrganizationId,
                ic.status::text AS Status,
                ic.name AS Name,
                ic.started_by_user_id AS StartedByUserId,
                ic.completed_by_user_id AS CompletedByUserId,
                ic.created_at AS CreatedAt,
                ic.completed_at AS CompletedAt,
                (SELECT COUNT(*) FROM inventory_check_product icp WHERE icp.inventory_check_id = ic.inventory_check_id)::int AS LineCount,
                (SELECT COUNT(*) FROM inventory_check_product icp WHERE icp.inventory_check_id = ic.inventory_check_id AND icp.counted_qty <> icp.expected_qty)::int AS DiscrepancyCount
            FROM inventory_check ic
            WHERE ic.store_id = @storeId
              AND ic.organization_id = @organizationId
            ORDER BY ic.created_at DESC
            """;

        return QueryAsync<InventoryCheckEntity>(organizationId, storeId, sql, new { storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<InventoryCheckEntity?> GetStoreInventoryCheckByIdAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId)
    {
        const string sql = """
            SELECT
                ic.inventory_check_id AS InventoryCheckId,
                ic.store_id AS StoreId,
                ic.organization_id AS OrganizationId,
                ic.status::text AS Status,
                ic.name AS Name,
                ic.started_by_user_id AS StartedByUserId,
                ic.completed_by_user_id AS CompletedByUserId,
                ic.created_at AS CreatedAt,
                ic.completed_at AS CompletedAt,
                (SELECT COUNT(*) FROM inventory_check_product icp WHERE icp.inventory_check_id = ic.inventory_check_id)::int AS LineCount,
                (SELECT COUNT(*) FROM inventory_check_product icp WHERE icp.inventory_check_id = ic.inventory_check_id AND icp.counted_qty <> icp.expected_qty)::int AS DiscrepancyCount,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'storeProductId', sp.store_product_id,
                                    'name', COALESCE(sp.name, spg.name),
                                    'sku', sp.sku,
                                    'expectedQty', icp.expected_qty,
                                    'countedQty', icp.counted_qty,
                                    'note', icp.note,
                                    'countedAt', icp.counted_at
                                ) ORDER BY COALESCE(sp.name, spg.name)
                            )
                     FROM inventory_check_product icp
                     JOIN store_product sp ON sp.store_product_id = icp.store_product_id
                     LEFT JOIN store_product_group spg ON sp.group_id = spg.group_id
                     WHERE icp.inventory_check_id = ic.inventory_check_id),
                    '[]'
                ) AS Lines
            FROM inventory_check ic
            WHERE ic.inventory_check_id = @inventoryCheckId
              AND ic.store_id = @storeId
              AND ic.organization_id = @organizationId
            """;

        return QuerySingleOrDefaultAsync<InventoryCheckEntity>(organizationId, storeId, sql, new { inventoryCheckId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<InventoryCheckEntity> CreateInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, string? name, Guid startedByUserId, DateTimeOffset now)
    {
        const string sql = """
            INSERT INTO inventory_check (
                inventory_check_id, store_id, organization_id, status, name, started_by_user_id, created_at
            )
            VALUES (
                @inventoryCheckId, @storeId, @organizationId, 'OPEN'::inventory_check_status, @name, @startedByUserId, @now
            )
            RETURNING
                inventory_check_id AS InventoryCheckId,
                store_id AS StoreId,
                organization_id AS OrganizationId,
                status::text AS Status,
                name AS Name,
                started_by_user_id AS StartedByUserId,
                completed_by_user_id AS CompletedByUserId,
                created_at AS CreatedAt,
                completed_at AS CompletedAt
            """;

        return QuerySingleAsync<InventoryCheckEntity>(organizationId, storeId, sql, new
        {
            inventoryCheckId,
            storeId,
            organizationId,
            name,
            startedByUserId,
            now,
        });
    }

    /// <inheritdoc />
    public Task<int> UpsertInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId, int countedQty, string? note, DateTimeOffset now)
    {
        // expected_qty is only ever set on the INSERT branch — the ON CONFLICT DO UPDATE never touches
        // it, which is what keeps it a one-time snapshot instead of drifting on every re-count.
        const string sql = """
            INSERT INTO inventory_check_product (inventory_check_id, store_product_id, expected_qty, counted_qty, note, counted_at)
            SELECT ic.inventory_check_id, sp.store_product_id, sp.stock, @countedQty, @note, @now
            FROM inventory_check ic
            JOIN store_product sp ON sp.store_id = ic.store_id AND sp.store_product_id = @storeProductId AND NOT sp.is_deleted
            WHERE ic.inventory_check_id = @inventoryCheckId
              AND ic.store_id = @storeId
              AND ic.organization_id = @organizationId
              AND ic.status = 'OPEN'
            ON CONFLICT (inventory_check_id, store_product_id)
            DO UPDATE SET counted_qty = EXCLUDED.counted_qty, note = EXCLUDED.note, counted_at = EXCLUDED.counted_at
            """;

        return ExecuteAsync(organizationId, storeId, sql, new
        {
            inventoryCheckId,
            storeId,
            organizationId,
            storeProductId,
            countedQty,
            note,
            now,
        });
    }

    /// <inheritdoc />
    public Task<int> DeleteInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId)
    {
        const string sql = """
            DELETE FROM inventory_check_product icp
            USING inventory_check ic
            WHERE icp.inventory_check_id = ic.inventory_check_id
              AND icp.inventory_check_id = @inventoryCheckId
              AND icp.store_product_id = @storeProductId
              AND ic.store_id = @storeId
              AND ic.organization_id = @organizationId
              AND ic.status = 'OPEN'
            """;

        return ExecuteAsync(organizationId, storeId, sql, new { inventoryCheckId, storeProductId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<int> CompleteInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid completedByUserId, DateTimeOffset now)
    {
        // stock_update is a data-modifying CTE — Postgres always runs it to completion in this one
        // statement/transaction even though the final SELECT never reads its output (documented Postgres
        // behavior for WITH-embedded INSERT/UPDATE/DELETE). That decouples the "did the check complete"
        // signal (check_to_complete's row count) from how many store_product rows happened to change —
        // a check with zero counted lines still completes correctly.
        const string sql = """
            WITH check_to_complete AS (
                UPDATE inventory_check
                SET status = 'COMPLETED', completed_by_user_id = @completedByUserId, completed_at = @now
                WHERE inventory_check_id = @inventoryCheckId
                  AND store_id = @storeId
                  AND organization_id = @organizationId
                  AND status = 'OPEN'
                RETURNING inventory_check_id
            ),
            stock_update AS (
                UPDATE store_product sp
                SET stock = icp.counted_qty, updated_at = @now
                FROM inventory_check_product icp
                WHERE icp.inventory_check_id IN (SELECT inventory_check_id FROM check_to_complete)
                  AND sp.store_product_id = icp.store_product_id
                RETURNING sp.store_product_id
            )
            SELECT COUNT(*)::int FROM check_to_complete
            """;

        return QuerySingleAsync<int>(organizationId, storeId, sql, new
        {
            inventoryCheckId,
            storeId,
            organizationId,
            completedByUserId,
            now,
        });
    }

    /// <inheritdoc />
    public Task<int> VoidInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId)
    {
        const string sql = """
            UPDATE inventory_check
            SET status = 'VOIDED'
            WHERE inventory_check_id = @inventoryCheckId
              AND store_id = @storeId
              AND organization_id = @organizationId
              AND status = 'OPEN'
            """;

        return ExecuteAsync(organizationId, storeId, sql, new { inventoryCheckId, storeId, organizationId });
    }
}
