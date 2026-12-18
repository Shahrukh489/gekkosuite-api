using System.Text.RegularExpressions;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public partial class AccountsReceivableService : IAccountsReceivableService
{
    private static readonly string[] Methods = ["CHECK", "ACH", "WIRE", "CASH", "CARD", "OTHER"];

    private readonly IAccountsReceivableRepository _repository;
    private readonly IDealerAuthRepository _dealerAuthRepository;
    private readonly BusinessCalendar _calendar;
    private readonly ILogger<AccountsReceivableService> _logger;

    public AccountsReceivableService(IAccountsReceivableRepository repository, IDealerAuthRepository dealerAuthRepository, BusinessCalendar calendar, ILogger<AccountsReceivableService> logger)
    {
        _repository = repository;
        _dealerAuthRepository = dealerAuthRepository;
        _calendar = calendar;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<DealerAccountDto?> GetAccountAsync(Guid organizationId, Guid customerId)
    {
        return await BuildAccountAsync(organizationId, customerId, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<DealerAccountDto?> GetPortalAccountAsync(Guid contactId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        return await BuildAccountAsync(dealer.OrganizationId, dealer.CustomerId, includeStaffFields: false);
    }

    /// <inheritdoc />
    public async Task<DealerAccountDto?> RecordPaymentAsync(Guid organizationId, Guid customerId, Guid userId, RecordPaymentRequest request)
    {
        if (await _repository.GetTermsAsync(organizationId, customerId) is null)
        {
            return null;
        }

        string method = (request.Method ?? string.Empty).Trim().ToUpperInvariant();
        if (!Methods.Contains(method))
        {
            throw new BadRequestException("Choose how it was paid: check, ACH, wire, cash, card or other.");
        }

        if (request.Amount <= 0 || request.Amount > 10_000_000m || decimal.Round(request.Amount, 2) != request.Amount)
        {
            throw new BadRequestException("Enter an amount greater than zero, in dollars and cents.");
        }

        DateOnly today = _calendar.Today();
        DateOnly receivedOn = request.ReceivedOn ?? today;
        if (receivedOn > today)
        {
            throw new BadRequestException("The date received can't be in the future.");
        }

        string? reference = Clean(request.Reference, 100, "Reference");
        string? notes = Clean(request.Notes, 1000, "Notes");

        // Payments are recorded, never processed here: a full card number has no business in these fields.
        if (LooksLikeCardNumber(reference) || LooksLikeCardNumber(notes))
        {
            throw new BadRequestException("Don't enter a full card number. For a card payment, put just the last 4 digits in the reference.");
        }

        var paymentId = Guid.NewGuid();
        await _repository.RecordPaymentAsync(organizationId, customerId, paymentId, method, request.Amount, receivedOn, reference, notes, userId);
        _logger.LogInformation("Payment {PaymentId} of {Amount} ({Method}) recorded for dealer {CustomerId} by user {UserId}.", paymentId, request.Amount, method, customerId, userId);

        return await BuildAccountAsync(organizationId, customerId, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<DealerAccountDto?> VoidPaymentAsync(Guid organizationId, Guid customerId, Guid paymentId, Guid userId, VoidPaymentRequest request)
    {
        string? reason = Clean(request.Reason, 500, "Reason");
        if (reason is null)
        {
            throw new BadRequestException("Say why the payment is being voided (e.g. \"check bounced\" or \"entered twice\").");
        }

        if (!await _repository.VoidPaymentAsync(organizationId, customerId, paymentId, userId, reason))
        {
            return null;
        }

        _logger.LogInformation("Payment {PaymentId} for dealer {CustomerId} voided by user {UserId}: {Reason}", paymentId, customerId, userId, reason);
        return await BuildAccountAsync(organizationId, customerId, includeStaffFields: true);
    }

    /// <inheritdoc />
    public async Task<string?> GetApprovalReasonAsync(Guid organizationId, Guid customerId, decimal orderTotal)
    {
        DealerAccountDto? account = await BuildAccountAsync(organizationId, customerId, includeStaffFields: false);
        if (account?.CreditLimit is not decimal limit)
        {
            return null;
        }

        decimal exposure = account.Balance + account.PendingApprovalTotal + orderTotal;
        if (exposure <= limit)
        {
            return null;
        }

        var money = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        string pending = account.PendingApprovalTotal > 0 ? $" + {account.PendingApprovalTotal.ToString("C", money)} awaiting approval" : string.Empty;
        return $"Over credit limit: balance {account.Balance.ToString("C", money)}{pending} + this order {orderTotal.ToString("C", money)} = {exposure.ToString("C", money)}, limit {limit.ToString("C", money)}.";
    }

    /// <summary>
    /// Reads a dealer's invoices and payments and works out every figure from them: each invoice's balance
    /// and status, the overall balance, credit, overdue amount and aging, all as of today in the business's
    /// time zone.
    /// </summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <param name="includeStaffFields">Include payment notes and who recorded them.</param>
    /// <returns>The account, or null if the dealer isn't the org's.</returns>
    private async Task<DealerAccountDto?> BuildAccountAsync(Guid organizationId, Guid customerId, bool includeStaffFields)
    {
        ArCustomerTermsEntity? terms = await _repository.GetTermsAsync(organizationId, customerId);
        if (terms is null)
        {
            return null;
        }

        List<ArInvoiceEntity> invoices = (await _repository.GetInvoicesAsync(organizationId, customerId)).ToList();
        List<ArPaymentEntity> payments = (await _repository.GetPaymentsAsync(organizationId, customerId)).ToList();
        decimal pendingApprovalTotal = await _repository.GetPendingApprovalTotalAsync(organizationId, customerId);
        DateOnly today = _calendar.Today();

        var account = new DealerAccountDto
        {
            TermsLabel = BillingTermsRules.Label(terms.BillingTerms),
            CreditLimit = terms.CreditLimit,
            PendingApprovalTotal = pendingApprovalTotal,
            AsOf = today,
        };

        foreach (ArInvoiceEntity invoice in invoices)
        {
            decimal balance = invoice.IsVoid ? 0m : invoice.Total - invoice.Paid;
            int daysOverdue = !invoice.IsVoid && balance > 0 && invoice.DueDate < today ? today.DayNumber - invoice.DueDate.DayNumber : 0;

            string status = invoice.IsVoid ? "VOID"
                : balance <= 0 ? "PAID"
                : daysOverdue > 0 ? "OVERDUE"
                : invoice.Paid > 0 ? "PARTIAL"
                : "OPEN";

            account.Invoices.Add(new ArInvoiceDto
            {
                InvoiceId = invoice.InvoiceId,
                OrderId = invoice.OrderId,
                InvoiceNumber = invoice.InvoiceNumber,
                InvoiceDate = invoice.InvoiceDate,
                DueDate = invoice.DueDate,
                Total = invoice.Total,
                Paid = invoice.IsVoid ? 0m : invoice.Paid,
                Balance = balance,
                Status = status,
                DaysOverdue = daysOverdue,
            });

            if (balance <= 0)
            {
                continue;
            }

            account.OpenInvoicesTotal += balance;
            if (daysOverdue == 0)
            {
                account.Aging.Current += balance;
            }
            else
            {
                account.OverdueTotal += balance;
                if (daysOverdue <= 30)
                {
                    account.Aging.Days1To30 += balance;
                }
                else if (daysOverdue <= 60)
                {
                    account.Aging.Days31To60 += balance;
                }
                else if (daysOverdue <= 90)
                {
                    account.Aging.Days61To90 += balance;
                }
                else
                {
                    account.Aging.Over90 += balance;
                }
            }
        }

        foreach (ArPaymentEntity payment in payments)
        {
            bool isVoided = payment.VoidedAt is not null;
            decimal applied = isVoided ? 0m : payment.Allocations.Sum(allocation => allocation.Amount);

            account.Payments.Add(new ArPaymentDto
            {
                PaymentId = payment.PaymentId,
                Method = payment.Method,
                Amount = payment.Amount,
                ReceivedOn = payment.ReceivedOn,
                Reference = payment.Reference,
                Applied = applied,
                Unapplied = isVoided ? 0m : payment.Amount - applied,
                Allocations = isVoided ? [] : payment.Allocations.Select(allocation => new ArAllocationDto { InvoiceId = allocation.InvoiceId, InvoiceNumber = allocation.InvoiceNumber, Amount = allocation.Amount }).ToList(),
                IsVoided = isVoided,
                VoidReason = payment.VoidReason,
                Notes = includeStaffFields ? payment.Notes : null,
                RecordedByName = includeStaffFields ? payment.RecordedByName : null,
                RecordedAt = payment.CreatedAt,
            });

            if (!isVoided)
            {
                account.UnappliedCredit += payment.Amount - applied;
            }
        }

        // Owed overall = what's open on invoices minus credit not yet applied to any.
        account.Balance = account.OpenInvoicesTotal - account.UnappliedCredit;
        return account;
    }

    /// <summary>Trims an optional text field; null when blank. Throws when it's too long.</summary>
    /// <param name="value">The input.</param>
    /// <param name="maxLength">Longest allowed.</param>
    /// <param name="label">Field name for the error.</param>
    /// <returns>The trimmed value or null.</returns>
    private static string? Clean(string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new BadRequestException($"{label} can be at most {maxLength} characters.");
        }

        return trimmed;
    }

    /// <summary>True when text contains 13–19 digits in a row (spaces and dashes allowed) that pass the Luhn check, as card numbers do.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether it holds something that looks like a card number.</returns>
    private static bool LooksLikeCardNumber(string? text)
    {
        if (text is null)
        {
            return false;
        }

        foreach (Match match in DigitRun().Matches(text))
        {
            string digits = new(match.Value.Where(char.IsDigit).ToArray());
            if (digits.Length is >= 13 and <= 19 && PassesLuhn(digits))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The Luhn checksum every card number satisfies.</summary>
    /// <param name="digits">Digits only.</param>
    /// <returns>Whether the checksum holds.</returns>
    private static bool PassesLuhn(string digits)
    {
        int sum = 0;
        bool doubleIt = false;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int digit = digits[i] - '0';
            if (doubleIt)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
            doubleIt = !doubleIt;
        }

        return sum % 10 == 0;
    }

    /// <summary>Runs of digits, possibly broken by spaces or dashes.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\d[\d \-]{11,}\d")]
    private static partial Regex DigitRun();
}
