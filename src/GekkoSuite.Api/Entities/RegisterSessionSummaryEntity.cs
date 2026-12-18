namespace GekkoSuite.Api.Entities;

/// <summary>The closing-summary report for a register session: what the system expects, broken down by
/// tender, plus every receipt so staff can see the composition, not just a total (docs/register.md).
/// Deliberately flat (no nested session object) — RegisterService composes this with the
/// RegisterSessionEntity it already has to build the client-facing RegisterSessionSummaryDto.</summary>
public class RegisterSessionSummaryEntity
{
    /// <summary>The session's counted starting cash, carried through for ExpectedCash.</summary>
    public decimal OpeningFloat { get; set; }

    /// <summary>Sum of completed sales paid by cash during this session.</summary>
    public decimal CashSalesTotal { get; set; }

    /// <summary>Sum of completed sales paid by card during this session — the figure that should match
    /// the card terminal's own end-of-day batch settlement (docs/register.md: "batch report = credit
    /// total").</summary>
    public decimal CardSalesTotal { get; set; }

    /// <summary>Count of completed sales during this session, cash and card combined.</summary>
    public int TransactionCount { get; set; }

    /// <summary>opening_float + cash sales. Refunds aren't subtracted yet — docs/returns.md isn't
    /// built, so there's no refund data to include; a known, noted gap.</summary>
    public decimal ExpectedCash { get; set; }

    /// <summary>Every completed sale during this session, newest first.</summary>
    public List<RegisterSessionReceiptEntity> Receipts { get; set; } = [];
}
