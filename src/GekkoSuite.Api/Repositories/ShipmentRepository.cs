using Dapper;
using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class ShipmentRepository : BaseRepository, IShipmentRepository
{
    private const string DealerOrderSelect = $"""
        SELECT
            o.order_id AS OrderId,
            o.order_number AS OrderNumber,
            o.customer_id AS CustomerId,
            c.name AS DealerName,
            s.name AS StoreName,
            cc.name AS PlacedByName,
            cc.email AS PlacedByEmail,
            org.name AS OrganizationName,
            o.status::text AS Status,
            o.approval_status AS ApprovalStatus,
            o.prepayment_status AS PrepaymentStatus,
            o.purchase_order_number AS PurchaseOrderNumber,
            o.dealer_note AS DealerNote,
            o.total AS Total,
            COALESCE((SELECT SUM(op.quantity) FROM sales_order_product op WHERE op.order_id = o.order_id), 0)::int AS ItemCount,
            o.created_at AS CreatedAt,
            (SELECT COUNT(*) FROM shipment sh WHERE sh.order_id = o.order_id)::int AS ShipmentCount,
            (SELECT MAX(sh.shipped_on) FROM shipment sh WHERE sh.order_id = o.order_id) AS LastShippedOn,
            o.fulfillment_method AS FulfillmentMethod,
            {ShipToSql.Columns}
        FROM sales_order o
        JOIN customer c ON c.customer_id = o.customer_id
        JOIN store s ON s.store_id = o.store_id
        JOIN customer_contact cc ON cc.customer_contact_id = o.placed_by_contact_id
        JOIN organization org ON org.organization_id = o.organization_id
        WHERE o.organization_id = @organizationId
          AND o.channel = 'DEALER_PORTAL'
        """;

    private const string ShipmentSelect = """
        SELECT
            sh.shipment_id AS ShipmentId,
            sh.order_id AS OrderId,
            sh.carrier AS Carrier,
            sh.tracking_number AS TrackingNumber,
            sh.shipped_on AS ShippedOn,
            sh.note AS Note,
            NULLIF(trim(concat_ws(' ', u.first_name, u.last_name)), '') AS CreatedByName,
            sh.created_at AS CreatedAt,
            sh.source AS Source,
            sh.easypost_shipment_id AS EasyPostShipmentId,
            sh.label_service AS LabelService,
            sh.postage_amount AS PostageAmount,
            sh.label_url AS LabelUrl,
            COALESCE(
                (SELECT json_agg(json_build_object('photoId', p.photo_id, 'width', p.width, 'height', p.height) ORDER BY p.created_at)
                 FROM shipment_photo p
                 WHERE p.shipment_id = sh.shipment_id),
                '[]'
            ) AS Photos
        FROM shipment sh
        LEFT JOIN user_account u ON u.user_id = sh.created_by_user_id
        WHERE sh.organization_id = @organizationId
          AND sh.order_id = @orderId
        """;

    public ShipmentRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<StaffDealerOrderEntity>> GetDealerOrdersAsync(Guid organizationId, string filter)
    {
        string condition = filter switch
        {
            "to_ship" => "AND o.status = 'COMPLETED' AND NOT EXISTS (SELECT 1 FROM shipment sh WHERE sh.order_id = o.order_id)",
            "shipped" => "AND EXISTS (SELECT 1 FROM shipment sh WHERE sh.order_id = o.order_id)",
            _ => string.Empty,
        };

        // Oldest unshipped first is the packing queue; otherwise newest first.
        string order = filter == "to_ship" ? "o.created_at" : "o.created_at DESC";
        string sql = $"""
            {DealerOrderSelect}
              {condition}
            ORDER BY {order}
            LIMIT 300
            """;
        return QueryAsync<StaffDealerOrderEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<int> CountToShipAsync(Guid organizationId)
    {
        const string sql = """
            SELECT COUNT(*)::int
            FROM sales_order o
            WHERE o.organization_id = @organizationId
              AND o.channel = 'DEALER_PORTAL'
              AND o.status = 'COMPLETED'
              AND NOT EXISTS (SELECT 1 FROM shipment sh WHERE sh.order_id = o.order_id)
            """;
        return QuerySingleAsync<int>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<StaffDealerOrderEntity?> GetDealerOrderAsync(Guid organizationId, Guid orderId)
    {
        const string sql = $"""
            {DealerOrderSelect}
              AND o.order_id = @orderId
            """;
        return QuerySingleOrDefaultAsync<StaffDealerOrderEntity>(organizationId, sql, new { organizationId, orderId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<ShipmentEntity>> GetShipmentsAsync(Guid organizationId, Guid orderId)
    {
        const string sql = $"""
            {ShipmentSelect}
            ORDER BY sh.shipped_on, sh.created_at
            """;
        return QueryAsync<ShipmentEntity>(organizationId, sql, new { organizationId, orderId });
    }

    /// <inheritdoc />
    public Task<ShipmentEntity?> GetShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId)
    {
        const string sql = $"""
            {ShipmentSelect}
              AND sh.shipment_id = @shipmentId
            """;
        return QuerySingleOrDefaultAsync<ShipmentEntity>(organizationId, sql, new { organizationId, orderId, shipmentId });
    }

    /// <inheritdoc />
    public Task CreateShipmentAsync(Guid organizationId, ShipmentEntity shipment, Guid userId)
    {
        const string sql = """
            INSERT INTO shipment (shipment_id, organization_id, order_id, carrier, tracking_number, shipped_on, note, created_by_user_id, source, easypost_shipment_id, label_service, postage_amount, label_url)
            VALUES (@ShipmentId, @organizationId, @OrderId, @Carrier, @TrackingNumber, @ShippedOn, @Note, @userId, @Source, @EasyPostShipmentId, @LabelService, @PostageAmount, @LabelUrl)
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, shipment.ShipmentId, shipment.OrderId, shipment.Carrier, shipment.TrackingNumber, shipment.ShippedOn, shipment.Note, userId, shipment.Source, shipment.EasyPostShipmentId, shipment.LabelService, shipment.PostageAmount, shipment.LabelUrl });
    }

    /// <inheritdoc />
    public async Task<bool> UpdateShipmentAsync(Guid organizationId, ShipmentEntity shipment)
    {
        const string sql = """
            UPDATE shipment
            SET carrier = @Carrier, tracking_number = @TrackingNumber, shipped_on = @ShippedOn, note = @Note, updated_at = now()
            WHERE shipment_id = @ShipmentId
              AND order_id = @OrderId
              AND organization_id = @organizationId
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, shipment.ShipmentId, shipment.OrderId, shipment.Carrier, shipment.TrackingNumber, shipment.ShippedOn, shipment.Note }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId)
    {
        const string sql = """
            DELETE FROM shipment
            WHERE shipment_id = @shipmentId
              AND order_id = @orderId
              AND organization_id = @organizationId
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, orderId, shipmentId }) > 0;
    }

    /// <inheritdoc />
    public Task<bool> AddPhotoAsync(Guid organizationId, Guid shipmentId, byte[] image, int width, int height, int maxPhotos)
    {
        const string lockSql = "SELECT 1 FROM shipment WHERE shipment_id = @shipmentId AND organization_id = @organizationId FOR UPDATE";
        const string countSql = "SELECT COUNT(*) FROM shipment_photo WHERE shipment_id = @shipmentId";
        const string insertSql = """
            INSERT INTO shipment_photo (organization_id, shipment_id, image, content_type, width, height)
            VALUES (@organizationId, @shipmentId, @image, 'image/jpeg', @width, @height)
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            // Locks the shipment row so two uploads at once are counted one after the other.
            if (await connection.QuerySingleOrDefaultAsync<int?>(lockSql, new { shipmentId, organizationId }) is null)
            {
                return false;
            }

            if (await connection.QuerySingleAsync<long>(countSql, new { shipmentId }) >= maxPhotos)
            {
                return false;
            }

            await connection.ExecuteAsync(insertSql, new { organizationId, shipmentId, image, width, height });
            return true;
        });
    }

    /// <inheritdoc />
    public async Task<bool> DeletePhotoAsync(Guid organizationId, Guid shipmentId, Guid photoId)
    {
        const string sql = """
            DELETE FROM shipment_photo
            WHERE photo_id = @photoId
              AND shipment_id = @shipmentId
              AND organization_id = @organizationId
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, shipmentId, photoId }) > 0;
    }

    /// <inheritdoc />
    public Task<ShipmentPhotoFileEntity?> GetPhotoAsync(Guid organizationId, Guid photoId)
    {
        const string sql = """
            SELECT image AS Image, content_type AS ContentType
            FROM shipment_photo
            WHERE photo_id = @photoId
              AND organization_id = @organizationId
            """;
        return QuerySingleOrDefaultAsync<ShipmentPhotoFileEntity>(organizationId, sql, new { organizationId, photoId });
    }
}
