using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class InventoryCheckService : IInventoryCheckService
{
    private readonly IInventoryCheckRepository _inventoryCheckRepository;

    public InventoryCheckService(IInventoryCheckRepository inventoryCheckRepository)
    {
        _inventoryCheckRepository = inventoryCheckRepository;
    }

    /// <inheritdoc />
    public async Task<List<InventoryCheckDto>> GetStoreInventoryChecksAsync(Guid organizationId, Guid storeId)
    {
        IEnumerable<InventoryCheckEntity> entities = await _inventoryCheckRepository.GetStoreInventoryChecksAsync(organizationId, storeId);
        return entities.Select(InventoryCheckDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> GetStoreInventoryCheckByIdAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId)
    {
        InventoryCheckEntity? entity = await _inventoryCheckRepository.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
        return entity is null ? null : InventoryCheckDto.FromEntity(entity);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto> CreateInventoryCheckAsync(Guid organizationId, Guid storeId, Guid startedByUserId, CreateInventoryCheckRequest request)
    {
        InventoryCheckEntity created = await _inventoryCheckRepository.CreateInventoryCheckAsync(
            organizationId, storeId, Guid.NewGuid(), NormalizeOptional(request.Name), startedByUserId, DateTimeOffset.UtcNow);

        return InventoryCheckDto.FromEntity(created);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> UpsertInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId, UpsertInventoryCheckProductRequest request)
    {
        if (request.CountedQty < 0)
        {
            throw new BadRequestException("Counted quantity can not be negative.");
        }

        InventoryCheckEntity? check = await _inventoryCheckRepository.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
        if (check is null)
        {
            return null;
        }

        if (check.Status != InventoryCheckStatus.OPEN)
        {
            throw new BadRequestException("This inventory check is no longer open.");
        }

        int affected = await _inventoryCheckRepository.UpsertInventoryCheckProductAsync(
            organizationId, storeId, inventoryCheckId, storeProductId, request.CountedQty, NormalizeOptional(request.Note), DateTimeOffset.UtcNow);

        if (affected == 0)
        {
            throw new BadRequestException("Product not found at this store.");
        }

        return await GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> DeleteInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId)
    {
        InventoryCheckEntity? check = await _inventoryCheckRepository.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
        if (check is null)
        {
            return null;
        }

        if (check.Status != InventoryCheckStatus.OPEN)
        {
            throw new BadRequestException("This inventory check is no longer open.");
        }

        int affected = await _inventoryCheckRepository.DeleteInventoryCheckProductAsync(organizationId, storeId, inventoryCheckId, storeProductId);
        if (affected == 0)
        {
            throw new BadRequestException("Line not found on this check.");
        }

        return await GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> CompleteInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid completedByUserId)
    {
        InventoryCheckEntity? check = await _inventoryCheckRepository.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
        if (check is null)
        {
            return null;
        }

        if (check.Status != InventoryCheckStatus.OPEN)
        {
            throw new BadRequestException("This inventory check is no longer open.");
        }

        int affected = await _inventoryCheckRepository.CompleteInventoryCheckAsync(organizationId, storeId, inventoryCheckId, completedByUserId, DateTimeOffset.UtcNow);
        if (affected == 0)
        {
            throw new BadRequestException("This inventory check is no longer open.");
        }

        return await GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> VoidInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId)
    {
        InventoryCheckEntity? check = await _inventoryCheckRepository.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
        if (check is null)
        {
            return null;
        }

        if (check.Status != InventoryCheckStatus.OPEN)
        {
            throw new BadRequestException("This inventory check is no longer open.");
        }

        int affected = await _inventoryCheckRepository.VoidInventoryCheckAsync(organizationId, storeId, inventoryCheckId);
        if (affected == 0)
        {
            throw new BadRequestException("This inventory check is no longer open.");
        }

        return await GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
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
