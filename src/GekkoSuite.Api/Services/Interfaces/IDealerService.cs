using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>
/// The dealer portal's catalog and ordering (docs/dealer-portal.md, Build order step 5). Every method takes
/// only the signed-in contact's id and resolves the dealer, org and home store live from it, so a request
/// can never name another dealer or store.
/// </summary>
public interface IDealerService
{
    /// <summary>The dealer's home-store catalog: active items that are in stock or don't count stock.</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <returns>The catalog; empty when the dealer has no home store yet. Null if the login is no longer live.</returns>
    Task<List<DealerCatalogItemDto>?> GetCatalogAsync(Guid contactId);

    /// <summary>The dealer's saved shipping addresses (staff manage them), default first, for checkout.</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <returns>The addresses. Null if the login is no longer live.</returns>
    Task<List<ShippingAddressDto>?> GetShippingAddressesAsync(Guid contactId);

    /// <summary>The dealer adds one of its own shipping addresses (the first becomes the default).</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <param name="request">The address.</param>
    /// <returns>The dealer's addresses. Null if the login is no longer live.</returns>
    Task<List<ShippingAddressDto>?> CreateShippingAddressAsync(Guid contactId, SaveShippingAddressRequest request);

    /// <summary>The dealer edits one of its addresses (orders already placed keep their copy).</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <param name="addressId">The address.</param>
    /// <param name="request">The new values.</param>
    /// <returns>The dealer's addresses. Null if the login isn't live or the address isn't the dealer's.</returns>
    Task<List<ShippingAddressDto>?> UpdateShippingAddressAsync(Guid contactId, Guid addressId, SaveShippingAddressRequest request);

    /// <summary>The dealer deletes one of its addresses (orders already placed keep their copy).</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <param name="addressId">The address.</param>
    /// <returns>The dealer's addresses. Null if the login isn't live or the address isn't the dealer's.</returns>
    Task<List<ShippingAddressDto>?> DeleteShippingAddressAsync(Guid contactId, Guid addressId);

    /// <summary>
    /// Places an order at the dealer's home store: every line repriced from that store's current catalog,
    /// tax applied unless the dealer is exempt, billed on account, stock taken in the same transaction.
    /// </summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <param name="request">The cart.</param>
    /// <returns>The placed order. Null if the login is no longer live.</returns>
    Task<DealerOrderDto?> CreateOrderAsync(Guid contactId, CreateDealerOrderRequest request);

    /// <summary>
    /// What placing the cart would come to (lines repriced, tax, total, and whether it would be paid by card, need
    /// approval or need a PO number), checked exactly as placing it is. Nothing is saved and no stock is taken.
    /// </summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <param name="request">The cart (PO number and note are ignored).</param>
    /// <returns>The preview. Null if the login is no longer live.</returns>
    Task<DealerOrderPreviewDto?> PreviewOrderAsync(Guid contactId, CreateDealerOrderRequest request);

    /// <summary>The dealer's own orders, newest first.</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <returns>The orders. Null if the login is no longer live.</returns>
    Task<List<DealerOrderDto>?> GetOrdersAsync(Guid contactId);

    /// <summary>One of the dealer's own orders.</summary>
    /// <param name="contactId">The signed-in contact.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The order, or null if it isn't this dealer's (or the login is no longer live).</returns>
    Task<DealerOrderDto?> GetOrderAsync(Guid contactId, Guid orderId);
}
