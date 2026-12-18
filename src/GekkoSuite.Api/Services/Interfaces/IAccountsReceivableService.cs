using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>Dealer accounts: invoices, payments, balances (docs/accounts-receivable.md).</summary>
public interface IAccountsReceivableService
{
    /// <summary>A dealer's account as staff see it.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The account, or null if the dealer isn't a business customer of the org.</returns>
    Task<DealerAccountDto?> GetAccountAsync(Guid organizationId, Guid customerId);

    /// <summary>The signed-in dealer's own account (no staff-only fields).</summary>
    /// <param name="contactId">The signed-in dealer contact.</param>
    /// <returns>The account, or null if the login is no longer live.</returns>
    Task<DealerAccountDto?> GetPortalAccountAsync(Guid contactId);

    /// <summary>
    /// Records a payment received from the dealer and applies it to the oldest open invoices; anything left
    /// is credit on the account. Throws BadRequestException for invalid input.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="userId">Who records it.</param>
    /// <param name="request">The payment.</param>
    /// <returns>The updated account, or null if the dealer isn't the org's.</returns>
    Task<DealerAccountDto?> RecordPaymentAsync(Guid organizationId, Guid customerId, Guid userId, RecordPaymentRequest request);

    /// <summary>
    /// Voids a payment (e.g. a bounced check): it stops counting, the invoices it paid reopen, and other
    /// credit is re-applied. Throws BadRequestException without a reason.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="paymentId">The payment.</param>
    /// <param name="userId">Who voids it.</param>
    /// <param name="request">The reason.</param>
    /// <returns>The updated account, or null if no live payment of this dealer has that id.</returns>
    Task<DealerAccountDto?> VoidPaymentAsync(Guid organizationId, Guid customerId, Guid paymentId, Guid userId, VoidPaymentRequest request);

    /// <summary>
    /// Whether a new order of this total needs staff approval: only when the dealer has a credit limit and its
    /// balance + orders already awaiting approval + this order would exceed it.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="orderTotal">The new order's total.</param>
    /// <returns>Null when it can go straight through; otherwise the reason, for staff.</returns>
    Task<string?> GetApprovalReasonAsync(Guid organizationId, Guid customerId, decimal orderTotal);
}
