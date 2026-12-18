using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>An org's EasyPost connection (1_0_27.sql, docs/easypost.md).</summary>
public interface IShippingAccountRepository
{
    /// <summary>The org's connection, with its encrypted key, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The connection.</returns>
    Task<ShippingAccountEntity?> GetAccountAsync(Guid organizationId);

    /// <summary>Connects (or replaces) the org's EasyPost account.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="account">The connection; ConnectedAt and ConnectedByName are ignored.</param>
    /// <param name="userId">Who connected it.</param>
    /// <returns>A task.</returns>
    Task SaveAccountAsync(Guid organizationId, ShippingAccountEntity account, Guid userId);

    /// <summary>Updates the account name and email EasyPost has for the connected key.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="accountId">user_...</param>
    /// <param name="accountName">Its name.</param>
    /// <param name="accountEmail">Its email.</param>
    /// <returns>A task.</returns>
    Task UpdateAccountDetailsAsync(Guid organizationId, string? accountId, string? accountName, string? accountEmail);

    /// <summary>Removes the connection and its key.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>A task.</returns>
    Task DeleteAccountAsync(Guid organizationId);

    /// <summary>The ship-from for a dealer order: its store's address and the org's name.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>It, or null if the order isn't the org's dealer order.</returns>
    Task<ShipFromEntity?> GetShipFromAsync(Guid organizationId, Guid orderId);

    /// <summary>The org's live stores with their addresses (the return address on labels).</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The stores, by name.</returns>
    Task<IEnumerable<StoreAddressEntity>> GetStoreAddressesAsync(Guid organizationId);

    /// <summary>Sets a store's address and phone.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="store">The store id and the new values.</param>
    /// <returns>False if it isn't one of the org's live stores.</returns>
    Task<bool> UpdateStoreAddressAsync(Guid organizationId, StoreAddressEntity store);
}
