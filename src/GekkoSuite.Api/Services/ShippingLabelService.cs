using System.Security.Cryptography;
using System.Text.RegularExpressions;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public partial class ShippingLabelService : IShippingLabelService
{
    private const string ProviderEasyPost = "EASYPOST";

    // 150 lb, the largest USPS/UPS/FedEx parcel; 108 in, the longest side most carriers take.
    private const decimal MaxWeightOz = 2400m;
    private const decimal MaxSideInches = 108m;

    private readonly IShippingAccountRepository _repository;
    private readonly IEasyPostGateway _easyPost;
    private readonly SecretProtector _secrets;
    private readonly IShipmentRepository _shipmentRepository;
    private readonly IShipmentService _shipmentService;
    private readonly ILogger<ShippingLabelService> _logger;

    public ShippingLabelService(IShippingAccountRepository repository, IEasyPostGateway easyPost, SecretProtector secrets, IShipmentRepository shipmentRepository, IShipmentService shipmentService, ILogger<ShippingLabelService> logger)
    {
        _repository = repository;
        _easyPost = easyPost;
        _secrets = secrets;
        _shipmentRepository = shipmentRepository;
        _shipmentService = shipmentService;
        _logger = logger;
    }

    [GeneratedRegex("^shp_[A-Za-z0-9]+$")]
    private static partial Regex ShipmentIdPattern();

    [GeneratedRegex("^rate_[A-Za-z0-9]+$")]
    private static partial Regex RateIdPattern();

    // Splits EasyPost's service names, e.g. GroundAdvantage -> Ground Advantage, NextDayAir -> Next Day Air.
    [GeneratedRegex("(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordBoundary();

    // EasyPost keys: EZAK... (production) or EZTK... (test), letters and digits.
    [GeneratedRegex("^EZ(AK|TK)[A-Za-z0-9]{8,200}$")]
    private static partial Regex ApiKeyPattern();

    /// <inheritdoc />
    public async Task<ShippingLabelSettingsDto> GetSettingsAsync(Guid organizationId)
    {
        ShippingAccountEntity? account = await _repository.GetAccountAsync(organizationId);
        return ShippingLabelSettingsDto.From(account, _secrets.IsAvailable());
    }

    /// <inheritdoc />
    public async Task<ShippingLabelSettingsDto> ConnectAsync(Guid organizationId, Guid userId, string? apiKey)
    {
        if (!_secrets.IsAvailable())
        {
            throw new BadRequestException("Shipping labels aren't set up on this GekkoSuite server yet.");
        }

        string key = (apiKey ?? string.Empty).Trim();
        if (key.Length == 0)
        {
            throw new BadRequestException("Paste your EasyPost API key.");
        }

        if (!ApiKeyPattern().IsMatch(key))
        {
            throw new BadRequestException("That doesn't look like an EasyPost API key. It starts with EZAK (production) or EZTK (test) and is in EasyPost under Account settings → API keys.");
        }

        EasyPostAccount easyPostAccount = await CheckKeyAsync(key);
        var account = new ShippingAccountEntity
        {
            Provider = ProviderEasyPost,
            ApiKeyEncrypted = _secrets.Protect(organizationId, key),
            ApiKeyLast4 = key[^4..],
            TestMode = key.StartsWith("EZTK", StringComparison.Ordinal),
            ProviderAccountId = easyPostAccount.Id,
            AccountName = easyPostAccount.Name,
            AccountEmail = easyPostAccount.Email,
        };
        await _repository.SaveAccountAsync(organizationId, account, userId);
        _logger.LogInformation("Org {OrganizationId} connected EasyPost account {AccountId} ({Mode}).", organizationId, easyPostAccount.Id ?? "unknown", account.TestMode ? "test" : "production");
        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<ShippingLabelSettingsDto> RefreshAsync(Guid organizationId)
    {
        string key = await GetApiKeyAsync(organizationId) ?? throw new BadRequestException("No EasyPost account is connected.");
        EasyPostAccount easyPostAccount = await CheckKeyAsync(key);
        await _repository.UpdateAccountDetailsAsync(organizationId, easyPostAccount.Id, easyPostAccount.Name, easyPostAccount.Email);
        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<ShippingLabelSettingsDto> DisconnectAsync(Guid organizationId)
    {
        await _repository.DeleteAccountAsync(organizationId);
        _logger.LogInformation("Org {OrganizationId} disconnected EasyPost.", organizationId);
        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<string?> GetApiKeyAsync(Guid organizationId)
    {
        ShippingAccountEntity? account = await _repository.GetAccountAsync(organizationId);
        if (account is null)
        {
            return null;
        }

        if (!_secrets.IsAvailable())
        {
            throw new BadRequestException("Shipping labels aren't set up on this GekkoSuite server yet.");
        }

        try
        {
            return _secrets.Unprotect(organizationId, account.ApiKeyEncrypted);
        }
        catch (CryptographicException ex)
        {
            _logger.LogError(ex, "Org {OrganizationId}'s EasyPost key can't be decrypted (SECRETS_ENCRYPTION_KEY changed?).", organizationId);
            throw new BadRequestException("The saved EasyPost key can't be read any more. Disconnect and connect it again.");
        }
    }

    /// <inheritdoc />
    public async Task<LabelRatesDto?> GetRatesAsync(Guid organizationId, Guid orderId, LabelRatesRequest request)
    {
        StaffDealerOrderEntity? order = await _shipmentRepository.GetDealerOrderAsync(organizationId, orderId);
        if (order is null)
        {
            return null;
        }

        EnsureShippable(order);
        if (order.FulfillmentMethod == "PICKUP")
        {
            throw new BadRequestException("This order is for pickup, so it doesn't need a label. Switch it to shipping first if the dealer asked for that.");
        }

        ShipToDto shipTo = ShipToDto.From(order) ?? throw new BadRequestException("This order has no ship-to address yet. Choose one in the Ship to section first.");
        string key = await GetApiKeyAsync(organizationId) ?? throw new BadRequestException("Connect your EasyPost account first (Shipping labels in the sidebar).");
        ShipFromEntity from = await _repository.GetShipFromAsync(organizationId, orderId) ?? throw new BadRequestException("This order's store wasn't found.");
        if (string.IsNullOrWhiteSpace(from.Address) || string.IsNullOrWhiteSpace(from.City) || string.IsNullOrWhiteSpace(from.State) || string.IsNullOrWhiteSpace(from.PostalCode))
        {
            throw new BadRequestException($"The {from.StoreName} store has no full address. Add its street, city, state and ZIP in the store's settings: it's the return address on the label.");
        }

        decimal weightOz = ((request.Pounds ?? 0m) * 16m) + (request.Ounces ?? 0m);
        if (weightOz <= 0m || weightOz > MaxWeightOz)
        {
            throw new BadRequestException("Enter the package's weight (up to 150 lb).");
        }

        bool anySide = request.Length is not null || request.Width is not null || request.Height is not null;
        bool allSides = request.Length is not null && request.Width is not null && request.Height is not null;
        if (anySide && (!allSides || new[] { request.Length!.Value, request.Width!.Value, request.Height!.Value }.Any(side => side <= 0m || side > MaxSideInches)))
        {
            throw new BadRequestException("Enter all three box dimensions in inches (or leave them all blank).");
        }

        var shipmentRequest = new EasyPostShipmentRequest
        {
            From = new EasyPostAddress { Name = from.StoreName, Company = from.OrganizationName, Street1 = from.Address!, City = from.City!, State = from.State!, Zip = from.PostalCode!, Country = string.IsNullOrWhiteSpace(from.Country) ? "US" : from.Country, Phone = from.Phone },
            To = new EasyPostAddress { Name = shipTo.RecipientName, Company = shipTo.Company, Street1 = shipTo.Line1, Street2 = shipTo.Line2, City = shipTo.City, State = shipTo.State, Zip = shipTo.PostalCode, Country = shipTo.Country, Phone = shipTo.Phone },
            WeightOz = Math.Round(weightOz, 1),
            Length = request.Length,
            Width = request.Width,
            Height = request.Height,
            Reference = orderId.ToString(),
        };

        EasyPostShipment shipment = await CallAsync(() => _easyPost.CreateShipmentAsync(key, shipmentRequest), "get prices");
        return new LabelRatesDto
        {
            EasyPostShipmentId = shipment.Id,
            TestMode = shipment.Mode == "test",
            Rates = shipment.Rates.OrderBy(rate => rate.Amount).Select(rate => new LabelRateDto
            {
                RateId = rate.Id,
                Carrier = CarrierDisplayName(rate.Carrier),
                Service = ServiceDisplayName(rate.Service),
                Amount = rate.Amount,
                Currency = rate.Currency,
                DeliveryDays = rate.DeliveryDays,
                DeliveryDate = rate.DeliveryDate,
            }).ToList(),
            Messages = shipment.Messages,
        };
    }

    /// <inheritdoc />
    public async Task<ShipmentDto?> BuyLabelAsync(Guid organizationId, Guid userId, Guid orderId, BuyLabelRequest request)
    {
        string shipmentId = (request.EasyPostShipmentId ?? string.Empty).Trim();
        string rateId = (request.RateId ?? string.Empty).Trim();
        if (!ShipmentIdPattern().IsMatch(shipmentId) || !RateIdPattern().IsMatch(rateId))
        {
            throw new BadRequestException("Choose a price first.");
        }

        string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is not null && note.Length > 1000)
        {
            throw new BadRequestException("The note can be at most 1000 characters.");
        }

        StaffDealerOrderEntity? order = await _shipmentRepository.GetDealerOrderAsync(organizationId, orderId);
        if (order is null)
        {
            return null;
        }

        EnsureShippable(order);
        string key = await GetApiKeyAsync(organizationId) ?? throw new BadRequestException("Connect your EasyPost account first (Shipping labels in the sidebar).");

        // The prices must be the ones made for this order (on this org's account: another account's shipment is a 404 there).
        EasyPostShipment current = await CallAsync(() => _easyPost.GetShipmentAsync(key, shipmentId), "check the label");
        if (current.Reference != orderId.ToString())
        {
            throw new BadRequestException("Those prices are for a different order. Get prices again.");
        }

        if ((await _shipmentRepository.GetShipmentsAsync(organizationId, orderId)).Any(existing => existing.EasyPostShipmentId == shipmentId))
        {
            throw new ConflictException("This label was already bought. It's in the shipments list.");
        }

        // Already bought on EasyPost but not recorded here (e.g. the last attempt timed out): record it rather than buy twice.
        EasyPostShipment bought = current.TrackingCode is not null && current.LabelUrl is not null
            ? current
            : await CallAsync(() => _easyPost.BuyAsync(key, shipmentId, rateId), "buy the label");
        if (bought.TrackingCode is null || bought.LabelUrl is null)
        {
            throw new BadRequestException("EasyPost didn't return a label. Check your EasyPost account, then try again.");
        }

        EasyPostRate? rate = bought.SelectedRate;
        string carrierName = CarrierDisplayName(rate?.Carrier ?? string.Empty);
        var shipment = new ShipmentEntity
        {
            Carrier = CarrierCode(rate?.Carrier ?? string.Empty),
            TrackingNumber = bought.TrackingCode,
            Note = note,
            Source = "EASYPOST",
            EasyPostShipmentId = bought.Id,
            LabelService = rate is null ? null : $"{carrierName} {ServiceDisplayName(rate.Service)}",
            PostageAmount = rate?.Amount,
            LabelUrl = bought.LabelUrl,
        };
        _logger.LogInformation("Org {OrganizationId} bought EasyPost label {EasyPostShipmentId} ({Service}, {Amount}) for dealer order {OrderId}.", organizationId, bought.Id, shipment.LabelService, shipment.PostageAmount, orderId);
        return await _shipmentService.RecordLabelShipmentAsync(organizationId, userId, orderId, shipment, request.NotifyDealer);
    }

    /// <inheritdoc />
    public async Task<bool> VoidLabelAsync(Guid organizationId, Guid orderId, Guid shipmentId)
    {
        ShipmentEntity? shipment = await _shipmentRepository.GetShipmentAsync(organizationId, orderId, shipmentId);
        if (shipment is null)
        {
            return false;
        }

        if (shipment.Source != "EASYPOST" || shipment.EasyPostShipmentId is null)
        {
            throw new BadRequestException("Only a label bought in GekkoSuite can be voided. Delete a typed-in shipment instead.");
        }

        string key = await GetApiKeyAsync(organizationId) ?? throw new BadRequestException("Connect your EasyPost account first (Shipping labels in the sidebar).");
        EasyPostShipment refunded = await CallAsync(() => _easyPost.RefundAsync(key, shipment.EasyPostShipmentId), "void the label");
        if (refunded.RefundStatus == "rejected")
        {
            throw new BadRequestException("The carrier refused to refund this label (it may already have been scanned). The shipment was kept.");
        }

        await _shipmentRepository.DeleteShipmentAsync(organizationId, orderId, shipmentId);
        _logger.LogInformation("Org {OrganizationId} voided EasyPost label {EasyPostShipmentId} on dealer order {OrderId}; refund {RefundStatus}.", organizationId, shipment.EasyPostShipmentId, orderId, refunded.RefundStatus);
        return true;
    }

    /// <inheritdoc />
    public async Task<List<StoreAddressDto>> GetStoreAddressesAsync(Guid organizationId)
    {
        IEnumerable<StoreAddressEntity> stores = await _repository.GetStoreAddressesAsync(organizationId);
        return stores.Select(StoreAddressDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<List<StoreAddressDto>?> UpdateStoreAddressAsync(Guid organizationId, Guid storeId, SaveStoreAddressRequest request)
    {
        // Same rules as a dealer's address (US: two-letter state, 5-digit ZIP); the store name is the label's sender.
        ShippingAddressEntity checkedAddress = ShippingAddressService.ValidateAddressParts(request.Address, request.City, request.State, request.PostalCode, request.Country, request.Phone);
        if (checkedAddress.Phone is not null && checkedAddress.Phone.Length > 32)
        {
            throw new BadRequestException("The phone number can be at most 32 characters.");
        }

        var store = new StoreAddressEntity
        {
            StoreId = storeId,
            Address = checkedAddress.Line1,
            City = checkedAddress.City,
            State = checkedAddress.State,
            PostalCode = checkedAddress.PostalCode,
            Country = checkedAddress.Country,
            Phone = checkedAddress.Phone,
        };
        if (!await _repository.UpdateStoreAddressAsync(organizationId, store))
        {
            return null;
        }

        return await GetStoreAddressesAsync(organizationId);
    }

    /// <summary>Only confirmed orders ship: not awaiting approval or payment, not cancelled.</summary>
    /// <param name="order">The order.</param>
    private static void EnsureShippable(StaffDealerOrderEntity order)
    {
        if (!StaffDealerOrderDto.IsShippable(order))
        {
            throw new BadRequestException(order.Status == "VOIDED" ? "This order was cancelled, so it can't be shipped." : "This order isn't confirmed yet (it's awaiting approval or payment), so it can't be shipped.");
        }
    }

    /// <summary>Calls EasyPost, turning its errors into messages for staff.</summary>
    /// <typeparam name="T">The result.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="what">What was being done, for the message.</param>
    /// <returns>The result.</returns>
    private static async Task<T> CallAsync<T>(Func<Task<T>> call, string what)
    {
        try
        {
            return await call();
        }
        catch (EasyPostException ex) when (ex.IsAuthenticationError())
        {
            throw new BadRequestException("EasyPost no longer accepts the saved API key. Replace it in Shipping labels.");
        }
        catch (EasyPostException ex) when (ex.StatusCode == 404)
        {
            throw new BadRequestException("EasyPost doesn't have those prices any more. Get prices again.");
        }
        catch (EasyPostException ex) when (ex.Message.Contains("address", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException($"Couldn't {what}: {ex.Message} Check the ship-to address and the store's address (the return address).");
        }
        catch (EasyPostException ex)
        {
            throw new BadRequestException($"Couldn't {what}: {ex.Message}");
        }
    }

    /// <summary>A carrier's service code as words: GroundAdvantage -> Ground Advantage, FEDEX_2_DAY -> 2 Day, SMART_POST -> Smart Post.</summary>
    /// <param name="service">EasyPost's service name.</param>
    /// <returns>The display name.</returns>
    private static string ServiceDisplayName(string service)
    {
        if (!service.Contains('_'))
        {
            return WordBoundary().Replace(service, " ");
        }

        IEnumerable<string> words = service.Split('_', StringSplitOptions.RemoveEmptyEntries).SkipWhile(word => word.Equals("FEDEX", StringComparison.OrdinalIgnoreCase) || word.Equals("UPS", StringComparison.OrdinalIgnoreCase));
        return string.Join(' ', words.Select(word => word.Length <= 2 && word.Any(char.IsLetter) ? word.ToUpperInvariant() : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
    }

    /// <summary>EasyPost's carrier name as staff know it.</summary>
    /// <param name="carrier">e.g. USPS, UPSDAP, FedExDefault, DHLExpress.</param>
    /// <returns>e.g. USPS, UPS, FedEx, DHL Express.</returns>
    private static string CarrierDisplayName(string carrier)
    {
        return CarrierCode(carrier) switch
        {
            "USPS" => "USPS",
            "UPS" => "UPS",
            "FEDEX" => "FedEx",
            "DHL" => carrier.Contains("Express", StringComparison.OrdinalIgnoreCase) ? "DHL Express" : "DHL",
            _ => carrier,
        };
    }

    /// <summary>EasyPost's carrier name as a shipment carrier code (1_0_26).</summary>
    /// <param name="carrier">EasyPost's name.</param>
    /// <returns>USPS, UPS, FEDEX, DHL or OTHER.</returns>
    private static string CarrierCode(string carrier)
    {
        if (carrier.StartsWith("USPS", StringComparison.OrdinalIgnoreCase))
        {
            return "USPS";
        }

        if (carrier.StartsWith("UPS", StringComparison.OrdinalIgnoreCase))
        {
            return "UPS";
        }

        if (carrier.StartsWith("FedEx", StringComparison.OrdinalIgnoreCase))
        {
            return "FEDEX";
        }

        return carrier.StartsWith("DHL", StringComparison.OrdinalIgnoreCase) ? "DHL" : "OTHER";
    }

    /// <summary>Asks EasyPost whether a key works, turning its errors into messages for staff.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The account behind it.</returns>
    private async Task<EasyPostAccount> CheckKeyAsync(string key)
    {
        try
        {
            return await _easyPost.GetAccountAsync(key);
        }
        catch (EasyPostException ex) when (ex.IsAuthenticationError())
        {
            throw new BadRequestException("EasyPost didn't accept this API key. Check that you copied the whole key and that it hasn't been deleted in EasyPost.");
        }
        catch (EasyPostException ex) when (ex.StatusCode is null)
        {
            throw new BadRequestException(ex.Message);
        }
        catch (EasyPostException ex)
        {
            throw new BadRequestException($"EasyPost couldn't check the key: {ex.Message}");
        }
    }
}
