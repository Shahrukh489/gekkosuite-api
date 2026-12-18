using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Repositories;

public interface IOrderRepository
{
    /// <summary>
    /// Lists the sales orders (receipts) rung up at the given store, newest first. Lines are not included.
    /// </summary>
    public Task<IEnumerable<OrderEntity>> GetStoreOrdersAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one sales order (receipt) by id at the given store, with its line items, or null if not found.
    /// </summary>
    public Task<OrderEntity?> GetStoreOrderByIdAsync(Guid organizationId, Guid storeId, Guid orderId);

    /// <summary>
    /// Writes a completed sale in one statement: assigns the next per-store order number, inserts the
    /// order and its lines, and decrements stock for every tracked product sold — so a partial failure
    /// can't leave a receipt with missing lines or untouched inventory.
    /// </summary>
    public Task CreateOrderAsync(CreateOrderDto dto, DateTimeOffset now);

    /// <summary>
    /// Summarizes the store for the given period: completed sales/transactions/items and a bucketed
    /// sales trend (hourly for TODAY, daily for WEEK/MONTH), plus its most recent completed sales (not
    /// limited to the period, so a slow day/week doesn't show an empty feed).
    /// </summary>
    public Task<DashboardSummaryEntity> GetStoreDashboardSummaryAsync(Guid organizationId, Guid storeId, DashboardPeriod period);

    /// <summary>
    /// Summarizes the org across every store for the given period: completed sales/transactions/items
    /// and a bucketed sales trend, plus the org's most recent completed sales (not limited to the
    /// period), each naming its store.
    /// </summary>
    public Task<OrganizationDashboardSummaryEntity> GetOrganizationDashboardSummaryAsync(Guid organizationId, DashboardPeriod period);

    /// <summary>
    /// Lists every return processed at the given store, newest first, with line items included.
    /// </summary>
    public Task<IEnumerable<ReturnEntity>> GetStoreReturnsAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one return by id at the given store, with its line items, or null if not found.
    /// </summary>
    public Task<ReturnEntity?> GetReturnByIdAsync(Guid organizationId, Guid storeId, Guid returnId);

    /// <summary>
    /// Sums, per store_product, how many units of the given order have already come back across every
    /// non-voided return against it — used to cap a new return's line quantities.
    /// </summary>
    public Task<IEnumerable<ReturnProductEntity>> GetReturnedQuantitiesByOrderIdAsync(Guid organizationId, Guid storeId, Guid orderId);

    /// <summary>
    /// Writes a completed return in one statement: inserts the return and its lines, restocks every
    /// line flagged restock=true, and — for a STORE_CREDIT refund — credits the customer's balance, so
    /// a partial failure can't leave a return recorded without its stock/credit effects.
    /// </summary>
    public Task CreateReturnAsync(CreateReturnDto dto, DateTimeOffset now);
}
