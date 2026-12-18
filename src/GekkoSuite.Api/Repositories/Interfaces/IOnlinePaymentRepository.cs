using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

/// <summary>Stripe connections and dealer checkouts (1_0_22.sql). The ledger side (ar_payment) stays in IAccountsReceivableRepository.</summary>
public interface IOnlinePaymentRepository
{
    /// <summary>The org's connected Stripe account, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The connection.</returns>
    Task<PaymentAccountEntity?> GetAccountAsync(Guid organizationId);

    /// <summary>The org connected to a Stripe account, before the tenant is known (webhooks). Read-only.</summary>
    /// <param name="stripeAccountId">acct_...</param>
    /// <returns>The org, or null if no org has that account connected.</returns>
    Task<Guid?> FindOrganizationByStripeAccountAsync(string stripeAccountId);

    /// <summary>Connects (or reconnects) the org's Stripe account; dealer payment methods reset to both.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="account">The connection; ConnectedAt and ConnectedByName are ignored.</param>
    /// <param name="userId">Who connected it.</param>
    /// <returns>A task.</returns>
    Task SaveAccountAsync(Guid organizationId, PaymentAccountEntity account, Guid userId);

    /// <summary>Copies Stripe's current flags and name onto the connection, if it's still the same account.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account the flags are for.</param>
    /// <param name="businessName">Its business name.</param>
    /// <param name="chargesEnabled">Can take payments.</param>
    /// <param name="payoutsEnabled">Gets paid out.</param>
    /// <param name="detailsSubmitted">Onboarding finished.</param>
    /// <returns>A task.</returns>
    Task UpdateAccountStatusAsync(Guid organizationId, string stripeAccountId, string? businessName, bool chargesEnabled, bool payoutsEnabled, bool detailsSubmitted);

    /// <summary>Which methods dealers may pay with.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="allowCard">Card.</param>
    /// <param name="allowAch">Bank (ACH).</param>
    /// <returns>False if no account is connected.</returns>
    Task<bool> UpdateMethodsAsync(Guid organizationId, bool allowCard, bool allowAch);

    /// <summary>Removes the connection, if it's still the given account.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account being disconnected.</param>
    /// <returns>False if there was nothing to remove.</returns>
    Task<bool> DeleteAccountAsync(Guid organizationId, string stripeAccountId);

    /// <summary>The dealer's open invoices with what's still owed, oldest due first.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>Open invoices.</returns>
    Task<IEnumerable<PayableInvoiceEntity>> GetPayableInvoicesAsync(Guid organizationId, Guid customerId);

    /// <summary>Invoices with a bank payment still clearing for the dealer.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>Invoice ids.</returns>
    Task<IEnumerable<Guid>> GetProcessingInvoiceIdsAsync(Guid organizationId, Guid customerId);

    /// <summary>Starts a checkout record (status CREATED).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="payment">The checkout.</param>
    /// <returns>A task.</returns>
    Task CreateAsync(Guid organizationId, OnlinePaymentEntity payment);

    /// <summary>Stores the Stripe Checkout Session made for a checkout.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <param name="checkoutSessionId">cs_...</param>
    /// <param name="checkoutUrl">Stripe's page, so the dealer can go back to it.</param>
    /// <returns>A task.</returns>
    Task SetCheckoutSessionAsync(Guid organizationId, Guid onlinePaymentId, string checkoutSessionId, string checkoutUrl);

    /// <summary>The checkout paying for a pay-first order, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The checkout.</returns>
    Task<OnlinePaymentEntity?> GetByOrderAsync(Guid organizationId, Guid orderId);

    /// <summary>Cancels a pay-first order still awaiting payment and puts its stock back, in one transaction.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>False if it wasn't awaiting payment (already paid or cancelled).</returns>
    Task<bool> CancelAwaitingOrderAsync(Guid organizationId, Guid orderId);

    /// <summary>One checkout, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <returns>The checkout.</returns>
    Task<OnlinePaymentEntity?> GetAsync(Guid organizationId, Guid onlinePaymentId);

    /// <summary>The checkout charged by a PaymentIntent, or null.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="paymentIntentId">pi_...</param>
    /// <returns>The checkout.</returns>
    Task<OnlinePaymentEntity?> GetByPaymentIntentAsync(Guid organizationId, string paymentIntentId);

    /// <summary>Moves a checkout from one status to another (only if it's still in one of <paramref name="fromStatuses"/>).</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <param name="fromStatuses">Statuses it may move from.</param>
    /// <param name="toStatus">The new status.</param>
    /// <param name="method">CARD or ACH, if now known.</param>
    /// <param name="paymentIntentId">pi_..., if now known.</param>
    /// <param name="failureReason">Why it failed, if it did.</param>
    /// <returns>Whether it moved.</returns>
    Task<bool> SetStatusAsync(Guid organizationId, Guid onlinePaymentId, string[] fromStatuses, string toStatus, string? method, string? paymentIntentId, string? failureReason);

    /// <summary>Records Stripe's dispute status on a checkout.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <param name="disputeStatus">Stripe's status, e.g. needs_response, won, lost.</param>
    /// <returns>A task.</returns>
    Task SetDisputeStatusAsync(Guid organizationId, Guid onlinePaymentId, string disputeStatus);

    /// <summary>Whether a webhook event has already been handled.</summary>
    /// <param name="organizationId">The org the event belongs to (stripe_event itself isn't tenant data).</param>
    /// <param name="eventId">evt_...</param>
    /// <returns>True if handled before.</returns>
    Task<bool> IsEventHandledAsync(Guid organizationId, string eventId);

    /// <summary>Marks a webhook event handled.</summary>
    /// <param name="organizationId">The org the event belongs to.</param>
    /// <param name="eventId">evt_...</param>
    /// <param name="eventType">Its type.</param>
    /// <returns>A task.</returns>
    Task MarkEventHandledAsync(Guid organizationId, string eventId, string eventType);
}
