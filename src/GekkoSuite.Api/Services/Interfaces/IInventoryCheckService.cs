using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface IInventoryCheckService
{
    /// <summary>
    /// Lists the inventory checks at the given store, newest first.
    /// </summary>
    Task<List<InventoryCheckDto>> GetStoreInventoryChecksAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one inventory check by id at the given store, with its counted lines, or null if not found.
    /// </summary>
    Task<InventoryCheckDto?> GetStoreInventoryCheckByIdAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId);

    /// <summary>
    /// Starts a new OPEN inventory check at the given store.
    /// </summary>
    Task<InventoryCheckDto> CreateInventoryCheckAsync(Guid organizationId, Guid storeId, Guid startedByUserId, CreateInventoryCheckRequest request);

    /// <summary>
    /// Adds or updates a counted line on a check. Returns the updated check with its lines, or null if
    /// no check matches at this store. Throws BadRequestException for a negative counted quantity, if
    /// the check isn't OPEN, or if the product isn't a live product at this store.
    /// </summary>
    Task<InventoryCheckDto?> UpsertInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId, UpsertInventoryCheckProductRequest request);

    /// <summary>
    /// Removes a counted line from a check. Returns the updated check with its lines, or null if no
    /// check matches at this store. Throws BadRequestException if the check isn't OPEN.
    /// </summary>
    Task<InventoryCheckDto?> DeleteInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId);

    /// <summary>
    /// Completes a check: applies every counted line's counted_qty to store_product.stock. Returns the
    /// completed check, or null if no check matches at this store. Throws BadRequestException if the
    /// check isn't OPEN.
    /// </summary>
    Task<InventoryCheckDto?> CompleteInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid completedByUserId);

    /// <summary>
    /// Cancels a check without touching stock. Returns the voided check, or null if no check matches at
    /// this store. Throws BadRequestException if the check isn't OPEN.
    /// </summary>
    Task<InventoryCheckDto?> VoidInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId);
}
