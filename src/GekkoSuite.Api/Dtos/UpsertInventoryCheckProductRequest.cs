namespace GekkoSuite.Api.Dtos;

public class UpsertInventoryCheckProductRequest
{
    /// <summary>What staff physically counted for this product.</summary>
    public int CountedQty { get; set; }

    /// <summary>Optional free-text note for this line.</summary>
    public string? Note { get; set; }
}
