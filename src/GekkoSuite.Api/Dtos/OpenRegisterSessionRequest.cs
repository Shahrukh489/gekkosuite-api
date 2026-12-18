namespace GekkoSuite.Api.Dtos;

public class OpenRegisterSessionRequest
{
    /// <summary>The counted starting cash, client-computed from Breakdown; re-verified server-side
    /// rather than trusted, same as a sale's total is never taken from the client.</summary>
    public decimal OpeningFloat { get; set; }

    /// <summary>Denomination -> count, e.g. { "penny": 40, "bill_20": 15 }, must sum to OpeningFloat.</summary>
    public Dictionary<string, int> Breakdown { get; set; } = [];
}
