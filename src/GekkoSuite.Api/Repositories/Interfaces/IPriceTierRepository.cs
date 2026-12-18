using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>Dealer price tiers and their per-product override prices (1_0_15.sql). Org-scoped throughout.</summary>
public interface IPriceTierRepository
{
    /// <summary>The org's live tiers, by name.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <returns>The tiers with usage counts.</returns>
    Task<IEnumerable<PriceTierEntity>> GetPriceTiersAsync(Guid organizationId);

    /// <summary>One live tier of the org.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <returns>The tier, or null if it isn't the org's or is deleted.</returns>
    Task<PriceTierEntity?> GetPriceTierByIdAsync(Guid organizationId, Guid priceTierId);

    /// <summary>Creates a tier. A duplicate name in the org is a ConflictException.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The new tier's id.</param>
    /// <param name="name">Its name, trimmed.</param>
    /// <param name="markupPercent">Its markup over cost.</param>
    /// <param name="now">The timestamp to stamp.</param>
    /// <returns>A task.</returns>
    Task CreatePriceTierAsync(Guid organizationId, Guid priceTierId, string name, decimal markupPercent, DateTimeOffset now);

    /// <summary>Renames a tier or changes its markup. A duplicate name is a ConflictException.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="name">Its name, trimmed.</param>
    /// <param name="markupPercent">Its markup over cost.</param>
    /// <param name="now">The timestamp to stamp.</param>
    /// <returns>False if the tier isn't the org's or is deleted.</returns>
    Task<bool> UpdatePriceTierAsync(Guid organizationId, Guid priceTierId, string name, decimal markupPercent, DateTimeOffset now);

    /// <summary>Soft-deletes a tier that no live dealer is on.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="now">The timestamp to stamp.</param>
    /// <returns>False if the tier isn't the org's, is already deleted, or still has dealers.</returns>
    Task<bool> DeletePriceTierAsync(Guid organizationId, Guid priceTierId, DateTimeOffset now);

    /// <summary>Every non-deleted product at one store, as this tier prices it.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier.</param>
    /// <param name="storeId">The store whose products to list.</param>
    /// <returns>The products, by name.</returns>
    Task<IEnumerable<PriceTierProductEntity>> GetPriceTierProductsAsync(Guid organizationId, Guid priceTierId, Guid storeId);

    /// <summary>Sets a product's override price on a tier, or removes it when price is null.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="priceTierId">The tier, already checked to be the org's.</param>
    /// <param name="storeProductId">The product.</param>
    /// <param name="price">The override, or null to clear it.</param>
    /// <param name="now">The timestamp to stamp.</param>
    /// <returns>False if the product isn't a live product of the org.</returns>
    Task<bool> SetProductOverrideAsync(Guid organizationId, Guid priceTierId, Guid storeProductId, decimal? price, DateTimeOffset now);
}
