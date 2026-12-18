using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface IPurchaseOrderRepository
{
    /// <summary>
    /// Lists the purchase orders at the given store, newest first. Lines are not included.
    /// </summary>
    public Task<IEnumerable<PurchaseOrderEntity>> GetStorePurchaseOrdersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one purchase order by id at the given store, with its line items, or null if not found.
    /// </summary>
    public Task<PurchaseOrderEntity?> GetStorePurchaseOrderByIdAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId);

    /// <summary>
    /// Starts a new DRAFT purchase order at the given store for the given supplier, and returns the
    /// created header row.
    /// </summary>
    public Task<PurchaseOrderEntity> CreatePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid supplierId, string? description, Guid? createdByUserId, DateTimeOffset now);

    /// <summary>
    /// Adds or updates a line on a DRAFT order and recomputes its total. Returns the number of rows
    /// affected — 0 means the order wasn't found at this store, isn't DRAFT, or the product isn't a live
    /// product at this store.
    /// </summary>
    public Task<int> UpsertPurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId, int quantity, decimal unitCost);

    /// <summary>
    /// Removes a line from a DRAFT order and recomputes its total. Returns the number of rows affected —
    /// 0 means the order/line wasn't found at this store or the order isn't DRAFT.
    /// </summary>
    public Task<int> DeletePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId);

    /// <summary>
    /// Checks in a DRAFT order's shipment in one transaction: adds every line's quantity to
    /// store_product.stock and flips the order to RECEIVED. Returns 1 if it completed, 0 if the order
    /// wasn't found at this store, wasn't DRAFT, or has no lines.
    /// </summary>
    public Task<int> ReceivePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid receivedByUserId, DateTimeOffset now);

    /// <summary>
    /// Cancels a DRAFT order without touching stock. Returns the number of rows affected — 0 means the
    /// order wasn't found at this store or was already RECEIVED/CANCELLED.
    /// </summary>
    public Task<int> CancelPurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId);
}
