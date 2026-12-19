using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.WebUtilities;

using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class ShipmentService : IShipmentService
{
    private const int MaxPhotosPerShipment = 5;
    private const int MaxTrackingLength = 100;
    private const int MaxNoteLength = 1000;

    // Photo addresses stay valid this long, rounded to the hour so a page's photos keep one address (and cache) for a while.
    private static readonly TimeSpan PhotoUrlLifetime = TimeSpan.FromHours(6);

    private static readonly Dictionary<string, string> CarrierLabels = new()
    {
        ["USPS"] = "USPS",
        ["UPS"] = "UPS",
        ["FEDEX"] = "FedEx",
        ["DHL"] = "DHL",
        ["OTHER"] = "Other",
    };

    private readonly IShipmentRepository _repository;
    private readonly IDealerRepository _dealerRepository;
    private readonly IEmailSender _emailSender;
    private readonly IEmailBranding _emailBranding;
    private readonly EmailOptions _emailOptions;
    private readonly BusinessCalendar _calendar;
    private readonly byte[] _photoUrlKey;
    private readonly ILogger<ShipmentService> _logger;

    public ShipmentService(IShipmentRepository repository, IDealerRepository dealerRepository, IEmailSender emailSender, IEmailBranding emailBranding, EmailOptions emailOptions, BusinessCalendar calendar, JwtOptions jwtOptions, ILogger<ShipmentService> logger)
    {
        _repository = repository;
        _dealerRepository = dealerRepository;
        _emailSender = emailSender;
        _emailBranding = emailBranding;
        _emailOptions = emailOptions;
        _calendar = calendar;
        // Its own key, derived so a photo signature can never pass for anything else.
        _photoUrlKey = HMACSHA256.HashData(Encoding.UTF8.GetBytes(jwtOptions.Secret), Encoding.UTF8.GetBytes("gekkosuite:shipment-photo-url"));
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<List<StaffDealerOrderDto>> GetDealerOrdersAsync(Guid organizationId, string? filter)
    {
        string normalized = filter is "to_ship" or "shipped" ? filter : "all";
        IEnumerable<StaffDealerOrderEntity> orders = await _repository.GetDealerOrdersAsync(organizationId, normalized);
        return orders.Select(StaffDealerOrderDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<ShippingSummaryDto> GetSummaryAsync(Guid organizationId)
    {
        return new ShippingSummaryDto { ToShip = await _repository.CountToShipAsync(organizationId) };
    }

    /// <inheritdoc />
    public async Task<StaffDealerOrderDto?> GetDealerOrderAsync(Guid organizationId, Guid orderId)
    {
        StaffDealerOrderEntity? order = await _repository.GetDealerOrderAsync(organizationId, orderId);
        if (order is null)
        {
            return null;
        }

        DealerOrderEntity? withLines = await _dealerRepository.GetOrderAsync(organizationId, order.CustomerId, orderId);
        StaffDealerOrderDto dto = StaffDealerOrderDto.FromEntity(order);
        dto.Lines = withLines?.Lines.Select(OrderProductDto.FromEntity).ToList() ?? [];
        dto.Shipments = (await _repository.GetShipmentsAsync(organizationId, orderId)).Select(shipment => ToDto(organizationId, shipment, includeStaffFields: true)).ToList();
        return dto;
    }

    /// <inheritdoc />
    public async Task<ShipmentDto?> CreateShipmentAsync(Guid organizationId, Guid userId, Guid orderId, SaveShipmentRequest request)
    {
        StaffDealerOrderEntity? order = await _repository.GetDealerOrderAsync(organizationId, orderId);
        if (order is null)
        {
            return null;
        }

        if (!StaffDealerOrderDto.IsShippable(order))
        {
            throw new BadRequestException(order.Status == "VOIDED" ? "This order was cancelled, so it can't be shipped." : "This order isn't confirmed yet (it's awaiting approval or payment), so it can't be shipped.");
        }

        ShipmentEntity shipment = Validate(request);
        return await RecordAsync(organizationId, userId, order, shipment, request.NotifyDealer);
    }

    /// <inheritdoc />
    public async Task<ShipmentDto> RecordLabelShipmentAsync(Guid organizationId, Guid userId, Guid orderId, ShipmentEntity shipment, bool notifyDealer)
    {
        StaffDealerOrderEntity order = await _repository.GetDealerOrderAsync(organizationId, orderId) ?? throw new InvalidOperationException($"Dealer order {orderId} disappeared while its label was bought.");
        shipment.ShippedOn = _calendar.Today();
        return await RecordAsync(organizationId, userId, order, shipment, notifyDealer) ?? throw new InvalidOperationException("The label's shipment wasn't saved.");
    }

    /// <summary>Saves a shipment on an order and emails the dealer if asked.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">Who recorded it.</param>
    /// <param name="order">The order.</param>
    /// <param name="shipment">The shipment; its id is assigned here.</param>
    /// <param name="notifyDealer">Email the dealer.</param>
    /// <returns>The saved shipment.</returns>
    private async Task<ShipmentDto?> RecordAsync(Guid organizationId, Guid userId, StaffDealerOrderEntity order, ShipmentEntity shipment, bool notifyDealer)
    {
        Guid orderId = order.OrderId;
        shipment.ShipmentId = Guid.NewGuid();
        shipment.OrderId = orderId;
        await _repository.CreateShipmentAsync(organizationId, shipment, userId);
        _logger.LogInformation("Shipment {ShipmentId} ({Carrier} {Tracking}, {Source}) recorded on dealer order {OrderId} by user {UserId}.", shipment.ShipmentId, shipment.Carrier, shipment.TrackingNumber, shipment.Source, orderId, userId);

        if (notifyDealer)
        {
            // Sent off the request: the shipment is recorded whether or not mail is slow or down.
            _ = Task.Run(() => EmailDealerAsync(organizationId, order, shipment));
        }

        ShipmentEntity? created = await _repository.GetShipmentAsync(organizationId, orderId, shipment.ShipmentId);
        return created is null ? null : ToDto(organizationId, created, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<ShipmentDto?> UpdateShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId, SaveShipmentRequest request)
    {
        ShipmentEntity shipment = Validate(request);
        shipment.ShipmentId = shipmentId;
        shipment.OrderId = orderId;
        if (!await _repository.UpdateShipmentAsync(organizationId, shipment))
        {
            return null;
        }

        ShipmentEntity? updated = await _repository.GetShipmentAsync(organizationId, orderId, shipmentId);
        return updated is null ? null : ToDto(organizationId, updated, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteShipmentAsync(Guid organizationId, Guid orderId, Guid shipmentId)
    {
        // A bought label is paid for: deleting it here would lose the way to get the postage back.
        ShipmentEntity? shipment = await _repository.GetShipmentAsync(organizationId, orderId, shipmentId);
        if (shipment?.Source == "EASYPOST")
        {
            throw new BadRequestException("This shipment is a label bought through EasyPost. Use Void label to cancel it and get the postage back.");
        }

        return await _repository.DeleteShipmentAsync(organizationId, orderId, shipmentId);
    }

    /// <inheritdoc />
    public async Task<ShipmentDto?> AddPhotoAsync(Guid organizationId, Guid orderId, Guid shipmentId, byte[] upload)
    {
        if (upload.Length == 0)
        {
            throw new BadRequestException("Choose a photo to upload.");
        }

        if (upload.Length > ShipmentPhotoProcessor.MaxUploadBytes)
        {
            throw new BadRequestException("That photo is too big. Upload one under 15 MB.");
        }

        if (await _repository.GetShipmentAsync(organizationId, orderId, shipmentId) is null)
        {
            return null;
        }

        (byte[] jpeg, int width, int height) = ShipmentPhotoProcessor.Process(upload);
        if (!await _repository.AddPhotoAsync(organizationId, shipmentId, jpeg, width, height, MaxPhotosPerShipment))
        {
            throw new BadRequestException($"A shipment can have at most {MaxPhotosPerShipment} photos. Remove one first.");
        }

        ShipmentEntity? shipment = await _repository.GetShipmentAsync(organizationId, orderId, shipmentId);
        return shipment is null ? null : ToDto(organizationId, shipment, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<ShipmentDto?> DeletePhotoAsync(Guid organizationId, Guid orderId, Guid shipmentId, Guid photoId)
    {
        if (await _repository.GetShipmentAsync(organizationId, orderId, shipmentId) is null || !await _repository.DeletePhotoAsync(organizationId, shipmentId, photoId))
        {
            return null;
        }

        ShipmentEntity? shipment = await _repository.GetShipmentAsync(organizationId, orderId, shipmentId);
        return shipment is null ? null : ToDto(organizationId, shipment, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<List<ShipmentDto>> GetShipmentsForDealerAsync(Guid organizationId, Guid orderId)
    {
        IEnumerable<ShipmentEntity> shipments = await _repository.GetShipmentsAsync(organizationId, orderId);
        return shipments.Select(shipment => ToDto(organizationId, shipment, includeStaffFields: false)).ToList();
    }

    /// <inheritdoc />
    public async Task<ShipmentPhotoFileEntity?> GetSignedPhotoAsync(Guid organizationId, Guid photoId, long expires, string? signature)
    {
        if (signature is null || DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expires)
        {
            return null;
        }

        byte[] expected = Sign(organizationId, photoId, expires);
        byte[] actual;
        try
        {
            actual = WebEncoders.Base64UrlDecode(signature);
        }
        catch (FormatException)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            return null;
        }

        return await _repository.GetPhotoAsync(organizationId, photoId);
    }

    /// <summary>How a carrier code is shown, e.g. FEDEX → "FedEx".</summary>
    /// <param name="carrier">USPS, UPS, FEDEX, DHL or OTHER.</param>
    /// <returns>The label.</returns>
    public static string CarrierLabel(string carrier)
    {
        return CarrierLabels.GetValueOrDefault(carrier, carrier);
    }

    /// <summary>The carrier's public tracking page for a number; null for OTHER or no number.</summary>
    /// <param name="carrier">USPS, UPS, FEDEX, DHL or OTHER.</param>
    /// <param name="trackingNumber">The number.</param>
    /// <returns>The URL, or null.</returns>
    public static string? TrackingUrl(string carrier, string? trackingNumber)
    {
        if (string.IsNullOrWhiteSpace(trackingNumber))
        {
            return null;
        }

        string number = Uri.EscapeDataString(trackingNumber.Replace(" ", string.Empty));
        return carrier switch
        {
            "USPS" => $"https://tools.usps.com/go/TrackConfirmAction?tLabels={number}",
            "UPS" => $"https://www.ups.com/track?tracknum={number}",
            "FEDEX" => $"https://www.fedex.com/fedextrack/?trknbr={number}",
            "DHL" => $"https://www.dhl.com/us-en/home/tracking/tracking-express.html?submit=1&tracking-id={number}",
            _ => null,
        };
    }

    /// <summary>Checks and tidies a shipment's details from staff.</summary>
    /// <param name="request">The details.</param>
    /// <returns>The shipment fields (ids not set).</returns>
    private ShipmentEntity Validate(SaveShipmentRequest request)
    {
        string carrier = (request.Carrier ?? string.Empty).Trim().ToUpperInvariant();
        if (!CarrierLabels.ContainsKey(carrier))
        {
            throw new BadRequestException("Choose the carrier: USPS, UPS, FedEx, DHL or Other.");
        }

        string? tracking = string.IsNullOrWhiteSpace(request.TrackingNumber) ? null : request.TrackingNumber.Trim();
        if (tracking is null && carrier != "OTHER")
        {
            throw new BadRequestException($"Enter the {CarrierLabels[carrier]} tracking number.");
        }

        if (tracking is not null && tracking.Length > MaxTrackingLength)
        {
            throw new BadRequestException($"The tracking number can be at most {MaxTrackingLength} characters.");
        }

        string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is not null && note.Length > MaxNoteLength)
        {
            throw new BadRequestException($"The note can be at most {MaxNoteLength} characters.");
        }

        DateOnly today = _calendar.Today();
        DateOnly shippedOn = request.ShippedOn ?? today;
        if (shippedOn > today.AddDays(1))
        {
            throw new BadRequestException("The ship date can't be in the future.");
        }

        return new ShipmentEntity { Carrier = carrier, TrackingNumber = tracking, ShippedOn = shippedOn, Note = note };
    }

    /// <summary>Maps a shipment, giving each photo a signed address.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="shipment">The shipment.</param>
    /// <param name="includeStaffFields">Include who recorded it.</param>
    /// <returns>The DTO.</returns>
    private ShipmentDto ToDto(Guid organizationId, ShipmentEntity shipment, bool includeStaffFields)
    {
        long expires = SignedExpiry();
        return new ShipmentDto
        {
            ShipmentId = shipment.ShipmentId,
            Carrier = shipment.Carrier,
            CarrierLabel = CarrierLabels.GetValueOrDefault(shipment.Carrier, shipment.Carrier),
            TrackingNumber = shipment.TrackingNumber,
            TrackingUrl = TrackingUrl(shipment.Carrier, shipment.TrackingNumber),
            ShippedOn = shipment.ShippedOn,
            Note = shipment.Note,
            Photos = shipment.Photos.Select(photo => new ShipmentPhotoDto
            {
                PhotoId = photo.PhotoId,
                Url = $"/shipment-photos/{organizationId:N}/{photo.PhotoId:N}?exp={expires}&sig={WebEncoders.Base64UrlEncode(Sign(organizationId, photo.PhotoId, expires))}",
                Width = photo.Width,
                Height = photo.Height,
            }).ToList(),
            CreatedByName = includeStaffFields ? shipment.CreatedByName : null,
            Source = includeStaffFields ? shipment.Source : null,
            LabelService = includeStaffFields ? shipment.LabelService : null,
            PostageAmount = includeStaffFields ? shipment.PostageAmount : null,
            LabelUrl = includeStaffFields ? shipment.LabelUrl : null,
            CreatedAt = shipment.CreatedAt,
        };
    }

    /// <summary>When photo addresses made now expire: PhotoUrlLifetime from the start of the current hour.</summary>
    /// <returns>Unix seconds.</returns>
    private static long SignedExpiry()
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return now - (now % 3600) + (long)PhotoUrlLifetime.TotalSeconds;
    }

    /// <summary>Signs a photo address: org, photo and expiry, so none can be changed.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="photoId">The photo.</param>
    /// <param name="expires">Expiry, unix seconds.</param>
    /// <returns>The signature.</returns>
    private byte[] Sign(Guid organizationId, Guid photoId, long expires)
    {
        return HMACSHA256.HashData(_photoUrlKey, Encoding.UTF8.GetBytes($"{organizationId:N}.{photoId:N}.{expires.ToString(CultureInfo.InvariantCulture)}"));
    }

    /// <summary>Emails the contact who placed the order that a shipment is on its way. Failures are only logged.</summary>
    /// <param name="organizationId">The org, for its logo.</param>
    /// <param name="order">The order.</param>
    /// <param name="shipment">The shipment.</param>
    /// <returns>A task.</returns>
    private async Task EmailDealerAsync(Guid organizationId, StaffDealerOrderEntity order, ShipmentEntity shipment)
    {
        try
        {
            string portalUrl = string.IsNullOrWhiteSpace(_emailOptions.DealerPortalUrl) ? string.Empty : $"{_emailOptions.DealerPortalUrl.TrimEnd('/')}/orders/{order.OrderId}";
            string shippedOn = shipment.ShippedOn.ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-US"));
            AccountEmails.Message email = OrderEmails.DealerOrderShipped(order.PlacedByName, order.OrganizationName, order.OrderNumber, CarrierLabels[shipment.Carrier], shipment.TrackingNumber, TrackingUrl(shipment.Carrier, shipment.TrackingNumber), shippedOn, shipment.Note, portalUrl, await _emailBranding.GetLogoAsync(organizationId));
            await _emailSender.SendAsync(order.PlacedByEmail, order.PlacedByName, email.Subject, email.Html, email.Text);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Couldn't email the dealer about shipment {ShipmentId} of order {OrderId}.", shipment.ShipmentId, order.OrderId);
        }
    }
}
