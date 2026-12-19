using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class DealerApprovalService : IDealerApprovalService
{
    private readonly IAccountsReceivableRepository _repository;
    private readonly IInvoiceService _invoiceService;
    private readonly IEmailSender _emailSender;
    private readonly IEmailBranding _emailBranding;
    private readonly BusinessCalendar _calendar;
    private readonly InvoiceOptions _invoiceOptions;
    private readonly ILogger<DealerApprovalService> _logger;

    public DealerApprovalService(IAccountsReceivableRepository repository, IInvoiceService invoiceService, IEmailSender emailSender, IEmailBranding emailBranding, BusinessCalendar calendar, InvoiceOptions invoiceOptions, ILogger<DealerApprovalService> logger)
    {
        _repository = repository;
        _invoiceService = invoiceService;
        _emailSender = emailSender;
        _emailBranding = emailBranding;
        _calendar = calendar;
        _invoiceOptions = invoiceOptions;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<List<PendingDealerOrderDto>> GetPendingOrdersAsync(Guid organizationId, Guid? customerId)
    {
        IEnumerable<PendingDealerOrderEntity> orders = await _repository.GetPendingOrdersAsync(organizationId, customerId);
        return orders.Select(PendingDealerOrderDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<bool> ApproveAsync(Guid organizationId, Guid orderId, Guid userId, OrderDecisionRequest request)
    {
        PendingDealerOrderEntity? order = await _repository.GetPendingOrderAsync(organizationId, orderId);
        if (order is null)
        {
            return false;
        }

        // Dated the day it's approved, so the dealer's payment terms start when the order actually goes ahead.
        DateOnly invoiceDate = _calendar.Today();
        DateOnly dueDate = invoiceDate.AddDays(BillingTermsRules.DaysToPay(order.BillingTerms));
        string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note?.Length > 500)
        {
            throw new BadRequestException("The note can be at most 500 characters.");
        }

        if (!await _repository.ApproveOrderAsync(organizationId, order.CustomerId, orderId, userId, note, invoiceDate, dueDate))
        {
            return false;
        }

        _logger.LogInformation("Dealer order {OrderId} approved by user {UserId}.", orderId, userId);

        if (_invoiceOptions.EmailDealerInvoices)
        {
            _ = Task.Run(() => _invoiceService.EmailDealerInvoiceAsync(organizationId, order.CustomerId, orderId));
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> RejectAsync(Guid organizationId, Guid orderId, Guid userId, OrderDecisionRequest request)
    {
        string reason = request.Note?.Trim() ?? string.Empty;
        if (reason.Length == 0)
        {
            throw new BadRequestException("Give a reason for declining. The dealer is sent it by email.");
        }

        if (reason.Length > 500)
        {
            throw new BadRequestException("The reason can be at most 500 characters.");
        }

        PendingDealerOrderEntity? order = await _repository.GetPendingOrderAsync(organizationId, orderId);
        if (order is null || !await _repository.RejectOrderAsync(organizationId, orderId, userId, reason))
        {
            return false;
        }

        _logger.LogInformation("Dealer order {OrderId} declined by user {UserId}: {Reason}", orderId, userId, reason);

        // Off the request, like invoice emails: the decision stands whether or not mail is up.
        _ = Task.Run(async () =>
        {
            try
            {
                AccountEmails.Message email = OrderEmails.DealerOrderDeclined(order.PlacedByName, order.OrganizationName, order.OrderNumber, reason, await _emailBranding.GetLogoAsync(organizationId));
                await _emailSender.SendAsync(order.PlacedByEmail, order.PlacedByName, email.Subject, email.Html, email.Text);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Couldn't email the decline of dealer order {OrderId}.", orderId);
            }
        });

        return true;
    }
}
