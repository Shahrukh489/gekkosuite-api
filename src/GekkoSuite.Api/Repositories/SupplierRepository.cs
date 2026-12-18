using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class SupplierRepository : BaseRepository, ISupplierRepository
{
    public SupplierRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<SupplierEntity>> GetSuppliersAsync(Guid organizationId)
    {
        const string sql = """
            SELECT
                supplier_id AS SupplierId,
                organization_id AS OrganizationId,
                name AS Name,
                description AS Description,
                email AS Email,
                phone AS Phone,
                created_at AS CreatedAt
            FROM supplier
            WHERE organization_id = @organizationId
              AND NOT is_deleted
            ORDER BY name
            """;

        return QueryAsync<SupplierEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<SupplierEntity?> GetSupplierByIdAsync(Guid organizationId, Guid supplierId)
    {
        const string sql = """
            SELECT
                supplier_id AS SupplierId,
                organization_id AS OrganizationId,
                name AS Name,
                description AS Description,
                email AS Email,
                phone AS Phone,
                created_at AS CreatedAt
            FROM supplier
            WHERE supplier_id = @supplierId
              AND organization_id = @organizationId
              AND NOT is_deleted
            """;

        return QuerySingleOrDefaultAsync<SupplierEntity>(organizationId, sql, new { supplierId, organizationId });
    }

    /// <inheritdoc />
    public Task<SupplierEntity> CreateSupplierAsync(Guid organizationId, Guid supplierId, string name, string? description, string? email, string? phone, DateTimeOffset now)
    {
        const string sql = """
            INSERT INTO supplier (supplier_id, organization_id, name, description, email, phone, created_at, is_deleted)
            VALUES (@supplierId, @organizationId, @name, @description, @email, @phone, @now, FALSE)
            RETURNING
                supplier_id AS SupplierId,
                organization_id AS OrganizationId,
                name AS Name,
                description AS Description,
                email AS Email,
                phone AS Phone,
                created_at AS CreatedAt
            """;

        return QuerySingleAsync<SupplierEntity>(organizationId, sql, new
        {
            supplierId,
            organizationId,
            name,
            description,
            email,
            phone,
            now,
        });
    }

    /// <inheritdoc />
    public Task<SupplierEntity?> UpdateSupplierAsync(Guid organizationId, Guid supplierId, string? name, string? description, string? email, string? phone)
    {
        const string sql = """
            UPDATE supplier
            SET name = COALESCE(@name, name),
                description = COALESCE(@description, description),
                email = COALESCE(@email, email),
                phone = COALESCE(@phone, phone)
            WHERE supplier_id = @supplierId
              AND organization_id = @organizationId
              AND NOT is_deleted
            RETURNING
                supplier_id AS SupplierId,
                organization_id AS OrganizationId,
                name AS Name,
                description AS Description,
                email AS Email,
                phone AS Phone,
                created_at AS CreatedAt
            """;

        return QuerySingleOrDefaultAsync<SupplierEntity>(organizationId, sql, new
        {
            supplierId,
            organizationId,
            name,
            description,
            email,
            phone,
        });
    }
}
