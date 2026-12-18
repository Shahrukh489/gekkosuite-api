using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

[ApiController]
[Route("stores")]
public class StoreController : BaseController
{
    private readonly ILogger<StoreController> _logger;
    private readonly IStoreService _storeService;

    public StoreController(ILogger<StoreController> logger, IStoreService storeService) : base(logger)
    {
        _logger = logger;
        _storeService = storeService;
    }

    /// <summary>
    /// Returns a store's record and its store-scoped features. The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}")]
    [EndpointName("GetStoreById")]
    [HasPermission(MembershipScope.STORE, "store:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StoreDto>> GetStoreByIdAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            StoreDto? store = await _storeService.GetStoreByIdAsync(organizationId, storeId);
            if (store is null)
            {
                return NotFound(new { message = "Store not found." });
            }

            return Ok(store);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Summarizes a store for its dashboard over the given period (TODAY, WEEK, or MONTH — defaults to
    /// TODAY) — sales/transactions/items, a bucketed sales trend, and its most recent completed sales,
    /// derived from the store's own sales_order rows.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/dashboard")]
    [EndpointName("GetStoreDashboardSummary")]
    [HasPermission(MembershipScope.STORE, "dashboard:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DashboardSummaryDto>> GetStoreDashboardSummaryAsync(Guid storeId, string? period)
    {
        try
        {
            if (!Enum.TryParse(period ?? nameof(DashboardPeriod.TODAY), out DashboardPeriod parsedPeriod))
            {
                return BadRequest(new { message = $"'{period}' is not a valid period." });
            }

            var organizationId = User.GetOrganizationId();

            DashboardSummaryDto summary = await _storeService.GetStoreDashboardSummaryAsync(organizationId, storeId, parsedPeriod);

            return Ok(summary);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the staff roster at a store — the users with a membership there, each with their store role(s).
    /// The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/users")]
    [EndpointName("GetStoreUsers")]
    [HasPermission(MembershipScope.STORE, "user:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<UserDto>>> GetStoreUsersByStoreIdAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<UserDto> users = await _storeService.GetStoreUsersByStoreIdAsync(organizationId, storeId);

            return Ok(users);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the STORE-scoped roles assignable in the caller's org, for a store the caller belongs to.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/roles")]
    [EndpointName("GetStoreRoles")]
    [HasPermission(MembershipScope.STORE, "role:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<RoleDto>>> GetStoreRolesAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<RoleDto> roles = await _storeService.GetStoreRolesAsync(organizationId);

            return Ok(roles);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one role and the permissions it grants, in the context of a store the caller belongs to.
    /// The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/roles/{roleId}")]
    [EndpointName("GetStoreRoleById")]
    [HasPermission(MembershipScope.STORE, "role:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RoleDto>> GetStoreRoleByIdAsync(Guid storeId, Guid roleId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            RoleDto? role = await _storeService.GetStoreRoleByIdAsync(organizationId, roleId);
            if (role is null)
            {
                return NotFound(new { message = "Role not found." });
            }

            return Ok(role);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the products at a store — the store's own catalog with its per-store stock and price.
    /// The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/products")]
    [EndpointName("GetStoreProducts")]
    [HasPermission(MembershipScope.STORE, "product:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ProductDto>>> GetStoreProductsAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<ProductDto> products = await _storeService.GetStoreProductsAsync(organizationId, storeId);

            return Ok(products);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Creates a product at a store the caller belongs to. There is no dual-write to a shared, org-wide
    /// product identity — that toggle (organization.allow_share_products) doesn't exist in the schema
    /// yet (see docs/product.md), so this always writes store_product only.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/products")]
    [EndpointName("CreateStoreProduct")]
    [HasPermission(MembershipScope.STORE, "product:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductDto>> CreateStoreProductAsync(Guid storeId, CreateProductRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            ProductDto product = await _storeService.CreateStoreProductAsync(organizationId, storeId, request);

            return Ok(product);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Updates the given fields on a live product at a store the caller belongs to (unset fields are
    /// left unchanged).
    /// </summary>
    [HttpPatch("{" + Constants.STORE_ID + "}/products/{productId}")]
    [EndpointName("UpdateStoreProduct")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductDto>> UpdateStoreProductAsync(Guid storeId, Guid productId, UpdateProductRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            ProductDto? product = await _storeService.UpdateStoreProductAsync(organizationId, storeId, productId, request);
            if (product is null)
            {
                return NotFound(new { message = "Product not found." });
            }

            return Ok(product);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Turns a live standalone product at a store the caller belongs to into a variant — joins an
    /// existing group or creates a new one together with this product as its first variant.
    /// </summary>
    [HttpPatch("{" + Constants.STORE_ID + "}/products/{productId}/group")]
    [EndpointName("AssignStoreProductGroup")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductDto>> AssignStoreProductGroupAsync(Guid storeId, Guid productId, AssignProductGroupRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            ProductDto? product = await _storeService.AssignStoreProductGroupAsync(organizationId, storeId, productId, request);
            if (product is null)
            {
                return NotFound(new { message = "Product not found." });
            }

            return Ok(product);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Updates the given fields on a live product group (variant family) at a store the caller belongs
    /// to (unset fields are left unchanged). Reuses product:edit — a group is never created or deleted
    /// on its own, only renamed alongside the products it already owns.
    /// </summary>
    [HttpPatch("{" + Constants.STORE_ID + "}/product-groups/{groupId}")]
    [EndpointName("UpdateStoreProductGroup")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductGroupSummaryDto>> UpdateStoreProductGroupAsync(Guid storeId, Guid groupId, UpdateProductGroupRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            ProductGroupSummaryDto? group = await _storeService.UpdateStoreProductGroupAsync(organizationId, storeId, groupId, request);
            if (group is null)
            {
                return NotFound(new { message = "Product group not found." });
            }

            return Ok(group);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the customers at a store — the store's own roster with contact details.
    /// The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/customers")]
    [EndpointName("GetStoreCustomers")]
    [HasPermission(MembershipScope.STORE, "customer:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<CustomerDto>>> GetStoreCustomersAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<CustomerDto> customers = await _storeService.GetStoreCustomersAsync(organizationId, storeId);

            return Ok(customers);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Creates a customer at a store the caller belongs to.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/customers")]
    [EndpointName("CreateStoreCustomer")]
    [HasPermission(MembershipScope.STORE, "customer:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CustomerDto>> CreateStoreCustomerAsync(Guid storeId, CreateCustomerRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            CustomerDto customer = await _storeService.CreateStoreCustomerAsync(organizationId, storeId, request);

            return Ok(customer);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the sales orders (receipts) rung up at a store, newest first. The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/orders")]
    [EndpointName("GetStoreOrders")]
    [HasPermission(MembershipScope.STORE, "order:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<OrderDto>>> GetStoreOrdersAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<OrderDto> orders = await _storeService.GetStoreOrdersAsync(organizationId, storeId);

            return Ok(orders);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Rings up a sale at a store the caller belongs to: prices and taxes the cart server-side from the
    /// store's live catalog, writes the order, decrements stock, and returns the created receipt.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/orders")]
    [EndpointName("CreateStoreOrder")]
    [HasPermission(MembershipScope.STORE, "sales_order:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OrderDto>> CreateStoreOrderAsync(Guid storeId, CreateOrderRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var soldByUserId = User.GetUserId();

            OrderDto order = await _storeService.CreateStoreOrderAsync(organizationId, storeId, soldByUserId, request);

            return Ok(order);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one sales order (receipt) and its line items, at a store the caller belongs to.
    /// The store must belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/orders/{orderId}")]
    [EndpointName("GetStoreOrderById")]
    [HasPermission(MembershipScope.STORE, "order:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OrderDto>> GetStoreOrderByIdAsync(Guid storeId, Guid orderId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            OrderDto? order = await _storeService.GetStoreOrderByIdAsync(organizationId, storeId, orderId);
            if (order is null)
            {
                return NotFound(new { message = "Order not found." });
            }

            return Ok(order);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists every return processed at a store the caller belongs to, newest first. The store must
    /// belong to the caller's org.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/returns")]
    [EndpointName("GetStoreReturns")]
    [HasPermission(MembershipScope.STORE, "order:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<ReturnDto>>> GetStoreReturnsAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<ReturnDto> returns = await _storeService.GetStoreReturnsAsync(organizationId, storeId);

            return Ok(returns);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Processes a return against a completed sale at a store the caller belongs to: validates the
    /// requested lines against what's actually still returnable, prices them from the original sale's
    /// own snapshot, restocks flagged lines, and — for a STORE_CREDIT refund — credits the customer's
    /// balance. Always creates the return already COMPLETED; there is no separate approval step in v1.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/orders/{orderId}/returns")]
    [EndpointName("CreateStoreOrderReturn")]
    [HasPermission(MembershipScope.STORE, "order:refund")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ReturnDto>> CreateStoreOrderReturnAsync(Guid storeId, Guid orderId, CreateReturnRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var processedByUserId = User.GetUserId();

            ReturnDto? storeReturn = await _storeService.CreateStoreReturnAsync(organizationId, storeId, orderId, processedByUserId, request);
            if (storeReturn is null)
            {
                return NotFound(new { message = "Order not found." });
            }

            return Ok(storeReturn);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns the store's currently OPEN register session, or null if the register hasn't been opened
    /// today — drives the Sell page's register gate.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/register-session")]
    [EndpointName("GetCurrentRegisterSession")]
    [HasPermission(MembershipScope.STORE, "register:open")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RegisterSessionDto?>> GetCurrentRegisterSessionAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            RegisterSessionDto? session = await _storeService.GetCurrentRegisterSessionAsync(organizationId, storeId);

            return Ok(session);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Opens a new register session for the store with a counted opening float. Fails if the register
    /// is already open.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/register-sessions")]
    [EndpointName("OpenRegisterSession")]
    [HasPermission(MembershipScope.STORE, "register:open")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RegisterSessionDto>> OpenRegisterSessionAsync(Guid storeId, OpenRegisterSessionRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var openedByUserId = User.GetUserId();

            RegisterSessionDto session = await _storeService.OpenRegisterSessionAsync(organizationId, storeId, openedByUserId, request);

            return Ok(session);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Closes an OPEN register session with a counted final total.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/register-sessions/{registerSessionId}/close")]
    [EndpointName("CloseRegisterSession")]
    [HasPermission(MembershipScope.STORE, "register:close")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RegisterSessionDto>> CloseRegisterSessionAsync(Guid storeId, Guid registerSessionId, CloseRegisterSessionRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var closedByUserId = User.GetUserId();

            RegisterSessionDto session = await _storeService.CloseRegisterSessionAsync(organizationId, storeId, registerSessionId, closedByUserId, request);

            return Ok(session);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// The closing-summary report for one register session: cash/card totals, expected cash, variance
    /// (once counted), and every receipt.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/register-sessions/{registerSessionId}/summary")]
    [EndpointName("GetRegisterSessionSummary")]
    [HasPermission(MembershipScope.STORE, "register:open")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RegisterSessionSummaryDto>> GetRegisterSessionSummaryAsync(Guid storeId, Guid registerSessionId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            RegisterSessionSummaryDto? summary = await _storeService.GetRegisterSessionSummaryAsync(organizationId, storeId, registerSessionId);
            if (summary is null)
            {
                return NotFound(new { message = "Register session not found." });
            }

            return Ok(summary);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Starts a new inventory check (stocktake) at a store the caller belongs to.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/inventory-checks")]
    [EndpointName("CreateStoreInventoryCheck")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InventoryCheckDto>> CreateStoreInventoryCheckAsync(Guid storeId, CreateInventoryCheckRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var startedByUserId = User.GetUserId();

            InventoryCheckDto check = await _storeService.CreateStoreInventoryCheckAsync(organizationId, storeId, startedByUserId, request);

            return Ok(check);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the inventory checks at a store the caller belongs to, newest first.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/inventory-checks")]
    [EndpointName("GetStoreInventoryChecks")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<InventoryCheckDto>>> GetStoreInventoryChecksAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<InventoryCheckDto> checks = await _storeService.GetStoreInventoryChecksAsync(organizationId, storeId);

            return Ok(checks);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one inventory check and its counted lines, at a store the caller belongs to.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/inventory-checks/{inventoryCheckId}")]
    [EndpointName("GetStoreInventoryCheckById")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InventoryCheckDto>> GetStoreInventoryCheckByIdAsync(Guid storeId, Guid inventoryCheckId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            InventoryCheckDto? check = await _storeService.GetStoreInventoryCheckByIdAsync(organizationId, storeId, inventoryCheckId);
            if (check is null)
            {
                return NotFound(new { message = "Inventory check not found." });
            }

            return Ok(check);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Adds or updates a counted line on an open inventory check at a store the caller belongs to. The
    /// first call for a given product snapshots its expected quantity from current stock; later calls
    /// only update the counted quantity/note.
    /// </summary>
    [HttpPut("{" + Constants.STORE_ID + "}/inventory-checks/{inventoryCheckId}/products/{storeProductId}")]
    [EndpointName("UpsertStoreInventoryCheckProduct")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InventoryCheckDto>> UpsertStoreInventoryCheckProductAsync(Guid storeId, Guid inventoryCheckId, Guid storeProductId, UpsertInventoryCheckProductRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            InventoryCheckDto? check = await _storeService.UpsertStoreInventoryCheckProductAsync(organizationId, storeId, inventoryCheckId, storeProductId, request);
            if (check is null)
            {
                return NotFound(new { message = "Inventory check not found." });
            }

            return Ok(check);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Removes a counted line from an open inventory check at a store the caller belongs to.
    /// </summary>
    [HttpDelete("{" + Constants.STORE_ID + "}/inventory-checks/{inventoryCheckId}/products/{storeProductId}")]
    [EndpointName("DeleteStoreInventoryCheckProduct")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InventoryCheckDto>> DeleteStoreInventoryCheckProductAsync(Guid storeId, Guid inventoryCheckId, Guid storeProductId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            InventoryCheckDto? check = await _storeService.DeleteStoreInventoryCheckProductAsync(organizationId, storeId, inventoryCheckId, storeProductId);
            if (check is null)
            {
                return NotFound(new { message = "Inventory check not found." });
            }

            return Ok(check);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Completes an open inventory check at a store the caller belongs to: applies every counted line's
    /// counted quantity to store_product.stock in one transaction.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/inventory-checks/{inventoryCheckId}/complete")]
    [EndpointName("CompleteStoreInventoryCheck")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InventoryCheckDto>> CompleteStoreInventoryCheckAsync(Guid storeId, Guid inventoryCheckId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var completedByUserId = User.GetUserId();

            InventoryCheckDto? check = await _storeService.CompleteStoreInventoryCheckAsync(organizationId, storeId, inventoryCheckId, completedByUserId);
            if (check is null)
            {
                return NotFound(new { message = "Inventory check not found." });
            }

            return Ok(check);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Cancels an open inventory check at a store the caller belongs to — no stock is touched.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/inventory-checks/{inventoryCheckId}/void")]
    [EndpointName("VoidStoreInventoryCheck")]
    [HasPermission(MembershipScope.STORE, "product:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InventoryCheckDto>> VoidStoreInventoryCheckAsync(Guid storeId, Guid inventoryCheckId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            InventoryCheckDto? check = await _storeService.VoidStoreInventoryCheckAsync(organizationId, storeId, inventoryCheckId);
            if (check is null)
            {
                return NotFound(new { message = "Inventory check not found." });
            }

            return Ok(check);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the org's live suppliers, by name — read-only, for picking a supplier when creating a
    /// purchase order at a store the caller belongs to. Suppliers are a shared, org-wide vendor list;
    /// managing that list (create/edit) stays an organization-level action.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/suppliers")]
    [EndpointName("GetStoreSuppliers")]
    [HasPermission(MembershipScope.STORE, "supplier:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<SupplierDto>>> GetStoreSuppliersAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<SupplierDto> suppliers = await _storeService.GetStoreSuppliersAsync(organizationId, storeId);

            return Ok(suppliers);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Starts a new draft purchase order at a store the caller belongs to, for a supplier already on file.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/purchase-orders")]
    [EndpointName("CreateStorePurchaseOrder")]
    [HasPermission(MembershipScope.STORE, "purchase_order:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseOrderDto>> CreateStorePurchaseOrderAsync(Guid storeId, CreatePurchaseOrderRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var createdByUserId = User.GetUserId();

            PurchaseOrderDto purchaseOrder = await _storeService.CreateStorePurchaseOrderAsync(organizationId, storeId, createdByUserId, request);

            return Ok(purchaseOrder);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the purchase orders at a store the caller belongs to, newest first.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/purchase-orders")]
    [EndpointName("GetStorePurchaseOrders")]
    [HasPermission(MembershipScope.STORE, "purchase_order:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<PurchaseOrderDto>>> GetStorePurchaseOrdersAsync(Guid storeId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<PurchaseOrderDto> purchaseOrders = await _storeService.GetStorePurchaseOrdersAsync(organizationId, storeId);

            return Ok(purchaseOrders);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one purchase order and its line items, at a store the caller belongs to.
    /// </summary>
    [HttpGet("{" + Constants.STORE_ID + "}/purchase-orders/{purchaseOrderId}")]
    [EndpointName("GetStorePurchaseOrderById")]
    [HasPermission(MembershipScope.STORE, "purchase_order:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseOrderDto>> GetStorePurchaseOrderByIdAsync(Guid storeId, Guid purchaseOrderId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            PurchaseOrderDto? purchaseOrder = await _storeService.GetStorePurchaseOrderByIdAsync(organizationId, storeId, purchaseOrderId);
            if (purchaseOrder is null)
            {
                return NotFound(new { message = "Purchase order not found." });
            }

            return Ok(purchaseOrder);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Adds or updates a line on a draft purchase order at a store the caller belongs to. The first call
    /// for a given product sets its quantity/cost; later calls update them, until the shipment is checked in.
    /// </summary>
    [HttpPut("{" + Constants.STORE_ID + "}/purchase-orders/{purchaseOrderId}/products/{storeProductId}")]
    [EndpointName("UpsertStorePurchaseOrderProduct")]
    [HasPermission(MembershipScope.STORE, "purchase_order:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseOrderDto>> UpsertStorePurchaseOrderProductAsync(Guid storeId, Guid purchaseOrderId, Guid storeProductId, UpsertPurchaseOrderProductRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            PurchaseOrderDto? purchaseOrder = await _storeService.UpsertStorePurchaseOrderProductAsync(organizationId, storeId, purchaseOrderId, storeProductId, request);
            if (purchaseOrder is null)
            {
                return NotFound(new { message = "Purchase order not found." });
            }

            return Ok(purchaseOrder);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Removes a line from a draft purchase order at a store the caller belongs to.
    /// </summary>
    [HttpDelete("{" + Constants.STORE_ID + "}/purchase-orders/{purchaseOrderId}/products/{storeProductId}")]
    [EndpointName("DeleteStorePurchaseOrderProduct")]
    [HasPermission(MembershipScope.STORE, "purchase_order:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseOrderDto>> DeleteStorePurchaseOrderProductAsync(Guid storeId, Guid purchaseOrderId, Guid storeProductId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            PurchaseOrderDto? purchaseOrder = await _storeService.DeleteStorePurchaseOrderProductAsync(organizationId, storeId, purchaseOrderId, storeProductId);
            if (purchaseOrder is null)
            {
                return NotFound(new { message = "Purchase order not found." });
            }

            return Ok(purchaseOrder);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Checks in a draft purchase order's shipment at a store the caller belongs to: applies every
    /// line's quantity to store_product.stock in one transaction and flips the order to RECEIVED.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/purchase-orders/{purchaseOrderId}/receive")]
    [EndpointName("ReceiveStorePurchaseOrder")]
    [HasPermission(MembershipScope.STORE, "purchase_order:receive")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseOrderDto>> ReceiveStorePurchaseOrderAsync(Guid storeId, Guid purchaseOrderId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var receivedByUserId = User.GetUserId();

            PurchaseOrderDto? purchaseOrder = await _storeService.ReceiveStorePurchaseOrderAsync(organizationId, storeId, purchaseOrderId, receivedByUserId);
            if (purchaseOrder is null)
            {
                return NotFound(new { message = "Purchase order not found." });
            }

            return Ok(purchaseOrder);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Cancels a draft purchase order at a store the caller belongs to — no stock is touched.
    /// </summary>
    [HttpPost("{" + Constants.STORE_ID + "}/purchase-orders/{purchaseOrderId}/cancel")]
    [EndpointName("CancelStorePurchaseOrder")]
    [HasPermission(MembershipScope.STORE, "purchase_order:cancel")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseOrderDto>> CancelStorePurchaseOrderAsync(Guid storeId, Guid purchaseOrderId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            PurchaseOrderDto? purchaseOrder = await _storeService.CancelStorePurchaseOrderAsync(organizationId, storeId, purchaseOrderId);
            if (purchaseOrder is null)
            {
                return NotFound(new { message = "Purchase order not found." });
            }

            return Ok(purchaseOrder);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
