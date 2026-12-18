using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface IInventoryCheckRepository
{
    /// <summary>
    /// Lists the inventory checks at the given store, newest first, each with its line/discrepancy
    /// counts. Lines themselves are not included.
    /// </summary>
    public Task<IEnumerable<InventoryCheckEntity>> GetStoreInventoryChecksAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one inventory check by id at the given store, with its counted lines, or null if not found.
    /// </summary>
    public Task<InventoryCheckEntity?> GetStoreInventoryCheckByIdAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId);

    /// <summary>
    /// Starts a new OPEN inventory check at the given store and returns the created header row.
    /// </summary>
    public Task<InventoryCheckEntity> CreateInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, string? name, Guid startedByUserId, DateTimeOffset now);

    /// <summary>
    /// Adds or updates a counted line on an OPEN check. expected_qty is snapshotted from the product's
    /// current stock only when the line is first added; a later call for the same product only updates
    /// counted_qty/note. Returns the number of rows affected — 0 means the check wasn't found at this
    /// store, isn't OPEN, or the product isn't a live product at this store.
    /// </summary>
    public Task<int> UpsertInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId, int countedQty, string? note, DateTimeOffset now);

    /// <summary>
    /// Removes a counted line from an OPEN check. Returns the number of rows affected — 0 means the
    /// check/line wasn't found at this store or the check isn't OPEN.
    /// </summary>
    public Task<int> DeleteInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId);

    /// <summary>
    /// Completes an OPEN check in one transaction: flips its status to COMPLETED, stamps the completer,
    /// and sets every counted line's store_product.stock to its counted_qty (an absolute set against
    /// live stock, not a delta off the stale expected_qty snapshot). Returns 1 if it completed, 0 if the
    /// check wasn't found at this store or wasn't OPEN.
    /// </summary>
    public Task<int> CompleteInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid completedByUserId, DateTimeOffset now);

    /// <summary>
    /// Cancels an OPEN check without touching stock. Returns the number of rows affected — 0 means the
    /// check wasn't found at this store or wasn't OPEN.
    /// </summary>
    public Task<int> VoidInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId);
}
