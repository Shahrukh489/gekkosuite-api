using GekkoSuite.Api.Configurations;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Calendar dates as the business sees them: invoice dates, due dates and "today" for overdue checks are all
/// taken in Invoices:TimeZone (stores have no time zone of their own yet), so an evening order isn't dated
/// tomorrow and an invoice doesn't turn overdue at 6 pm.
/// </summary>
public class BusinessCalendar
{
    private readonly TimeZoneInfo _timeZone;

    public BusinessCalendar(InvoiceOptions options, ILogger<BusinessCalendar> logger)
    {
        // A typo here shouldn't take invoices down; fall back to UTC and say so once.
        try
        {
            _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            logger.LogError("Invoices:TimeZone '{TimeZone}' isn't a known time zone; business dates will use UTC.", options.TimeZone);
            _timeZone = TimeZoneInfo.Utc;
        }
    }

    /// <summary>The calendar date of a moment in the business's time zone.</summary>
    /// <param name="moment">The moment.</param>
    /// <returns>Its date there.</returns>
    public DateOnly DateOf(DateTimeOffset moment)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, _timeZone).DateTime);
    }

    /// <summary>Today's date in the business's time zone.</summary>
    /// <returns>Today.</returns>
    public DateOnly Today()
    {
        return DateOf(DateTimeOffset.UtcNow);
    }
}

/// <summary>What each billing-terms code (customer_business_detail.billing_terms) means.</summary>
public static class BillingTermsRules
{
    /// <summary>
    /// Whether a dealer must pay by card when ordering (docs/online-payments.md). Only net terms let a dealer
    /// order on account and pay later; due on receipt (or no terms) means pay first.
    /// </summary>
    /// <param name="billingTerms">DUE_ON_RECEIPT, NET_15, NET_30, NET_60, or null.</param>
    /// <returns>True unless the dealer has net terms.</returns>
    public static bool PaysAtCheckout(string? billingTerms)
    {
        return billingTerms is not ("NET_15" or "NET_30" or "NET_60");
    }

    /// <summary>Days from invoice date to due date.</summary>
    /// <param name="billingTerms">DUE_ON_RECEIPT, NET_15, NET_30, NET_60, or null (= due on receipt).</param>
    /// <returns>The days.</returns>
    public static int DaysToPay(string? billingTerms)
    {
        return billingTerms switch
        {
            "NET_15" => 15,
            "NET_30" => 30,
            "NET_60" => 60,
            _ => 0,
        };
    }

    /// <summary>The terms as printed, e.g. "Net 30".</summary>
    /// <param name="billingTerms">The code.</param>
    /// <returns>The label; empty if none.</returns>
    public static string Label(string? billingTerms)
    {
        return billingTerms switch
        {
            "DUE_ON_RECEIPT" => "Due on receipt",
            "NET_15" => "Net 15",
            "NET_30" => "Net 30",
            "NET_60" => "Net 60",
            _ => string.Empty,
        };
    }
}
