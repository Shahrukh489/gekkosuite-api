using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class RegisterRepository : BaseRepository, IRegisterRepository
{
    public RegisterRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<RegisterSessionEntity?> GetOpenSessionAsync(Guid organizationId, Guid storeId)
    {
        const string sql = """
            SELECT
                register_session_id AS RegisterSessionId,
                store_id AS StoreId,
                organization_id AS OrganizationId,
                status::text AS Status,
                opening_float AS OpeningFloat,
                opening_float_breakdown AS OpeningFloatBreakdown,
                opened_by_user_id AS OpenedByUserId,
                opened_at AS OpenedAt,
                closing_counted_cash AS ClosingCountedCash,
                closing_counted_breakdown AS ClosingCountedBreakdown,
                closed_by_user_id AS ClosedByUserId,
                closed_at AS ClosedAt
            FROM register_session
            WHERE store_id = @storeId
              AND organization_id = @organizationId
              AND status = 'OPEN'
            """;

        return QuerySingleOrDefaultAsync<RegisterSessionEntity>(organizationId, storeId, sql, new { storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<RegisterSessionEntity?> GetSessionByIdAsync(Guid organizationId, Guid storeId, Guid registerSessionId)
    {
        const string sql = """
            SELECT
                register_session_id AS RegisterSessionId,
                store_id AS StoreId,
                organization_id AS OrganizationId,
                status::text AS Status,
                opening_float AS OpeningFloat,
                opening_float_breakdown AS OpeningFloatBreakdown,
                opened_by_user_id AS OpenedByUserId,
                opened_at AS OpenedAt,
                closing_counted_cash AS ClosingCountedCash,
                closing_counted_breakdown AS ClosingCountedBreakdown,
                closed_by_user_id AS ClosedByUserId,
                closed_at AS ClosedAt
            FROM register_session
            WHERE register_session_id = @registerSessionId
              AND store_id = @storeId
              AND organization_id = @organizationId
            """;

        return QuerySingleOrDefaultAsync<RegisterSessionEntity>(organizationId, storeId, sql, new { registerSessionId, storeId, organizationId });
    }

    /// <inheritdoc />
    public async Task<Guid> InsertSessionAsync(Guid organizationId, Guid storeId, Guid? openedByUserId, decimal openingFloat, Dictionary<string, int> breakdown, DateTimeOffset now)
    {
        var registerSessionId = Guid.NewGuid();

        const string sql = """
            -- Serializes register-open attempts for this one store (held for the whole transaction) so
            -- two concurrent "open the register" clicks can't both pass the "is one already open" check
            -- before either has committed. Same pattern as CreateOrderAsync's order-number lock.
            SELECT pg_advisory_xact_lock(hashtext(@storeId::text));

            INSERT INTO register_session (
                register_session_id, store_id, organization_id, status,
                opening_float, opening_float_breakdown, opened_by_user_id, opened_at
            )
            SELECT @registerSessionId, @storeId, @organizationId, 'OPEN'::register_session_status,
                   @openingFloat, @breakdown, @openedByUserId, @now
            WHERE NOT EXISTS (
                SELECT 1 FROM register_session WHERE store_id = @storeId AND status = 'OPEN'
            )
            """;

        int rowsInserted = await ExecuteAsync(organizationId, storeId, sql, new
        {
            registerSessionId,
            storeId,
            organizationId,
            openingFloat,
            breakdown,
            openedByUserId,
            now,
        });

        return rowsInserted == 1 ? registerSessionId : Guid.Empty;
    }

    /// <inheritdoc />
    public Task CloseSessionAsync(Guid organizationId, Guid storeId, Guid registerSessionId, Guid? closedByUserId, decimal countedCash, Dictionary<string, int> breakdown, DateTimeOffset now)
    {
        const string sql = """
            UPDATE register_session
            SET status = 'CLOSED'::register_session_status,
                closing_counted_cash = @countedCash,
                closing_counted_breakdown = @breakdown,
                closed_by_user_id = @closedByUserId,
                closed_at = @now
            WHERE register_session_id = @registerSessionId
              AND store_id = @storeId
              AND organization_id = @organizationId
              AND status = 'OPEN'
            """;

        return ExecuteAsync(organizationId, storeId, sql, new { registerSessionId, storeId, organizationId, countedCash, breakdown, closedByUserId, now });
    }

    /// <inheritdoc />
    public Task<RegisterSessionSummaryEntity> GetSessionSummaryAsync(Guid organizationId, Guid storeId, Guid registerSessionId)
    {
        const string sql = """
            SELECT
                rs.opening_float AS OpeningFloat,
                -- Register figures count POS sales only: a dealer-portal order (channel DEALER_PORTAL, paid
                -- on ACCOUNT) is never rung at this register even though it's a sale at this store.
                -- Summed from sales_order_payment, not filtered on sales_order.payment_method — a
                -- SPLIT sale's cash and card portions each need to land in their own bucket here, not
                -- be missed entirely or double-counted as one (docs/payments.md).
                COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN sales_order o ON o.order_id = pay.order_id
                    WHERE o.store_id = rs.store_id AND o.status = 'COMPLETED' AND o.channel = 'POS' AND pay.payment_method = 'CASH'
                      AND o.created_at >= rs.opened_at AND o.created_at <= COALESCE(rs.closed_at, now())
                ), 0) AS CashSalesTotal,
                COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN sales_order o ON o.order_id = pay.order_id
                    WHERE o.store_id = rs.store_id AND o.status = 'COMPLETED' AND o.channel = 'POS' AND pay.payment_method = 'CARD'
                      AND o.created_at >= rs.opened_at AND o.created_at <= COALESCE(rs.closed_at, now())
                ), 0) AS CardSalesTotal,
                (
                    SELECT COUNT(*) FROM sales_order o
                    WHERE o.store_id = rs.store_id AND o.status = 'COMPLETED' AND o.channel = 'POS'
                      AND o.created_at >= rs.opened_at AND o.created_at <= COALESCE(rs.closed_at, now())
                ) AS TransactionCount,
                rs.opening_float + COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN sales_order o ON o.order_id = pay.order_id
                    WHERE o.store_id = rs.store_id AND o.status = 'COMPLETED' AND o.channel = 'POS' AND pay.payment_method = 'CASH'
                      AND o.created_at >= rs.opened_at AND o.created_at <= COALESCE(rs.closed_at, now())
                ), 0) AS ExpectedCash,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'orderId', o.order_id,
                                    'orderNumber', o.order_number,
                                    'createdAt', o.created_at,
                                    'paymentMethod', o.payment_method,
                                    'total', o.total
                                ) ORDER BY o.created_at DESC
                            )
                     FROM sales_order o
                     WHERE o.store_id = rs.store_id AND o.status = 'COMPLETED' AND o.channel = 'POS'
                       AND o.created_at >= rs.opened_at AND o.created_at <= COALESCE(rs.closed_at, now())),
                    '[]'
                ) AS Receipts
            FROM register_session rs
            WHERE rs.register_session_id = @registerSessionId
              AND rs.store_id = @storeId
              AND rs.organization_id = @organizationId
            """;

        return QuerySingleAsync<RegisterSessionSummaryEntity>(organizationId, storeId, sql, new { registerSessionId, storeId, organizationId });
    }
}
