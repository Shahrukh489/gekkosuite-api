namespace GekkoSuite.Api.Entities;

/// <summary>A store's at-a-glance summary for a selected period, derived from its own sales_order rows.</summary>
public class DashboardSummaryEntity
{
    /// <summary>Sum of completed sales within the selected period.</summary>
    public decimal Sales { get; set; }

    /// <summary>Count of completed sales within the selected period.</summary>
    public int Transactions { get; set; }

    /// <summary>Total units sold within the selected period, across every line of every completed sale.</summary>
    public int ItemsSold { get; set; }

    /// <summary>Sum of the cash portion of completed sales within the selected period — includes the
    /// cash leg of SPLIT sales, not just CASH-tendered ones.</summary>
    public decimal CashSalesTotal { get; set; }

    /// <summary>Sum of the card portion of completed sales within the selected period — includes the
    /// card leg of SPLIT sales, not just CARD-tendered ones.</summary>
    public decimal CardSalesTotal { get; set; }

    /// <summary>Sales bucketed across the selected period (hourly for TODAY, daily for WEEK/MONTH), for
    /// a trend chart.</summary>
    public List<DashboardChartPointEntity> ChartPoints { get; set; } = [];

    /// <summary>The store's most recent completed sales (not limited to the selected period), newest first.</summary>
    public List<RecentSaleEntity> RecentSales { get; set; } = [];
}
