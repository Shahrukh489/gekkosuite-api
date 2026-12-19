namespace GekkoSuite.Api.Entities;

/// <summary>An organization's stored logo (organization_logo): the re-encoded image and its version.</summary>
public class OrganizationLogoEntity
{
    /// <summary>The organization the logo belongs to.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The image bytes, as BrandingService re-encoded them.</summary>
    public byte[] Image { get; set; } = [];

    /// <summary>The image's MIME type (image/png).</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Width in pixels.</summary>
    public int Width { get; set; }

    /// <summary>Height in pixels.</summary>
    public int Height { get; set; }

    /// <summary>When it was uploaded; also the logo's version in its URL.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>An organization logo's size and upload time, without the image (for emails).</summary>
public class OrganizationLogoInfoEntity
{
    /// <summary>LIGHT or DARK.</summary>
    public string Variant { get; set; } = string.Empty;

    /// <summary>Width in pixels.</summary>
    public int Width { get; set; }

    /// <summary>Height in pixels.</summary>
    public int Height { get; set; }

    /// <summary>When it was uploaded (the cache-busting version in its URL).</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
