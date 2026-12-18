using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Shipping labels through the org's own EasyPost account (docs/easypost.md). Step 1: connecting the account by
/// its API key; buying labels and tracking build on GetApiKeyAsync.
/// </summary>
public interface IShippingLabelService
{
    /// <summary>The org's connection, for the settings page.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The settings.</returns>
    Task<ShippingLabelSettingsDto> GetSettingsAsync(Guid organizationId);

    /// <summary>Checks the key with EasyPost, then stores it encrypted (replacing any earlier key).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">Who is connecting.</param>
    /// <param name="apiKey">The pasted key.</param>
    /// <returns>The new settings.</returns>
    Task<ShippingLabelSettingsDto> ConnectAsync(Guid organizationId, Guid userId, string? apiKey);

    /// <summary>Checks the stored key with EasyPost again and refreshes the account name.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The settings.</returns>
    Task<ShippingLabelSettingsDto> RefreshAsync(Guid organizationId);

    /// <summary>Deletes the stored key.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The settings.</returns>
    Task<ShippingLabelSettingsDto> DisconnectAsync(Guid organizationId);

    /// <summary>The org's decrypted key, for calls to EasyPost. Never return it to a client.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The key, or null when no account is connected.</returns>
    Task<string?> GetApiKeyAsync(Guid organizationId);

    /// <summary>
    /// Label prices for one package on a dealer order, from the org's EasyPost account: ship-from is the order's store,
    /// ship-to the order's ship-to. Nothing is charged until one is bought.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="request">Weight and size.</param>
    /// <returns>The rates, or null if the order isn't the org's dealer order.</returns>
    Task<LabelRatesDto?> GetRatesAsync(Guid organizationId, Guid orderId, LabelRatesRequest request);

    /// <summary>Buys one of the rates (charged to the org's EasyPost account), records the shipment and emails the dealer if asked.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">Who is buying.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="request">The EasyPost shipment and rate.</param>
    /// <returns>The shipment, or null if the order isn't the org's dealer order.</returns>
    Task<ShipmentDto?> BuyLabelAsync(Guid organizationId, Guid userId, Guid orderId, BuyLabelRequest request);

    /// <summary>Voids an unused label: asks EasyPost for the postage back, then removes the shipment.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="shipmentId">The label's shipment.</param>
    /// <returns>False if the shipment isn't on the order.</returns>
    Task<bool> VoidLabelAsync(Guid organizationId, Guid orderId, Guid shipmentId);

    /// <summary>The org's stores and their return addresses.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The stores.</returns>
    Task<List<StoreAddressDto>> GetStoreAddressesAsync(Guid organizationId);

    /// <summary>Sets a store's return address (validated like a shipping address).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="storeId">The store.</param>
    /// <param name="request">The address.</param>
    /// <returns>The stores, or null if the store isn't the org's.</returns>
    Task<List<StoreAddressDto>?> UpdateStoreAddressAsync(Guid organizationId, Guid storeId, SaveStoreAddressRequest request);
}
