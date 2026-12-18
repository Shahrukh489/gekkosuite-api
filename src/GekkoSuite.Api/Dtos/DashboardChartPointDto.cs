using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Dtos;

public class DashboardChartPointDto
{
    /// <summary>The bucket's start.</summary>
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>Sum of completed sales within this bucket.</summary>
    public decimal Sales { get; set; }

    /// <summary>Map from DashboardChartPointEntity to DashboardChartPointDto.</summary>
    public static DashboardChartPointDto FromEntity(DashboardChartPointEntity entity)
    {
        return new DashboardChartPointDto()
        {
            Timestamp = entity.Timestamp,
            Sales = entity.Sales,
        };
    }
}
