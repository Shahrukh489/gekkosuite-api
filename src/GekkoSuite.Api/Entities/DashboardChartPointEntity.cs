namespace GekkoSuite.Api.Entities;

/// <summary>One point on a dashboard's sales trend line — a bucket's start (hour for TODAY, day for
/// WEEK/MONTH) and the sales total within it.</summary>
public class DashboardChartPointEntity
{
    /// <summary>The bucket's start (stored UTC).</summary>
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>Sum of completed sales within this bucket.</summary>
    public decimal Sales { get; set; }
}
