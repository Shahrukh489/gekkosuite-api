using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class PurchaseOrderRepository : BaseRepository, IPurchaseOrderRepository
{
    public PurchaseOrderRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<PurchaseOrderEntity>> GetStorePurchaseOrdersAsync(Guid organizationId, Guid storeId)
    {
        const string sql = """
            SELECT
                po.purchase_order_id AS PurchaseOrderId,
                po.organization_id AS OrganizationId,
                po.store_id AS StoreId,
                po.supplier_id AS SupplierId,
                s.name AS SupplierName,
                po.created_by_user_id AS CreatedByUserId,
                po.description AS Description,
                po.status::text AS Status,
                po.total AS Total,
                po.created_at AS CreatedAt,
                po.received_by_user_id AS ReceivedByUserId,
                po.received_at AS ReceivedAt
            FROM purchase_order po
            JOIN supplier s ON s.supplier_id = po.supplier_id
            WHERE po.store_id = @storeId
              AND po.organization_id = @organizationId
            ORDER BY po.created_at DESC
            """;

        return QueryAsync<PurchaseOrderEntity>(organizationId, storeId, sql, new { storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<PurchaseOrderEntity?> GetStorePurchaseOrderByIdAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId)
    {
        const string sql = """
            SELECT
                po.purchase_order_id AS PurchaseOrderId,
                po.organization_id AS OrganizationId,
                po.store_id AS StoreId,
                po.supplier_id AS SupplierId,
                s.name AS SupplierName,
                po.created_by_user_id AS CreatedByUserId,
                po.description AS Description,
                po.status::text AS Status,
                po.total AS Total,
                po.created_at AS CreatedAt,
                po.received_by_user_id AS ReceivedByUserId,
                po.received_at AS ReceivedAt,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'storeProductId', sp.store_product_id,
                                    'name', COALESCE(sp.name, spg.name),
                                    'sku', sp.sku,
                                    'quantity', pop.quantity,
                                    'unitCost', pop.unit_cost
                                ) ORDER BY COALESCE(sp.name, spg.name)
                            )
                     FROM purchase_order_product pop
                     JOIN store_product sp ON sp.store_product_id = pop.store_product_id
                     LEFT JOIN store_product_group spg ON sp.group_id = spg.group_id
                     WHERE pop.purchase_order_id = po.purchase_order_id),
                    '[]'
                ) AS Lines
            FROM purchase_order po
            JOIN supplier s ON s.supplier_id = po.supplier_id
            WHERE po.purchase_order_id = @purchaseOrderId
              AND po.store_id = @storeId
              AND po.organization_id = @organizationId
            """;

        return QuerySingleOrDefaultAsync<PurchaseOrderEntity>(organizationId, storeId, sql, new { purchaseOrderId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<PurchaseOrderEntity> CreatePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid supplierId, string? description, Guid? createdByUserId, DateTimeOffset now)
    {
        const string sql = """
            WITH inserted AS (
                INSERT INTO purchase_order (
                    purchase_order_id, organization_id, store_id, supplier_id, created_by_user_id,
                    description, status, total, created_at
                )
                VALUES (
                    @purchaseOrderId, @organizationId, @storeId, @supplierId, @createdByUserId,
                    @description, 'DRAFT'::purchase_order_status, 0, @now
                )
                RETURNING *
            )
            SELECT
                inserted.purchase_order_id AS PurchaseOrderId,
                inserted.organization_id AS OrganizationId,
                inserted.store_id AS StoreId,
                inserted.supplier_id AS SupplierId,
                s.name AS SupplierName,
                inserted.created_by_user_id AS CreatedByUserId,
                inserted.description AS Description,
                inserted.status::text AS Status,
                inserted.total AS Total,
                inserted.created_at AS CreatedAt,
                inserted.received_by_user_id AS ReceivedByUserId,
                inserted.received_at AS ReceivedAt
            FROM inserted
            JOIN supplier s ON s.supplier_id = inserted.supplier_id
            """;

        return QuerySingleAsync<PurchaseOrderEntity>(organizationId, storeId, sql, new
        {
            purchaseOrderId,
            organizationId,
            storeId,
            supplierId,
            createdByUserId,
            description,
            now,
        });
    }

    /// <inheritdoc />
    public Task<int> UpsertPurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId, int quantity, decimal unitCost)
    {
        // The total recompute deliberately excludes @storeProductId from the SUM and adds this line's
        // new value in directly from the parameters, rather than re-reading it back from
        // purchase_order_product. A data-modifying CTE's writes are NOT visible to a sibling subquery
        // in the same statement (all parts share the snapshot from the start of the statement, per
        // Postgres's documented WITH semantics) — summing the whole table here would silently compute
        // the total as of *before* this line's own insert/update, one step behind every time.
        const string sql = """
            WITH upserted AS (
                INSERT INTO purchase_order_product (purchase_order_id, store_product_id, quantity, unit_cost)
                SELECT po.purchase_order_id, sp.store_product_id, @quantity, @unitCost
                FROM purchase_order po
                JOIN store_product sp ON sp.store_id = po.store_id AND sp.store_product_id = @storeProductId AND NOT sp.is_deleted
                WHERE po.purchase_order_id = @purchaseOrderId
                  AND po.store_id = @storeId
                  AND po.organization_id = @organizationId
                  AND po.status = 'DRAFT'
                ON CONFLICT (purchase_order_id, store_product_id)
                DO UPDATE SET quantity = EXCLUDED.quantity, unit_cost = EXCLUDED.unit_cost
                RETURNING purchase_order_id
            )
            UPDATE purchase_order po
            SET total = COALESCE(
                (SELECT SUM(quantity * unit_cost) FROM purchase_order_product
                 WHERE purchase_order_id = po.purchase_order_id AND store_product_id <> @storeProductId),
                0
            ) + (@quantity * @unitCost)
            FROM upserted
            WHERE po.purchase_order_id = upserted.purchase_order_id
            """;

        return ExecuteAsync(organizationId, storeId, sql, new
        {
            purchaseOrderId,
            storeId,
            organizationId,
            storeProductId,
            quantity,
            unitCost,
        });
    }

    /// <inheritdoc />
    public Task<int> DeletePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId)
    {
        // Same reasoning as UpsertPurchaseOrderProductAsync: exclude @storeProductId from the SUM
        // explicitly rather than relying on the DELETE CTE's effect being visible to this subquery —
        // it isn't, within the same statement, so excluding by id is what actually gets this right
        // regardless of that snapshot semantics (an over-count, not the upsert case's under-count).
        const string sql = """
            WITH deleted AS (
                DELETE FROM purchase_order_product pop
                USING purchase_order po
                WHERE pop.purchase_order_id = po.purchase_order_id
                  AND pop.purchase_order_id = @purchaseOrderId
                  AND pop.store_product_id = @storeProductId
                  AND po.store_id = @storeId
                  AND po.organization_id = @organizationId
                  AND po.status = 'DRAFT'
                RETURNING pop.purchase_order_id
            )
            UPDATE purchase_order po
            SET total = COALESCE(
                (SELECT SUM(quantity * unit_cost) FROM purchase_order_product
                 WHERE purchase_order_id = po.purchase_order_id AND store_product_id <> @storeProductId),
                0
            )
            FROM deleted
            WHERE po.purchase_order_id = deleted.purchase_order_id
            """;

        return ExecuteAsync(organizationId, storeId, sql, new { purchaseOrderId, storeProductId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<int> ReceivePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid receivedByUserId, DateTimeOffset now)
    {
        // stock_update is a data-modifying CTE — Postgres always runs it to completion in this one
        // statement/transaction even though the final SELECT never reads its output (same documented
        // behavior InventoryCheckRepository.CompleteInventoryCheckAsync relies on). This adds each
        // line's quantity as a delta onto whatever stock already is, per product.md's "Purchase order ->
        // RECEIVED" stock-flow row — there's no separate ordered-vs-received split to reconcile: the
        // lines already record what physically arrived.
        const string sql = """
            WITH po_to_receive AS (
                UPDATE purchase_order
                SET status = 'RECEIVED', received_by_user_id = @receivedByUserId, received_at = @now
                WHERE purchase_order_id = @purchaseOrderId
                  AND store_id = @storeId
                  AND organization_id = @organizationId
                  AND status = 'DRAFT'
                  AND EXISTS (SELECT 1 FROM purchase_order_product WHERE purchase_order_id = purchase_order.purchase_order_id)
                RETURNING purchase_order_id
            ),
            stock_update AS (
                UPDATE store_product sp
                SET stock = sp.stock + pop.quantity, updated_at = @now
                FROM purchase_order_product pop
                WHERE pop.purchase_order_id IN (SELECT purchase_order_id FROM po_to_receive)
                  AND sp.store_product_id = pop.store_product_id
                RETURNING sp.store_product_id
            )
            SELECT COUNT(*)::int FROM po_to_receive
            """;

        return QuerySingleAsync<int>(organizationId, storeId, sql, new
        {
            purchaseOrderId,
            storeId,
            organizationId,
            receivedByUserId,
            now,
        });
    }

    /// <inheritdoc />
    public Task<int> CancelPurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId)
    {
        const string sql = """
            UPDATE purchase_order
            SET status = 'CANCELLED'
            WHERE purchase_order_id = @purchaseOrderId
              AND store_id = @storeId
              AND organization_id = @organizationId
              AND status = 'DRAFT'
            """;

        return ExecuteAsync(organizationId, storeId, sql, new { purchaseOrderId, storeId, organizationId });
    }
}
