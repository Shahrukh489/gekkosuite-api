using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class DealerRepository : BaseRepository, IDealerRepository
{
    // Every product at the store, priced for one dealer's tier (1_0_15.sql): the tier's override, else
    // cost + the tier's markup when there's a cost, else the store's own price. A dealer with no tier
    // (@priceTierId NULL) joins no tier row and so pays the store price. Cost is used here but never
    // selected out. A variant has no name of its own, so it shows as its group's name plus its option
    // values ("Flavored Syrup - Vanilla"). Callers add their own filters and keep only Price > 0: an item
    // with no usable price (e.g. a $0-cost import nobody priced yet) is never offered.
    private const string PricedProducts = """
        SELECT
            sp.store_product_id AS StoreProductId,
            COALESCE(sp.name, concat_ws(' - ', spg.name, NULLIF(concat_ws(' / ', sp.variant_option_one_value, sp.variant_option_two_value, sp.variant_option_three_value), ''))) AS Name,
            sp.sku AS Sku,
            COALESCE(sp.category, spg.category) AS Category,
            COALESCE(sp.brand, spg.brand) AS Brand,
            COALESCE(
                ptp.price,
                CASE WHEN pt.price_tier_id IS NOT NULL AND sp.cost > 0 THEN round(sp.cost * (1 + pt.markup_percent / 100), 2) END,
                sp.price
            ) AS Price,
            sp.stock AS Stock,
            sp.track_inventory AS TrackInventory,
            sp.is_taxable AS IsTaxable,
            sp.tax_rate AS TaxRate
        FROM store_product sp
        LEFT JOIN store_product_group spg ON spg.group_id = sp.group_id
        LEFT JOIN price_tier pt ON pt.price_tier_id = @priceTierId::uuid AND pt.organization_id = sp.organization_id AND NOT pt.is_deleted
        LEFT JOIN price_tier_product ptp ON ptp.price_tier_id = pt.price_tier_id AND ptp.store_product_id = sp.store_product_id
        WHERE sp.store_id = @storeId
          AND sp.organization_id = @organizationId
          AND sp.is_active
          AND NOT sp.is_deleted
        """;

    // Orders are the dealer's own only: customer_id from the token, and the portal channel.
    private const string OrderColumns = $"""
        o.order_id AS OrderId,
        o.order_number AS OrderNumber,
        o.status::text AS Status,
        o.payment_method::text AS PaymentMethod,
        s.name AS StoreName,
        cc.name AS PlacedByName,
        COALESCE((SELECT SUM(op.quantity) FROM sales_order_product op WHERE op.order_id = o.order_id), 0)::int AS ItemCount,
        o.subtotal AS Subtotal,
        o.tax_total AS TaxTotal,
        o.total AS Total,
        o.created_at AS CreatedAt,
        o.approval_status AS ApprovalStatus,
        -- only a decline's reason is meant for the dealer; an approval note stays internal
        CASE WHEN o.approval_status = 'REJECTED' THEN o.approval_note END AS DeclineReason,
        o.prepayment_status AS PrepaymentStatus,
        o.purchase_order_number AS PurchaseOrderNumber,
        o.dealer_note AS DealerNote,
        (SELECT COUNT(*) FROM shipment sh WHERE sh.order_id = o.order_id)::int AS ShipmentCount,
        latest.carrier AS LatestCarrier,
        latest.tracking_number AS LatestTrackingNumber,
        latest.shipped_on AS LatestShippedOn,
        o.fulfillment_method AS FulfillmentMethod,
        s.address AS StoreAddress,
        s.city AS StoreCity,
        s.state AS StoreState,
        s.postal_code AS StorePostalCode,
        {ShipToSql.Columns}
        """;

    public DealerRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<DealerCatalogItemEntity>> GetCatalogAsync(Guid organizationId, Guid storeId, Guid? priceTierId)
    {
        const string sql = $"""
            SELECT * FROM (
                {PricedProducts}
                  AND (sp.stock > 0 OR NOT sp.track_inventory)
            ) priced
            WHERE Price > 0
            ORDER BY Name, Sku
            """;

        return QueryAsync<DealerCatalogItemEntity>(organizationId, storeId, sql, new { storeId, organizationId, priceTierId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<DealerCatalogItemEntity>> GetOrderableProductsAsync(Guid organizationId, Guid storeId, Guid? priceTierId, Guid[] storeProductIds)
    {
        const string sql = $"""
            SELECT * FROM (
                {PricedProducts}
                  AND sp.store_product_id = ANY(@storeProductIds)
            ) priced
            WHERE Price > 0
            """;

        return QueryAsync<DealerCatalogItemEntity>(organizationId, storeId, sql, new { storeProductIds, storeId, organizationId, priceTierId });
    }

    /// <inheritdoc />
    public async Task<bool> IsTaxExemptAsync(Guid organizationId, Guid customerId)
    {
        const string sql = """
            SELECT c.tax_exempt AND (c.tax_exemption_expires_at IS NULL OR c.tax_exemption_expires_at > now())
            FROM customer c
            WHERE c.customer_id = @customerId
              AND c.organization_id = @organizationId
            """;

        bool? exempt = await QuerySingleOrDefaultAsync<bool?>(organizationId, sql, new { customerId, organizationId });
        return exempt ?? false;
    }

    /// <inheritdoc />
    public Task<IEnumerable<DealerOrderEntity>> GetOrdersAsync(Guid organizationId, Guid customerId)
    {
        const string sql = $"""
            SELECT {OrderColumns}
            FROM sales_order o
            -- the order's most recent shipment, for the list's tracking column
            LEFT JOIN LATERAL (
                SELECT sh.carrier, sh.tracking_number, sh.shipped_on
                FROM shipment sh
                WHERE sh.order_id = o.order_id
                ORDER BY sh.shipped_on DESC, sh.created_at DESC
                LIMIT 1
            ) latest ON TRUE
            JOIN store s ON s.store_id = o.store_id
            JOIN customer_contact cc ON cc.customer_contact_id = o.placed_by_contact_id
            WHERE o.customer_id = @customerId
              AND o.organization_id = @organizationId
              AND o.channel = 'DEALER_PORTAL'
            ORDER BY o.created_at DESC
            """;

        return QueryAsync<DealerOrderEntity>(organizationId, sql, new { customerId, organizationId });
    }

    /// <inheritdoc />
    public Task<DealerOrderEntity?> GetOrderAsync(Guid organizationId, Guid customerId, Guid orderId)
    {
        const string sql = $"""
            SELECT
                {OrderColumns},
                COALESCE(
                    (SELECT json_agg(
                                json_build_object(
                                    'productId', sp.store_product_id,
                                    'name', COALESCE(sp.name, concat_ws(' - ', spg.name, NULLIF(concat_ws(' / ', sp.variant_option_one_value, sp.variant_option_two_value, sp.variant_option_three_value), ''))),
                                    'sku', sp.sku,
                                    'quantity', op.quantity,
                                    'unitPrice', op.unit_price
                                ) ORDER BY sp.name
                            )
                     FROM sales_order_product op
                     JOIN store_product sp ON sp.store_product_id = op.store_product_id
                     LEFT JOIN store_product_group spg ON spg.group_id = sp.group_id
                     WHERE op.order_id = o.order_id),
                    '[]'
                ) AS Lines
            FROM sales_order o
            -- the order's most recent shipment, for the list's tracking column
            LEFT JOIN LATERAL (
                SELECT sh.carrier, sh.tracking_number, sh.shipped_on
                FROM shipment sh
                WHERE sh.order_id = o.order_id
                ORDER BY sh.shipped_on DESC, sh.created_at DESC
                LIMIT 1
            ) latest ON TRUE
            JOIN store s ON s.store_id = o.store_id
            JOIN customer_contact cc ON cc.customer_contact_id = o.placed_by_contact_id
            WHERE o.order_id = @orderId
              AND o.customer_id = @customerId
              AND o.organization_id = @organizationId
              AND o.channel = 'DEALER_PORTAL'
            """;

        return QuerySingleOrDefaultAsync<DealerOrderEntity>(organizationId, sql, new { orderId, customerId, organizationId });
    }

    /// <inheritdoc />
    public Task<Guid?> GetDealerOrderCustomerIdAsync(Guid organizationId, Guid orderId)
    {
        const string sql = """
            SELECT customer_id
            FROM sales_order
            WHERE order_id = @orderId
              AND organization_id = @organizationId
              AND channel = 'DEALER_PORTAL'
              AND customer_id IS NOT NULL
            """;

        return QuerySingleOrDefaultAsync<Guid?>(organizationId, sql, new { orderId, organizationId });
    }

    /// <inheritdoc />
    public Task<InvoicePartiesEntity?> GetInvoicePartiesAsync(Guid organizationId, Guid customerId, Guid orderId)
    {
        const string sql = """
            SELECT
                org.organization_id AS OrganizationId,
                org.name AS OrganizationName,
                s.address AS StoreAddress,
                s.city AS StoreCity,
                s.state AS StoreState,
                s.postal_code AS StorePostalCode,
                s.phone AS StorePhone,
                s.email AS StoreEmail,
                c.name AS CustomerName,
                cbd.legal_business_name AS LegalBusinessName,
                c.phone AS CustomerPhone,
                c.address_line1 AS AddressLine1,
                c.address_line2 AS AddressLine2,
                c.city AS City,
                c.state AS State,
                c.postal_code AS PostalCode,
                c.country AS Country,
                cbd.billing_terms AS BillingTerms,
                cc.name AS PlacedByName,
                cc.email AS PlacedByEmail
            FROM sales_order o
            JOIN organization org ON org.organization_id = o.organization_id
            JOIN store s ON s.store_id = o.store_id
            JOIN customer c ON c.customer_id = o.customer_id
            LEFT JOIN customer_business_detail cbd ON cbd.customer_id = c.customer_id
            JOIN customer_contact cc ON cc.customer_contact_id = o.placed_by_contact_id
            WHERE o.order_id = @orderId
              AND o.customer_id = @customerId
              AND o.organization_id = @organizationId
              AND o.channel = 'DEALER_PORTAL'
            """;

        return QuerySingleOrDefaultAsync<InvoicePartiesEntity>(organizationId, sql, new { orderId, customerId, organizationId });
    }
}
