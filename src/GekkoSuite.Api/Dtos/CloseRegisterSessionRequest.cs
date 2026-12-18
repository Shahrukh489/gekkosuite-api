namespace GekkoSuite.Api.Dtos;

public class CloseRegisterSessionRequest
{
    /// <summary>The counted final cash, client-computed from Breakdown; re-verified server-side.</summary>
    public decimal CountedCash { get; set; }

    /// <summary>Denomination -> count, must sum to CountedCash.</summary>
    public Dictionary<string, int> Breakdown { get; set; } = [];
}
