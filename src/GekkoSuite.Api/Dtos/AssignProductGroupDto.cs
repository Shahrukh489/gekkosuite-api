namespace GekkoSuite.Api.Dtos;

public class AssignProductGroupDto
{
    /// <summary>The tenant the store belongs to (from the caller's token).</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The store the product belongs to.</summary>
    public Guid StoreId { get; set; }

    /// <summary>The standalone product being turned into a variant.</summary>
    public Guid ProductId { get; set; }

    /// <summary>Joins this product to an existing group. Mutually exclusive with <see cref="NewGroup"/>.</summary>
    public Guid? GroupId { get; set; }

    /// <summary>Creates a new group and makes this product its first variant. Mutually exclusive with <see cref="GroupId"/>.</summary>
    public CreateProductGroupDto? NewGroup { get; set; }

    /// <summary>This variant's own value along the group's first dimension; optional.</summary>
    public string? VariantOptionOneValue { get; set; }

    /// <summary>This variant's own value along the group's second dimension; optional.</summary>
    public string? VariantOptionTwoValue { get; set; }

    /// <summary>This variant's own value along the group's third dimension; optional.</summary>
    public string? VariantOptionThreeValue { get; set; }
}
