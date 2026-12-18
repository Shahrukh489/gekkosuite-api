namespace GekkoSuite.Api.Entities;

/// <summary>An org's connected Stripe account (organization_payment_account, 1_0_22).</summary>
public class PaymentAccountEntity
{
    /// <summary>The org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The connected Stripe account, acct_...</summary>
    public string StripeAccountId { get; set; } = string.Empty;

    /// <summary>The business name Stripe has for the account.</summary>
    public string? BusinessName { get; set; }

    /// <summary>Live or test mode.</summary>
    public bool Livemode { get; set; }

    /// <summary>Stripe lets the account take payments.</summary>
    public bool ChargesEnabled { get; set; }

    /// <summary>Stripe pays the account out.</summary>
    public bool PayoutsEnabled { get; set; }

    /// <summary>The account holder finished Stripe's onboarding.</summary>
    public bool DetailsSubmitted { get; set; }

    /// <summary>Dealers may pay by card.</summary>
    public bool AllowCard { get; set; }

    /// <summary>Dealers may pay by US bank account (ACH).</summary>
    public bool AllowAch { get; set; }

    /// <summary>When it was connected.</summary>
    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>Who connected it.</summary>
    public string? ConnectedByName { get; set; }
}

/// <summary>One dealer checkout (online_payment, 1_0_22).</summary>
public class OnlinePaymentEntity
{
    /// <summary>The checkout.</summary>
    public Guid OnlinePaymentId { get; set; }

    /// <summary>The org.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The dealer.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The contact who started it.</summary>
    public Guid PlacedByContactId { get; set; }

    /// <summary>The Stripe account it was charged on.</summary>
    public string StripeAccountId { get; set; } = string.Empty;

    /// <summary>Stripe Checkout Session id.</summary>
    public string? CheckoutSessionId { get; set; }

    /// <summary>Stripe PaymentIntent id, once known.</summary>
    public string? PaymentIntentId { get; set; }

    /// <summary>Amount charged.</summary>
    public decimal Amount { get; set; }

    /// <summary>The invoices it pays first (empty when it pays for a held order).</summary>
    public Guid[] InvoiceIds { get; set; } = [];

    /// <summary>The pay-first order it pays for, if any.</summary>
    public Guid? OrderId { get; set; }

    /// <summary>Stripe's page, while it's open.</summary>
    public string? CheckoutUrl { get; set; }

    /// <summary>CREATED, PROCESSING, SUCCEEDED, FAILED or EXPIRED.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>CARD or ACH, once known.</summary>
    public string? Method { get; set; }

    /// <summary>The ledger payment it became.</summary>
    public Guid? ArPaymentId { get; set; }

    /// <summary>Refunded so far in Stripe.</summary>
    public decimal RefundedAmount { get; set; }

    /// <summary>Stripe's dispute status, if a chargeback was opened.</summary>
    public string? DisputeStatus { get; set; }

    /// <summary>Why a bank payment failed.</summary>
    public string? FailureReason { get; set; }

    /// <summary>When the checkout was started.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>What recording a successful online payment did.</summary>
public enum OnlinePaymentRecording
{
    /// <summary>Already recorded (a redelivered webhook): nothing changed.</summary>
    AlreadyRecorded,

    /// <summary>Recorded against the dealer's invoices.</summary>
    Recorded,

    /// <summary>Recorded, and the pay-first order it paid for is now complete with its (paid) invoice.</summary>
    RecordedAndOrderCompleted,
}

/// <summary>An open invoice a dealer may pay online, with what's still owed on it.</summary>
public class PayableInvoiceEntity
{
    /// <summary>The invoice.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>Its number.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Still owed.</summary>
    public decimal Open { get; set; }
}
