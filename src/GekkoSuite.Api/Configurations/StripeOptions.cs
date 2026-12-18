namespace GekkoSuite.Api.Configurations;

/// <summary>
/// The GekkoSuite platform's own Stripe settings (docs/online-payments.md). These belong to the platform, never
/// to a client: each client org connects its own Stripe account through Connect, and GekkoSuite keeps only that
/// account's id. Online payments stay off until the secret key, Connect client id and webhook secret are all set.
/// </summary>
public class StripeOptions
{
    /// <summary>The platform's secret key (sk_test_... or sk_live_...). Env: STRIPE_SECRET_KEY.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>The platform's Connect client id (ca_...), from Stripe's Connect settings. Config: Stripe:ConnectClientId.</summary>
    public string ConnectClientId { get; set; } = string.Empty;

    /// <summary>Signing secret of the Connect webhook endpoint (whsec_...). Env: STRIPE_WEBHOOK_SECRET.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>
    /// Where Stripe sends a staff member back after they approve the connection: the staff app's payments
    /// settings page. Must also be listed as a redirect URI in Stripe's Connect settings. Defaults to
    /// Email:StaffAppUrl + "/organization/payments".
    /// </summary>
    public string ConnectRedirectUrl { get; set; } = string.Empty;

    /// <summary>Currency dealers pay in (ISO code, lower case).</summary>
    public string Currency { get; set; } = "usd";

    /// <summary>Whether every setting online payments need is present.</summary>
    /// <returns>True when Connect and checkout can be used.</returns>
    public bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(SecretKey) && !string.IsNullOrWhiteSpace(ConnectClientId) && !string.IsNullOrWhiteSpace(WebhookSecret) && !string.IsNullOrWhiteSpace(ConnectRedirectUrl);
    }

    /// <summary>Whether the platform key is a live-mode key (payments are real).</summary>
    /// <returns>True for sk_live_ / rk_live_ keys.</returns>
    public bool IsLiveMode()
    {
        return SecretKey.StartsWith("sk_live_", StringComparison.Ordinal) || SecretKey.StartsWith("rk_live_", StringComparison.Ordinal);
    }
}
