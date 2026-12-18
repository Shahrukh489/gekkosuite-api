using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.WebUtilities;
using Npgsql;
using Stripe;
using Stripe.Checkout;

using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class OnlinePaymentService : IOnlinePaymentService
{
    private static readonly TimeSpan ConnectStateLifetime = TimeSpan.FromMinutes(15);
    private static readonly CultureInfo Money = CultureInfo.GetCultureInfo("en-US");

    // Stripe's smallest US charge.
    private const decimal MinimumCharge = 0.50m;

    private readonly IOnlinePaymentRepository _repository;
    private readonly IAccountsReceivableRepository _accountsReceivableRepository;
    private readonly IDealerAuthRepository _dealerAuthRepository;
    private readonly IStripeGateway _stripe;
    private readonly StripeOptions _options;
    private readonly EmailOptions _emailOptions;
    private readonly BusinessCalendar _calendar;
    private readonly IInvoiceService _invoiceService;
    private readonly InvoiceOptions _invoiceOptions;
    private readonly byte[] _stateKey;
    private readonly ILogger<OnlinePaymentService> _logger;

    public OnlinePaymentService(IOnlinePaymentRepository repository, IAccountsReceivableRepository accountsReceivableRepository, IDealerAuthRepository dealerAuthRepository, IStripeGateway stripe, StripeOptions options, EmailOptions emailOptions, BusinessCalendar calendar, IInvoiceService invoiceService, InvoiceOptions invoiceOptions, JwtOptions jwtOptions, ILogger<OnlinePaymentService> logger)
    {
        _repository = repository;
        _accountsReceivableRepository = accountsReceivableRepository;
        _dealerAuthRepository = dealerAuthRepository;
        _stripe = stripe;
        _options = options;
        _emailOptions = emailOptions;
        _calendar = calendar;
        _invoiceService = invoiceService;
        _invoiceOptions = invoiceOptions;
        // Its own key for signing the connect state, derived so a state can never pass as a login token or vice versa.
        _stateKey = HMACSHA256.HashData(Encoding.UTF8.GetBytes(jwtOptions.Secret), Encoding.UTF8.GetBytes("gekkosuite:stripe-connect-state"));
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PaymentSettingsDto> GetSettingsAsync(Guid organizationId)
    {
        PaymentAccountEntity? account = await _repository.GetAccountAsync(organizationId);
        return PaymentSettingsDto.From(account, _options.IsConfigured(), !_options.IsLiveMode());
    }

    /// <inheritdoc />
    public Task<StripeConnectLinkDto> StartConnectAsync(Guid organizationId, Guid userId)
    {
        RequireConfigured();
        string state = SignState(organizationId, userId, DateTimeOffset.UtcNow.Add(ConnectStateLifetime));
        return Task.FromResult(new StripeConnectLinkDto { Url = _stripe.BuildConnectUrl(state) });
    }

    /// <inheritdoc />
    public async Task<PaymentSettingsDto> CompleteConnectAsync(Guid organizationId, Guid userId, CompleteStripeConnectRequest request)
    {
        RequireConfigured();

        if (string.IsNullOrWhiteSpace(request.Code) || !VerifyState(request.State, organizationId, userId))
        {
            throw new BadRequestException("This Stripe link has expired or wasn't started here. Click Connect Stripe again.");
        }

        StripeConnection connection;
        StripeAccountStatus status;
        try
        {
            connection = await _stripe.CompleteConnectAsync(request.Code.Trim());
            status = await _stripe.GetAccountStatusAsync(connection.StripeAccountId);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Stripe refused to complete the connection for org {OrganizationId}.", organizationId);
            throw new BadRequestException("Stripe didn't accept the connection. Click Connect Stripe and try again.");
        }

        if (connection.Livemode != _options.IsLiveMode())
        {
            throw new BadRequestException(_options.IsLiveMode() ? "That's a Stripe test account. Connect your live account." : "This GekkoSuite server is in test mode. Connect a Stripe test account.");
        }

        PaymentAccountEntity? previous = await _repository.GetAccountAsync(organizationId);
        var account = new PaymentAccountEntity
        {
            OrganizationId = organizationId,
            StripeAccountId = connection.StripeAccountId,
            BusinessName = status.BusinessName,
            Livemode = connection.Livemode,
            ChargesEnabled = status.ChargesEnabled,
            PayoutsEnabled = status.PayoutsEnabled,
            DetailsSubmitted = status.DetailsSubmitted,
        };

        try
        {
            await _repository.SaveAccountAsync(organizationId, account, userId);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Webhooks find the org by account id, so one Stripe account can serve only one org.
            throw new ConflictException("That Stripe account is already connected to another organization in GekkoSuite.");
        }

        // Switching accounts: the old one shouldn't keep a live link to GekkoSuite.
        if (previous is not null && previous.StripeAccountId != account.StripeAccountId)
        {
            await TryRevokeAsync(previous.StripeAccountId);
        }

        _logger.LogInformation("Org {OrganizationId} connected Stripe account {StripeAccountId} (user {UserId}).", organizationId, account.StripeAccountId, userId);
        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<PaymentSettingsDto> RefreshAsync(Guid organizationId)
    {
        RequireConfigured();
        PaymentAccountEntity account = await _repository.GetAccountAsync(organizationId) ?? throw new BadRequestException("No Stripe account is connected.");

        try
        {
            StripeAccountStatus status = await _stripe.GetAccountStatusAsync(account.StripeAccountId);
            await _repository.UpdateAccountStatusAsync(organizationId, account.StripeAccountId, status.BusinessName, status.ChargesEnabled, status.PayoutsEnabled, status.DetailsSubmitted);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Couldn't read Stripe account {StripeAccountId} for org {OrganizationId}.", account.StripeAccountId, organizationId);
            throw new BadRequestException("Stripe couldn't be reached, or GekkoSuite's access was revoked in Stripe. If it was revoked, disconnect and connect again.");
        }

        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<PaymentSettingsDto> UpdateMethodsAsync(Guid organizationId, UpdatePaymentSettingsRequest request)
    {
        if (!request.AllowCard && !request.AllowAch)
        {
            throw new BadRequestException("Allow at least one way to pay, or disconnect Stripe to turn online payment off.");
        }

        if (!await _repository.UpdateMethodsAsync(organizationId, request.AllowCard, request.AllowAch))
        {
            throw new BadRequestException("No Stripe account is connected.");
        }

        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<PaymentSettingsDto> DisconnectAsync(Guid organizationId)
    {
        PaymentAccountEntity? account = await _repository.GetAccountAsync(organizationId);
        if (account is null)
        {
            return await GetSettingsAsync(organizationId);
        }

        if (_options.IsConfigured())
        {
            await TryRevokeAsync(account.StripeAccountId);
        }

        await _repository.DeleteAccountAsync(organizationId, account.StripeAccountId);
        _logger.LogInformation("Org {OrganizationId} disconnected Stripe account {StripeAccountId}.", organizationId, account.StripeAccountId);
        return await GetSettingsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<DealerPaymentOptionsDto?> GetDealerOptionsAsync(Guid contactId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        ArCustomerTermsEntity? terms = await _accountsReceivableRepository.GetTermsAsync(dealer.OrganizationId, dealer.CustomerId);
        bool payAtCheckout = BillingTermsRules.PaysAtCheckout(terms?.BillingTerms);
        PaymentAccountEntity? account = await GetUsableAccountAsync(dealer.OrganizationId);
        bool canOrder = !payAtCheckout || (account is not null && account.AllowCard);

        var options = new DealerPaymentOptionsDto
        {
            PayAtCheckout = payAtCheckout,
            CanOrder = canOrder,
            OrderingMessage = canOrder ? null : PayFirstUnavailableMessage(dealer.OrganizationName),
        };

        if (account is null)
        {
            return options;
        }

        options.Enabled = true;
        options.Card = account.AllowCard;
        options.Ach = account.AllowAch;
        options.ProcessingInvoiceIds = (await _repository.GetProcessingInvoiceIdsAsync(dealer.OrganizationId, dealer.CustomerId)).ToList();
        return options;
    }

    /// <inheritdoc />
    public async Task<DealerCheckoutDto?> CreateCheckoutAsync(Guid contactId, CreateDealerCheckoutRequest request)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        PaymentAccountEntity account = await GetUsableAccountAsync(dealer.OrganizationId) ?? throw new BadRequestException($"{dealer.OrganizationName} doesn't take online payments right now.");

        if (string.IsNullOrWhiteSpace(_emailOptions.DealerPortalUrl))
        {
            throw new ValidationException("Email:DealerPortalUrl must be set for online payments to return to the portal.");
        }

        List<PayableInvoiceEntity> payable = (await _repository.GetPayableInvoicesAsync(dealer.OrganizationId, dealer.CustomerId)).ToList();
        HashSet<Guid> processing = (await _repository.GetProcessingInvoiceIdsAsync(dealer.OrganizationId, dealer.CustomerId)).ToHashSet();

        List<PayableInvoiceEntity> chosen;
        if (request.InvoiceIds.Count == 0)
        {
            chosen = payable.Where(invoice => !processing.Contains(invoice.InvoiceId)).ToList();
        }
        else
        {
            if (request.InvoiceIds.Count > 100)
            {
                throw new BadRequestException("Choose at most 100 invoices at a time.");
            }

            chosen = [];
            foreach (Guid invoiceId in request.InvoiceIds.Distinct())
            {
                PayableInvoiceEntity invoice = payable.FirstOrDefault(candidate => candidate.InvoiceId == invoiceId) ?? throw new BadRequestException("One of those invoices is already paid, or isn't on your account. Refresh the page and try again.");
                if (processing.Contains(invoiceId))
                {
                    throw new BadRequestException($"A bank payment for invoice {invoice.InvoiceNumber} is already on its way. It usually clears in about 4 business days.");
                }

                chosen.Add(invoice);
            }
        }

        if (chosen.Count == 0)
        {
            throw new BadRequestException("There's nothing to pay right now.");
        }

        decimal amount = chosen.Sum(invoice => invoice.Open);
        if (amount < MinimumCharge)
        {
            throw new BadRequestException($"Online payments must be at least {MinimumCharge.ToString("C", Money)}.");
        }

        var payment = new OnlinePaymentEntity
        {
            OnlinePaymentId = Guid.NewGuid(),
            OrganizationId = dealer.OrganizationId,
            CustomerId = dealer.CustomerId,
            PlacedByContactId = dealer.CustomerContactId,
            StripeAccountId = account.StripeAccountId,
            Amount = amount,
            InvoiceIds = chosen.Select(invoice => invoice.InvoiceId).ToArray(),
        };
        await _repository.CreateAsync(dealer.OrganizationId, payment);

        string invoiceList = DescribeInvoices(chosen.Select(invoice => invoice.InvoiceNumber).ToList());
        string portalUrl = _emailOptions.DealerPortalUrl.TrimEnd('/');
        var checkout = new StripeCheckoutRequest
        {
            OnlinePaymentId = payment.OnlinePaymentId,
            OrganizationId = dealer.OrganizationId,
            CustomerId = dealer.CustomerId,
            Amount = amount,
            Description = $"{(chosen.Count == 1 ? "Invoice" : "Invoices")} {invoiceList}",
            PaymentDescription = $"{dealer.BusinessName}: {(chosen.Count == 1 ? "invoice" : "invoices")} {invoiceList}",
            CustomerEmail = dealer.Email,
            AllowCard = account.AllowCard,
            AllowAch = account.AllowAch,
            SuccessUrl = $"{portalUrl}/account?payment={payment.OnlinePaymentId}",
            CancelUrl = $"{portalUrl}/account?payment={payment.OnlinePaymentId}&cancelled=1",
        };

        StripeCheckoutSession session = await OpenCheckoutAsync(payment, checkout);
        _logger.LogInformation("Dealer contact {ContactId} started online payment {OnlinePaymentId} of {Amount} for {InvoiceCount} invoice(s).", contactId, payment.OnlinePaymentId, amount, chosen.Count);

        return new DealerCheckoutDto { PaymentId = payment.OnlinePaymentId, Url = session.Url, Amount = amount };
    }

    /// <inheritdoc />
    public async Task<DealerOnlinePaymentDto?> GetDealerPaymentAsync(Guid contactId, Guid onlinePaymentId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        OnlinePaymentEntity? payment = await _repository.GetAsync(dealer.OrganizationId, onlinePaymentId);
        if (payment is null || payment.CustomerId != dealer.CustomerId)
        {
            return null;
        }

        if (await SyncWithStripeAsync(dealer.OrganizationId, payment))
        {
            payment = await _repository.GetAsync(dealer.OrganizationId, onlinePaymentId) ?? payment;
        }

        return DealerOnlinePaymentDto.FromEntity(payment);
    }

    /// <inheritdoc />
    public async Task<PaymentAccountEntity?> GetPayFirstAccountAsync(Guid organizationId)
    {
        PaymentAccountEntity? account = await GetUsableAccountAsync(organizationId);
        return account is not null && account.AllowCard ? account : null;
    }

    /// <inheritdoc />
    public async Task<string> StartOrderCheckoutAsync(DealerContactAuthEntity dealer, PaymentAccountEntity account, Guid orderId, string orderNumber, decimal total)
    {
        if (string.IsNullOrWhiteSpace(_emailOptions.DealerPortalUrl))
        {
            await _repository.CancelAwaitingOrderAsync(dealer.OrganizationId, orderId);
            throw new ValidationException("Email:DealerPortalUrl must be set for online payments to return to the portal.");
        }

        var payment = new OnlinePaymentEntity
        {
            OnlinePaymentId = Guid.NewGuid(),
            OrganizationId = dealer.OrganizationId,
            CustomerId = dealer.CustomerId,
            PlacedByContactId = dealer.CustomerContactId,
            StripeAccountId = account.StripeAccountId,
            Amount = total,
            InvoiceIds = [],
            OrderId = orderId,
        };
        await _repository.CreateAsync(dealer.OrganizationId, payment);

        string portalUrl = _emailOptions.DealerPortalUrl.TrimEnd('/');
        var checkout = new StripeCheckoutRequest
        {
            OnlinePaymentId = payment.OnlinePaymentId,
            OrganizationId = dealer.OrganizationId,
            CustomerId = dealer.CustomerId,
            Amount = total,
            Description = $"Order {orderNumber}",
            PaymentDescription = $"{dealer.BusinessName}: order {orderNumber}",
            CustomerEmail = dealer.Email,
            // Pay-first is card only: a bank payment takes days to clear, too long to hold the stock.
            AllowCard = true,
            AllowAch = false,
            SuccessUrl = $"{portalUrl}/orders/{orderId}?payment={payment.OnlinePaymentId}",
            CancelUrl = $"{portalUrl}/orders/{orderId}?payment={payment.OnlinePaymentId}&cancelled=1",
        };

        try
        {
            StripeCheckoutSession session = await OpenCheckoutAsync(payment, checkout);
            _logger.LogInformation("Pay-first order {OrderId} awaits card payment {OnlinePaymentId} of {Total}.", orderId, payment.OnlinePaymentId, total);
            return session.Url;
        }
        catch (BadRequestException)
        {
            // No payment page, so nothing can pay for the order: don't keep its stock.
            await _repository.CancelAwaitingOrderAsync(dealer.OrganizationId, orderId);
            throw new BadRequestException("Your order couldn't be placed because the payment page didn't open. Nothing was charged. Please try again in a few minutes.");
        }
    }

    /// <inheritdoc />
    public async Task<DealerCheckoutDto?> ResumeOrderCheckoutAsync(Guid contactId, Guid orderId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        OnlinePaymentEntity? payment = await _repository.GetByOrderAsync(dealer.OrganizationId, orderId);
        if (payment is not null && payment.CustomerId == dealer.CustomerId && await SyncWithStripeAsync(dealer.OrganizationId, payment))
        {
            payment = await _repository.GetByOrderAsync(dealer.OrganizationId, orderId);
        }

        if (payment is null || payment.CustomerId != dealer.CustomerId || payment.Status != "CREATED" || string.IsNullOrEmpty(payment.CheckoutUrl))
        {
            return null;
        }

        return new DealerCheckoutDto { PaymentId = payment.OnlinePaymentId, Url = payment.CheckoutUrl, Amount = payment.Amount };
    }

    /// <inheritdoc />
    public async Task<bool> CancelOrderCheckoutAsync(Guid contactId, Guid orderId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return false;
        }

        OnlinePaymentEntity? payment = await _repository.GetByOrderAsync(dealer.OrganizationId, orderId);
        if (payment is null || payment.CustomerId != dealer.CustomerId || payment.Status != "CREATED")
        {
            return false;
        }

        // Close Stripe's page first: if it was paid a moment ago Stripe refuses, and the order must not be cancelled.
        if (payment.CheckoutSessionId is not null)
        {
            try
            {
                await _stripe.ExpireCheckoutAsync(payment.StripeAccountId, payment.CheckoutSessionId);
            }
            catch (StripeException ex)
            {
                _logger.LogInformation("Checkout for order {OrderId} couldn't be closed ({Message}); leaving the order to Stripe's result.", orderId, ex.Message);
                return false;
            }
        }

        await _repository.SetStatusAsync(dealer.OrganizationId, payment.OnlinePaymentId, ["CREATED"], "EXPIRED", null, null, null);
        bool cancelled = await _repository.CancelAwaitingOrderAsync(dealer.OrganizationId, orderId);
        if (cancelled)
        {
            _logger.LogInformation("Dealer contact {ContactId} cancelled paying for order {OrderId}; order cancelled and stock returned.", contactId, orderId);
        }

        return cancelled;
    }

    /// <inheritdoc />
    public async Task<bool> SyncOrderPaymentAsync(Guid organizationId, Guid orderId)
    {
        OnlinePaymentEntity? payment = await _repository.GetByOrderAsync(organizationId, orderId);
        return payment is not null && await SyncWithStripeAsync(organizationId, payment);
    }

    /// <inheritdoc />
    public async Task<bool> HandleWebhookAsync(string payload, string? signatureHeader)
    {
        if (!_options.IsConfigured() || string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        Event stripeEvent;
        try
        {
            stripeEvent = _stripe.ParseWebhook(payload, signatureHeader);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning("Rejected a Stripe webhook: {Message}", ex.Message);
            return false;
        }

        // Only events from connected accounts matter here; platform events are acknowledged and ignored.
        if (string.IsNullOrEmpty(stripeEvent.Account))
        {
            return true;
        }

        Guid? organizationId = await _repository.FindOrganizationByStripeAccountAsync(stripeEvent.Account);
        if (organizationId is null)
        {
            _logger.LogInformation("Stripe event {EventId} ({EventType}) for unconnected account {StripeAccountId} ignored.", stripeEvent.Id, stripeEvent.Type, stripeEvent.Account);
            return true;
        }

        Guid org = organizationId.Value;
        if (await _repository.IsEventHandledAsync(org, stripeEvent.Id))
        {
            return true;
        }

        switch (stripeEvent.Type)
        {
            case EventTypes.CheckoutSessionCompleted:
                await HandleCheckoutCompletedAsync(org, stripeEvent.Account, (Session)stripeEvent.Data.Object);
                break;
            case EventTypes.CheckoutSessionAsyncPaymentSucceeded:
                await HandleAsyncSucceededAsync(org, stripeEvent.Account, (Session)stripeEvent.Data.Object);
                break;
            case EventTypes.CheckoutSessionAsyncPaymentFailed:
                await HandleSessionEndedAsync(org, stripeEvent.Account, (Session)stripeEvent.Data.Object, ["CREATED", "PROCESSING"], "FAILED", "The bank payment failed");
                break;
            case EventTypes.CheckoutSessionExpired:
                await HandleSessionEndedAsync(org, stripeEvent.Account, (Session)stripeEvent.Data.Object, ["CREATED"], "EXPIRED", null);
                break;
            case EventTypes.ChargeRefunded:
                await HandleRefundAsync(org, (Charge)stripeEvent.Data.Object);
                break;
            case EventTypes.ChargeDisputeCreated:
            case EventTypes.ChargeDisputeClosed:
                await HandleDisputeAsync(org, (Dispute)stripeEvent.Data.Object);
                break;
            case EventTypes.AccountUpdated:
                StripeAccountStatus status = StripeGateway.ToStatus((Account)stripeEvent.Data.Object);
                await _repository.UpdateAccountStatusAsync(org, stripeEvent.Account, status.BusinessName, status.ChargesEnabled, status.PayoutsEnabled, status.DetailsSubmitted);
                break;
            case EventTypes.AccountApplicationDeauthorized:
                await HandleDeauthorizedAsync(org, stripeEvent.Account);
                break;
        }

        await _repository.MarkEventHandledAsync(org, stripeEvent.Id, stripeEvent.Type);
        return true;
    }

    /// <summary>
    /// Checkout finished: a card payment is paid now and recorded; a bank payment has only started and waits for
    /// async_payment_succeeded.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account the event came from.</param>
    /// <param name="session">The session.</param>
    /// <returns>A task.</returns>
    private async Task HandleCheckoutCompletedAsync(Guid organizationId, string stripeAccountId, Session session)
    {
        OnlinePaymentEntity? payment = await FindSessionPaymentAsync(organizationId, stripeAccountId, session);
        if (payment is null)
        {
            return;
        }

        if (session.PaymentStatus == "paid")
        {
            await RecordAsync(organizationId, payment, session, "CARD");
            return;
        }

        await _repository.SetStatusAsync(organizationId, payment.OnlinePaymentId, ["CREATED"], "PROCESSING", "ACH", session.PaymentIntentId, null);
    }

    /// <summary>A bank payment cleared: record it.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account the event came from.</param>
    /// <param name="session">The session.</param>
    /// <returns>A task.</returns>
    private async Task HandleAsyncSucceededAsync(Guid organizationId, string stripeAccountId, Session session)
    {
        OnlinePaymentEntity? payment = await FindSessionPaymentAsync(organizationId, stripeAccountId, session);
        if (payment is not null)
        {
            await RecordAsync(organizationId, payment, session, "ACH");
        }
    }

    /// <summary>A checkout ended without money: the bank payment failed, or the page was abandoned.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account the event came from.</param>
    /// <param name="session">The session.</param>
    /// <param name="fromStatuses">Statuses it may move from.</param>
    /// <param name="toStatus">FAILED or EXPIRED.</param>
    /// <param name="reason">Why, for a failure.</param>
    /// <returns>A task.</returns>
    private async Task HandleSessionEndedAsync(Guid organizationId, string stripeAccountId, Session session, string[] fromStatuses, string toStatus, string? reason)
    {
        OnlinePaymentEntity? payment = await FindSessionPaymentAsync(organizationId, stripeAccountId, session);
        if (payment is null)
        {
            return;
        }

        bool ended = await _repository.SetStatusAsync(organizationId, payment.OnlinePaymentId, fromStatuses, toStatus, null, session.PaymentIntentId, reason);
        if (ended && toStatus == "FAILED")
        {
            _logger.LogWarning("Bank payment {OnlinePaymentId} of {Amount} from dealer {CustomerId} failed; the invoices stay open.", payment.OnlinePaymentId, payment.Amount, payment.CustomerId);
        }

        // A pay-first order that wasn't paid gives its stock back.
        if (payment.OrderId is Guid orderId && await _repository.CancelAwaitingOrderAsync(organizationId, orderId))
        {
            _logger.LogInformation("Pay-first order {OrderId} cancelled: checkout {Status}. Stock returned.", orderId, toStatus.ToLowerInvariant());
        }
    }

    /// <summary>A refund in Stripe (from the Dashboard or anywhere else): lower the ledger payment to what's kept.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="charge">The refunded charge.</param>
    /// <returns>A task.</returns>
    private async Task HandleRefundAsync(Guid organizationId, Charge charge)
    {
        OnlinePaymentEntity? payment = string.IsNullOrEmpty(charge.PaymentIntentId) ? null : await _repository.GetByPaymentIntentAsync(organizationId, charge.PaymentIntentId);
        if (payment is null || payment.Status != "SUCCEEDED")
        {
            return;
        }

        decimal refunded = Math.Min(StripeGateway.FromCents(charge.AmountRefunded), payment.Amount);
        decimal kept = payment.Amount - refunded;
        string reason = $"Refunded {refunded.ToString("C", Money)} in Stripe";

        if (await _accountsReceivableRepository.ReduceOnlinePaymentAsync(organizationId, payment.CustomerId, payment.OnlinePaymentId, charge.PaymentIntentId, kept, refunded, reason))
        {
            _logger.LogInformation("Online payment {OnlinePaymentId}: {Reason}; {Kept} kept.", payment.OnlinePaymentId, reason, kept);
        }
    }

    /// <summary>A chargeback opened or closed: note it, and take the money back out of the ledger if it was lost.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="dispute">The dispute.</param>
    /// <returns>A task.</returns>
    private async Task HandleDisputeAsync(Guid organizationId, Dispute dispute)
    {
        OnlinePaymentEntity? payment = string.IsNullOrEmpty(dispute.PaymentIntentId) ? null : await _repository.GetByPaymentIntentAsync(organizationId, dispute.PaymentIntentId);
        if (payment is null)
        {
            return;
        }

        await _repository.SetDisputeStatusAsync(organizationId, payment.OnlinePaymentId, dispute.Status);
        _logger.LogWarning("Online payment {OnlinePaymentId} from dealer {CustomerId}: chargeback {DisputeStatus}.", payment.OnlinePaymentId, payment.CustomerId, dispute.Status);

        if (dispute.Status != "lost" || payment.Status != "SUCCEEDED")
        {
            return;
        }

        decimal lost = Math.Min(StripeGateway.FromCents(dispute.Amount), payment.Amount - payment.RefundedAmount);
        decimal kept = payment.Amount - payment.RefundedAmount - lost;
        await _accountsReceivableRepository.ReduceOnlinePaymentAsync(organizationId, payment.CustomerId, payment.OnlinePaymentId, dispute.PaymentIntentId, kept, null, $"Chargeback of {lost.ToString("C", Money)} lost in Stripe");
    }

    /// <summary>
    /// "Access revoked" from Stripe. Events can arrive late or out of order (a disconnect followed by a reconnect
    /// can be delivered the other way round), so the connection is removed only if Stripe confirms the access
    /// really is gone.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account.</param>
    /// <returns>A task.</returns>
    private async Task HandleDeauthorizedAsync(Guid organizationId, string stripeAccountId)
    {
        try
        {
            await _stripe.GetAccountStatusAsync(stripeAccountId);
            _logger.LogInformation("Stale deauthorization for Stripe account {StripeAccountId} ignored: GekkoSuite still has access.", stripeAccountId);
            return;
        }
        catch (StripeException)
        {
            // Can't read the account any more: the access really was revoked.
        }

        await _repository.DeleteAccountAsync(organizationId, stripeAccountId);
        _logger.LogWarning("Org {OrganizationId} revoked GekkoSuite's access to Stripe account {StripeAccountId} from Stripe.", organizationId, stripeAccountId);
    }

    /// <summary>Turns a paid session into a ledger payment, using the amount Stripe actually collected.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="payment">Our checkout.</param>
    /// <param name="session">Stripe's session.</param>
    /// <param name="method">CARD or ACH.</param>
    /// <returns>A task.</returns>
    private async Task RecordAsync(Guid organizationId, OnlinePaymentEntity payment, Session session, string method)
    {
        decimal amount = session.AmountTotal is long cents ? StripeGateway.FromCents(cents) : payment.Amount;
        if (amount != payment.Amount)
        {
            _logger.LogWarning("Online payment {OnlinePaymentId}: Stripe collected {Collected}, expected {Expected}. Recording what was collected.", payment.OnlinePaymentId, amount, payment.Amount);
        }

        if (amount <= 0 || string.IsNullOrEmpty(session.PaymentIntentId))
        {
            _logger.LogError("Online payment {OnlinePaymentId}: paid session {SessionId} has no amount or PaymentIntent; not recorded.", payment.OnlinePaymentId, session.Id);
            return;
        }

        OnlinePaymentRecording result = await _accountsReceivableRepository.RecordOnlinePaymentAsync(organizationId, payment.CustomerId, payment.OnlinePaymentId, method, amount, _calendar.Today(), session.PaymentIntentId, payment.InvoiceIds, payment.OrderId);
        if (result == OnlinePaymentRecording.AlreadyRecorded)
        {
            return;
        }

        _logger.LogInformation("Online payment {OnlinePaymentId} of {Amount} ({Method}) recorded for dealer {CustomerId}.", payment.OnlinePaymentId, amount, method, payment.CustomerId);

        if (payment.OrderId is Guid orderId && result != OnlinePaymentRecording.RecordedAndOrderCompleted)
        {
            _logger.LogWarning("Order {OrderId} was paid ({Amount}) after it stopped awaiting payment; the money is credit on dealer {CustomerId}'s account.", orderId, amount, payment.CustomerId);
        }

        // A paid pay-first order now has its invoice (marked paid): email it, as an on-account order's is emailed when placed.
        if (result == OnlinePaymentRecording.RecordedAndOrderCompleted && payment.OrderId is Guid paidOrderId && _invoiceOptions.EmailDealerInvoices)
        {
            _ = Task.Run(() => _invoiceService.EmailDealerInvoiceAsync(organizationId, payment.CustomerId, paidOrderId));
        }
    }

    /// <summary>Our checkout behind a session, if it's ours and was charged on the account the event came from.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="stripeAccountId">The account the event came from.</param>
    /// <param name="session">Stripe's session.</param>
    /// <returns>The checkout, or null.</returns>
    private async Task<OnlinePaymentEntity?> FindSessionPaymentAsync(Guid organizationId, string stripeAccountId, Session session)
    {
        if (!Guid.TryParse(session.ClientReferenceId, out Guid onlinePaymentId))
        {
            return null;
        }

        OnlinePaymentEntity? payment = await _repository.GetAsync(organizationId, onlinePaymentId);
        if (payment is null || payment.StripeAccountId != stripeAccountId || (payment.CheckoutSessionId is not null && payment.CheckoutSessionId != session.Id))
        {
            _logger.LogWarning("Stripe session {SessionId} on {StripeAccountId} doesn't match a checkout of org {OrganizationId}; ignored.", session.Id, stripeAccountId, organizationId);
            return null;
        }

        return payment;
    }

    /// <summary>The org's connected account, if dealers can be charged on it right now.</summary>
    /// <param name="organizationId">The org.</param>
    /// <returns>The account, or null.</returns>
    private async Task<PaymentAccountEntity?> GetUsableAccountAsync(Guid organizationId)
    {
        if (!_options.IsConfigured())
        {
            return null;
        }

        PaymentAccountEntity? account = await _repository.GetAccountAsync(organizationId);
        if (account is null || !account.ChargesEnabled || account.Livemode != _options.IsLiveMode())
        {
            return null;
        }

        return account;
    }

    /// <summary>Revokes GekkoSuite's access to a Stripe account; already revoked is fine.</summary>
    /// <param name="stripeAccountId">acct_...</param>
    /// <returns>A task.</returns>
    private async Task TryRevokeAsync(string stripeAccountId)
    {
        try
        {
            await _stripe.DisconnectAsync(stripeAccountId);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Revoking access to Stripe account {StripeAccountId} failed (it may already be revoked).", stripeAccountId);
        }
    }

    /// <summary>
    /// Asks Stripe how a still-open checkout ended and applies it exactly as the webhook would have: paid → recorded
    /// (and a pay-first order completed), bank payment started → processing, expired → ended (and a pay-first order
    /// cancelled). Webhooks stay the main path; this covers one that's late, lost, or (in development) not forwarded.
    /// Safe to repeat: recording and cancelling only ever happen once.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="payment">The checkout.</param>
    /// <returns>True if it changed.</returns>
    private async Task<bool> SyncWithStripeAsync(Guid organizationId, OnlinePaymentEntity payment)
    {
        if (payment.Status is not ("CREATED" or "PROCESSING") || payment.CheckoutSessionId is null || !_options.IsConfigured())
        {
            return false;
        }

        Session session;
        try
        {
            session = await _stripe.GetCheckoutAsync(payment.StripeAccountId, payment.CheckoutSessionId);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning("Couldn't check checkout {OnlinePaymentId} with Stripe: {Message}", payment.OnlinePaymentId, ex.Message);
            return false;
        }

        if (session.PaymentStatus == "paid")
        {
            // A bank payment that was processing has cleared; anything paid on the spot was a card.
            await RecordAsync(organizationId, payment, session, payment.Status == "PROCESSING" ? "ACH" : "CARD");
            _logger.LogInformation("Checkout {OnlinePaymentId} found paid when checked with Stripe (its webhook hadn't arrived).", payment.OnlinePaymentId);
            return true;
        }

        if (session.Status == "expired")
        {
            await HandleSessionEndedAsync(organizationId, payment.StripeAccountId, session, ["CREATED"], "EXPIRED", null);
            return true;
        }

        if (session.Status == "complete" && payment.Status == "CREATED")
        {
            return await _repository.SetStatusAsync(organizationId, payment.OnlinePaymentId, ["CREATED"], "PROCESSING", "ACH", session.PaymentIntentId, null);
        }

        return false;
    }

    /// <summary>Creates Stripe's page for a checkout record and stores it; marks the record failed if Stripe refuses.</summary>
    /// <param name="payment">The checkout record (already saved, status CREATED).</param>
    /// <param name="checkout">What to charge and where to return.</param>
    /// <returns>The session.</returns>
    private async Task<StripeCheckoutSession> OpenCheckoutAsync(OnlinePaymentEntity payment, StripeCheckoutRequest checkout)
    {
        StripeCheckoutSession session;
        try
        {
            session = await _stripe.CreateCheckoutAsync(payment.StripeAccountId, checkout);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe checkout for online payment {OnlinePaymentId} (org {OrganizationId}) failed.", payment.OnlinePaymentId, payment.OrganizationId);
            await _repository.SetStatusAsync(payment.OrganizationId, payment.OnlinePaymentId, ["CREATED"], "FAILED", null, null, "Checkout couldn't be started");
            throw new BadRequestException("The payment page couldn't be opened. Please try again in a few minutes.");
        }

        await _repository.SetCheckoutSessionAsync(payment.OrganizationId, payment.OnlinePaymentId, session.SessionId, session.Url);
        return session;
    }

    /// <summary>What a pay-first dealer sees when its supplier can't take card payments.</summary>
    /// <param name="organizationName">The supplier.</param>
    /// <returns>The message.</returns>
    private static string PayFirstUnavailableMessage(string organizationName)
    {
        return $"Your account with {organizationName} pays by card when ordering, but online payment isn't available right now. Contact {organizationName} to place an order.";
    }

    /// <summary>Throws when the server has no Stripe settings.</summary>
    private void RequireConfigured()
    {
        if (!_options.IsConfigured())
        {
            throw new BadRequestException("Online payments aren't set up on this GekkoSuite server yet. Ask your GekkoSuite administrator.");
        }
    }

    /// <summary>"1068", "1068, 1069" or "1068, 1069, 1070, 1071, 1072 and 3 more".</summary>
    /// <param name="numbers">Invoice numbers.</param>
    /// <returns>The list.</returns>
    private static string DescribeInvoices(List<string> numbers)
    {
        const int shown = 5;
        string list = string.Join(", ", numbers.Take(shown));
        return numbers.Count > shown ? $"{list} and {numbers.Count - shown} more" : list;
    }

    /// <summary>Signs who started a connection and until when, so the code Stripe sends back can only finish it for them.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="userId">The staff member.</param>
    /// <param name="expiresAt">When it stops being accepted.</param>
    /// <returns>The state.</returns>
    private string SignState(Guid organizationId, Guid userId, DateTimeOffset expiresAt)
    {
        string body = $"{organizationId:N}.{userId:N}.{expiresAt.ToUnixTimeSeconds()}.{Convert.ToHexString(RandomNumberGenerator.GetBytes(8))}";
        byte[] signature = HMACSHA256.HashData(_stateKey, Encoding.UTF8.GetBytes(body));
        return $"{body}.{WebEncoders.Base64UrlEncode(signature)}";
    }

    /// <summary>Checks a returned state: our signature, the same org and user, not expired.</summary>
    /// <param name="state">The state.</param>
    /// <param name="organizationId">The caller's org.</param>
    /// <param name="userId">The caller.</param>
    /// <returns>Whether it's valid.</returns>
    private bool VerifyState(string? state, Guid organizationId, Guid userId)
    {
        string[] parts = (state ?? string.Empty).Split('.');
        if (parts.Length != 5)
        {
            return false;
        }

        string body = string.Join('.', parts.Take(4));
        byte[] expected = HMACSHA256.HashData(_stateKey, Encoding.UTF8.GetBytes(body));
        byte[] actual;
        try
        {
            actual = WebEncoders.Base64UrlDecode(parts[4]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            return false;
        }

        return parts[0] == organizationId.ToString("N") && parts[1] == userId.ToString("N") && long.TryParse(parts[2], out long expires) && DateTimeOffset.UtcNow.ToUnixTimeSeconds() <= expires;
    }
}
