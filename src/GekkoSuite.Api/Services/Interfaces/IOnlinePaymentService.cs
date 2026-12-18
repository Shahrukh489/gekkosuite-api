using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Online payments through Stripe Connect (docs/online-payments.md): an org connects its own Stripe account,
/// dealers pay invoices on Stripe's hosted page, and Stripe's webhooks turn successful payments into ledger
/// payments (and refunds or lost chargebacks back out of them).
/// </summary>
public interface IOnlinePaymentService
{
    /// <summary>The org's online-payment setup.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The settings.</returns>
    Task<PaymentSettingsDto> GetSettingsAsync(Guid organizationId);

    /// <summary>Starts connecting a Stripe account: a link to Stripe's approval page, valid for 15 minutes.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">The staff member connecting it.</param>
    /// <returns>The link.</returns>
    Task<StripeConnectLinkDto> StartConnectAsync(Guid organizationId, Guid userId);

    /// <summary>Finishes connecting, with what Stripe sent back to the settings page.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">The staff member (must be the one who started it).</param>
    /// <param name="request">Code and state.</param>
    /// <returns>The new settings.</returns>
    Task<PaymentSettingsDto> CompleteConnectAsync(Guid organizationId, Guid userId, CompleteStripeConnectRequest request);

    /// <summary>Reads the connected account's status from Stripe again.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The settings.</returns>
    Task<PaymentSettingsDto> RefreshAsync(Guid organizationId);

    /// <summary>Sets which methods dealers may pay with.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="request">Card and/or ACH.</param>
    /// <returns>The settings.</returns>
    Task<PaymentSettingsDto> UpdateMethodsAsync(Guid organizationId, UpdatePaymentSettingsRequest request);

    /// <summary>Disconnects the Stripe account: revokes GekkoSuite's access and turns online payment off.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The settings.</returns>
    Task<PaymentSettingsDto> DisconnectAsync(Guid organizationId);

    /// <summary>Whether the signed-in dealer can pay online, and how.</summary>
    /// <param name="contactId">The dealer contact from the token.</param>
    /// <returns>The options, or null if the login is no longer active.</returns>
    Task<DealerPaymentOptionsDto?> GetDealerOptionsAsync(Guid contactId);

    /// <summary>Starts a Stripe checkout for some (or all) of the dealer's open invoices.</summary>
    /// <param name="contactId">The dealer contact from the token.</param>
    /// <param name="request">The invoices.</param>
    /// <returns>Where to send the dealer, or null if the login is no longer active.</returns>
    Task<DealerCheckoutDto?> CreateCheckoutAsync(Guid contactId, CreateDealerCheckoutRequest request);

    /// <summary>One of the dealer's own checkouts.</summary>
    /// <param name="contactId">The dealer contact from the token.</param>
    /// <param name="onlinePaymentId">The checkout.</param>
    /// <returns>Its status, or null if it isn't this dealer's.</returns>
    Task<DealerOnlinePaymentDto?> GetDealerPaymentAsync(Guid contactId, Guid onlinePaymentId);

    /// <summary>
    /// The connected account a pay-first dealer of this org pays on, or null when card payment isn't available
    /// (not connected, Stripe has paused it, or the org turned card off): such a dealer can't order.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The account, or null.</returns>
    Task<PaymentAccountEntity?> GetPayFirstAccountAsync(Guid organizationId);

    /// <summary>
    /// Opens Stripe's card payment page for a pay-first order just placed (held, awaiting payment). If Stripe
    /// can't be reached the order is cancelled and its stock put back, and the dealer is told to try again.
    /// </summary>
    /// <param name="dealer">The signed-in dealer.</param>
    /// <param name="account">The org's connected account (from GetPayFirstAccountAsync).</param>
    /// <param name="orderId">The held order.</param>
    /// <param name="orderNumber">Its number, shown on Stripe's page.</param>
    /// <param name="total">Its total.</param>
    /// <returns>Stripe's page.</returns>
    Task<string> StartOrderCheckoutAsync(DealerContactAuthEntity dealer, PaymentAccountEntity account, Guid orderId, string orderNumber, decimal total);

    /// <summary>Stripe's page for one of the dealer's held orders, while it can still be paid (e.g. after closing the tab).</summary>
    /// <param name="contactId">The dealer contact from the token.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>Where to send the dealer, or null if the order isn't this dealer's or isn't awaiting payment.</returns>
    Task<DealerCheckoutDto?> ResumeOrderCheckoutAsync(Guid contactId, Guid orderId);

    /// <summary>The dealer gave up paying: closes Stripe's page and cancels the held order, putting its stock back.</summary>
    /// <param name="contactId">The dealer contact from the token.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>False if it isn't this dealer's, or was already paid or cancelled.</returns>
    Task<bool> CancelOrderCheckoutAsync(Guid contactId, Guid orderId);

    /// <summary>
    /// Brings a pay-first order up to date with Stripe if it's still awaiting payment: paid → completed with its
    /// invoice; checkout expired → cancelled and restocked. For when Stripe's webhook is late or never arrives.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>True if anything changed.</returns>
    Task<bool> SyncOrderPaymentAsync(Guid organizationId, Guid orderId);

    /// <summary>Handles a webhook from Stripe (Connect endpoint).</summary>
    /// <param name="payload">The raw body.</param>
    /// <param name="signatureHeader">Stripe-Signature.</param>
    /// <returns>False if the signature is missing or wrong (the caller answers 400).</returns>
    Task<bool> HandleWebhookAsync(string payload, string? signatureHeader);
}
