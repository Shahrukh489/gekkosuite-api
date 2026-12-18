using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>Dealers' shipping addresses and orders' ship-to (1_0_28.sql).</summary>
public interface IShippingAddressRepository
{
    /// <summary>A dealer's addresses, default first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The addresses.</returns>
    Task<IEnumerable<ShippingAddressEntity>> GetAddressesAsync(Guid organizationId, Guid customerId);

    /// <summary>One of a dealer's addresses.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="addressId">The address.</param>
    /// <returns>It, or null if it isn't this dealer's.</returns>
    Task<ShippingAddressEntity?> GetAddressAsync(Guid organizationId, Guid customerId, Guid addressId);

    /// <summary>Adds an address. If it's the default (or the dealer's first), any other default is cleared in the same transaction.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="address">The address; AddressId and CustomerId are used as given.</param>
    /// <returns>A task.</returns>
    Task CreateAddressAsync(Guid organizationId, ShippingAddressEntity address);

    /// <summary>Edits an address; making it the default clears the other one. An address can't stop being the default this way (choose another instead).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="address">The new values.</param>
    /// <returns>False if it isn't this dealer's.</returns>
    Task<bool> UpdateAddressAsync(Guid organizationId, ShippingAddressEntity address);

    /// <summary>Deletes an address; if it was the default, the oldest remaining one becomes the default.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="addressId">The address.</param>
    /// <returns>False if it isn't this dealer's.</returns>
    Task<bool> DeleteAddressAsync(Guid organizationId, Guid customerId, Guid addressId);

    /// <summary>Copies an address onto a dealer order as its ship-to.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order (must be this dealer's portal order).</param>
    /// <param name="address">The address to copy.</param>
    /// <returns>False if the order isn't the address's dealer's portal order.</returns>
    Task<bool> SetOrderShipToAsync(Guid organizationId, Guid orderId, ShippingAddressEntity address);

    /// <summary>Switches a dealer order between SHIP and PICKUP; PICKUP clears its ship-to.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="method">SHIP or PICKUP.</param>
    /// <returns>False if it isn't the org's dealer order.</returns>
    Task<bool> SetFulfillmentMethodAsync(Guid organizationId, Guid orderId, string method);

    /// <summary>A store's name and address (where a pickup order is collected).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="storeId">The store.</param>
    /// <returns>It, or null.</returns>
    Task<ShipFromEntity?> GetStoreAddressAsync(Guid organizationId, Guid storeId);
}
