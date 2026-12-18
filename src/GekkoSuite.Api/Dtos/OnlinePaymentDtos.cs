using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>The org's online-payment setup, for the staff Payments settings page (docs/online-payments.md).</summary>
public class PaymentSettingsDto
{
    /// <summary>The GekkoSuite server has Stripe set up at all; when false nothing else can be done.</summary>
    public bool Available { get; set; }

    /// <summary>The platform is in test mode (no real money moves).</summary>
    public bool TestMode { get; set; }

    /// <summary>A Stripe account is connected.</summary>
    public bool Connected { get; set; }

    /// <summary>The connected account, acct_...</summary>
    public string? StripeAccountId { get; set; }

    /// <summary>Its business name in Stripe.</summary>
    public string? BusinessName { get; set; }

    /// <summary>Stripe lets it take payments.</summary>
    public bool ChargesEnabled { get; set; }

    /// <summary>Stripe pays it out.</summary>
    public bool PayoutsEnabled { get; set; }

    /// <summary>Onboarding with Stripe is finished.</summary>
    public bool DetailsSubmitted { get; set; }

    /// <summary>Dealers may pay by card.</summary>
    public bool AllowCard { get; set; }

    /// <summary>Dealers may pay by bank (ACH).</summary>
    public bool AllowAch { get; set; }

    /// <summary>When it was connected.</summary>
    public DateTimeOffset? ConnectedAt { get; set; }

    /// <summary>Who connected it.</summary>
    public string? ConnectedByName { get; set; }

    /// <summary>Map from the stored connection (or none).</summary>
    /// <param name="account">The connection, or null.</param>
    /// <param name="available">Whether the server has Stripe configured.</param>
    /// <param name="testMode">Whether the platform key is a test key.</param>
    /// <returns>The DTO.</returns>
    public static PaymentSettingsDto From(PaymentAccountEntity? account, bool available, bool testMode)
    {
        if (account is null)
        {
            return new PaymentSettingsDto { Available = available, TestMode = testMode, AllowCard = true, AllowAch = true };
        }

        return new PaymentSettingsDto
        {
            Available = available,
            TestMode = testMode,
            Connected = true,
            StripeAccountId = account.StripeAccountId,
            BusinessName = account.BusinessName,
            ChargesEnabled = account.ChargesEnabled,
            PayoutsEnabled = account.PayoutsEnabled,
            DetailsSubmitted = account.DetailsSubmitted,
            AllowCard = account.AllowCard,
            AllowAch = account.AllowAch,
            ConnectedAt = account.ConnectedAt,
            ConnectedByName = account.ConnectedByName,
        };
    }
}

/// <summary>POST organization/payments/stripe/connect: where to send the browser.</summary>
public class StripeConnectLinkDto
{
    /// <summary>Stripe's page for approving the connection.</summary>
    public string Url { get; set; } = string.Empty;
}

/// <summary>POST organization/payments/stripe/connect/complete: what Stripe sent back to the settings page.</summary>
public class CompleteStripeConnectRequest
{
    /// <summary>The one-time authorization code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>The state GekkoSuite put in the link, returned unchanged.</summary>
    public string State { get; set; } = string.Empty;
}

/// <summary>PUT organization/payments/stripe/settings.</summary>
public class UpdatePaymentSettingsRequest
{
    /// <summary>Dealers may pay by card.</summary>
    public bool AllowCard { get; set; }

    /// <summary>Dealers may pay by bank (ACH).</summary>
    public bool AllowAch { get; set; }
}

/// <summary>GET dealer/payments/options: whether and how the dealer can pay online.</summary>
public class DealerPaymentOptionsDto
{
    /// <summary>Online payment is on for this supplier.</summary>
    public bool Enabled { get; set; }

    /// <summary>Card is offered.</summary>
    public bool Card { get; set; }

    /// <summary>Bank (ACH) is offered.</summary>
    public bool Ach { get; set; }

    /// <summary>Invoices with a bank payment still clearing: not payable again until it settles or fails.</summary>
    public List<Guid> ProcessingInvoiceIds { get; set; } = [];

    /// <summary>The dealer has no net terms, so it pays by card when ordering instead of being billed on account.</summary>
    public bool PayAtCheckout { get; set; }

    /// <summary>The dealer can place an order now (false for a pay-first dealer when card payment isn't available).</summary>
    public bool CanOrder { get; set; }

    /// <summary>Why the dealer can't order, to show instead of the order button.</summary>
    public string? OrderingMessage { get; set; }
}

/// <summary>POST dealer/payments/checkout: which invoices to pay. Empty = every open invoice.</summary>
public class CreateDealerCheckoutRequest
{
    /// <summary>The invoices to pay in full.</summary>
    public List<Guid> InvoiceIds { get; set; } = [];
}

/// <summary>A started checkout: send the dealer to Stripe's page.</summary>
public class DealerCheckoutDto
{
    /// <summary>The checkout, to look up its result on return.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>Stripe's hosted payment page.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Amount to be paid.</summary>
    public decimal Amount { get; set; }
}

/// <summary>GET dealer/payments/{id}: how a checkout ended, for the portal's return page.</summary>
public class DealerOnlinePaymentDto
{
    /// <summary>The checkout.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>CREATED, PROCESSING, SUCCEEDED, FAILED or EXPIRED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>CARD or ACH, once known.</summary>
    public string? Method { get; set; }

    /// <summary>Amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Map from the entity.</summary>
    /// <param name="entity">The checkout.</param>
    /// <returns>The DTO.</returns>
    public static DealerOnlinePaymentDto FromEntity(OnlinePaymentEntity entity)
    {
        return new DealerOnlinePaymentDto { PaymentId = entity.OnlinePaymentId, Status = entity.Status, Method = entity.Method, Amount = entity.Amount };
    }
}
