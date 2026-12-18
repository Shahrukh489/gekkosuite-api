using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Services;

public interface IStoreService
{
    /// <summary>
    /// Lists the users with a store membership at the given store (the staff roster), each with their membership(s).
    /// </summary>
    Task<List<UserDto>> GetStoreUsersByStoreIdAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Lists the stores in the given organization (the org's roster), default store first.
    /// </summary>
    Task<List<StoreDto>> GetStoresAsync(Guid organizationId);

    /// <summary>
    /// Finds a store by id within the given organization (with its store-scoped features), or null if it isn't in that org.
    /// </summary>
    Task<StoreDto?> GetStoreByIdAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Lists the STORE-scoped roles assignable in the org (managed + the org's own), for a store the caller belongs to.
    /// </summary>
    Task<List<RoleDto>> GetStoreRolesAsync(Guid organizationId);

    /// <summary>
    /// Returns one STORE-scoped role and the permissions it grants, or null if not visible to the org or not a store role.
    /// </summary>
    Task<RoleDto?> GetStoreRoleByIdAsync(Guid organizationId, Guid roleId);

    /// <summary>
    /// Lists the products at the given store — the store's own catalog with its per-store stock and price.
    /// </summary>
    Task<List<ProductDto>> GetStoreProductsAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Creates a product at the given store.
    /// </summary>
    Task<ProductDto> CreateStoreProductAsync(Guid organizationId, Guid storeId, CreateProductRequest request);

    /// <summary>
    /// Updates the given fields on a live product at the given store.
    /// </summary>
    Task<ProductDto?> UpdateStoreProductAsync(Guid organizationId, Guid storeId, Guid productId, UpdateProductRequest request);

    /// <summary>
    /// Updates the given fields on a live product group at the given store.
    /// </summary>
    Task<ProductGroupSummaryDto?> UpdateStoreProductGroupAsync(Guid organizationId, Guid storeId, Guid groupId, UpdateProductGroupRequest request);

    /// <summary>
    /// Turns a live standalone product at the given store into a variant.
    /// </summary>
    Task<ProductDto?> AssignStoreProductGroupAsync(Guid organizationId, Guid storeId, Guid productId, AssignProductGroupRequest request);

    /// <summary>
    /// Lists the customers at the given store — the store's own roster with contact details.
    /// </summary>
    Task<List<CustomerDto>> GetStoreCustomersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Lists the sales orders (receipts) rung up at the given store, newest first.
    /// </summary>
    Task<List<OrderDto>> GetStoreOrdersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one sales order (receipt) by id at the given store, with its line items, or null if not found.
    /// </summary>
    Task<OrderDto?> GetStoreOrderByIdAsync(Guid organizationId, Guid storeId, Guid orderId);

    /// <summary>
    /// Rings up a sale at the given store and returns the created receipt.
    /// </summary>
    Task<OrderDto> CreateStoreOrderAsync(Guid organizationId, Guid storeId, Guid soldByUserId, CreateOrderRequest request);

    /// <summary>
    /// Lists every return processed at the given store, newest first.
    /// </summary>
    Task<List<ReturnDto>> GetStoreReturnsAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Processes a return against a completed sale at the given store. Returns null if the order
    /// doesn't exist at this store.
    /// </summary>
    Task<ReturnDto?> CreateStoreReturnAsync(Guid organizationId, Guid storeId, Guid orderId, Guid processedByUserId, CreateReturnRequest request);

    /// <summary>
    /// Creates a customer at the given store.
    /// </summary>
    Task<CustomerDto> CreateStoreCustomerAsync(Guid organizationId, Guid storeId, CreateCustomerRequest request);

    /// <summary>
    /// Summarizes the given store for its dashboard over the given period.
    /// </summary>
    Task<DashboardSummaryDto> GetStoreDashboardSummaryAsync(Guid organizationId, Guid storeId, DashboardPeriod period);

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
    Task<InventoryCheckDto> CreateStoreInventoryCheckAsync(Guid organizationId, Guid storeId, Guid startedByUserId, CreateInventoryCheckRequest request);

    /// <summary>
    /// Adds or updates a counted line on a check at the given store.
    /// </summary>
    Task<InventoryCheckDto?> UpsertStoreInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId, UpsertInventoryCheckProductRequest request);

    /// <summary>
    /// Removes a counted line from a check at the given store.
    /// </summary>
    Task<InventoryCheckDto?> DeleteStoreInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId);

    /// <summary>
    /// Completes a check at the given store, applying its counted lines to stock.
    /// </summary>
    Task<InventoryCheckDto?> CompleteStoreInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid completedByUserId);

    /// <summary>
    /// Cancels a check at the given store without touching stock.
    /// </summary>
    Task<InventoryCheckDto?> VoidStoreInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId);

    /// <summary>
    /// Lists the org's live suppliers, by name — read-only, for picking a supplier when creating a
    /// purchase order at this store (suppliers are a shared, org-wide vendor list, not store-owned data).
    /// </summary>
    Task<List<SupplierDto>> GetStoreSuppliersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Lists the purchase orders at the given store, newest first.
    /// </summary>
    Task<List<PurchaseOrderDto>> GetStorePurchaseOrdersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one purchase order by id at the given store, with its line items, or null if not found.
    /// </summary>
    Task<PurchaseOrderDto?> GetStorePurchaseOrderByIdAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId);

    /// <summary>
    /// Starts a new DRAFT purchase order at the given store.
    /// </summary>
    Task<PurchaseOrderDto> CreateStorePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid? createdByUserId, CreatePurchaseOrderRequest request);

    /// <summary>
    /// Adds or updates a line on a purchase order at the given store.
    /// </summary>
    Task<PurchaseOrderDto?> UpsertStorePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId, UpsertPurchaseOrderProductRequest request);

    /// <summary>
    /// Removes a line from a purchase order at the given store.
    /// </summary>
    Task<PurchaseOrderDto?> DeleteStorePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId);

    /// <summary>
    /// Checks in a DRAFT purchase order's shipment at the given store, applying its lines to stock.
    /// </summary>
    Task<PurchaseOrderDto?> ReceiveStorePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid receivedByUserId);

    /// <summary>
    /// Cancels a DRAFT purchase order at the given store without touching stock.
    /// </summary>
    Task<PurchaseOrderDto?> CancelStorePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId);

    /// <summary>
    /// Returns the store's currently OPEN register session, or null if the register hasn't been opened today.
    /// </summary>
    Task<RegisterSessionDto?> GetCurrentRegisterSessionAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Opens a new register session for the store with a counted opening float.
    /// </summary>
    Task<RegisterSessionDto> OpenRegisterSessionAsync(Guid organizationId, Guid storeId, Guid openedByUserId, OpenRegisterSessionRequest request);

    /// <summary>
    /// Closes an OPEN register session with a counted final total.
    /// </summary>
    Task<RegisterSessionDto> CloseRegisterSessionAsync(Guid organizationId, Guid storeId, Guid registerSessionId, Guid closedByUserId, CloseRegisterSessionRequest request);

    /// <summary>
    /// The closing-summary report for one register session, or null if it doesn't belong to this store.
    /// </summary>
    Task<RegisterSessionSummaryDto?> GetRegisterSessionSummaryAsync(Guid organizationId, Guid storeId, Guid registerSessionId);
}
