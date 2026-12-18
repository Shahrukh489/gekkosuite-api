using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Stripe's Connect webhook (docs/online-payments.md). Anonymous because Stripe can't carry a token: the
/// Stripe-Signature header, checked against the endpoint's signing secret, is the authentication. A bad
/// signature is a 400; an error while handling is a 500, so Stripe delivers the event again later.
/// </summary>
[ApiController]
[Route("stripe/webhook")]
[AllowAnonymous]
public class StripeWebhookController : BaseController
{
    // Stripe's events are a few KB; anything far bigger isn't from Stripe.
    private const int MaxPayloadBytes = 512 * 1024;

    private readonly ILogger<StripeWebhookController> _logger;
    private readonly IOnlinePaymentService _onlinePaymentService;

    public StripeWebhookController(ILogger<StripeWebhookController> logger, IOnlinePaymentService onlinePaymentService) : base(logger)
    {
        _logger = logger;
        _onlinePaymentService = onlinePaymentService;
    }

    /// <summary>Receives one event from Stripe.</summary>
    /// <returns>200 once handled, 400 if not signed by Stripe.</returns>
    [HttpPost("")]
    [EndpointName("ReceiveStripeWebhook")]
    [RequestSizeLimit(MaxPayloadBytes)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> ReceiveAsync()
    {
        try
        {
            // The signature covers the exact bytes sent, so read the body raw, before anything parses it.
            using var reader = new StreamReader(Request.Body);
            string payload = await reader.ReadToEndAsync();

            bool accepted = await _onlinePaymentService.HandleWebhookAsync(payload, Request.Headers["Stripe-Signature"].FirstOrDefault());
            return accepted ? Ok() : BadRequest();
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
