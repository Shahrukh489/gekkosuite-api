using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

public class OrganizationDashboardSummaryDto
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

    /// <summary>Sales bucketed across the selected period, across every store, for a trend chart.</summary>
    public List<DashboardChartPointDto> ChartPoints { get; set; } = [];

    /// <summary>The org's most recent completed sales (not limited to the selected period), newest
    /// first, across every store.</summary>
    public List<OrgRecentSaleDto> RecentSales { get; set; } = [];

    /// <summary>Map from OrganizationDashboardSummaryEntity to OrganizationDashboardSummaryDto.</summary>
    public static OrganizationDashboardSummaryDto FromEntity(OrganizationDashboardSummaryEntity entity)
    {
        return new OrganizationDashboardSummaryDto()
        {
            Sales = entity.Sales,
            Transactions = entity.Transactions,
            ItemsSold = entity.ItemsSold,
            CashSalesTotal = entity.CashSalesTotal,
            CardSalesTotal = entity.CardSalesTotal,
            ChartPoints = entity.ChartPoints.Select(DashboardChartPointDto.FromEntity).ToList(),
            RecentSales = entity.RecentSales.Select(OrgRecentSaleDto.FromEntity).ToList(),
        };
    }
}
