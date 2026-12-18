using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Dtos;

public class RegisterSessionReceiptDto
{
    /// <summary>The order's id.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Human-readable receipt number.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>When the sale was made (stored UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>How the sale was paid.</summary>
    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>What the customer paid.</summary>
    public decimal Total { get; set; }

    /// <summary>Map from RegisterSessionReceiptEntity to RegisterSessionReceiptDto.</summary>
    public static RegisterSessionReceiptDto FromEntity(RegisterSessionReceiptEntity entity)
    {
        return new RegisterSessionReceiptDto()
        {
            OrderId = entity.OrderId,
            OrderNumber = entity.OrderNumber,
            CreatedAt = entity.CreatedAt,
            PaymentMethod = entity.PaymentMethod,
            Total = entity.Total,
        };
    }
}

public class RegisterSessionSummaryDto
{
    /// <summary>The register session this summarizes.</summary>
    public RegisterSessionDto Session { get; set; } = null!;

    /// <summary>Sum of completed sales paid by cash during this session.</summary>
    public decimal CashSalesTotal { get; set; }

    /// <summary>Sum of completed sales paid by card during this session — the figure that should match
    /// the card terminal's own end-of-day batch settlement.</summary>
    public decimal CardSalesTotal { get; set; }

    /// <summary>Count of completed sales during this session, cash and card combined.</summary>
    public int TransactionCount { get; set; }

    /// <summary>opening_float + cash sales (refunds aren't subtracted yet — returns aren't built).</summary>
    public decimal ExpectedCash { get; set; }

    /// <summary>Session.ClosingCountedCash - ExpectedCash, once the session has a counted close; null until then.</summary>
    public decimal? Variance { get; set; }

    /// <summary>Every completed sale during this session, newest first.</summary>
    public List<RegisterSessionReceiptDto> Receipts { get; set; } = [];

    /// <summary>Composes a RegisterSessionEntity (already fetched by the caller) with its summary into
    /// the client-facing DTO.</summary>
    public static RegisterSessionSummaryDto FromEntities(RegisterSessionEntity session, RegisterSessionSummaryEntity summary)
    {
        return new RegisterSessionSummaryDto()
        {
            Session = RegisterSessionDto.FromEntity(session),
            CashSalesTotal = summary.CashSalesTotal,
            CardSalesTotal = summary.CardSalesTotal,
            TransactionCount = summary.TransactionCount,
            ExpectedCash = summary.ExpectedCash,
            Variance = session.ClosingCountedCash.HasValue ? session.ClosingCountedCash.Value - summary.ExpectedCash : null,
            Receipts = summary.Receipts.Select(RegisterSessionReceiptDto.FromEntity).ToList(),
        };
    }
}
