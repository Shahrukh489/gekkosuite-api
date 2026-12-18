using Stripe;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Every call GekkoSuite makes to Stripe, with the platform's key (docs/online-payments.md). Calls that act on a
/// client's money pass that client's connected account id, so the charge is made on their account (a direct
/// charge), never on the platform's.
/// </summary>
public interface IStripeGateway
{
    /// <summary>Stripe's page where an org's Stripe user approves the connection.</summary>
    /// <param name="state">Signed value Stripe returns unchanged, tying the answer to this org and user.</param>
    /// <returns>The URL.</returns>
    string BuildConnectUrl(string state);

    /// <summary>Exchanges the one-time code Stripe sent back for the connected account's id.</summary>
    /// <param name="code">The authorization code.</param>
    /// <returns>The account id (acct_...) and whether it's live mode.</returns>
    Task<StripeConnection> CompleteConnectAsync(string code);

    /// <summary>A connected account's current state.</summary>
    /// <param name="stripeAccountId">acct_...</param>
    /// <returns>Its name and flags.</returns>
    Task<StripeAccountStatus> GetAccountStatusAsync(string stripeAccountId);

    /// <summary>Revokes the platform's access to a connected account.</summary>
    /// <param name="stripeAccountId">acct_...</param>
    /// <returns>A task.</returns>
    Task DisconnectAsync(string stripeAccountId);

    /// <summary>Creates a Stripe-hosted checkout page on the connected account.</summary>
    /// <param name="stripeAccountId">The account the money goes to.</param>
    /// <param name="checkout">What to charge and where to return.</param>
    /// <returns>The session id and its URL.</returns>
    Task<StripeCheckoutSession> CreateCheckoutAsync(string stripeAccountId, StripeCheckoutRequest checkout);

    /// <summary>A checkout session as Stripe has it now (to check one whose webhook hasn't arrived).</summary>
    /// <param name="stripeAccountId">The account it was created on.</param>
    /// <param name="checkoutSessionId">cs_...</param>
    /// <returns>The session.</returns>
    Task<Stripe.Checkout.Session> GetCheckoutAsync(string stripeAccountId, string checkoutSessionId);

    /// <summary>Closes an unpaid checkout page so it can no longer be paid.</summary>
    /// <param name="stripeAccountId">The account it was created on.</param>
    /// <param name="checkoutSessionId">cs_...</param>
    /// <returns>A task.</returns>
    /// <exception cref="StripeException">It can't be closed, e.g. because it was just paid.</exception>
    Task ExpireCheckoutAsync(string stripeAccountId, string checkoutSessionId);

    /// <summary>Checks a webhook's signature and parses it.</summary>
    /// <param name="payload">The raw request body.</param>
    /// <param name="signatureHeader">The Stripe-Signature header.</param>
    /// <returns>The event.</returns>
    /// <exception cref="StripeException">The signature doesn't match (or is too old).</exception>
    Event ParseWebhook(string payload, string signatureHeader);
}

/// <summary>A newly connected account.</summary>
public class StripeConnection
{
    /// <summary>acct_...</summary>
    public string StripeAccountId { get; set; } = string.Empty;

    /// <summary>Live mode.</summary>
    public bool Livemode { get; set; }
}

/// <summary>A connected account's name and capabilities.</summary>
public class StripeAccountStatus
{
    /// <summary>Business name, if Stripe has one.</summary>
    public string? BusinessName { get; set; }

    /// <summary>Can take payments.</summary>
    public bool ChargesEnabled { get; set; }

    /// <summary>Gets paid out.</summary>
    public bool PayoutsEnabled { get; set; }

    /// <summary>Onboarding finished.</summary>
    public bool DetailsSubmitted { get; set; }
}

/// <summary>A checkout to create.</summary>
public class StripeCheckoutRequest
{
    /// <summary>Our checkout id: idempotency key, client reference and metadata.</summary>
    public Guid OnlinePaymentId { get; set; }

    /// <summary>The org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The dealer.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>Amount in dollars.</summary>
    public decimal Amount { get; set; }

    /// <summary>The line the dealer sees, e.g. "Invoices 1068, 1069".</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Statement-friendly summary for the PaymentIntent.</summary>
    public string PaymentDescription { get; set; } = string.Empty;

    /// <summary>Pre-filled email for the receipt.</summary>
    public string? CustomerEmail { get; set; }

    /// <summary>Offer card.</summary>
    public bool AllowCard { get; set; }

    /// <summary>Offer US bank account (ACH).</summary>
    public bool AllowAch { get; set; }

    /// <summary>Where Stripe sends the dealer after paying.</summary>
    public string SuccessUrl { get; set; } = string.Empty;

    /// <summary>Where Stripe sends the dealer if they go back.</summary>
    public string CancelUrl { get; set; } = string.Empty;
}

/// <summary>A created checkout.</summary>
public class StripeCheckoutSession
{
    /// <summary>cs_...</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>The hosted page.</summary>
    public string Url { get; set; } = string.Empty;
}
