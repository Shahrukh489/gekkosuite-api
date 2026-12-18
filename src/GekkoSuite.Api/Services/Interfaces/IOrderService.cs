using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Services;

public interface IOrderService
{
    /// <summary>
    /// Lists the sales orders (receipts) rung up at the given store, newest first.
    /// </summary>
    Task<List<OrderDto>> GetStoreOrdersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one sales order (receipt) by id at the given store, with its line items, or null if not found.
    /// </summary>
    Task<OrderDto?> GetStoreOrderByIdAsync(Guid organizationId, Guid storeId, Guid orderId);

    /// <summary>
    /// Rings up a sale: validates the cart against the store's live catalog, prices and taxes it
    /// server-side, writes the order and decrements stock, and returns the created receipt. Throws
    /// BadRequestException for an empty cart, an invalid quantity, a product not sellable at this
    /// store, or a customer not at this store.
    /// </summary>
    Task<OrderDto> CreateOrderAsync(Guid organizationId, Guid storeId, Guid soldByUserId, CreateOrderRequest request);

    /// <summary>
    /// Summarizes the store for the dashboard over the given period: sales/transactions/items, a
    /// bucketed sales trend, plus its most recent completed sales.
    /// </summary>
    Task<DashboardSummaryDto> GetStoreDashboardSummaryAsync(Guid organizationId, Guid storeId, DashboardPeriod period);

    /// <summary>
    /// Summarizes the org across every store for the org dashboard over the given period.
    /// </summary>
    Task<OrganizationDashboardSummaryDto> GetOrganizationDashboardSummaryAsync(Guid organizationId, DashboardPeriod period);

    /// <summary>
    /// Lists every return processed at the given store, newest first.
    /// </summary>
    Task<List<ReturnDto>> GetStoreReturnsAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Processes a return against a completed sale: validates the requested lines against what's
    /// actually still returnable, prices them from the original order's own snapshot, and writes a
    /// completed return — restocking flagged lines and, for a STORE_CREDIT refund, crediting the
    /// customer's balance. Returns null if the order doesn't exist at this store. Throws
    /// BadRequestException for an uncompleted/non-existent-line/over-quantity return, an invalid refund
    /// method, or STORE_CREDIT against a walk-in sale.
    /// </summary>
    Task<ReturnDto?> CreateReturnAsync(Guid organizationId, Guid storeId, Guid orderId, Guid processedByUserId, CreateReturnRequest request);
}
