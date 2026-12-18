using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// An organization's logo (docs/branding.md). Staff with organization:edit upload or remove it; anyone can
/// fetch it by organization id, because the staff app, the dealer portal (before and after sign-in) and
/// emails all show it through a plain image URL that can't carry a token.
/// </summary>
[ApiController]
[Route("")]
public class BrandingController : BaseController
{
    // Allows the 2 MB file plus the multipart envelope around it.
    private const long MaxRequestBytes = IBrandingService.MaxUploadBytes + (64 * 1024);

    private readonly ILogger<BrandingController> _logger;
    private readonly IBrandingService _brandingService;

    public BrandingController(ILogger<BrandingController> logger, IBrandingService brandingService) : base(logger)
    {
        _logger = logger;
        _brandingService = brandingService;
    }

    /// <summary>
    /// Uploads (or replaces) the caller's organization logo: a PNG, JPEG or WebP under 2 MB, sent as the
    /// multipart field "file". It is stored re-encoded as a PNG of at most 512 × 512, with a solid white
    /// background removed and empty margins trimmed, unless the form field "removeBackground" is false.
    /// </summary>
    /// <param name="file">The image.</param>
    /// <param name="removeBackground">Remove a solid background box (default true): white for the main logo, dark for the dark one.</param>
    /// <param name="variant">"light" (the main logo, default) or "dark" (the logo for dark backgrounds).</param>
    /// <returns>The new logo's path.</returns>
    [HttpPut("organization/logo")]
    [EndpointName("UploadOrganizationLogo")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [Consumes("multipart/form-data")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OrganizationLogoResponse>> UploadLogoAsync(IFormFile? file, [FromForm] bool removeBackground = true, [FromQuery] string? variant = null)
    {
        try
        {
            if (!TryParseVariant(variant, out LogoVariant logoVariant))
            {
                return BadRequest(new { message = "variant must be light or dark." });
            }

            if (file is null || file.Length == 0)
            {
                return BadRequest(new { message = "Choose an image file to upload." });
            }

            if (file.Length > IBrandingService.MaxUploadBytes)
            {
                return BadRequest(new { message = "That file is too big. Upload an image under 2 MB." });
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer);

            OrganizationLogoResponse response = await _brandingService.SaveLogoAsync(User.GetOrganizationId(), User.GetUserId(), buffer.ToArray(), removeBackground, logoVariant);

            return Ok(response);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Removes one of the caller's organization logos. Succeeds even if there was none.</summary>
    /// <param name="variant">"light" (the main logo, default) or "dark".</param>
    /// <returns>A response with no logo path.</returns>
    [HttpDelete("organization/logo")]
    [EndpointName("DeleteOrganizationLogo")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OrganizationLogoResponse>> DeleteLogoAsync([FromQuery] string? variant = null)
    {
        try
        {
            if (!TryParseVariant(variant, out LogoVariant logoVariant))
            {
                return BadRequest(new { message = "variant must be light or dark." });
            }

            return Ok(await _brandingService.DeleteLogoAsync(User.GetOrganizationId(), logoVariant));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Serves an organization's logo to anyone. Clients use the versioned path the API hands out (?v=), which
    /// changes with every upload, so a versioned request is cached for a year; an unversioned one briefly.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="v">The logo version from its path; only affects caching.</param>
    /// <param name="variant">"light" (the main logo, default) or "dark".</param>
    /// <returns>The image, or 404 if the organization has no such logo.</returns>
    [HttpGet("branding/{organizationId:guid}/logo")]
    [EndpointName("GetOrganizationLogo")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> GetLogoAsync(Guid organizationId, string? v, string? variant)
    {
        try
        {
            if (!TryParseVariant(variant, out LogoVariant logoVariant))
            {
                return NotFound();
            }

            OrganizationLogoFileDto? logo = await _brandingService.GetLogoAsync(organizationId, logoVariant);
            if (logo is null)
            {
                return NotFound();
            }

            // Served as an image and nothing else: no sniffing into another type, and no scripts even if opened directly.
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; sandbox";
            Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";
            Response.Headers[HeaderNames.CacheControl] = string.IsNullOrEmpty(v) ? "public, max-age=300" : "public, max-age=31536000, immutable";

            var etag = new EntityTagHeaderValue($"\"{logo.UpdatedAt.ToUnixTimeMilliseconds()}\"");

            return File(logo.Image, logo.ContentType, logo.UpdatedAt, etag);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>Reads the variant query value: none or "light" is the main logo, "dark" the one for dark backgrounds.</summary>
    /// <param name="value">The query value.</param>
    /// <param name="variant">The variant.</param>
    /// <returns>False for anything else.</returns>
    private static bool TryParseVariant(string? value, out LogoVariant variant)
    {
        variant = LogoVariant.LIGHT;
        if (string.IsNullOrEmpty(value) || value.Equals("light", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (value.Equals("dark", StringComparison.OrdinalIgnoreCase))
        {
            variant = LogoVariant.DARK;
            return true;
        }

        return false;
    }
}
