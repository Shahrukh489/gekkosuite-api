using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface ISupplierRepository
{
    /// <summary>
    /// Lists the org's live suppliers, by name.
    /// </summary>
    public Task<IEnumerable<SupplierEntity>> GetSuppliersAsync(Guid organizationId);

    /// <summary>
    /// Finds one live supplier by id in the org, or null if not found.
    /// </summary>
    public Task<SupplierEntity?> GetSupplierByIdAsync(Guid organizationId, Guid supplierId);

    /// <summary>
    /// Creates a supplier in the org and returns the created row.
    /// </summary>
    public Task<SupplierEntity> CreateSupplierAsync(Guid organizationId, Guid supplierId, string name, string? description, string? email, string? phone, DateTimeOffset now);

    /// <summary>
    /// Updates the given fields on a live supplier (null fields are left unchanged). Returns the
    /// updated row, or null if no live supplier matches.
    /// </summary>
    public Task<SupplierEntity?> UpdateSupplierAsync(Guid organizationId, Guid supplierId, string? name, string? description, string? email, string? phone);
}
