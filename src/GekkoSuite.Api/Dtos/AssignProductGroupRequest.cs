namespace GekkoSuite.Api.Dtos;

/// <summary>
/// Turns an existing standalone product into a variant — joins an existing group (<see cref="GroupId"/>)
/// or creates a new one together with this product becoming its first variant (<see cref="NewGroup"/>).
/// Only ever moves a product out of "standalone"; moving a variant between groups is not supported.
/// </summary>
public class AssignProductGroupRequest
{
    /// <summary>Joins this product to an existing group. Mutually exclusive with <see cref="NewGroup"/>.</summary>
    public Guid? GroupId { get; set; }

    /// <summary>Creates a new group and makes this product its first variant. Mutually exclusive with <see cref="GroupId"/>.</summary>
    public CreateProductGroupRequest? NewGroup { get; set; }

    /// <summary>This variant's own value along the group's first dimension, e.g. "Vanilla"; optional.</summary>
    public string? VariantOptionOneValue { get; set; }

    /// <summary>This variant's own value along the group's second dimension; optional.</summary>
    public string? VariantOptionTwoValue { get; set; }

    /// <summary>This variant's own value along the group's third dimension; optional.</summary>
    public string? VariantOptionThreeValue { get; set; }
}
