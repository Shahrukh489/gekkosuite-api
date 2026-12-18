using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class PaymentLineDto
{
    /// <summary>How this line was paid — CASH or CARD, never SPLIT.</summary>
    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>How much of the order total this tender covers.</summary>
    public decimal Amount { get; set; }

    /// <summary>Cash only: what was physically handed over, for change-due. Null for card.</summary>
    public decimal? Tendered { get; set; }

    /// <summary>Map from SalesOrderPaymentEntity to PaymentLineDto.</summary>
    public static PaymentLineDto FromEntity(SalesOrderPaymentEntity entity)
    {
        return new PaymentLineDto()
        {
            PaymentMethod = entity.PaymentMethod,
            Amount = entity.Amount,
            Tendered = entity.Tendered,
        };
    }
}
