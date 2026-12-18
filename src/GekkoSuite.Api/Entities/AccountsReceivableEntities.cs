namespace GekkoSuite.Api.Entities;

/// <summary>An invoice (ar_invoice) with what live payments have paid against it.</summary>
public class ArInvoiceEntity
{
    /// <summary>The invoice.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>The order it bills.</summary>
    public Guid OrderId { get; set; }

    /// <summary>The invoice (order) number.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Invoice date.</summary>
    public DateOnly InvoiceDate { get; set; }

    /// <summary>Due date.</summary>
    public DateOnly DueDate { get; set; }

    /// <summary>Amount billed.</summary>
    public decimal Total { get; set; }

    /// <summary>Sum of allocations from payments that aren't voided.</summary>
    public decimal Paid { get; set; }

    /// <summary>True when the order was voided: the invoice no longer counts.</summary>
    public bool IsVoid { get; set; }
}

/// <summary>A recorded payment (ar_payment) with what it has been applied to.</summary>
public class ArPaymentEntity
{
    /// <summary>The payment.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>CHECK, ACH, WIRE, CASH, CARD or OTHER.</summary>
    public string Method { get; set; } = string.Empty;

    /// <summary>Amount received.</summary>
    public decimal Amount { get; set; }

    /// <summary>The day it was received.</summary>
    public DateOnly ReceivedOn { get; set; }

    /// <summary>Check number, ACH trace, etc.</summary>
    public string? Reference { get; set; }

    /// <summary>Staff notes.</summary>
    public string? Notes { get; set; }

    /// <summary>Who recorded it.</summary>
    public string? RecordedByName { get; set; }

    /// <summary>When it was recorded.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When it was voided; null while it counts.</summary>
    public DateTimeOffset? VoidedAt { get; set; }

    /// <summary>Why it was voided.</summary>
    public string? VoidReason { get; set; }

    /// <summary>Its allocations to invoices that still count (folded from json_agg).</summary>
    public List<ArAllocationEntity> Allocations { get; set; } = [];
}

/// <summary>Part of a payment applied to one invoice.</summary>
public class ArAllocationEntity
{
    /// <summary>The invoice.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>Its number.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Amount applied.</summary>
    public decimal Amount { get; set; }
}

/// <summary>A dealer's terms and limit, as accounts need them.</summary>
public class ArCustomerTermsEntity
{
    /// <summary>Billing terms code; null = due on receipt.</summary>
    public string? BillingTerms { get; set; }

    /// <summary>Credit limit; null = none set.</summary>
    public decimal? CreditLimit { get; set; }

    /// <summary>The dealer must give a purchase-order number on every portal order.</summary>
    public bool PurchaseOrderRequired { get; set; }
}

/// <summary>A dealer order waiting for staff approval (over the credit limit, 1_0_19.sql).</summary>
public class PendingDealerOrderEntity
{
    /// <summary>The order.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Its number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>The dealer.</summary>
    public Guid CustomerId { get; set; }

    /// <summary>The dealer's name.</summary>
    public string DealerName { get; set; } = string.Empty;

    /// <summary>The store it was ordered from.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>Who placed it.</summary>
    public string PlacedByName { get; set; } = string.Empty;

    /// <summary>Their email (for the decision email).</summary>
    public string PlacedByEmail { get; set; } = string.Empty;

    /// <summary>The supplier's name (for the decision email).</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>Order total.</summary>
    public decimal Total { get; set; }

    /// <summary>Items in it.</summary>
    public int ItemCount { get; set; }

    /// <summary>When it was placed.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Why it needs approval.</summary>
    public string? ApprovalReason { get; set; }

    /// <summary>The dealer's billing terms (for the invoice made on approval).</summary>
    public string? BillingTerms { get; set; }
}
