using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>
/// Reads behind the dealer-portal catalog and order endpoints (docs/dealer-portal.md, Build order step 5).
/// Every method takes the dealer's identity as resolved live from its token — never an id the client sent
/// — and scopes by it, so another dealer's orders and another store's products are simply not found.
/// </summary>
public interface IDealerRepository
{
    /// <summary>
    /// The store's orderable catalog for one dealer: active, non-deleted, in stock (or not stock-counted), with a
    /// price above zero once the dealer's tier is applied (1_0_15.sql).
    /// </summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="storeId">The dealer's home store.</param>
    /// <param name="priceTierId">The dealer's price tier; null = store prices.</param>
    /// <returns>The catalog, by name.</returns>
    Task<IEnumerable<DealerCatalogItemEntity>> GetCatalogAsync(Guid organizationId, Guid storeId, Guid? priceTierId);

    /// <summary>
    /// The named products, priced for the dealer's tier, if they're active, non-deleted, at this store and have a
    /// usable price. Stock is not
    /// filtered here: the service checks it per line so it can say which item is short.
    /// </summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="storeId">The dealer's home store.</param>
    /// <param name="priceTierId">The dealer's price tier; null = store prices.</param>
    /// <param name="storeProductIds">The products in the cart.</param>
    /// <returns>The ones that exist and can be sold; missing ids are left out.</returns>
    Task<IEnumerable<DealerCatalogItemEntity>> GetOrderableProductsAsync(Guid organizationId, Guid storeId, Guid? priceTierId, Guid[] storeProductIds);

    /// <summary>Whether the dealer holds a current tax exemption (tax_exempt and not past its expiry).</summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>True if its orders are not taxed.</returns>
    Task<bool> IsTaxExemptAsync(Guid organizationId, Guid customerId);

    /// <summary>The dealer's own portal orders, newest first, without lines.</summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The orders.</returns>
    Task<IEnumerable<DealerOrderEntity>> GetOrdersAsync(Guid organizationId, Guid customerId);

    /// <summary>One of the dealer's own portal orders, with lines.</summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The order, or null if it doesn't exist or isn't this dealer's.</returns>
    Task<DealerOrderEntity?> GetOrderAsync(Guid organizationId, Guid customerId, Guid orderId);

    /// <summary>
    /// The seller (org + the order's store) and buyer (the dealer business, its terms, who placed it) for one
    /// of the dealer's orders, scoped exactly like GetOrderAsync.
    /// </summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The parties, or null if the order doesn't exist or isn't this dealer's.</returns>
    Task<InvoicePartiesEntity?> GetInvoicePartiesAsync(Guid organizationId, Guid customerId, Guid orderId);

    /// <summary>
    /// The dealer business a dealer-portal order belongs to, for staff opening its invoice by order id.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The dealer's customer id, or null if it isn't a dealer order in this org.</returns>
    Task<Guid?> GetDealerOrderCustomerIdAsync(Guid organizationId, Guid orderId);
}
