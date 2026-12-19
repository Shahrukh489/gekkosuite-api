using System.Globalization;

using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class InvoiceService : IInvoiceService
{
    private static readonly CultureInfo Money = CultureInfo.GetCultureInfo("en-US");

    private readonly IDealerAuthRepository _dealerAuthRepository;
    private readonly IDealerRepository _dealerRepository;
    private readonly IBrandingRepository _brandingRepository;
    private readonly IEmailSender _emailSender;
    private readonly IEmailBranding _emailBranding;
    private readonly IAccountsReceivableService _accountsReceivableService;
    private readonly BusinessCalendar _calendar;
    private readonly ILogger<InvoiceService> _logger;

    public InvoiceService(IDealerAuthRepository dealerAuthRepository, IDealerRepository dealerRepository, IBrandingRepository brandingRepository, IEmailSender emailSender, IEmailBranding emailBranding, IAccountsReceivableService accountsReceivableService, BusinessCalendar calendar, ILogger<InvoiceService> logger)
    {
        _dealerAuthRepository = dealerAuthRepository;
        _dealerRepository = dealerRepository;
        _brandingRepository = brandingRepository;
        _emailSender = emailSender;
        _emailBranding = emailBranding;
        _accountsReceivableService = accountsReceivableService;
        _calendar = calendar;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<InvoicePdfDto?> GetDealerInvoiceAsync(Guid contactId, Guid orderId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        InvoiceDocumentDto? invoice = await BuildDealerInvoiceAsync(dealer.OrganizationId, dealer.CustomerId, orderId);
        if (invoice is null)
        {
            return null;
        }

        return new InvoicePdfDto { FileName = FileNameFor(invoice), Content = InvoicePdfRenderer.Render(invoice) };
    }

    /// <inheritdoc />
    public async Task<InvoicePdfDto?> GetStaffInvoiceAsync(Guid organizationId, Guid orderId)
    {
        Guid? customerId = await _dealerRepository.GetDealerOrderCustomerIdAsync(organizationId, orderId);
        if (customerId is null)
        {
            return null;
        }

        InvoiceDocumentDto? invoice = await BuildDealerInvoiceAsync(organizationId, customerId.Value, orderId);
        if (invoice is null)
        {
            return null;
        }

        return new InvoicePdfDto { FileName = FileNameFor(invoice), Content = InvoicePdfRenderer.Render(invoice) };
    }

    /// <inheritdoc />
    public async Task<bool> EmailDealerInvoiceAsync(Guid organizationId, Guid customerId, Guid orderId)
    {
        try
        {
            InvoicePartiesEntity? parties = await _dealerRepository.GetInvoicePartiesAsync(organizationId, customerId, orderId);
            InvoiceDocumentDto? invoice = await BuildDealerInvoiceAsync(organizationId, customerId, orderId);
            if (parties is null || invoice is null)
            {
                _logger.LogError("Invoice for dealer order {OrderId} couldn't be built for emailing.", orderId);
                return false;
            }

            byte[] pdf = InvoicePdfRenderer.Render(invoice);
            AccountEmails.Message email = OrderEmails.DealerInvoice(parties.PlacedByName, invoice.SellerName, invoice.InvoiceNumber, $"${invoice.Total.ToString("N2", Money)}", invoice.TermsLabel, await _emailBranding.GetLogoAsync(organizationId));
            var attachment = new EmailAttachment(FileNameFor(invoice), "application/pdf", pdf);

            bool sent = await _emailSender.SendAsync(parties.PlacedByEmail, parties.PlacedByName, email.Subject, email.Html, email.Text, [attachment]);
            if (!sent)
            {
                _logger.LogWarning("Invoice for dealer order {OrderId} wasn't emailed; the dealer can still download it.", orderId);
            }

            return sent;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Emailing the invoice for dealer order {OrderId} failed; the dealer can still download it.", orderId);
            return false;
        }
    }

    /// <summary>
    /// Gathers one dealer order's invoice: lines and totals from the order, seller and buyer from its parties,
    /// the seller's logo if it has one. Every query is scoped to the org and the dealer business.
    /// </summary>
    /// <param name="organizationId">The dealer's org.</param>
    /// <param name="customerId">The dealer business.</param>
    /// <param name="orderId">The order.</param>
    /// <returns>The invoice, or null if the order isn't this dealer's.</returns>
    private async Task<InvoiceDocumentDto?> BuildDealerInvoiceAsync(Guid organizationId, Guid customerId, Guid orderId)
    {
        DealerOrderEntity? order = await _dealerRepository.GetOrderAsync(organizationId, customerId, orderId);
        // An order still awaiting approval (over the credit limit) isn't an invoice yet, and a declined one never was.
        if (order is null || order.ApprovalStatus is "PENDING" or "REJECTED")
        {
            return null;
        }

        InvoicePartiesEntity? parties = await _dealerRepository.GetInvoicePartiesAsync(organizationId, customerId, orderId);
        if (parties is null)
        {
            return null;
        }

        // Invoices are printed on white: always the main logo.
        OrganizationLogoEntity? logo = await _brandingRepository.GetLogoAsync(organizationId, LogoVariant.LIGHT);

        // An order billed on account is an invoice on the dealer's account: paid, balance and due date come from
        // there (payments recorded against it), plus the account's overall balance. Anything else was paid at
        // the time of the sale.
        DealerAccountDto? account = order.PaymentMethod == PaymentMethod.ACCOUNT ? await _accountsReceivableService.GetAccountAsync(organizationId, customerId) : null;
        ArInvoiceDto? accountInvoice = account?.Invoices.FirstOrDefault(invoice => invoice.OrderId == orderId);
        decimal paid = accountInvoice?.Paid ?? (order.PaymentMethod == PaymentMethod.ACCOUNT ? 0m : order.Total);

        return new InvoiceDocumentDto
        {
            SellerLogo = logo?.Image,
            SellerName = parties.OrganizationName,
            SellerLines = NonBlank(parties.StoreAddress, CityLine(parties.StoreCity, parties.StoreState, parties.StorePostalCode), parties.StorePhone, parties.StoreEmail),
            InvoiceNumber = order.OrderNumber,
            InvoiceDate = (accountInvoice?.InvoiceDate ?? _calendar.DateOf(order.CreatedAt)).ToString("M/d/yyyy", Money),
            DueDate = accountInvoice?.DueDate.ToString("M/d/yyyy", Money) ?? string.Empty,
            AccountBalanceLine = account is null ? string.Empty : $"Account Balance As Of {account.AsOf.ToString("M/d/yyyy", Money)}: ${account.Balance.ToString("N2", Money)}",
            BillToLines = NonBlank(parties.LegalBusinessName ?? parties.CustomerName, $"Attn: {parties.PlacedByName}", parties.AddressLine1, parties.AddressLine2, CityLine(parties.City, parties.State, parties.PostalCode), parties.Country),
            CustomerPhone = parties.CustomerPhone ?? string.Empty,
            TermsLabel = BillingTermsRules.Label(parties.BillingTerms),
            PlacedBy = parties.PlacedByName,
            PurchaseOrderNumber = order.PurchaseOrderNumber ?? string.Empty,
            Lines = order.Lines.Select(line => new InvoiceLineDto { StockCode = line.Sku ?? string.Empty, Description = line.Name, Quantity = line.Quantity, Price = line.UnitPrice, Extended = line.Quantity * line.UnitPrice }).ToList(),
            Subtotal = order.Subtotal,
            Tax = order.TaxTotal,
            Shipping = 0m,
            Total = order.Total,
            Paid = paid,
            Balance = accountInvoice?.Balance ?? order.Total - paid,
            TermsNote = TermsNote(parties.BillingTerms),
            IsVoid = order.Status == OrderStatus.VOIDED,
        };
    }

    /// <summary>The download/attachment name.</summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>e.g. Invoice-1061.pdf.</returns>
    private static string FileNameFor(InvoiceDocumentDto invoice)
    {
        string safeNumber = new(invoice.InvoiceNumber.Where(char.IsLetterOrDigit).ToArray());
        return $"Invoice-{safeNumber}.pdf";
    }

    /// <summary>"City, ST 12345", or empty when all three are blank.</summary>
    /// <param name="city">City.</param>
    /// <param name="state">State.</param>
    /// <param name="postalCode">Postal code.</param>
    /// <returns>The line.</returns>
    private static string CityLine(string? city, string? state, string? postalCode)
    {
        string cityState = string.Join(", ", new[] { city, state }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return string.Join("  ", new[] { cityState, postalCode }.Where(part => !string.IsNullOrWhiteSpace(part)));
    }

    /// <summary>The non-blank values, trimmed.</summary>
    /// <param name="values">Candidate lines.</param>
    /// <returns>The lines worth printing.</returns>
    private static List<string> NonBlank(params string?[] values)
    {
        return values.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()).ToList();
    }

    /// <summary>The payment-terms sentence at the foot of the invoice.</summary>
    /// <param name="billingTerms">The dealer's billing-terms code.</param>
    /// <returns>The sentence; empty if the dealer has no terms.</returns>
    private static string TermsNote(string? billingTerms)
    {
        return billingTerms switch
        {
            "DUE_ON_RECEIPT" => "Terms: payment is due on receipt of this invoice.",
            "NET_15" => "Terms: total amount due is within 15 days of the invoice date.",
            "NET_30" => "Terms: total amount due is within 30 days of the invoice date.",
            "NET_60" => "Terms: total amount due is within 60 days of the invoice date.",
            _ => string.Empty,
        };
    }
}
