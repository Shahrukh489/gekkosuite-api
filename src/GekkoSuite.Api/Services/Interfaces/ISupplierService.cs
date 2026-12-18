using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface ISupplierService
{
    /// <summary>
    /// Lists the org's live suppliers, by name.
    /// </summary>
    Task<List<SupplierDto>> GetSuppliersAsync(Guid organizationId);

    /// <summary>
    /// Finds one live supplier by id in the org, or null if not found.
    /// </summary>
    Task<SupplierDto?> GetSupplierByIdAsync(Guid organizationId, Guid supplierId);

    /// <summary>
    /// Creates a supplier in the org. Throws BadRequestException for a blank name.
    /// </summary>
    Task<SupplierDto> CreateSupplierAsync(Guid organizationId, CreateSupplierRequest request);

    /// <summary>
    /// Updates the given fields on a live supplier (unset fields are left unchanged). Returns the
    /// updated supplier, or null if no live supplier matches. Throws BadRequestException for a blank name.
    /// </summary>
    Task<SupplierDto?> UpdateSupplierAsync(Guid organizationId, Guid supplierId, UpdateSupplierRequest request);
}
