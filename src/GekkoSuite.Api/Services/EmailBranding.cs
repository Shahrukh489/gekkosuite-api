using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Picks the logo for an organization's emails (docs/branding.md): its main logo, drawn for light backgrounds like an
/// email's white header; failing that, its dark-background logo on a dark tile. The image is the public
/// /branding/{id}/logo URL on the API, so mail apps load it like any web image.
/// </summary>
public class EmailBranding : IEmailBranding
{
    // The header's logo box: never taller or wider than this, shape kept.
    private const int MaxWidth = 200;
    private const int MaxHeight = 48;

    private readonly IBrandingRepository _brandingRepository;
    private readonly EmailOptions _emailOptions;
    private readonly ILogger<EmailBranding> _logger;

    public EmailBranding(IBrandingRepository brandingRepository, EmailOptions emailOptions, ILogger<EmailBranding> logger)
    {
        _brandingRepository = brandingRepository;
        _emailOptions = emailOptions;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<EmailLayout.Logo?> GetLogoAsync(Guid organizationId)
    {
        var apiUrl = _emailOptions.ApiPublicUrl.TrimEnd('/');
        if (apiUrl.Length == 0)
        {
            return null;
        }

        try
        {
            List<OrganizationLogoInfoEntity> logos = (await _brandingRepository.GetLogoInfoAsync(organizationId)).ToList();
            OrganizationLogoInfoEntity? light = logos.FirstOrDefault(logo => logo.Variant == nameof(LogoVariant.LIGHT));
            OrganizationLogoInfoEntity? chosen = light ?? logos.FirstOrDefault(logo => logo.Variant == nameof(LogoVariant.DARK));
            if (chosen is null || chosen.Width <= 0 || chosen.Height <= 0)
            {
                return null;
            }

            var variant = chosen == light ? LogoVariant.LIGHT : LogoVariant.DARK;
            var scale = Math.Min((double)MaxWidth / chosen.Width, (double)MaxHeight / chosen.Height);
            var width = Math.Max(1, (int)Math.Round(chosen.Width * scale));
            var height = Math.Max(1, (int)Math.Round(chosen.Height * scale));

            return new EmailLayout.Logo($"{apiUrl}{BrandingPaths.LogoPath(organizationId, chosen.UpdatedAt, variant)}", variant == LogoVariant.DARK, width, height);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't look up the email logo for organization {OrganizationId}; sending with its name instead.", organizationId);
            return null;
        }
    }
}
