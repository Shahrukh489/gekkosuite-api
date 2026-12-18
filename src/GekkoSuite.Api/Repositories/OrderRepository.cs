using Npgsql;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Repositories;

public class OrderRepository : BaseRepository, IOrderRepository
{
    public OrderRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<OrderEntity>> GetStoreOrdersAsync(Guid organizationId, Guid storeId)
    {
        const string sql = """
            SELECT
                o.order_id AS OrderId,
                o.store_id AS StoreId,
                o.organization_id AS OrganizationId,
                o.order_number AS OrderNumber,
                o.store_customer_id AS CustomerId,
                sc.name AS CustomerName,
                o.sold_by_user_id AS SoldByUserId,
                o.channel::text AS Channel,
                dealer.name AS DealerName,
                o.status::text AS Status,
                o.payment_method::text AS PaymentMethod,
                o.subtotal AS Subtotal,
                o.discount_total AS DiscountTotal,
                o.tax_total AS TaxTotal,
                o.total AS Total,
                o.created_at AS CreatedAt
            FROM sales_order o
            LEFT JOIN store_customer sc ON sc.store_customer_id = o.store_customer_id
            LEFT JOIN customer dealer ON dealer.customer_id = o.customer_id
            WHERE o.store_id = @storeId
              AND o.organization_id = @organizationId
            ORDER BY o.created_at DESC
            """;

        return QueryAsync<OrderEntity>(organizationId, storeId, sql, new { storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<OrderEntity?> GetStoreOrderByIdAsync(Guid organizationId, Guid storeId, Guid orderId)
    {
        const string sql = """
            SELECT
                o.order_id AS OrderId,
                o.store_id AS StoreId,
                o.organization_id AS OrganizationId,
                o.order_number AS OrderNumber,
                o.store_customer_id AS CustomerId,
                sc.name AS CustomerName,
                o.sold_by_user_id AS SoldByUserId,
                o.channel::text AS Channel,
                dealer.name AS DealerName,
                o.status::text AS Status,
                o.payment_method::text AS PaymentMethod,
                o.subtotal AS Subtotal,
                o.discount_total AS DiscountTotal,
                o.tax_total AS TaxTotal,
                o.total AS Total,
                o.created_at AS CreatedAt,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'productId', sp.store_product_id,
                                    'name', sp.name,
                                    'sku', sp.sku,
                                    'quantity', op.quantity,
                                    'unitPrice', op.unit_price
                                ) ORDER BY sp.name
                            )
                     FROM sales_order_product op
                     JOIN store_product sp ON sp.store_product_id = op.store_product_id
                     WHERE op.order_id = o.order_id),
                    '[]'
                ) AS Lines,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'paymentMethod', pay.payment_method,
                                    'amount', pay.amount,
                                    'tendered', pay.tendered
                                ) ORDER BY pay.payment_method
                            )
                     FROM sales_order_payment pay
                     WHERE pay.order_id = o.order_id),
                    '[]'
                ) AS Payments
            FROM sales_order o
            LEFT JOIN store_customer sc ON sc.store_customer_id = o.store_customer_id
            LEFT JOIN customer dealer ON dealer.customer_id = o.customer_id
            WHERE o.order_id = @orderId
              AND o.store_id = @storeId
              AND o.organization_id = @organizationId
            """;

        return QuerySingleOrDefaultAsync<OrderEntity>(organizationId, storeId, sql, new { orderId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task CreateOrderAsync(CreateOrderDto dto, DateTimeOffset now)
    {
        const string sql = """
            -- Serializes checkouts for this one store (held for the whole transaction, released at
            -- commit/rollback) so two concurrent sales at the same store can't both read the same
            -- "next order number" and collide. Checkouts at other stores are unaffected.
            SELECT pg_advisory_xact_lock(hashtext(@storeId::text));

            -- Only when @rejectOversell (dealer orders): a line that would take a tracked product below zero.
            -- Read after the lock above, so no other checkout at this store can change stock in between. If any
            -- exists, every write below is skipped and the order simply isn't created (the caller checks).
            WITH shortage AS (
                SELECT 1
                FROM unnest(@lineProductIds, @lineQuantities) AS line(product_id, quantity)
                JOIN store_product sp ON sp.store_product_id = line.product_id
                WHERE @rejectOversell
                  AND sp.track_inventory
                  AND sp.stock < line.quantity
            ),
            next_number AS (
                -- Every seeded/existing order_number is a plain increasing integer string (the way a
                -- register prints receipt numbers), so this assumes that convention rather than
                -- enforcing it in the schema.
                SELECT COALESCE(MAX(order_number::integer), 1000) + 1 AS n
                FROM sales_order
                WHERE store_id = @storeId
            ),
            ins_order AS (
                INSERT INTO sales_order (
                    order_id, store_id, organization_id, order_number, store_customer_id, sold_by_user_id,
                    status, payment_method, subtotal, discount_total, tax_total, total, created_at,
                    channel, customer_id, placed_by_contact_id, approval_status, approval_reason, prepayment_status,
                    purchase_order_number, dealer_note,
                    ship_to_recipient_name, ship_to_company, ship_to_line1, ship_to_line2, ship_to_city, ship_to_state, ship_to_postal_code, ship_to_country, ship_to_phone,
                    fulfillment_method
                )
                SELECT
                    @orderId, @storeId, @organizationId, next_number.n::text, @customerId, @soldByUserId,
                    CASE WHEN @requiresApproval OR @awaitingPayment THEN 'OPEN' ELSE 'COMPLETED' END::order_status, @paymentMethod::payment_method, @subtotal, @discountTotal, @taxTotal, @total, @now,
                    @channel::sales_channel, @dealerCustomerId, @placedByContactId,
                    CASE WHEN @requiresApproval THEN 'PENDING' END, @approvalReason,
                    CASE WHEN @awaitingPayment THEN 'AWAITING' END,
                    @purchaseOrderNumber, @dealerNote,
                    @shipToRecipientName, @shipToCompany, @shipToLine1, @shipToLine2, @shipToCity, @shipToState, @shipToPostalCode, @shipToCountry, @shipToPhone,
                    @fulfillmentMethod
                FROM next_number
                WHERE NOT EXISTS (SELECT 1 FROM shortage)
            ),
            ins_lines AS (
                INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price)
                SELECT @orderId, line.product_id, line.quantity, line.unit_price
                FROM unnest(@lineProductIds, @lineQuantities, @lineUnitPrices) AS line(product_id, quantity, unit_price)
                WHERE NOT EXISTS (SELECT 1 FROM shortage)
            ),
            ins_payments AS (
                -- One row per tender, always at least one — even a plain single-tender sale. The real
                -- per-tender breakdown always lives here; sales_order.payment_method above is only the
                -- fast-path summary (docs/payments.md).
                INSERT INTO sales_order_payment (order_id, payment_method, amount, tendered)
                SELECT @orderId, payment.method::payment_method, payment.amount, payment.tendered
                FROM unnest(@paymentMethods, @paymentAmounts, @paymentTendered) AS payment(method, amount, tendered)
                WHERE NOT EXISTS (SELECT 1 FROM shortage)
            )
            -- Every tracked product sold loses the sold quantity from stock; a product with
            -- track_inventory off (e.g. a gift card) is left untouched. Negative stock is allowed by
            -- design for register sales (product.md) — overselling/backorder is real there, not a bug.
            UPDATE store_product sp
            SET stock = sp.stock - line.quantity, updated_at = @now
            FROM unnest(@lineProductIds, @lineQuantities) AS line(product_id, quantity)
            WHERE sp.store_product_id = line.product_id
              AND sp.track_inventory
              AND NOT EXISTS (SELECT 1 FROM shortage);

            -- Orders billed on account are also invoices (1_0_18.sql). A separate statement so it sees the order
            -- row written above, and writes nothing when that order wasn't created (a shortage).
            INSERT INTO ar_invoice (organization_id, customer_id, order_id, invoice_number, invoice_date, due_date, total, created_at)
            SELECT o.organization_id, o.customer_id, o.order_id, o.order_number, @invoiceDate::date, @invoiceDueDate::date, o.total, @now
            FROM sales_order o
            WHERE o.order_id = @orderId
              AND o.customer_id IS NOT NULL
              AND @invoiceDate::date IS NOT NULL
            """;

        return ExecuteAsync(dto.OrganizationId, dto.StoreId, sql, new
        {
            rejectOversell = dto.RejectOversell,
            requiresApproval = dto.RequiresApproval,
            awaitingPayment = dto.AwaitingPayment,
            purchaseOrderNumber = dto.PurchaseOrderNumber,
            dealerNote = dto.DealerNote,
            shipToRecipientName = dto.ShipTo?.RecipientName,
            shipToCompany = dto.ShipTo?.Company,
            shipToLine1 = dto.ShipTo?.Line1,
            shipToLine2 = dto.ShipTo?.Line2,
            shipToCity = dto.ShipTo?.City,
            shipToState = dto.ShipTo?.State,
            shipToPostalCode = dto.ShipTo?.PostalCode,
            shipToCountry = dto.ShipTo?.Country,
            shipToPhone = dto.ShipTo?.Phone,
            fulfillmentMethod = dto.FulfillmentMethod,
            approvalReason = dto.ApprovalReason,
            invoiceDate = dto.InvoiceDate,
            invoiceDueDate = dto.InvoiceDueDate,
            orderId = dto.OrderId,
            storeId = dto.StoreId,
            organizationId = dto.OrganizationId,
            customerId = dto.CustomerId,
            soldByUserId = dto.SoldByUserId,
            channel = dto.Channel.ToString(),
            dealerCustomerId = dto.DealerCustomerId,
            placedByContactId = dto.PlacedByContactId,
            paymentMethod = dto.PaymentMethod.ToString(),
            subtotal = dto.Subtotal,
            discountTotal = dto.DiscountTotal,
            taxTotal = dto.TaxTotal,
            total = dto.Total,
            now,
            lineProductIds = dto.Lines.Select(line => line.ProductId).ToArray(),
            lineQuantities = dto.Lines.Select(line => line.Quantity).ToArray(),
            lineUnitPrices = dto.Lines.Select(line => line.UnitPrice).ToArray(),
            paymentMethods = dto.Payments.Select(payment => payment.Method.ToString()).ToArray(),
            paymentAmounts = dto.Payments.Select(payment => payment.Amount).ToArray(),
            paymentTendered = dto.Payments.Select(payment => payment.Tendered).ToArray(),
        });
    }

    /// <inheritdoc />
    public Task<DashboardSummaryEntity> GetStoreDashboardSummaryAsync(Guid organizationId, Guid storeId, DashboardPeriod period)
    {
        // "Now"/the calendar day-of-week-of-month are the DB session's (UTC) — the schema has no
        // per-store timezone yet, so this is the simplest correct boundary until one exists. bounds
        // resolves the selected period entirely in SQL: range_start/range_end frame which orders count,
        // bucket_unit/bucket_step drive the trend chart's granularity (hourly within a day reads better
        // than daily; daily is the only sane granularity across a week or month).
        const string sql = """
            WITH bounds AS (
                SELECT
                    CASE @period WHEN 'WEEK' THEN date_trunc('week', now()) WHEN 'MONTH' THEN date_trunc('month', now()) ELSE date_trunc('day', now()) END AS range_start,
                    now() AS range_end,
                    CASE @period WHEN 'TODAY' THEN 'hour' ELSE 'day' END AS bucket_unit,
                    CASE @period WHEN 'TODAY' THEN interval '1 hour' ELSE interval '1 day' END AS bucket_step
            ),
            period_orders AS (
                SELECT o.order_id, o.total, o.created_at, COALESCE(SUM(op.quantity), 0) AS item_count
                FROM sales_order o
                LEFT JOIN sales_order_product op ON op.order_id = o.order_id
                CROSS JOIN bounds b
                WHERE o.store_id = @storeId
                  AND o.organization_id = @organizationId
                  AND o.status = 'COMPLETED'
                  AND o.created_at >= b.range_start
                  AND o.created_at <= b.range_end
                GROUP BY o.order_id, o.total, o.created_at
            ),
            buckets AS (
                SELECT generate_series(date_trunc(b.bucket_unit, b.range_start), date_trunc(b.bucket_unit, b.range_end), b.bucket_step) AS bucket_start
                FROM bounds b
            ),
            chart AS (
                SELECT bk.bucket_start, COALESCE(SUM(po.total), 0) AS sales
                FROM buckets bk
                LEFT JOIN period_orders po ON date_trunc((SELECT bucket_unit FROM bounds), po.created_at) = bk.bucket_start
                GROUP BY bk.bucket_start
            ),
            recent_sales AS (
                -- Not limited to the period: a slow day/week would otherwise show an empty feed instead
                -- of the store's actual recent activity.
                SELECT o.order_id, o.order_number, o.total, o.created_at, COALESCE(SUM(op.quantity), 0) AS item_count
                FROM sales_order o
                LEFT JOIN sales_order_product op ON op.order_id = o.order_id
                WHERE o.store_id = @storeId
                  AND o.organization_id = @organizationId
                  AND o.status = 'COMPLETED'
                GROUP BY o.order_id, o.order_number, o.total, o.created_at
                ORDER BY o.created_at DESC
                LIMIT 5
            )
            SELECT
                COALESCE((SELECT SUM(total) FROM period_orders), 0) AS Sales,
                (SELECT COUNT(*) FROM period_orders) AS Transactions,
                COALESCE((SELECT SUM(item_count) FROM period_orders), 0)::int AS ItemsSold,
                -- Summed from sales_order_payment, not sales_order.payment_method — a SPLIT sale's cash
                -- and card portions each need to land in their own bucket here (docs/payments.md).
                COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN period_orders po ON po.order_id = pay.order_id
                    WHERE pay.payment_method = 'CASH'
                ), 0) AS CashSalesTotal,
                COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN period_orders po ON po.order_id = pay.order_id
                    WHERE pay.payment_method = 'CARD'
                ), 0) AS CardSalesTotal,
                COALESCE(
                    (SELECT json_agg(json_build_object('timestamp', bucket_start, 'sales', sales) ORDER BY bucket_start) FROM chart),
                    '[]'
                ) AS ChartPoints,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'orderId', order_id,
                                    'orderNumber', order_number,
                                    'createdAt', created_at,
                                    'itemCount', item_count,
                                    'total', total
                                ) ORDER BY created_at DESC
                            )
                     FROM recent_sales),
                    '[]'
                ) AS RecentSales
            """;

        return QuerySingleAsync<DashboardSummaryEntity>(organizationId, storeId, sql, new { storeId, organizationId, period = period.ToString() });
    }

    /// <inheritdoc />
    public Task<OrganizationDashboardSummaryEntity> GetOrganizationDashboardSummaryAsync(Guid organizationId, DashboardPeriod period)
    {
        const string sql = """
            WITH bounds AS (
                SELECT
                    CASE @period WHEN 'WEEK' THEN date_trunc('week', now()) WHEN 'MONTH' THEN date_trunc('month', now()) ELSE date_trunc('day', now()) END AS range_start,
                    now() AS range_end,
                    CASE @period WHEN 'TODAY' THEN 'hour' ELSE 'day' END AS bucket_unit,
                    CASE @period WHEN 'TODAY' THEN interval '1 hour' ELSE interval '1 day' END AS bucket_step
            ),
            period_orders AS (
                SELECT o.order_id, o.total, o.created_at, COALESCE(SUM(op.quantity), 0) AS item_count
                FROM sales_order o
                LEFT JOIN sales_order_product op ON op.order_id = o.order_id
                CROSS JOIN bounds b
                WHERE o.organization_id = @organizationId
                  AND o.status = 'COMPLETED'
                  AND o.created_at >= b.range_start
                  AND o.created_at <= b.range_end
                GROUP BY o.order_id, o.total, o.created_at
            ),
            buckets AS (
                SELECT generate_series(date_trunc(b.bucket_unit, b.range_start), date_trunc(b.bucket_unit, b.range_end), b.bucket_step) AS bucket_start
                FROM bounds b
            ),
            chart AS (
                SELECT bk.bucket_start, COALESCE(SUM(po.total), 0) AS sales
                FROM buckets bk
                LEFT JOIN period_orders po ON date_trunc((SELECT bucket_unit FROM bounds), po.created_at) = bk.bucket_start
                GROUP BY bk.bucket_start
            ),
            recent_sales AS (
                -- Spans every store in the org, so each row also names its store (the store dashboard's
                -- equivalent query doesn't need to, since it's already scoped to one).
                SELECT o.order_id, o.order_number, o.store_id, s.name AS store_name, o.total, o.created_at,
                       COALESCE(SUM(op.quantity), 0) AS item_count
                FROM sales_order o
                LEFT JOIN sales_order_product op ON op.order_id = o.order_id
                JOIN store s ON s.store_id = o.store_id
                WHERE o.organization_id = @organizationId
                  AND o.status = 'COMPLETED'
                GROUP BY o.order_id, o.order_number, o.store_id, s.name, o.total, o.created_at
                ORDER BY o.created_at DESC
                LIMIT 5
            )
            SELECT
                COALESCE((SELECT SUM(total) FROM period_orders), 0) AS Sales,
                (SELECT COUNT(*) FROM period_orders) AS Transactions,
                COALESCE((SELECT SUM(item_count) FROM period_orders), 0)::int AS ItemsSold,
                -- Summed from sales_order_payment, not sales_order.payment_method — a SPLIT sale's cash
                -- and card portions each need to land in their own bucket here (docs/payments.md).
                COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN period_orders po ON po.order_id = pay.order_id
                    WHERE pay.payment_method = 'CASH'
                ), 0) AS CashSalesTotal,
                COALESCE((
                    SELECT SUM(pay.amount) FROM sales_order_payment pay
                    JOIN period_orders po ON po.order_id = pay.order_id
                    WHERE pay.payment_method = 'CARD'
                ), 0) AS CardSalesTotal,
                COALESCE(
                    (SELECT json_agg(json_build_object('timestamp', bucket_start, 'sales', sales) ORDER BY bucket_start) FROM chart),
                    '[]'
                ) AS ChartPoints,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'orderId', order_id,
                                    'orderNumber', order_number,
                                    'storeId', store_id,
                                    'storeName', store_name,
                                    'createdAt', created_at,
                                    'itemCount', item_count,
                                    'total', total
                                ) ORDER BY created_at DESC
                            )
                     FROM recent_sales),
                    '[]'
                ) AS RecentSales
            """;

        return QuerySingleAsync<OrganizationDashboardSummaryEntity>(organizationId, sql, new { organizationId, period = period.ToString() });
    }

    /// <inheritdoc />
    public Task<IEnumerable<ReturnEntity>> GetStoreReturnsAsync(Guid organizationId, Guid storeId)
    {
        // Lines are included here (unlike GetStoreOrdersAsync's list), since the Returns tab computes
        // "how much of this order is still returnable" client-side from the full list, not a per-order
        // lookup — see returns.tsx's returnedQuantity(). Return volume is low enough for this to be cheap.
        const string sql = """
            SELECT
                r.return_id AS ReturnId,
                r.store_id AS StoreId,
                r.order_id AS OrderId,
                o.order_number AS OrderNumber,
                sc.name AS CustomerName,
                r.status::text AS Status,
                r.reason AS Reason,
                r.refund_method::text AS RefundMethod,
                r.refund_total AS RefundTotal,
                TRIM(ua.first_name || ' ' || ua.last_name) AS ProcessedByName,
                r.created_at AS CreatedAt,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'productId', sp.store_product_id,
                                    'name', sp.name,
                                    'sku', sp.sku,
                                    'quantity', rp.quantity,
                                    'soldPrice', rp.sold_price,
                                    'refundAmount', rp.refund_amount,
                                    'restock', rp.restock
                                ) ORDER BY sp.name
                            )
                     FROM sales_order_return_product rp
                     JOIN store_product sp ON sp.store_product_id = rp.store_product_id
                     WHERE rp.return_id = r.return_id),
                    '[]'
                ) AS Lines
            FROM sales_order_return r
            JOIN sales_order o ON o.order_id = r.order_id
            LEFT JOIN store_customer sc ON sc.store_customer_id = o.store_customer_id
            LEFT JOIN user_account ua ON ua.user_id = r.processed_by_user_id
            WHERE r.store_id = @storeId
              AND r.organization_id = @organizationId
            ORDER BY r.created_at DESC
            """;

        return QueryAsync<ReturnEntity>(organizationId, storeId, sql, new { storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<ReturnEntity?> GetReturnByIdAsync(Guid organizationId, Guid storeId, Guid returnId)
    {
        const string sql = """
            SELECT
                r.return_id AS ReturnId,
                r.store_id AS StoreId,
                r.order_id AS OrderId,
                o.order_number AS OrderNumber,
                sc.name AS CustomerName,
                r.status::text AS Status,
                r.reason AS Reason,
                r.refund_method::text AS RefundMethod,
                r.refund_total AS RefundTotal,
                TRIM(ua.first_name || ' ' || ua.last_name) AS ProcessedByName,
                r.created_at AS CreatedAt,
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'productId', sp.store_product_id,
                                    'name', sp.name,
                                    'sku', sp.sku,
                                    'quantity', rp.quantity,
                                    'soldPrice', rp.sold_price,
                                    'refundAmount', rp.refund_amount,
                                    'restock', rp.restock
                                ) ORDER BY sp.name
                            )
                     FROM sales_order_return_product rp
                     JOIN store_product sp ON sp.store_product_id = rp.store_product_id
                     WHERE rp.return_id = r.return_id),
                    '[]'
                ) AS Lines
            FROM sales_order_return r
            JOIN sales_order o ON o.order_id = r.order_id
            LEFT JOIN store_customer sc ON sc.store_customer_id = o.store_customer_id
            LEFT JOIN user_account ua ON ua.user_id = r.processed_by_user_id
            WHERE r.return_id = @returnId
              AND r.store_id = @storeId
              AND r.organization_id = @organizationId
            """;

        return QuerySingleOrDefaultAsync<ReturnEntity>(organizationId, storeId, sql, new { returnId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<ReturnProductEntity>> GetReturnedQuantitiesByOrderIdAsync(Guid organizationId, Guid storeId, Guid orderId)
    {
        // How much of each line on this order has already come back, across every non-voided return
        // against it — used to cap a new return's quantities server-side. Only Quantity/ProductId of
        // the returned entity are meaningful here; the rest come back default/empty.
        const string sql = """
            SELECT
                rp.store_product_id AS ProductId,
                ''::text AS Name,
                SUM(rp.quantity)::int AS Quantity
            FROM sales_order_return_product rp
            JOIN sales_order_return r ON r.return_id = rp.return_id
            WHERE r.order_id = @orderId
              AND r.store_id = @storeId
              AND r.organization_id = @organizationId
              AND r.status != 'VOIDED'
            GROUP BY rp.store_product_id
            """;

        return QueryAsync<ReturnProductEntity>(organizationId, storeId, sql, new { orderId, storeId, organizationId });
    }

    /// <inheritdoc />
    public Task CreateReturnAsync(CreateReturnDto dto, DateTimeOffset now)
    {
        // One statement, same shape as CreateOrderAsync: the return + its lines + the restock and (if
        // applicable) store-credit side effects all land together, so a partial failure can't leave a
        // return recorded without its stock/credit effects actually happening.
        const string sql = """
            WITH ins_return AS (
                INSERT INTO sales_order_return (
                    return_id, store_id, organization_id, order_id, processed_by_user_id,
                    status, reason, refund_method, refund_total, created_at, completed_at
                )
                VALUES (
                    @returnId, @storeId, @organizationId, @orderId, @processedByUserId,
                    'COMPLETED'::return_status, @reason, @refundMethod::refund_method, @refundTotal, @now, @now
                )
            ),
            ins_lines AS (
                INSERT INTO sales_order_return_product (return_id, store_product_id, quantity, sold_price, refund_amount, restock)
                SELECT @returnId, line.store_product_id, line.quantity, line.sold_price, line.refund_amount, line.restock
                FROM unnest(@lineProductIds, @lineQuantities, @lineSoldPrices, @lineRefundAmounts, @lineRestocks)
                    AS line(store_product_id, quantity, sold_price, refund_amount, restock)
            ),
            restock_upd AS (
                -- Only the lines the cashier flagged restock=true — pre-filtered by the caller, not
                -- filtered here, so this simply updates whatever it's given.
                UPDATE store_product sp
                SET stock = sp.stock + line.quantity, updated_at = @now
                FROM unnest(@restockProductIds, @restockQuantities) AS line(store_product_id, quantity)
                WHERE sp.store_product_id = line.store_product_id
                  AND sp.track_inventory
            )
            -- No-op unless refund_method is STORE_CREDIT — @customerId is null for a walk-in sale, and
            -- `store_customer_id = NULL` never matches any row, so this is safe to run unconditionally.
            UPDATE store_customer sc
            SET store_credit_balance = store_credit_balance + @refundTotal, updated_at = @now
            WHERE sc.store_customer_id = @customerId
              AND @isStoreCredit
            """;

        return ExecuteAsync(dto.OrganizationId, dto.StoreId, sql, new
        {
            returnId = dto.ReturnId,
            storeId = dto.StoreId,
            organizationId = dto.OrganizationId,
            orderId = dto.OrderId,
            processedByUserId = dto.ProcessedByUserId,
            reason = dto.Reason,
            refundMethod = dto.RefundMethod.ToString(),
            refundTotal = dto.RefundTotal,
            now,
            customerId = dto.CustomerId,
            isStoreCredit = dto.RefundMethod == RefundMethod.STORE_CREDIT,
            lineProductIds = dto.Lines.Select(line => line.ProductId).ToArray(),
            lineQuantities = dto.Lines.Select(line => line.Quantity).ToArray(),
            lineSoldPrices = dto.Lines.Select(line => line.SoldPrice).ToArray(),
            lineRefundAmounts = dto.Lines.Select(line => line.RefundAmount).ToArray(),
            lineRestocks = dto.Lines.Select(line => line.Restock).ToArray(),
            restockProductIds = dto.Lines.Where(line => line.Restock).Select(line => line.ProductId).ToArray(),
            restockQuantities = dto.Lines.Where(line => line.Restock).Select(line => line.Quantity).ToArray(),
        });
    }
}
