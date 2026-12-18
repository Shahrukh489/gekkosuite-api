using System.Data;

using Dapper;

namespace GekkoSuite.Api.Repositories;

/// <summary>
/// Maps Postgres DATE columns to and from DateOnly. Npgsql hands Dapper a DateTime for a date column, and
/// Dapper won't convert that to DateOnly itself (the same gap as timestamptz → DateTimeOffset).
/// </summary>
public class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    /// <summary>Writes a DateOnly parameter as a date.</summary>
    /// <param name="parameter">The parameter.</param>
    /// <param name="value">The date.</param>
    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value;
    }

    /// <summary>Reads a date column.</summary>
    /// <param name="value">What the driver returned (DateTime or DateOnly).</param>
    /// <returns>The date.</returns>
    public override DateOnly Parse(object value)
    {
        return value switch
        {
            DateOnly date => date,
            DateTime dateTime => DateOnly.FromDateTime(dateTime),
            _ => DateOnly.Parse(value.ToString()!, System.Globalization.CultureInfo.InvariantCulture),
        };
    }
}
