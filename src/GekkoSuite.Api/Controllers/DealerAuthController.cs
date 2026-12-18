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
/// Dealer-portal sign-in and session (docs/dealer-portal.md, Build order step 4). Separate from staff auth
/// end to end: its own token, scheme and guard.
/// </summary>
[ApiController]
[Route("dealer")]
public class DealerAuthController : BaseController
{
    private readonly ILogger<DealerAuthController> _logger;
    private readonly IDealerAuthService _dealerAuthService;

    public DealerAuthController(ILogger<DealerAuthController> logger, IDealerAuthService dealerAuthService) : base(logger)
    {
        _logger = logger;
        _dealerAuthService = dealerAuthService;
    }

    /// <summary>
    /// Exchanges a dealer contact's email + password for a dealer access token. Rate-limited per IP; a
    /// login locks after repeated wrong passwords. Every failure is the same 401, so the response never
    /// reveals whether an email has portal access or is locked. When the password matches the email's logins
    /// at more than one organization, the 200 lists them instead of a token; the client asks the dealer
    /// which one and sends it back as organizationId.
    /// </summary>
    /// <param name="request">The email, password and, after a choice, the organization.</param>
    /// <returns>The dealer token, or the organizations to choose from.</returns>
    [HttpPost("auth/login")]
    [EndpointName("DealerLogin")]
    [AllowAnonymous]
    [EnableRateLimiting(DealerAuth.LoginRateLimitPolicy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerLoginResponse>> LoginAsync([FromBody] DealerLoginRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "Email and password are required." });
            }

            if (request.Email.Length > 254 || request.Password.Length > 128)
            {
                return BadRequest(new { message = "Email or password is too long." });
            }

            DealerLoginResponse? response = await _dealerAuthService.LoginAsync(request.Email, request.Password, request.OrganizationId);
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
    /// Returns the signed-in dealer: contact, business and home store. Identity comes only from the
    /// validated dealer token, resolved live.
    /// </summary>
    /// <returns>The dealer session.</returns>
    [HttpGet("me")]
    [EndpointName("GetCurrentDealer")]
    [DealerAuthenticated]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<DealerSessionDto>> GetCurrentDealerAsync()
    {
        try
        {
            if (!Guid.TryParse(User.FindFirst(DealerAuth.ContactIdClaim)?.Value, out Guid contactId))
            {
                return Unauthorized();
            }

            DealerSessionDto? session = await _dealerAuthService.GetSessionAsync(contactId);
            if (session is null)
            {
                return Unauthorized();
            }

            return Ok(session);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
