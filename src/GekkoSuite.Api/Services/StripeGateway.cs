using Stripe;
using Stripe.Checkout;

using GekkoSuite.Api.Configurations;

namespace GekkoSuite.Api.Services;

public class StripeGateway : IStripeGateway
{
    // Stripe's minimum lifetime for a Checkout Session; an abandoned one then expires and we hear about it.
    private static readonly TimeSpan CheckoutLifetime = TimeSpan.FromMinutes(31);

    private readonly StripeOptions _options;
    private readonly StripeClient _client;

    public StripeGateway(StripeOptions options)
    {
        _options = options;
        // A placeholder key keeps construction working when Stripe isn't configured; the service refuses every call first.
        _client = new StripeClient(apiKey: string.IsNullOrWhiteSpace(options.SecretKey) ? "sk_test_unconfigured" : options.SecretKey, clientId: options.ConnectClientId);
    }

    /// <inheritdoc />
    public string BuildConnectUrl(string state)
    {
        var query = new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = _options.ConnectClientId,
            ["scope"] = "read_write",
            ["redirect_uri"] = _options.ConnectRedirectUrl,
            ["state"] = state,
        };

        string queryString = string.Join("&", query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        return $"https://connect.stripe.com/oauth/authorize?{queryString}";
    }

    /// <inheritdoc />
    public async Task<StripeConnection> CompleteConnectAsync(string code)
    {
        var service = new OAuthTokenService(_client);
        OAuthToken token = await service.CreateAsync(new OAuthTokenCreateOptions { GrantType = "authorization_code", Code = code });

        // The returned access token is never stored: the platform key plus the account id is all a direct charge needs.
        return new StripeConnection { StripeAccountId = token.StripeUserId, Livemode = token.Livemode };
    }

    /// <inheritdoc />
    public async Task<StripeAccountStatus> GetAccountStatusAsync(string stripeAccountId)
    {
        var service = new AccountService(_client);
        Account account = await service.GetAsync(stripeAccountId);
        return ToStatus(account);
    }

    /// <inheritdoc />
    public async Task DisconnectAsync(string stripeAccountId)
    {
        var service = new OAuthTokenService(_client);
        await service.DeauthorizeAsync(new OAuthDeauthorizeOptions { ClientId = _options.ConnectClientId, StripeUserId = stripeAccountId });
    }

    /// <inheritdoc />
    public async Task<StripeCheckoutSession> CreateCheckoutAsync(string stripeAccountId, StripeCheckoutRequest checkout)
    {
        var metadata = new Dictionary<string, string>
        {
            ["gekko_online_payment_id"] = checkout.OnlinePaymentId.ToString(),
            ["gekko_organization_id"] = checkout.OrganizationId.ToString(),
            ["gekko_customer_id"] = checkout.CustomerId.ToString(),
        };

        var methods = new List<string>();
        if (checkout.AllowCard)
        {
            methods.Add("card");
        }

        if (checkout.AllowAch)
        {
            methods.Add("us_bank_account");
        }

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            ClientReferenceId = checkout.OnlinePaymentId.ToString(),
            CustomerEmail = checkout.CustomerEmail,
            // A filter on what the client has turned on in their own Stripe Dashboard, not a list that forces methods on.
            AllowedPaymentMethodTypes = methods,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = _options.Currency,
                        UnitAmount = ToCents(checkout.Amount),
                        ProductData = new SessionLineItemPriceDataProductDataOptions { Name = checkout.Description },
                    },
                },
            ],
            PaymentIntentData = new SessionPaymentIntentDataOptions { Description = checkout.PaymentDescription, Metadata = metadata },
            Metadata = metadata,
            SuccessUrl = checkout.SuccessUrl,
            CancelUrl = checkout.CancelUrl,
            ExpiresAt = DateTime.UtcNow.Add(CheckoutLifetime),
        };

        // StripeAccount makes it a direct charge on the client's account; the idempotency key stops a retried request making two.
        var requestOptions = new RequestOptions { StripeAccount = stripeAccountId, IdempotencyKey = $"checkout-{checkout.OnlinePaymentId}" };
        var service = new SessionService(_client);
        Session session = await service.CreateAsync(options, requestOptions);

        return new StripeCheckoutSession { SessionId = session.Id, Url = session.Url };
    }

    /// <inheritdoc />
    public async Task<Session> GetCheckoutAsync(string stripeAccountId, string checkoutSessionId)
    {
        var service = new SessionService(_client);
        return await service.GetAsync(checkoutSessionId, null, new RequestOptions { StripeAccount = stripeAccountId });
    }

    /// <inheritdoc />
    public async Task ExpireCheckoutAsync(string stripeAccountId, string checkoutSessionId)
    {
        var service = new SessionService(_client);
        await service.ExpireAsync(checkoutSessionId, null, new RequestOptions { StripeAccount = stripeAccountId });
    }

    /// <inheritdoc />
    public Event ParseWebhook(string payload, string signatureHeader)
    {
        // Accept events from any API version: the fields read here are stable across versions.
        return EventUtility.ConstructEvent(payload, signatureHeader, _options.WebhookSecret, throwOnApiVersionMismatch: false);
    }

    /// <summary>Converts dollars to Stripe's smallest unit (cents).</summary>
    /// <param name="amount">Dollars, at most 2 decimals.</param>
    /// <returns>Cents.</returns>
    public static long ToCents(decimal amount)
    {
        return (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
    }

    /// <summary>Converts Stripe's cents to dollars.</summary>
    /// <param name="cents">Cents.</param>
    /// <returns>Dollars.</returns>
    public static decimal FromCents(long cents)
    {
        return cents / 100m;
    }

    /// <summary>Reads the name and flags off a Stripe account.</summary>
    /// <param name="account">The account.</param>
    /// <returns>Its status.</returns>
    public static StripeAccountStatus ToStatus(Account account)
    {
        string? name = account.BusinessProfile?.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = account.Settings?.Dashboard?.DisplayName;
        }

        return new StripeAccountStatus { BusinessName = string.IsNullOrWhiteSpace(name) ? null : name, ChargesEnabled = account.ChargesEnabled, PayoutsEnabled = account.PayoutsEnabled, DetailsSubmitted = account.DetailsSubmitted };
    }
}
