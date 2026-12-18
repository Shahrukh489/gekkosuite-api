using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Dealers' shipping addresses and orders' ship-to (docs/easypost.md, 1_0_28). Staff manage the addresses; the dealer
/// picks one at checkout and the order keeps a copy.
/// </summary>
public interface IShippingAddressService
{
    /// <summary>A dealer's addresses, default first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The addresses, or null if the dealer isn't the org's.</returns>
    Task<List<ShippingAddressDto>?> GetAddressesAsync(Guid organizationId, Guid customerId);

    /// <summary>Adds an address to a dealer; the first one becomes the default.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="request">The address.</param>
    /// <returns>The dealer's addresses, or null if the dealer isn't the org's.</returns>
    Task<List<ShippingAddressDto>?> CreateAddressAsync(Guid organizationId, Guid customerId, SaveShippingAddressRequest request);

    /// <summary>Edits one of a dealer's addresses. Orders already placed keep their copy.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="addressId">The address.</param>
    /// <param name="request">The new values.</param>
    /// <returns>The dealer's addresses, or null if the address isn't the dealer's.</returns>
    Task<List<ShippingAddressDto>?> UpdateAddressAsync(Guid organizationId, Guid customerId, Guid addressId, SaveShippingAddressRequest request);

    /// <summary>Deletes one of a dealer's addresses. Orders already placed keep their copy.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="addressId">The address.</param>
    /// <returns>The dealer's addresses, or null if the address isn't the dealer's.</returns>
    Task<List<ShippingAddressDto>?> DeleteAddressAsync(Guid organizationId, Guid customerId, Guid addressId);

    /// <summary>
    /// The address a new dealer order ships to: the one chosen, else the dealer's default, else none (a dealer with no
    /// saved address can still order; staff add the ship-to later).
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer (from the token).</param>
    /// <param name="addressId">The address the dealer chose, if any.</param>
    /// <returns>The address, or null when the dealer has none.</returns>
    /// <exception cref="Exceptions.BadRequestException">The chosen address isn't the dealer's.</exception>
    Task<ShippingAddressEntity?> ResolveForOrderAsync(Guid organizationId, Guid customerId, Guid? addressId);

    /// <summary>Staff set (or change) a dealer order's ship-to from one of the dealer's saved addresses.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The order's dealer.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="addressId">The address.</param>
    /// <returns>False if the order or the address isn't the dealer's.</returns>
    Task<bool> SetOrderShipToAsync(Guid organizationId, Guid customerId, Guid orderId, Guid addressId);

    /// <summary>Staff correct a dealer order's ship-to by hand (only this order changes; the dealer's saved addresses don't).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The order's dealer.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="request">The address.</param>
    /// <returns>False if the order isn't the dealer's.</returns>
    Task<bool> SetOrderShipToAddressAsync(Guid organizationId, Guid customerId, Guid orderId, SaveShippingAddressRequest request);

    /// <summary>Staff switch a dealer order between SHIP and PICKUP (PICKUP removes its ship-to).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="method">SHIP or PICKUP.</param>
    /// <returns>False if it isn't the org's dealer order.</returns>
    Task<bool> SetFulfillmentMethodAsync(Guid organizationId, Guid orderId, string? method);

    /// <summary>SHIP or PICKUP from a request; blank means SHIP.</summary>
    /// <param name="method">The request's value.</param>
    /// <returns>The method.</returns>
    /// <exception cref="Exceptions.BadRequestException">Anything else.</exception>
    string ParseFulfillmentMethod(string? method);
}
