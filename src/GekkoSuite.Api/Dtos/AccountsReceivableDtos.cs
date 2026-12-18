using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

/// <summary>
/// A dealer's account (docs/accounts-receivable.md): what it owes, how late, and its invoices and payments.
/// Staff and the dealer see the same figures; the dealer's copy leaves out staff-only fields (notes, who
/// recorded a payment).
/// </summary>
public class DealerAccountDto
{
    /// <summary>Owed overall: live invoices minus live payments. Negative = the dealer is in credit.</summary>
    public decimal Balance { get; set; }

    /// <summary>Orders waiting for staff approval (over the credit limit): not invoices yet, but counted against the limit.</summary>
    public decimal PendingApprovalTotal { get; set; }

    /// <summary>Unpaid amounts on live invoices.</summary>
    public decimal OpenInvoicesTotal { get; set; }

    /// <summary>Payments received but not yet applied to an invoice.</summary>
    public decimal UnappliedCredit { get; set; }

    /// <summary>Unpaid amounts on invoices past their due date.</summary>
    public decimal OverdueTotal { get; set; }

    /// <summary>Unpaid amounts by how late they are.</summary>
    public ArAgingDto Aging { get; set; } = new();

    /// <summary>The dealer's terms, e.g. "Net 30"; empty if none.</summary>
    public string TermsLabel { get; set; } = string.Empty;

    /// <summary>Credit limit; null = none set.</summary>
    public decimal? CreditLimit { get; set; }

    /// <summary>The date the figures are as of (business time zone).</summary>
    public DateOnly AsOf { get; set; }

    /// <summary>Invoices, newest first.</summary>
    public List<ArInvoiceDto> Invoices { get; set; } = [];

    /// <summary>Payments, newest first, voided ones included.</summary>
    public List<ArPaymentDto> Payments { get; set; } = [];
}

/// <summary>Unpaid invoice amounts by lateness.</summary>
public class ArAgingDto
{
    /// <summary>Not yet due.</summary>
    public decimal Current { get; set; }

    /// <summary>1–30 days past due.</summary>
    public decimal Days1To30 { get; set; }

    /// <summary>31–60 days past due.</summary>
    public decimal Days31To60 { get; set; }

    /// <summary>61–90 days past due.</summary>
    public decimal Days61To90 { get; set; }

    /// <summary>More than 90 days past due.</summary>
    public decimal Over90 { get; set; }
}

/// <summary>One invoice on a dealer's account.</summary>
public class ArInvoiceDto
{
    /// <summary>The invoice.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>The order it bills (for its PDF and detail page).</summary>
    public Guid OrderId { get; set; }

    /// <summary>Invoice number.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Invoice date.</summary>
    public DateOnly InvoiceDate { get; set; }

    /// <summary>Due date.</summary>
    public DateOnly DueDate { get; set; }

    /// <summary>Amount billed.</summary>
    public decimal Total { get; set; }

    /// <summary>Paid so far.</summary>
    public decimal Paid { get; set; }

    /// <summary>Still owed.</summary>
    public decimal Balance { get; set; }

    /// <summary>OPEN, PARTIAL, OVERDUE, PAID or VOID.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Days past due (0 if not overdue).</summary>
    public int DaysOverdue { get; set; }
}

/// <summary>One payment on a dealer's account.</summary>
public class ArPaymentDto
{
    /// <summary>The payment.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>CHECK, ACH, WIRE, CASH, CARD or OTHER.</summary>
    public string Method { get; set; } = string.Empty;

    /// <summary>Amount received.</summary>
    public decimal Amount { get; set; }

    /// <summary>Day received.</summary>
    public DateOnly ReceivedOn { get; set; }

    /// <summary>Check number, ACH trace, etc.</summary>
    public string? Reference { get; set; }

    /// <summary>Applied to invoices.</summary>
    public decimal Applied { get; set; }

    /// <summary>Not yet applied (credit).</summary>
    public decimal Unapplied { get; set; }

    /// <summary>Which invoices it paid.</summary>
    public List<ArAllocationDto> Allocations { get; set; } = [];

    /// <summary>True if voided (no longer counts).</summary>
    public bool IsVoided { get; set; }

    /// <summary>Why it was voided.</summary>
    public string? VoidReason { get; set; }

    /// <summary>Staff notes; staff only.</summary>
    public string? Notes { get; set; }

    /// <summary>Who recorded it; staff only.</summary>
    public string? RecordedByName { get; set; }

    /// <summary>When it was recorded.</summary>
    public DateTimeOffset RecordedAt { get; set; }
}

/// <summary>Part of a payment applied to an invoice.</summary>
public class ArAllocationDto
{
    /// <summary>The invoice.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>Its number.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Amount applied.</summary>
    public decimal Amount { get; set; }
}

/// <summary>POST .../account/payments: a payment received from the dealer.</summary>
public class RecordPaymentRequest
{
    /// <summary>CHECK, ACH, WIRE, CASH, CARD or OTHER.</summary>
    public string Method { get; set; } = string.Empty;

    /// <summary>Amount received, more than 0.</summary>
    public decimal Amount { get; set; }

    /// <summary>The day it was received; defaults to today.</summary>
    public DateOnly? ReceivedOn { get; set; }

    /// <summary>Check number, ACH trace, last 4 of a card. Never a full card number.</summary>
    public string? Reference { get; set; }

    /// <summary>Staff notes.</summary>
    public string? Notes { get; set; }
}

/// <summary>POST .../account/payments/{id}/void.</summary>
public class VoidPaymentRequest
{
    /// <summary>Why (e.g. "check bounced", "entered twice").</summary>
    public string Reason { get; set; } = string.Empty;
}

/// <summary>A dealer order waiting for staff to approve or decline it.</summary>
public class PendingDealerOrderDto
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

    /// <summary>Order total.</summary>
    public decimal Total { get; set; }

    /// <summary>Items in it.</summary>
    public int ItemCount { get; set; }

    /// <summary>When it was placed.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Why it needs approval (balance, order and limit).</summary>
    public string? ApprovalReason { get; set; }

    /// <summary>Map from the entity, dropping the contact's email.</summary>
    /// <param name="entity">The pending order.</param>
    /// <returns>The DTO.</returns>
    public static PendingDealerOrderDto FromEntity(PendingDealerOrderEntity entity)
    {
        return new PendingDealerOrderDto
        {
            OrderId = entity.OrderId,
            OrderNumber = entity.OrderNumber,
            CustomerId = entity.CustomerId,
            DealerName = entity.DealerName,
            StoreName = entity.StoreName,
            PlacedByName = entity.PlacedByName,
            Total = entity.Total,
            ItemCount = entity.ItemCount,
            CreatedAt = entity.CreatedAt,
            ApprovalReason = entity.ApprovalReason,
        };
    }
}

/// <summary>POST .../approve or .../reject: staff's note. Required to decline (the dealer is told it).</summary>
public class OrderDecisionRequest
{
    /// <summary>Note on approval (optional) or reason for declining (required; sent to the dealer).</summary>
    public string? Note { get; set; }
}
