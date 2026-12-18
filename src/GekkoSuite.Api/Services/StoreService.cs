using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class StoreService : IStoreService
{
    private readonly IStoreRepository _storeRepository;
    private readonly IProductService _productService;
    private readonly ICustomerService _customerService;
    private readonly IUserService _userService;
    private readonly IRoleService _roleService;
    private readonly IOrderService _orderService;
    private readonly IInventoryCheckService _inventoryCheckService;
    private readonly ISupplierService _supplierService;
    private readonly IPurchaseOrderService _purchaseOrderService;
    private readonly IRegisterService _registerService;

    public StoreService(IStoreRepository storeRepository, IProductService productService, ICustomerService customerService, IUserService userService, IRoleService roleService, IOrderService orderService, IInventoryCheckService inventoryCheckService, ISupplierService supplierService, IPurchaseOrderService purchaseOrderService, IRegisterService registerService)
    {
        _storeRepository = storeRepository;
        _productService = productService;
        _customerService = customerService;
        _userService = userService;
        _roleService = roleService;
        _orderService = orderService;
        _inventoryCheckService = inventoryCheckService;
        _supplierService = supplierService;
        _purchaseOrderService = purchaseOrderService;
        _registerService = registerService;
    }

    /// <inheritdoc />
    public async Task<RegisterSessionDto?> GetCurrentRegisterSessionAsync(Guid organizationId, Guid storeId)
    {
        return await _registerService.GetCurrentSessionAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<RegisterSessionDto> OpenRegisterSessionAsync(Guid organizationId, Guid storeId, Guid openedByUserId, OpenRegisterSessionRequest request)
    {
        return await _registerService.OpenSessionAsync(organizationId, storeId, openedByUserId, request);
    }

    /// <inheritdoc />
    public async Task<RegisterSessionDto> CloseRegisterSessionAsync(Guid organizationId, Guid storeId, Guid registerSessionId, Guid closedByUserId, CloseRegisterSessionRequest request)
    {
        return await _registerService.CloseSessionAsync(organizationId, storeId, registerSessionId, closedByUserId, request);
    }

    /// <inheritdoc />
    public async Task<RegisterSessionSummaryDto?> GetRegisterSessionSummaryAsync(Guid organizationId, Guid storeId, Guid registerSessionId)
    {
        return await _registerService.GetSessionSummaryAsync(organizationId, storeId, registerSessionId);
    }

    /// <inheritdoc />
    public async Task<List<UserDto>> GetStoreUsersByStoreIdAsync(Guid organizationId, Guid storeId)
    {
        return await _userService.GetUsersByStoreIdWithMembershipsAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<List<StoreDto>> GetStoresAsync(Guid organizationId)
    {
        IEnumerable<StoreEntity> storeEntities = await _storeRepository.GetStoresAsync(organizationId);
        return storeEntities.Select(StoreDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<StoreDto?> GetStoreByIdAsync(Guid organizationId, Guid storeId)
    {
        StoreEntity? storeEntity = await _storeRepository.GetStoreByIdAsync(organizationId, storeId);
        if (storeEntity == null)
        {
            return null;
        }

        return StoreDto.FromEntity(storeEntity);
    }

    /// <inheritdoc />
    public async Task<List<RoleDto>> GetStoreRolesAsync(Guid organizationId)
    {
        return await _roleService.GetRolesAsync(organizationId, MembershipScope.STORE);
    }

    /// <inheritdoc />
    public async Task<RoleDto?> GetStoreRoleByIdAsync(Guid organizationId, Guid roleId)
    {
        return await _roleService.GetRoleByIdAsync(organizationId, roleId, MembershipScope.STORE);
    }

    /// <inheritdoc />
    public async Task<List<ProductDto>> GetStoreProductsAsync(Guid organizationId, Guid storeId)
    {
        return await _productService.GetStoreProductsAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<ProductDto> CreateStoreProductAsync(Guid organizationId, Guid storeId, CreateProductRequest request)
    {
        return await _productService.CreateProductAsync(organizationId, storeId, request);
    }

    /// <inheritdoc />
    public async Task<ProductDto?> UpdateStoreProductAsync(Guid organizationId, Guid storeId, Guid productId, UpdateProductRequest request)
    {
        return await _productService.UpdateProductAsync(organizationId, storeId, productId, request);
    }

    /// <inheritdoc />
    public async Task<ProductGroupSummaryDto?> UpdateStoreProductGroupAsync(Guid organizationId, Guid storeId, Guid groupId, UpdateProductGroupRequest request)
    {
        return await _productService.UpdateProductGroupAsync(organizationId, storeId, groupId, request);
    }

    /// <inheritdoc />
    public async Task<ProductDto?> AssignStoreProductGroupAsync(Guid organizationId, Guid storeId, Guid productId, AssignProductGroupRequest request)
    {
        return await _productService.AssignProductGroupAsync(organizationId, storeId, productId, request);
    }

    /// <inheritdoc />
    public async Task<List<CustomerDto>> GetStoreCustomersAsync(Guid organizationId, Guid storeId)
    {
        return await _customerService.GetStoreCustomersAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<List<OrderDto>> GetStoreOrdersAsync(Guid organizationId, Guid storeId)
    {
        return await _orderService.GetStoreOrdersAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<OrderDto?> GetStoreOrderByIdAsync(Guid organizationId, Guid storeId, Guid orderId)
    {
        return await _orderService.GetStoreOrderByIdAsync(organizationId, storeId, orderId);
    }

    /// <inheritdoc />
    public async Task<OrderDto> CreateStoreOrderAsync(Guid organizationId, Guid storeId, Guid soldByUserId, CreateOrderRequest request)
    {
        return await _orderService.CreateOrderAsync(organizationId, storeId, soldByUserId, request);
    }

    /// <inheritdoc />
    public async Task<List<ReturnDto>> GetStoreReturnsAsync(Guid organizationId, Guid storeId)
    {
        return await _orderService.GetStoreReturnsAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<ReturnDto?> CreateStoreReturnAsync(Guid organizationId, Guid storeId, Guid orderId, Guid processedByUserId, CreateReturnRequest request)
    {
        return await _orderService.CreateReturnAsync(organizationId, storeId, orderId, processedByUserId, request);
    }

    /// <inheritdoc />
    public async Task<CustomerDto> CreateStoreCustomerAsync(Guid organizationId, Guid storeId, CreateCustomerRequest request)
    {
        return await _customerService.CreateCustomerAsync(organizationId, storeId, request);
    }

    /// <inheritdoc />
    public async Task<DashboardSummaryDto> GetStoreDashboardSummaryAsync(Guid organizationId, Guid storeId, DashboardPeriod period)
    {
        return await _orderService.GetStoreDashboardSummaryAsync(organizationId, storeId, period);
    }

    /// <inheritdoc />
    public async Task<List<InventoryCheckDto>> GetStoreInventoryChecksAsync(Guid organizationId, Guid storeId)
    {
        return await _inventoryCheckService.GetStoreInventoryChecksAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> GetStoreInventoryCheckByIdAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId)
    {
        return await _inventoryCheckService.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto> CreateStoreInventoryCheckAsync(Guid organizationId, Guid storeId, Guid startedByUserId, CreateInventoryCheckRequest request)
    {
        return await _inventoryCheckService.CreateInventoryCheckAsync(organizationId, storeId, startedByUserId, request);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> UpsertStoreInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId, UpsertInventoryCheckProductRequest request)
    {
        return await _inventoryCheckService.UpsertInventoryCheckProductAsync(organizationId, storeId, inventoryCheckId, storeProductId, request);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> DeleteStoreInventoryCheckProductAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid storeProductId)
    {
        return await _inventoryCheckService.DeleteInventoryCheckProductAsync(organizationId, storeId, inventoryCheckId, storeProductId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> CompleteStoreInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId, Guid completedByUserId)
    {
        return await _inventoryCheckService.CompleteInventoryCheckAsync(organizationId, storeId, inventoryCheckId, completedByUserId);
    }

    /// <inheritdoc />
    public async Task<InventoryCheckDto?> VoidStoreInventoryCheckAsync(Guid organizationId, Guid storeId, Guid inventoryCheckId)
    {
        return await _inventoryCheckService.VoidInventoryCheckAsync(organizationId, storeId, inventoryCheckId);
    }

    /// <inheritdoc />
    public async Task<List<SupplierDto>> GetStoreSuppliersAsync(Guid organizationId, Guid storeId)
    {
        return await _supplierService.GetSuppliersAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<List<PurchaseOrderDto>> GetStorePurchaseOrdersAsync(Guid organizationId, Guid storeId)
    {
        return await _purchaseOrderService.GetStorePurchaseOrdersAsync(organizationId, storeId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> GetStorePurchaseOrderByIdAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId)
    {
        return await _purchaseOrderService.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto> CreateStorePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid? createdByUserId, CreatePurchaseOrderRequest request)
    {
        return await _purchaseOrderService.CreatePurchaseOrderAsync(organizationId, storeId, createdByUserId, request);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> UpsertStorePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId, UpsertPurchaseOrderProductRequest request)
    {
        return await _purchaseOrderService.UpsertPurchaseOrderProductAsync(organizationId, storeId, purchaseOrderId, storeProductId, request);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> DeleteStorePurchaseOrderProductAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid storeProductId)
    {
        return await _purchaseOrderService.DeletePurchaseOrderProductAsync(organizationId, storeId, purchaseOrderId, storeProductId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> ReceiveStorePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId, Guid receivedByUserId)
    {
        return await _purchaseOrderService.ReceivePurchaseOrderAsync(organizationId, storeId, purchaseOrderId, receivedByUserId);
    }

    /// <inheritdoc />
    public async Task<PurchaseOrderDto?> CancelStorePurchaseOrderAsync(Guid organizationId, Guid storeId, Guid purchaseOrderId)
    {
        return await _purchaseOrderService.CancelPurchaseOrderAsync(organizationId, storeId, purchaseOrderId);
    }
}
