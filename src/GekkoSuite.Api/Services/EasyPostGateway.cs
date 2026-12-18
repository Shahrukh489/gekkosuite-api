using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace GekkoSuite.Api.Services;

/// <summary>
/// EasyPost's REST API over plain HTTP (https://api.easypost.com/v2). The key is sent as the basic-auth user name,
/// per request, so one HttpClient serves every org. Keys are never logged.
/// </summary>
public class EasyPostGateway : IEasyPostGateway
{
    /// <summary>The named HttpClient (base address and timeout are set in Program.cs).</summary>
    public const string HttpClientName = "EasyPost";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EasyPostGateway> _logger;

    public EasyPostGateway(IHttpClientFactory httpClientFactory, ILogger<EasyPostGateway> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<EasyPostAccount> GetAccountAsync(string apiKey)
    {
        try
        {
            using JsonDocument user = await SendAsync(apiKey, HttpMethod.Get, "users");
            JsonElement root = user.RootElement;
            return new EasyPostAccount
            {
                Id = ReadString(root, "id"),
                Name = ReadString(root, "name"),
                Email = ReadString(root, "email"),
            };
        }
        catch (EasyPostException ex) when (!ex.IsAuthenticationError() && ex.StatusCode is not null)
        {
            // The user endpoint isn't open to every key; any authenticated list call still proves the key works.
            _logger.LogInformation("EasyPost /users answered {StatusCode}; checking the key with /addresses instead.", ex.StatusCode);
            using JsonDocument _ = await SendAsync(apiKey, HttpMethod.Get, "addresses?page_size=1");
            return new EasyPostAccount();
        }
    }

    /// <inheritdoc />
    public async Task<EasyPostShipment> CreateShipmentAsync(string apiKey, EasyPostShipmentRequest request)
    {
        var parcel = new Dictionary<string, object> { ["weight"] = request.WeightOz };
        if (request.Length is not null && request.Width is not null && request.Height is not null)
        {
            parcel["length"] = request.Length.Value;
            parcel["width"] = request.Width.Value;
            parcel["height"] = request.Height.Value;
        }

        var body = new
        {
            shipment = new
            {
                to_address = ToJson(request.To),
                from_address = ToJson(request.From),
                parcel,
                reference = request.Reference,
                // A 4x6 PDF prints on any printer, including label printers set to 4x6.
                options = new { label_format = "PDF", label_size = "4x6" },
            },
        };
        using JsonDocument doc = await SendAsync(apiKey, HttpMethod.Post, "shipments", body);
        return ReadShipment(doc.RootElement);
    }

    /// <inheritdoc />
    public async Task<EasyPostShipment> GetShipmentAsync(string apiKey, string shipmentId)
    {
        using JsonDocument doc = await SendAsync(apiKey, HttpMethod.Get, $"shipments/{Uri.EscapeDataString(shipmentId)}");
        return ReadShipment(doc.RootElement);
    }

    /// <inheritdoc />
    public async Task<EasyPostShipment> BuyAsync(string apiKey, string shipmentId, string rateId)
    {
        using JsonDocument doc = await SendAsync(apiKey, HttpMethod.Post, $"shipments/{Uri.EscapeDataString(shipmentId)}/buy", new { rate = new { id = rateId } });
        return ReadShipment(doc.RootElement);
    }

    /// <inheritdoc />
    public async Task<EasyPostShipment> RefundAsync(string apiKey, string shipmentId)
    {
        using JsonDocument doc = await SendAsync(apiKey, HttpMethod.Post, $"shipments/{Uri.EscapeDataString(shipmentId)}/refund");
        return ReadShipment(doc.RootElement);
    }

    /// <summary>An address in EasyPost's field names.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The JSON object.</returns>
    private static object ToJson(EasyPostAddress address)
    {
        return new { name = address.Name, company = address.Company, street1 = address.Street1, street2 = address.Street2, city = address.City, state = address.State, zip = address.Zip, country = address.Country, phone = address.Phone };
    }

    /// <summary>Reads the parts of a shipment GekkoSuite uses.</summary>
    /// <param name="root">The shipment object.</param>
    /// <returns>The shipment.</returns>
    private static EasyPostShipment ReadShipment(JsonElement root)
    {
        var shipment = new EasyPostShipment
        {
            Id = ReadString(root, "id") ?? string.Empty,
            Reference = ReadString(root, "reference"),
            Mode = ReadString(root, "mode"),
            TrackingCode = ReadString(root, "tracking_code"),
            RefundStatus = ReadString(root, "refund_status"),
        };

        if (root.TryGetProperty("rates", out JsonElement rates) && rates.ValueKind == JsonValueKind.Array)
        {
            shipment.Rates = rates.EnumerateArray().Select(ReadRate).ToList();
        }

        if (root.TryGetProperty("selected_rate", out JsonElement selected) && selected.ValueKind == JsonValueKind.Object)
        {
            shipment.SelectedRate = ReadRate(selected);
        }

        if (root.TryGetProperty("postage_label", out JsonElement label) && label.ValueKind == JsonValueKind.Object)
        {
            shipment.LabelUrl = ReadString(label, "label_pdf_url") ?? ReadString(label, "label_url");
        }

        if (root.TryGetProperty("messages", out JsonElement messages) && messages.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement message in messages.EnumerateArray())
            {
                string? text = ReadString(message, "message");
                if (text is not null)
                {
                    string? carrier = ReadString(message, "carrier");
                    shipment.Messages.Add(carrier is null ? text : $"{carrier}: {text}");
                }
            }
        }

        return shipment;
    }

    /// <summary>Reads a rate object.</summary>
    /// <param name="rate">The rate.</param>
    /// <returns>The rate.</returns>
    private static EasyPostRate ReadRate(JsonElement rate)
    {
        int? days = null;
        foreach (string name in new[] { "delivery_days", "est_delivery_days" })
        {
            if (days is null && rate.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number)
            {
                days = value.GetInt32();
            }
        }

        decimal.TryParse(ReadString(rate, "rate"), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount);
        return new EasyPostRate
        {
            Id = ReadString(rate, "id") ?? string.Empty,
            Carrier = ReadString(rate, "carrier") ?? string.Empty,
            Service = ReadString(rate, "service") ?? string.Empty,
            Amount = amount,
            Currency = ReadString(rate, "currency") ?? "USD",
            DeliveryDays = days,
            DeliveryDate = ReadString(rate, "delivery_date"),
        };
    }

    /// <summary>Sends one request with the org's key and parses the JSON answer, turning errors into EasyPostException.</summary>
    /// <param name="apiKey">The org's key.</param>
    /// <param name="method">GET, POST...</param>
    /// <param name="path">Relative to /v2/.</param>
    /// <param name="body">A JSON body, or null.</param>
    /// <returns>The parsed response.</returns>
    private async Task<JsonDocument> SendAsync(string apiKey, HttpMethod method, string path, object? body = null)
    {
        HttpClient client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:")));
        if (body is not null)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        }

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new EasyPostException("EasyPost couldn't be reached. Try again in a minute.", null, null, ex);
        }

        using (response)
        {
            string text = await response.Content.ReadAsStringAsync();
            if (response.IsSuccessStatusCode)
            {
                return JsonDocument.Parse(text);
            }

            (string? code, string? message) = ReadError(text);
            _logger.LogWarning("EasyPost {Method} {Path} failed: {StatusCode} {ErrorCode}.", method, path.Split('?')[0], (int)response.StatusCode, code);
            string fallback = response.StatusCode == HttpStatusCode.Unauthorized ? "EasyPost didn't accept this API key." : "EasyPost returned an error.";
            throw new EasyPostException(message ?? fallback, (int)response.StatusCode, code);
        }
    }

    /// <summary>Reads EasyPost's error body: {"error": {"code": "...", "message": "..."}}.</summary>
    /// <param name="text">The response body.</param>
    /// <returns>Code and message, either may be null.</returns>
    private static (string? Code, string? Message) ReadError(string text)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("error", out JsonElement error) && error.ValueKind == JsonValueKind.Object)
            {
                return (ReadString(error, "code"), ReadString(error, "message"));
            }
        }
        catch (JsonException)
        {
        }

        return (null, null);
    }

    /// <summary>A string property, or null when it's missing or not a string.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value.</returns>
    private static string? ReadString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }
}
