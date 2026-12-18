namespace GekkoSuite.Api.Services;

/// <summary>
/// Every call GekkoSuite makes to EasyPost (docs/easypost.md). Each call takes the client org's own API key, so
/// labels are bought on, and paid from, the client's EasyPost account, never GekkoSuite's.
/// </summary>
public interface IEasyPostGateway
{
    /// <summary>Checks an API key and reads the EasyPost account it belongs to.</summary>
    /// <param name="apiKey">The client's key.</param>
    /// <returns>The account (name and email may be null when EasyPost doesn't return them for this key).</returns>
    /// <exception cref="EasyPostException">EasyPost refused the key or couldn't be reached.</exception>
    Task<EasyPostAccount> GetAccountAsync(string apiKey);

    /// <summary>Creates a shipment (addresses + parcel) on the org's account; EasyPost answers with every carrier's rates. Nothing is charged.</summary>
    /// <param name="apiKey">The org's key.</param>
    /// <param name="request">From, to, parcel and our reference.</param>
    /// <returns>The shipment with its rates and any carrier messages.</returns>
    Task<EasyPostShipment> CreateShipmentAsync(string apiKey, EasyPostShipmentRequest request);

    /// <summary>A shipment as EasyPost has it now.</summary>
    /// <param name="apiKey">The org's key.</param>
    /// <param name="shipmentId">shp_...</param>
    /// <returns>The shipment.</returns>
    Task<EasyPostShipment> GetShipmentAsync(string apiKey, string shipmentId);

    /// <summary>Buys one of a shipment's rates: the postage is charged to the org's EasyPost account and the label made.</summary>
    /// <param name="apiKey">The org's key.</param>
    /// <param name="shipmentId">shp_...</param>
    /// <param name="rateId">rate_...</param>
    /// <returns>The shipment with its tracking code and label.</returns>
    Task<EasyPostShipment> BuyAsync(string apiKey, string shipmentId, string rateId);

    /// <summary>Asks for an unused label's postage back (the carrier confirms later).</summary>
    /// <param name="apiKey">The org's key.</param>
    /// <param name="shipmentId">shp_...</param>
    /// <returns>The shipment with its refund status.</returns>
    Task<EasyPostShipment> RefundAsync(string apiKey, string shipmentId);
}

/// <summary>An address as EasyPost takes it.</summary>
public class EasyPostAddress
{
    /// <summary>Person.</summary>
    public string? Name { get; set; }

    /// <summary>Company.</summary>
    public string? Company { get; set; }

    /// <summary>Street.</summary>
    public string Street1 { get; set; } = string.Empty;

    /// <summary>Suite, unit...</summary>
    public string? Street2 { get; set; }

    /// <summary>City.</summary>
    public string City { get; set; } = string.Empty;

    /// <summary>State.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>ZIP.</summary>
    public string Zip { get; set; } = string.Empty;

    /// <summary>Country code.</summary>
    public string Country { get; set; } = "US";

    /// <summary>Phone.</summary>
    public string? Phone { get; set; }
}

/// <summary>A shipment to rate.</summary>
public class EasyPostShipmentRequest
{
    /// <summary>Ship from (the store).</summary>
    public EasyPostAddress From { get; set; } = new();

    /// <summary>Ship to (the order's ship-to).</summary>
    public EasyPostAddress To { get; set; } = new();

    /// <summary>Weight in ounces.</summary>
    public decimal WeightOz { get; set; }

    /// <summary>Length in inches, or null.</summary>
    public decimal? Length { get; set; }

    /// <summary>Width in inches, or null.</summary>
    public decimal? Width { get; set; }

    /// <summary>Height in inches, or null.</summary>
    public decimal? Height { get; set; }

    /// <summary>Our reference (the order id), checked again before buying.</summary>
    public string Reference { get; set; } = string.Empty;
}

/// <summary>A shipment as EasyPost returns it (only the parts GekkoSuite uses).</summary>
public class EasyPostShipment
{
    /// <summary>shp_...</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Our reference.</summary>
    public string? Reference { get; set; }

    /// <summary>Test or production.</summary>
    public string? Mode { get; set; }

    /// <summary>Rates, when not bought yet.</summary>
    public List<EasyPostRate> Rates { get; set; } = [];

    /// <summary>Carrier messages, e.g. why a carrier gave no rate.</summary>
    public List<string> Messages { get; set; } = [];

    /// <summary>The bought rate.</summary>
    public EasyPostRate? SelectedRate { get; set; }

    /// <summary>The tracking number, once bought.</summary>
    public string? TrackingCode { get; set; }

    /// <summary>The label file (PDF when asked for), once bought.</summary>
    public string? LabelUrl { get; set; }

    /// <summary>submitted, refunded, rejected or null.</summary>
    public string? RefundStatus { get; set; }
}

/// <summary>One carrier service's price.</summary>
public class EasyPostRate
{
    /// <summary>rate_...</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>EasyPost's carrier name, e.g. USPS, UPSDAP, FedEx.</summary>
    public string Carrier { get; set; } = string.Empty;

    /// <summary>e.g. GroundAdvantage, Priority.</summary>
    public string Service { get; set; } = string.Empty;

    /// <summary>Price.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Business days in transit, if known.</summary>
    public int? DeliveryDays { get; set; }

    /// <summary>Estimated delivery date, if known.</summary>
    public string? DeliveryDate { get; set; }
}

/// <summary>The EasyPost account behind a key.</summary>
public class EasyPostAccount
{
    /// <summary>user_...</summary>
    public string? Id { get; set; }

    /// <summary>The account's name.</summary>
    public string? Name { get; set; }

    /// <summary>The account's email.</summary>
    public string? Email { get; set; }
}

/// <summary>An EasyPost call that failed.</summary>
public class EasyPostException : Exception
{
    /// <summary>The HTTP status EasyPost answered with; null when it couldn't be reached.</summary>
    public int? StatusCode { get; }

    /// <summary>EasyPost's error code, e.g. APIKEY.INVALID.</summary>
    public string? ErrorCode { get; }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">EasyPost's message, or ours.</param>
    /// <param name="statusCode">The HTTP status.</param>
    /// <param name="errorCode">EasyPost's error code.</param>
    /// <param name="inner">The underlying exception.</param>
    public EasyPostException(string message, int? statusCode, string? errorCode, Exception? inner = null) : base(message, inner)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }

    /// <summary>Whether EasyPost rejected the key itself.</summary>
    /// <returns>True for 401, or 403 with an API-key error.</returns>
    public bool IsAuthenticationError()
    {
        return StatusCode == 401 || (StatusCode == 403 && ErrorCode is not null && ErrorCode.StartsWith("APIKEY", StringComparison.OrdinalIgnoreCase));
    }
}
