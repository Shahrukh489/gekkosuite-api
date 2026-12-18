using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Dealer price tiers: a tier prices a product at cost + its markup unless it has an override for it; a
/// dealer with no tier pays the store price (1_0_15.sql).
/// </summary>
public class PriceTierService : IPriceTierService
{
    private const int MaxNameLength = 100;
    private const decimal MaxMarkupPercent = 1000m;
    private const decimal MaxPrice = 1_000_000_000m;

    private readonly IPriceTierRepository _priceTierRepository;
    private readonly IStoreRepository _storeRepository;

    public PriceTierService(IPriceTierRepository priceTierRepository, IStoreRepository storeRepository)
    {
        _priceTierRepository = priceTierRepository;
        _storeRepository = storeRepository;
    }

    /// <inheritdoc />
    public async Task<List<PriceTierDto>> GetPriceTiersAsync(Guid organizationId)
    {
        IEnumerable<PriceTierEntity> tiers = await _priceTierRepository.GetPriceTiersAsync(organizationId);
        return tiers.Select(PriceTierDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<PriceTierDto?> GetPriceTierByIdAsync(Guid organizationId, Guid priceTierId)
    {
        PriceTierEntity? tier = await _priceTierRepository.GetPriceTierByIdAsync(organizationId, priceTierId);
        return tier is null ? null : PriceTierDto.FromEntity(tier);
    }

    /// <inheritdoc />
    public async Task<PriceTierDto> CreatePriceTierAsync(Guid organizationId, SavePriceTierRequest request)
    {
        (string name, decimal markupPercent) = Validate(request);

        var priceTierId = Guid.NewGuid();
        await _priceTierRepository.CreatePriceTierAsync(organizationId, priceTierId, name, markupPercent, DateTimeOffset.UtcNow);

        PriceTierDto? created = await GetPriceTierByIdAsync(organizationId, priceTierId);
        if (created is null)
        {
            throw new InvalidOperationException($"Price tier {priceTierId} was created but could not be read back.");
        }

        return created;
    }

    /// <inheritdoc />
    public async Task<PriceTierDto?> UpdatePriceTierAsync(Guid organizationId, Guid priceTierId, SavePriceTierRequest request)
    {
        (string name, decimal markupPercent) = Validate(request);

        if (!await _priceTierRepository.UpdatePriceTierAsync(organizationId, priceTierId, name, markupPercent, DateTimeOffset.UtcNow))
        {
            return null;
        }

        return await GetPriceTierByIdAsync(organizationId, priceTierId);
    }

    /// <inheritdoc />
    public async Task<bool> DeletePriceTierAsync(Guid organizationId, Guid priceTierId)
    {
        PriceTierEntity? tier = await _priceTierRepository.GetPriceTierByIdAsync(organizationId, priceTierId);
        if (tier is null)
        {
            return false;
        }

        if (!await _priceTierRepository.DeletePriceTierAsync(organizationId, priceTierId, DateTimeOffset.UtcNow))
        {
            throw new ConflictException("Dealers are still on this tier. Move them to another tier first.");
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<List<PriceTierProductDto>?> GetPriceTierProductsAsync(Guid organizationId, Guid priceTierId, Guid storeId)
    {
        if (await _priceTierRepository.GetPriceTierByIdAsync(organizationId, priceTierId) is null)
        {
            return null;
        }

        if (await _storeRepository.GetStoreByIdAsync(organizationId, storeId) is null)
        {
            throw new BadRequestException("The selected store does not belong to this organization.");
        }

        IEnumerable<PriceTierProductEntity> products = await _priceTierRepository.GetPriceTierProductsAsync(organizationId, priceTierId, storeId);
        return products.Select(PriceTierProductDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<bool> SetProductOverrideAsync(Guid organizationId, Guid priceTierId, Guid storeProductId, SetPriceTierProductRequest request)
    {
        if (request.Price is < 0 or > MaxPrice)
        {
            throw new BadRequestException("The price must be zero or more.");
        }

        if (await _priceTierRepository.GetPriceTierByIdAsync(organizationId, priceTierId) is null)
        {
            return false;
        }

        decimal? price = request.Price is null ? null : Math.Round(request.Price.Value, 2, MidpointRounding.AwayFromZero);
        return await _priceTierRepository.SetProductOverrideAsync(organizationId, priceTierId, storeProductId, price, DateTimeOffset.UtcNow);
    }

    /// <summary>Checks and normalizes a tier's name and markup.</summary>
    /// <param name="request">The incoming fields.</param>
    /// <returns>The trimmed name and the markup.</returns>
    private static (string Name, decimal MarkupPercent) Validate(SavePriceTierRequest request)
    {
        var name = request.Name.Trim();

        if (name.Length == 0 || name.Length > MaxNameLength)
        {
            throw new BadRequestException($"A tier name is required (up to {MaxNameLength} characters).");
        }

        if (request.MarkupPercent is < 0 or > MaxMarkupPercent)
        {
            throw new BadRequestException($"The markup must be between 0% and {MaxMarkupPercent:0}%.");
        }

        return (name, Math.Round(request.MarkupPercent, 2, MidpointRounding.AwayFromZero));
    }
}
