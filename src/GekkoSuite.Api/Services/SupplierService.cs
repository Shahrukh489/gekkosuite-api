using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class SupplierService : ISupplierService
{
    private readonly ISupplierRepository _supplierRepository;

    public SupplierService(ISupplierRepository supplierRepository)
    {
        _supplierRepository = supplierRepository;
    }

    /// <inheritdoc />
    public async Task<List<SupplierDto>> GetSuppliersAsync(Guid organizationId)
    {
        IEnumerable<SupplierEntity> entities = await _supplierRepository.GetSuppliersAsync(organizationId);
        return entities.Select(SupplierDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<SupplierDto?> GetSupplierByIdAsync(Guid organizationId, Guid supplierId)
    {
        SupplierEntity? entity = await _supplierRepository.GetSupplierByIdAsync(organizationId, supplierId);
        return entity is null ? null : SupplierDto.FromEntity(entity);
    }

    /// <inheritdoc />
    public async Task<SupplierDto> CreateSupplierAsync(Guid organizationId, CreateSupplierRequest request)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            throw new BadRequestException("A name is required to add a supplier.");
        }

        SupplierEntity created = await _supplierRepository.CreateSupplierAsync(
            organizationId, Guid.NewGuid(), name, NormalizeOptional(request.Description), NormalizeOptional(request.Email), NormalizeOptional(request.Phone), DateTimeOffset.UtcNow);

        return SupplierDto.FromEntity(created);
    }

    /// <inheritdoc />
    public async Task<SupplierDto?> UpdateSupplierAsync(Guid organizationId, Guid supplierId, UpdateSupplierRequest request)
    {
        string? name = request.Name?.Trim();
        if (name?.Length == 0)
        {
            throw new BadRequestException("Name can not be blank.");
        }

        SupplierEntity? updated = await _supplierRepository.UpdateSupplierAsync(
            organizationId, supplierId, name, request.Description, request.Email, request.Phone);

        return updated is null ? null : SupplierDto.FromEntity(updated);
    }

    /// <summary>
    /// Trims a string field and turns blank into null, so an empty form field clears rather than sets
    /// the value to whitespace.
    /// </summary>
    private static string? NormalizeOptional(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim();

        return trimmed.Length == 0 ? null : trimmed;
    }
}
