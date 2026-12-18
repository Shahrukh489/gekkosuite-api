using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

/// <summary>Staff decisions on dealer orders over the credit limit (docs/accounts-receivable.md, step 2).</summary>
public interface IDealerApprovalService
{
    /// <summary>Orders awaiting approval in the org, oldest first.</summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="customerId">Only this dealer's, or null for all.</param>
    /// <returns>The pending orders.</returns>
    Task<List<PendingDealerOrderDto>> GetPendingOrdersAsync(Guid organizationId, Guid? customerId);

    /// <summary>
    /// Approves a pending order: it completes, becomes an invoice dated today (due by the dealer's terms), and
    /// the invoice is emailed to the dealer.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="userId">Who approves it.</param>
    /// <param name="request">Optional note.</param>
    /// <returns>False if it isn't (or is no longer) an order of the org awaiting approval.</returns>
    Task<bool> ApproveAsync(Guid organizationId, Guid orderId, Guid userId, OrderDecisionRequest request);

    /// <summary>
    /// Declines a pending order: it's voided, its held stock goes back, and the dealer is emailed the reason.
    /// Throws BadRequestException without a reason.
    /// </summary>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="userId">Who declines it.</param>
    /// <param name="request">The reason, sent to the dealer.</param>
    /// <returns>False if it isn't (or is no longer) an order of the org awaiting approval.</returns>
    Task<bool> RejectAsync(Guid organizationId, Guid orderId, Guid userId, OrderDecisionRequest request);
}
