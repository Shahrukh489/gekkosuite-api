using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class PurchaseOrderService : IPurchaseOrderService
{
    private readonly IPurchaseOrderRepository _purchaseOrderRepository;
    private readonly ISupplierRepository _supplierRepository;

    public PurchaseOrderService(IPurchaseOrderRepository purchaseOrderRepository, ISupplierRepository supplierRepository)
    {
        _purchaseOrderRepository = purchaseOrderRepository;
        _supplierRepository = supplierRepository;
    }

    /// <inheritdoc />
    public async Task<List<PurchaseOrderDto>> GetStorePurchaseOrdersAsync(Guid organizationId, Guid storeId)
    {
        IEnumerable<PurchaseOrderEntity> entities = await _purchaseOrderRepository.GetStorePurchaseOrdersAsync(organizationId, storeId);
        return entities.Select(PurchaseOrderDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> GetStorePurchaseOrderByIdAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId)
    {
        PurchaseOrderEntity? entity = await _purchaseOrderRepository.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
        return entity is null ? null : PurchaseOrderDto.FromEntity(entity);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto> CreatePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid? createdByUserId, CreatePurchaseOrderRequest request)
    {
        SupplierEntity? supplier = await _supplierRepository.GetSupplierByIdAsync(organizationId, request.SupplierId);
        if (supplier is null)
        {
            throw new BadRequestException("Supplier not found.");
        }

        PurchaseOrderEntity created = await _purchaseOrderRepository.CreatePurchaseOrderAsync(
            organizationId, storeId, Guid.NewGuid(), request.SupplierId, NormalizeOptional(request.Description), createdByUserId, DateTimeOffset.UtcNow);

        return PurchaseOrderDto.FromEntity(created);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> UpsertPurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId, UpsertPurchaseOrderProductRequest request)
    {
        if (request.Quantity <= 0)
        {
            throw new BadRequestException("Quantity must be at least 1.");
        }

        if (request.UnitCost < 0)
        {
            throw new BadRequestException("Unit cost can not be negative.");
        }

        PurchaseOrderEntity? order = await _purchaseOrderRepository.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
        if (order is null)
        {
            return null;
        }

        if (order.Status != PurchaseOrderStatus.DRAFT)
        {
            throw new BadRequestException("This purchase order is no longer a draft.");
        }

        int affected = await _purchaseOrderRepository.UpsertPurchaseOrderProductAsync(organizationId, storeId, purchaseOrderId, storeProductId, request.Quantity, request.UnitCost);
        if (affected == 0)
        {
            throw new BadRequestException("Product not found at this store.");
        }

        return await GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> DeletePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId)
    {
        PurchaseOrderEntity? order = await _purchaseOrderRepository.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
        if (order is null)
        {
            return null;
        }

        if (order.Status != PurchaseOrderStatus.DRAFT)
        {
            throw new BadRequestException("This purchase order is no longer a draft.");
        }

        int affected = await _purchaseOrderRepository.DeletePurchaseOrderProductAsync(organizationId, storeId, purchaseOrderId, storeProductId);
        if (affected == 0)
        {
            throw new BadRequestException("Line not found on this order.");
        }

        return await GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> ReceivePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid receivedByUserId)
    {
        PurchaseOrderEntity? order = await _purchaseOrderRepository.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
        if (order is null)
        {
            return null;
        }

        if (order.Status != PurchaseOrderStatus.DRAFT)
        {
            throw new BadRequestException("This shipment has already been checked in or cancelled.");
        }

        if (order.Lines.Count == 0)
        {
            throw new BadRequestException("Add at least one line before checking in.");
        }

        int affected = await _purchaseOrderRepository.ReceivePurchaseOrderAsync(organizationId, storeId, purchaseOrderId, receivedByUserId, DateTimeOffset.UtcNow);
        if (affected == 0)
        {
            throw new BadRequestException("This shipment has already been checked in or cancelled.");
        }

        return await GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> CancelPurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId)
    {
        PurchaseOrderEntity? order = await _purchaseOrderRepository.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
        if (order is null)
        {
            return null;
        }

        if (order.Status != PurchaseOrderStatus.DRAFT)
        {
            throw new BadRequestException("This purchase order can no longer be cancelled.");
        }

        int affected = await _purchaseOrderRepository.CancelPurchaseOrderAsync(organizationId, storeId, purchaseOrderId);
        if (affected == 0)
        {
            throw new BadRequestException("This purchase order can no longer be cancelled.");
        }

        return await GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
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
