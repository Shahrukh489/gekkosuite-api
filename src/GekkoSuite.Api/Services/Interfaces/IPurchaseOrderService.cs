using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface IPurchaseOrderService
{
    /// <summary>
    /// Lists the purchase orders at the given store, newest first.
    /// </summary>
    Task<List<PurchaseOrderDto>> GetStorePurchaseOrdersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one purchase order by id at the given store, with its line items, or null if not found.
    /// </summary>
    Task<PurchaseOrderDto?> GetStorePurchaseOrderByIdAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId);

    /// <summary>
    /// Starts a new DRAFT purchase order at the given store. Throws BadRequestException if the supplier
    /// doesn't belong to this org.
    /// </summary>
    Task<PurchaseOrderDto> CreatePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid? createdByUserId, CreatePurchaseOrderRequest request);

    /// <summary>
    /// Adds or updates a line on a purchase order at the given store. Returns the updated order with its
    /// lines, or null if no order matches. Throws BadRequestException for a non-positive quantity/
    /// negative cost, if the order isn't DRAFT, or if the product isn't a live product at this store.
    /// </summary>
    Task<PurchaseOrderDto?> UpsertPurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId, UpsertPurchaseOrderProductRequest request);

    /// <summary>
    /// Removes a line from a purchase order at the given store. Returns the updated order with its
    /// lines, or null if no order matches. Throws BadRequestException if the order isn't DRAFT.
    /// </summary>
    Task<PurchaseOrderDto?> DeletePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId);

    /// <summary>
    /// Checks in a DRAFT order's shipment at the given store: applies every line's quantity to
    /// store_product.stock and flips the order to RECEIVED. Returns the received order, or null if no
    /// order matches. Throws BadRequestException if the order isn't DRAFT or has no lines.
    /// </summary>
    Task<PurchaseOrderDto?> ReceivePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid receivedByUserId);

    /// <summary>
    /// Cancels a DRAFT order at the given store without touching stock. Returns the cancelled order, or
    /// null if no order matches. Throws BadRequestException if the order was already RECEIVED/CANCELLED.
    /// </summary>
    Task<PurchaseOrderDto?> CancelPurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId);
}
