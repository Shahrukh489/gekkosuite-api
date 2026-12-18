using Dapper;
using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class ShippingAddressRepository : BaseRepository, IShippingAddressRepository
{
    private const string AddressSelect = """
        SELECT
            address_id AS AddressId,
            customer_id AS CustomerId,
            label AS Label,
            recipient_name AS RecipientName,
            company AS Company,
            line1 AS Line1,
            line2 AS Line2,
            city AS City,
            state AS State,
            postal_code AS PostalCode,
            country AS Country,
            phone AS Phone,
            is_default AS IsDefault
        FROM customer_shipping_address
        WHERE organization_id = @organizationId
          AND customer_id = @customerId
        """;

    // Clears the dealer's current default so another row can take it (the one-default index is checked per statement).
    private const string ClearDefaultSql = "UPDATE customer_shipping_address SET is_default = FALSE, updated_at = now() WHERE organization_id = @organizationId AND customer_id = @customerId AND is_default AND address_id <> @addressId";

    public ShippingAddressRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<ShippingAddressEntity>> GetAddressesAsync(Guid organizationId, Guid customerId)
    {
        const string sql = $"""
            {AddressSelect}
            ORDER BY is_default DESC, created_at
            """;
        return QueryAsync<ShippingAddressEntity>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task<ShippingAddressEntity?> GetAddressAsync(Guid organizationId, Guid customerId, Guid addressId)
    {
        const string sql = $"""
            {AddressSelect}
              AND address_id = @addressId
            """;
        return QuerySingleOrDefaultAsync<ShippingAddressEntity>(organizationId, sql, new { organizationId, customerId, addressId });
    }

    /// <inheritdoc />
    public Task CreateAddressAsync(Guid organizationId, ShippingAddressEntity address)
    {
        const string sql = """
            INSERT INTO customer_shipping_address (address_id, organization_id, customer_id, label, recipient_name, company, line1, line2, city, state, postal_code, country, phone, is_default)
            VALUES (@AddressId, @organizationId, @CustomerId, @Label, @RecipientName, @Company, @Line1, @Line2, @City, @State, @PostalCode, @Country, @Phone,
                    @IsDefault OR NOT EXISTS (SELECT 1 FROM customer_shipping_address WHERE customer_id = @CustomerId))
            """;
        return RunInTransactionAsync(organizationId, async connection =>
        {
            if (address.IsDefault)
            {
                await connection.ExecuteAsync(ClearDefaultSql, new { organizationId, customerId = address.CustomerId, addressId = address.AddressId });
            }

            return await connection.ExecuteAsync(sql, new { organizationId, address.AddressId, address.CustomerId, address.Label, address.RecipientName, address.Company, address.Line1, address.Line2, address.City, address.State, address.PostalCode, address.Country, address.Phone, address.IsDefault });
        });
    }

    /// <inheritdoc />
    public Task<bool> UpdateAddressAsync(Guid organizationId, ShippingAddressEntity address)
    {
        const string sql = """
            UPDATE customer_shipping_address
            SET label = @Label,
                recipient_name = @RecipientName,
                company = @Company,
                line1 = @Line1,
                line2 = @Line2,
                city = @City,
                state = @State,
                postal_code = @PostalCode,
                country = @Country,
                phone = @Phone,
                is_default = is_default OR @IsDefault,
                updated_at = now()
            WHERE organization_id = @organizationId
              AND customer_id = @CustomerId
              AND address_id = @AddressId
            """;
        return RunInTransactionAsync(organizationId, async connection =>
        {
            const string existsSql = "SELECT 1 FROM customer_shipping_address WHERE organization_id = @organizationId AND customer_id = @CustomerId AND address_id = @AddressId FOR UPDATE";
            if (await connection.QuerySingleOrDefaultAsync<int?>(existsSql, new { organizationId, address.CustomerId, address.AddressId }) is null)
            {
                return false;
            }

            if (address.IsDefault)
            {
                await connection.ExecuteAsync(ClearDefaultSql, new { organizationId, customerId = address.CustomerId, addressId = address.AddressId });
            }

            await connection.ExecuteAsync(sql, new { organizationId, address.AddressId, address.CustomerId, address.Label, address.RecipientName, address.Company, address.Line1, address.Line2, address.City, address.State, address.PostalCode, address.Country, address.Phone, address.IsDefault });
            return true;
        });
    }

    /// <inheritdoc />
    public Task<bool> DeleteAddressAsync(Guid organizationId, Guid customerId, Guid addressId)
    {
        const string deleteSql = "DELETE FROM customer_shipping_address WHERE organization_id = @organizationId AND customer_id = @customerId AND address_id = @addressId RETURNING is_default";
        const string promoteSql = """
            UPDATE customer_shipping_address
            SET is_default = TRUE, updated_at = now()
            WHERE address_id = (
                SELECT address_id FROM customer_shipping_address
                WHERE organization_id = @organizationId AND customer_id = @customerId
                ORDER BY created_at
                LIMIT 1)
            """;
        return RunInTransactionAsync(organizationId, async connection =>
        {
            bool? wasDefault = await connection.QuerySingleOrDefaultAsync<bool?>(deleteSql, new { organizationId, customerId, addressId });
            if (wasDefault is null)
            {
                return false;
            }

            if (wasDefault.Value)
            {
                await connection.ExecuteAsync(promoteSql, new { organizationId, customerId });
            }

            return true;
        });
    }

    /// <inheritdoc />
    public async Task<bool> SetOrderShipToAsync(Guid organizationId, Guid orderId, ShippingAddressEntity address)
    {
        const string sql = """
            UPDATE sales_order
            SET ship_to_recipient_name = @RecipientName,
                ship_to_company = @Company,
                ship_to_line1 = @Line1,
                ship_to_line2 = @Line2,
                ship_to_city = @City,
                ship_to_state = @State,
                ship_to_postal_code = @PostalCode,
                ship_to_country = @Country,
                ship_to_phone = @Phone,
                fulfillment_method = 'SHIP'
            WHERE organization_id = @organizationId
              AND order_id = @orderId
              AND customer_id = @CustomerId
              AND channel = 'DEALER_PORTAL'
            """;
        int rows = await ExecuteAsync(organizationId, sql, new { organizationId, orderId, address.CustomerId, address.RecipientName, address.Company, address.Line1, address.Line2, address.City, address.State, address.PostalCode, address.Country, address.Phone });
        return rows == 1;
    }

    /// <inheritdoc />
    public async Task<bool> SetFulfillmentMethodAsync(Guid organizationId, Guid orderId, string method)
    {
        const string sql = """
            UPDATE sales_order
            SET fulfillment_method = @method,
                ship_to_recipient_name = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_recipient_name END,
                ship_to_company = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_company END,
                ship_to_line1 = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_line1 END,
                ship_to_line2 = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_line2 END,
                ship_to_city = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_city END,
                ship_to_state = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_state END,
                ship_to_postal_code = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_postal_code END,
                ship_to_country = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_country END,
                ship_to_phone = CASE WHEN @method = 'PICKUP' THEN NULL ELSE ship_to_phone END
            WHERE organization_id = @organizationId
              AND order_id = @orderId
              AND channel = 'DEALER_PORTAL'
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, orderId, method }) == 1;
    }

    /// <inheritdoc />
    public Task<ShipFromEntity?> GetStoreAddressAsync(Guid organizationId, Guid storeId)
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
            FROM store s
            JOIN organization org ON org.organization_id = s.organization_id
            WHERE s.organization_id = @organizationId
              AND s.store_id = @storeId
            """;
        return QuerySingleOrDefaultAsync<ShipFromEntity>(organizationId, sql, new { organizationId, storeId });
    }
}

/// <summary>The ship_to_* columns of sales_order o, aliased for IShipToFields, for the order queries that show them.</summary>
public static class ShipToSql
{
    /// <summary>Columns to append to a SELECT on sales_order aliased o.</summary>
    public const string Columns = """
        o.ship_to_recipient_name AS ShipToRecipientName,
        o.ship_to_company AS ShipToCompany,
        o.ship_to_line1 AS ShipToLine1,
        o.ship_to_line2 AS ShipToLine2,
        o.ship_to_city AS ShipToCity,
        o.ship_to_state AS ShipToState,
        o.ship_to_postal_code AS ShipToPostalCode,
        o.ship_to_country AS ShipToCountry,
        o.ship_to_phone AS ShipToPhone
        """;
}
