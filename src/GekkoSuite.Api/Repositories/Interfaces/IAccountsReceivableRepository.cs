using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>Dealer invoices, payments and their allocations (1_0_18.sql). Every call is scoped to one dealer of one org.</summary>
public interface IAccountsReceivableRepository
{
    /// <summary>The dealer's invoices with their paid amounts, newest first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The invoices.</returns>
    Task<IEnumerable<ArInvoiceEntity>> GetInvoicesAsync(Guid organizationId, Guid customerId);

    /// <summary>The dealer's payments with their allocations, newest first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The payments.</returns>
    Task<IEnumerable<ArPaymentEntity>> GetPaymentsAsync(Guid organizationId, Guid customerId);

    /// <summary>The dealer's billing terms and credit limit, or null if it isn't a business customer of the org.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The terms.</returns>
    Task<ArCustomerTermsEntity?> GetTermsAsync(Guid organizationId, Guid customerId);

    /// <summary>
    /// Turns a successful online checkout into a ledger payment (recorded by no user), applied first to the
    /// invoices the dealer chose and then oldest-first, in one transaction. Does nothing if the checkout was
    /// already recorded (a redelivered webhook).
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <param name="method">CARD or ACH.</param>
    /// <param name="amount">Amount received.</param>
    /// <param name="receivedOn">Day received.</param>
    /// <param name="paymentIntentId">Stripe PaymentIntent, stored as the reference.</param>
    /// <param name="invoiceIds">The invoices the dealer chose to pay.</param>
    /// <param name="orderId">A pay-first order it pays for: completed now, with an invoice dated and due today. If it's no longer awaiting payment, the money stays on the account as credit.</param>
    /// <returns>What was recorded.</returns>
    Task<OnlinePaymentRecording> RecordOnlinePaymentAsync(Guid organizationId, Guid customerId, Guid onlinePaymentId, string method, decimal amount, DateOnly receivedOn, string paymentIntentId, Guid[] invoiceIds, Guid? orderId);

    /// <summary>
    /// Lowers an online payment after a refund or lost chargeback in Stripe: the live ledger payment is voided
    /// (by the system) and the amount kept, if any, recorded again. Does nothing if it's already that low.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <param name="paymentIntentId">Its PaymentIntent.</param>
    /// <param name="keptAmount">What the business keeps after the reversal.</param>
    /// <param name="refundedAmount">Total refunded so far, to store on the checkout; null to leave it.</param>
    /// <param name="reason">Shown as the void reason, e.g. "Refunded $20.00 in Stripe".</param>
    /// <returns>True if the ledger changed.</returns>
    Task<bool> ReduceOnlinePaymentAsync(Guid organizationId, Guid customerId, Guid onlinePaymentId, string paymentIntentId, decimal keptAmount, decimal? refundedAmount, string reason);

    /// <summary>Records a payment and applies it (with any other unapplied credit) to open invoices, oldest first, in one transaction.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="paymentId">New payment id.</param>
    /// <param name="method">Payment method code.</param>
    /// <param name="amount">Amount received.</param>
    /// <param name="receivedOn">Day received.</param>
    /// <param name="reference">Reference, if any.</param>
    /// <param name="notes">Notes, if any.</param>
    /// <param name="userId">Who recorded it.</param>
    /// <returns>A task.</returns>
    Task RecordPaymentAsync(Guid organizationId, Guid customerId, Guid paymentId, string method, decimal amount, DateOnly receivedOn, string? reference, string? notes, Guid userId);

    /// <summary>Voids a live payment of the dealer and re-applies remaining credit, in one transaction.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="paymentId">The payment.</param>
    /// <param name="userId">Who voided it.</param>
    /// <param name="reason">Why.</param>
    /// <returns>False if no live payment of this dealer has that id.</returns>
    Task<bool> VoidPaymentAsync(Guid organizationId, Guid customerId, Guid paymentId, Guid userId, string reason);

    /// <summary>Applies the dealer's unapplied payments to its open invoices, oldest first (e.g. after a new invoice).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>A task.</returns>
    Task ApplyCreditAsync(Guid organizationId, Guid customerId);

    /// <summary>Total of the dealer's orders awaiting approval.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The total (0 if none).</returns>
    Task<decimal> GetPendingApprovalTotalAsync(Guid organizationId, Guid customerId);

    /// <summary>Dealer orders awaiting approval in the org, oldest first; optionally one dealer's only.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">Only this dealer's, or null for all.</param>
    /// <returns>The pending orders.</returns>
    Task<IEnumerable<PendingDealerOrderEntity>> GetPendingOrdersAsync(Guid organizationId, Guid? customerId);

    /// <summary>One pending order of the org, or null if it isn't pending (or isn't the org's).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The order.</returns>
    Task<PendingDealerOrderEntity?> GetPendingOrderAsync(Guid organizationId, Guid orderId);

    /// <summary>
    /// Approves a pending order in one transaction: it becomes COMPLETED, its invoice is created with the given
    /// dates, and credit on the account is applied. False if it was no longer pending (e.g. decided by someone else).
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The order's dealer.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="userId">Who approved it.</param>
    /// <param name="note">Optional note.</param>
    /// <param name="invoiceDate">Invoice date (the approval day).</param>
    /// <param name="dueDate">Due date by the dealer's terms.</param>
    /// <returns>Whether it was approved.</returns>
    Task<bool> ApproveOrderAsync(Guid organizationId, Guid customerId, Guid orderId, Guid userId, string? note, DateOnly invoiceDate, DateOnly dueDate);

    /// <summary>Declines a pending order in one transaction: it becomes VOIDED and its held stock goes back. False if no longer pending.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="userId">Who declined it.</param>
    /// <param name="reason">Why (shown to the dealer).</param>
    /// <returns>Whether it was declined.</returns>
    Task<bool> RejectOrderAsync(Guid organizationId, Guid orderId, Guid userId, string reason);
}
