using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Net.Mime;

using GekkoSuite.Api.Auth;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// The platform console (docs/platform-console.md): GekkoSuite's own operators sign in here, see every client
/// organization's figures and onboard new ones. Separate from staff and dealer auth end to end.
/// </summary>
[ApiController]
[Route("platform")]
public class PlatformController : BaseController
{
    // The periods the console offers; anything else falls back to 30 days.
    private static readonly int[] AllowedPeriods = [7, 30, 90, 365];

    private readonly IPlatformAuthService _platformAuthService;
    private readonly IPlatformService _platformService;

    public PlatformController(ILogger<PlatformController> logger, IPlatformAuthService platformAuthService, IPlatformService platformService) : base(logger)
    {
        _platformAuthService = platformAuthService;
        _platformService = platformService;
    }

    /// <summary>
    /// Exchanges a platform admin's email + password for a console token. Rate-limited per IP; the login locks
    /// after repeated wrong passwords. Every failure is the same 401.
    /// </summary>
    /// <param name="request">The email and password.</param>
    /// <returns>The token.</returns>
    [HttpPost("auth/login")]
    [EndpointName("PlatformLogin")]
    [AllowAnonymous]
    [EnableRateLimiting(PlatformAuth.LoginRateLimitPolicy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> LoginAsync([FromBody] PlatformLoginRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password) || request.Email.Length > 254 || request.Password.Length > 128)
            {
                return BadRequest(new { message = "Email and password are required." });
            }

            LoginResponse? response = await _platformAuthService.LoginAsync(request.Email, request.Password);
            if (response is null)
            {
                return Unauthorized(new { message = "Incorrect email or password, or the account is temporarily locked after too many attempts." });
            }

            return Ok(response);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Says who a set-password link is for, so the page can greet them. 404 if it's invalid, used or expired.
    /// </summary>
    /// <param name="token">The secret from the link.</param>
    /// <returns>The admin's name and email.</returns>
    [HttpGet("auth/setup")]
    [EndpointName("CheckPlatformSetup")]
    [AllowAnonymous]
    [EnableRateLimiting(PlatformAuth.LoginRateLimitPolicy)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlatformSetupInfoDto>> CheckSetupAsync([FromQuery] string token)
    {
        try
        {
            PlatformSetupInfoDto? info = await _platformAuthService.CheckSetupAsync(token);
            if (info is null)
            {
                return NotFound(new { message = "This link is invalid, already used, or expired." });
            }

            return Ok(info);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Sets a platform admin's password from a one-time link.
    /// </summary>
    /// <param name="request">The link secret and the new password.</param>
    /// <returns>204, or 404 if the link is invalid, used or expired.</returns>
    [HttpPost("auth/set-password")]
    [EndpointName("CompletePlatformSetup")]
    [AllowAnonymous]
    [EnableRateLimiting(PlatformAuth.LoginRateLimitPolicy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CompleteSetupAsync([FromBody] PlatformSetPasswordRequest request)
    {
        try
        {
            if (!await _platformAuthService.CompleteSetupAsync(request.Token ?? string.Empty, request.Password ?? string.Empty))
            {
                return NotFound(new { message = "This link is invalid, already used, or expired." });
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// The signed-in platform admin.
    /// </summary>
    /// <returns>The admin.</returns>
    [HttpGet("auth/me")]
    [EndpointName("GetCurrentPlatformAdmin")]
    [PlatformAuthenticated]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PlatformAdminDto>> GetCurrentAdminAsync()
    {
        try
        {
            PlatformAdminDto? admin = await _platformAuthService.GetAdminAsync(CurrentAdminId());
            if (admin is null)
            {
                return Unauthorized();
            }

            return Ok(admin);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Every organization with its figures for the period, and the platform-wide totals.
    /// </summary>
    /// <param name="days">7, 30, 90 or 365.</param>
    /// <returns>The overview.</returns>
    [HttpGet("overview")]
    [EndpointName("GetPlatformOverview")]
    [PlatformAuthenticated]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PlatformOverviewDto>> GetOverviewAsync([FromQuery] int? days)
    {
        try
        {
            return Ok(await _platformService.GetOverviewAsync(ResolvePeriod(days)));
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// One organization in depth: figures, plan, daily sales, stores, staff and console activity.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <param name="days">7, 30, 90 or 365.</param>
    /// <returns>The detail, or 404.</returns>
    [HttpGet("organizations/{organizationId:guid}")]
    [EndpointName("GetPlatformTenant")]
    [PlatformAuthenticated]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TenantDetailDto>> GetTenantAsync(Guid organizationId, [FromQuery] int? days)
    {
        try
        {
            TenantDetailDto? detail = await _platformService.GetTenantAsync(organizationId, ResolvePeriod(days));
            if (detail is null)
            {
                return NotFound();
            }

            return Ok(detail);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// The plans and add-ons a new organization can be put on.
    /// </summary>
    /// <returns>The offerings.</returns>
    [HttpGet("offerings")]
    [EndpointName("GetPlatformOfferings")]
    [PlatformAuthenticated]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PlatformOfferingDto>>> GetOfferingsAsync()
    {
        try
        {
            return Ok(await _platformService.GetOfferingsAsync());
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Onboards a client organization and sends its owner a set-password link.
    /// </summary>
    /// <param name="request">The organization, owner, first store and plan.</param>
    /// <returns>The new organization and how the invite went.</returns>
    [HttpPost("organizations")]
    [EndpointName("OnboardOrganization")]
    [PlatformAuthenticated]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OnboardResultDto>> OnboardAsync([FromBody] OnboardOrganizationRequest request)
    {
        try
        {
            OnboardResultDto result = await _platformService.OnboardAsync(request, CurrentAdminId());
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Sends the organization's owner a fresh set-password link.
    /// </summary>
    /// <param name="organizationId">The organization.</param>
    /// <returns>How it went, or 404.</returns>
    [HttpPost("organizations/{organizationId:guid}/owner-invite")]
    [EndpointName("ResendOwnerInvite")]
    [PlatformAuthenticated]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InviteResultDto>> ResendOwnerInviteAsync(Guid organizationId)
    {
        try
        {
            InviteResultDto? invite = await _platformService.ResendOwnerInviteAsync(organizationId, CurrentAdminId());
            if (invite is null)
            {
                return NotFound();
            }

            return Ok(invite);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// The signed-in admin's id, from the token the platform scheme validated (and resolved live).
    /// </summary>
    /// <returns>The id.</returns>
    private Guid CurrentAdminId()
    {
        return Guid.Parse(User.FindFirst(PlatformAuth.AdminIdClaim)!.Value);
    }

    /// <summary>
    /// The requested period, or 30 days.
    /// </summary>
    /// <param name="days">What was asked for.</param>
    /// <returns>An allowed period.</returns>
    private static int ResolvePeriod(int? days)
    {
        return days is not null && AllowedPeriods.Contains(days.Value) ? days.Value : 30;
    }
}
