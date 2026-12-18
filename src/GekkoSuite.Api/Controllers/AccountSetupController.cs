using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Public endpoints behind the emailed set-password links, used by both the staff app and the dealer portal.
/// The link's secret is the only credential; it travels in the request body, never the URL path, so it
/// stays out of access logs. Rate-limited per IP.
/// </summary>
[ApiController]
[Route("account/setup-password")]
public class AccountSetupController : BaseController
{
    // Shared by every set-password endpoint.
    public const string RateLimitPolicy = "account-setup";

    // "Forgot password?" sends email, so it gets a tighter per-IP limit than the link endpoints.
    public const string ForgotPasswordRateLimitPolicy = "forgot-password";

    // The one answer to every "Forgot password?" request, so the form can't be used to find out who has an account.
    private const string ForgotPasswordMessage = "If that email has an account, a link to choose a new password is on its way. It works for 1 hour.";

    private const string InvalidLinkMessage = "This link is invalid, has already been used, or has expired. Ask for a new one.";

    private readonly ILogger<AccountSetupController> _logger;
    private readonly IAccountSetupService _accountSetupService;

    public AccountSetupController(ILogger<AccountSetupController> logger, IAccountSetupService accountSetupService) : base(logger)
    {
        _logger = logger;
        _accountSetupService = accountSetupService;
    }

    /// <summary>
    /// "Forgot password?" for both apps. Always 202 with the same message, and the lookup and email happen
    /// after the response, so neither the answer nor its timing says whether the email has an account.
    /// </summary>
    /// <param name="request">The email and which app it's for.</param>
    /// <returns>202 Accepted.</returns>
    [HttpPost("~/account/forgot-password")]
    [EndpointName("ForgotPassword")]
    [AllowAnonymous]
    [EnableRateLimiting(ForgotPasswordRateLimitPolicy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public IActionResult ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var accountType = request.AccountType?.Trim().ToUpperInvariant();
        if (accountType is not ("STAFF" or "DEALER"))
        {
            return BadRequest(new { message = "AccountType must be STAFF or DEALER." });
        }

        var email = request.Email ?? string.Empty;
        var isDealer = accountType == "DEALER";

        // Fire and forget: the service is a singleton, and every failure is caught and logged here.
        _ = Task.Run(async () =>
        {
            try
            {
                await _accountSetupService.RequestPasswordResetAsync(email, isDealer);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "A password reset request failed.");
            }
        });

        return Accepted(new { message = ForgotPasswordMessage });
    }

    /// <summary>
    /// Says who a set-password link is for, so the page can greet them; 400 if the link isn't usable.
    /// </summary>
    /// <param name="request">The link secret.</param>
    /// <returns>The account the link opens.</returns>
    [HttpPost("check")]
    [EndpointName("CheckSetupToken")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SetupTokenInfoDto>> CheckAsync([FromBody] CheckSetupTokenRequest request)
    {
        try
        {
            SetupTokenInfoDto? info = await _accountSetupService.CheckAsync(request.Token);
            if (info is null)
            {
                return BadRequest(new { message = InvalidLinkMessage });
            }

            return Ok(info);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Uses a set-password link to choose a password. The link stops working once used.
    /// </summary>
    /// <param name="request">The link secret and the new password.</param>
    /// <returns>The account whose password was set (so the page knows where to send them to sign in).</returns>
    [HttpPost("")]
    [EndpointName("CompleteAccountSetup")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    [Consumes(MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SetupTokenInfoDto>> CompleteAsync([FromBody] CompleteAccountSetupRequest request)
    {
        try
        {
            SetupTokenInfoDto? info = await _accountSetupService.CompleteAsync(request.Token, request.Password);
            if (info is null)
            {
                return BadRequest(new { message = InvalidLinkMessage });
            }

            return Ok(info);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
