namespace GekkoSuite.Api.Entities;

/// <summary>An org's at-a-glance summary for a selected period — the same shape as a store's, but
/// rolled up across every store in the org.</summary>
public class OrganizationDashboardSummaryEntity
{
    /// <summary>Sum of completed sales within the selected period, across every store.</summary>
    public decimal Sales { get; set; }

    /// <summary>Count of completed sales within the selected period, across every store.</summary>
    public int Transactions { get; set; }

    /// <summary>Total units sold within the selected period, across every line of every completed sale
    /// at every store.</summary>
    public int ItemsSold { get; set; }

    /// <summary>Sum of the cash portion of completed sales within the selected period, across every
    /// store — includes the cash leg of SPLIT sales, not just CASH-tendered ones.</summary>
    public decimal CashSalesTotal { get; set; }

    /// <summary>Sum of the card portion of completed sales within the selected period, across every
    /// store — includes the card leg of SPLIT sales, not just CARD-tendered ones.</summary>
    public decimal CardSalesTotal { get; set; }

    /// <summary>Sales bucketed across the selected period (hourly for TODAY, daily for WEEK/MONTH),
    /// across every store, for a trend chart.</summary>
    public List<DashboardChartPointEntity> ChartPoints { get; set; } = [];

    /// <summary>The org's most recent completed sales (not limited to the selected period), newest
    /// first, across every store.</summary>
    public List<OrgRecentSaleEntity> RecentSales { get; set; } = [];
}
