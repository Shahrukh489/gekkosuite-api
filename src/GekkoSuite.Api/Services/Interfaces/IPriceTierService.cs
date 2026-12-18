using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>Staff management of dealer price tiers (docs/dealer-portal.md, "Price tiers").</summary>
public interface IPriceTierService
{
    /// <summary>The org's tiers.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <returns>The tiers, cheapest markup first.</returns>
    Task<List<PriceTierDto>> GetPriceTiersAsync(Guid organizationId);

    /// <summary>One tier.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <returns>The tier, or null if it isn't the org's.</returns>
    Task<PriceTierDto?> GetPriceTierByIdAsync(Guid organizationId, Guid priceTierId);

    /// <summary>Creates a tier.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="request">Name and markup.</param>
    /// <returns>The created tier.</returns>
    Task<PriceTierDto> CreatePriceTierAsync(Guid organizationId, SavePriceTierRequest request);

    /// <summary>Renames a tier or changes its markup.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="request">Name and markup.</param>
    /// <returns>The updated tier, or null if it isn't the org's.</returns>
    Task<PriceTierDto?> UpdatePriceTierAsync(Guid organizationId, Guid priceTierId, SavePriceTierRequest request);

    /// <summary>Deletes a tier no dealer is on.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <returns>False if it isn't the org's. Throws ConflictException if dealers are still on it.</returns>
    Task<bool> DeletePriceTierAsync(Guid organizationId, Guid priceTierId);

    /// <summary>One store's products as a tier prices them.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="storeId">The store.</param>
    /// <returns>The products, or null if the tier isn't the org's. Throws BadRequestException for another org's store.</returns>
    Task<List<PriceTierProductDto>?> GetPriceTierProductsAsync(Guid organizationId, Guid priceTierId, Guid storeId);

    /// <summary>Sets or clears one product's override price on a tier.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="storeProductId">The product.</param>
    /// <param name="request">The price, or null to clear.</param>
    /// <returns>False if the tier or product isn't the org's.</returns>
    Task<bool> SetProductOverrideAsync(Guid organizationId, Guid priceTierId, Guid storeProductId, SetPriceTierProductRequest request);
}
