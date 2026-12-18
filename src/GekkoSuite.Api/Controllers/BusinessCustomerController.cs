using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

/// <summary>
/// Staff management of business (dealer) customers, their contacts, and contacts' dealer-portal logins
/// (docs/dealer-portal.md, Build order step 3). Org-scoped: the organization always comes from the token,
/// and another org's customer or contact is a 404.
/// </summary>
[ApiController]
[Route("organization/business-customers")]
public class BusinessCustomerController : BaseController
{
    private readonly ILogger<BusinessCustomerController> _logger;
    private readonly IBusinessCustomerService _businessCustomerService;

    public BusinessCustomerController(ILogger<BusinessCustomerController> logger, IBusinessCustomerService businessCustomerService) : base(logger)
    {
        _logger = logger;
        _businessCustomerService = businessCustomerService;
    }

    /// <summary>
    /// Lists the org's business (dealer) customers, by name.
    /// </summary>
    /// <returns>The business customers, without contacts.</returns>
    [HttpGet("")]
    [EndpointName("GetBusinessCustomers")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<BusinessCustomerDto>>> GetBusinessCustomersAsync()
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<BusinessCustomerDto> customers = await _businessCustomerService.GetBusinessCustomersAsync(organizationId);

            return Ok(customers);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one business customer with its contacts, or 404.
    /// </summary>
    /// <param name="customerId">The customer to read.</param>
    /// <returns>The customer.</returns>
    [HttpGet("{customerId}")]
    [EndpointName("GetBusinessCustomerById")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BusinessCustomerDto>> GetBusinessCustomerByIdAsync(Guid customerId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            BusinessCustomerDto? customer = await _businessCustomerService.GetBusinessCustomerByIdAsync(organizationId, customerId);
            if (customer is null)
            {
                return NotFound(new { message = "Dealer not found." });
            }

            return Ok(customer);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Creates a business customer in the caller's org.
    /// </summary>
    /// <param name="request">The customer's fields.</param>
    /// <returns>The created customer.</returns>
    [HttpPost("")]
    [EndpointName("CreateBusinessCustomer")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BusinessCustomerDto>> CreateBusinessCustomerAsync(SaveBusinessCustomerRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            BusinessCustomerDto customer = await _businessCustomerService.CreateBusinessCustomerAsync(organizationId, request);

            return Ok(customer);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Replaces a business customer's editable fields. Deactivating it revokes every contact's portal login.
    /// </summary>
    /// <param name="customerId">The customer to update.</param>
    /// <param name="request">The customer's fields.</param>
    /// <returns>The updated customer.</returns>
    [HttpPut("{customerId}")]
    [EndpointName("UpdateBusinessCustomer")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BusinessCustomerDto>> UpdateBusinessCustomerAsync(Guid customerId, SaveBusinessCustomerRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            BusinessCustomerDto? customer = await _businessCustomerService.UpdateBusinessCustomerAsync(organizationId, customerId, request);
            if (customer is null)
            {
                return NotFound(new { message = "Dealer not found." });
            }

            return Ok(customer);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Adds a contact to a business customer.
    /// </summary>
    /// <param name="customerId">The business customer.</param>
    /// <param name="request">The contact's fields.</param>
    /// <returns>The created contact.</returns>
    [HttpPost("{customerId}/contacts")]
    [EndpointName("CreateBusinessCustomerContact")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CustomerContactDto>> CreateContactAsync(Guid customerId, SaveCustomerContactRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            CustomerContactDto? contact = await _businessCustomerService.CreateContactAsync(organizationId, customerId, request);
            if (contact is null)
            {
                return NotFound(new { message = "Dealer not found." });
            }

            return Ok(contact);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Replaces a contact's editable fields. Deactivating a contact revokes their portal login.
    /// </summary>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact to update.</param>
    /// <param name="request">The contact's fields.</param>
    /// <returns>The updated contact.</returns>
    [HttpPut("{customerId}/contacts/{contactId}")]
    [EndpointName("UpdateBusinessCustomerContact")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CustomerContactDto>> UpdateContactAsync(Guid customerId, Guid contactId, SaveCustomerContactRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            CustomerContactDto? contact = await _businessCustomerService.UpdateContactAsync(organizationId, customerId, contactId, request);
            if (contact is null)
            {
                return NotFound(new { message = "Contact not found." });
            }

            return Ok(contact);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Grants a contact a dealer-portal login, or resets it, and emails them a one-time set-password link.
    /// </summary>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <returns>The contact and how the invite email went.</returns>
    [HttpPost("{customerId}/contacts/{contactId}/portal-access")]
    [EndpointName("GrantContactPortalAccess")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:portal_access")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GrantPortalAccessResponse>> GrantPortalAccessAsync(Guid customerId, Guid contactId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            var sentByUserId = User.GetUserId();

            (CustomerContactDto Contact, InviteResultDto Invite)? granted = await _businessCustomerService.GrantPortalAccessAsync(organizationId, customerId, contactId, sentByUserId);
            if (granted is null)
            {
                return NotFound(new { message = "Contact not found." });
            }

            return Ok(new GrantPortalAccessResponse { Contact = granted.Value.Contact, Invite = granted.Value.Invite });
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Revokes a contact's dealer-portal login.
    /// </summary>
    /// <param name="customerId">The business customer.</param>
    /// <param name="contactId">The contact.</param>
    /// <returns>The contact, now without portal access.</returns>
    [HttpDelete("{customerId}/contacts/{contactId}/portal-access")]
    [EndpointName("RevokeContactPortalAccess")]
    [HasPermission(MembershipScope.ORGANIZATION, "business_customer:portal_access")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CustomerContactDto>> RevokePortalAccessAsync(Guid customerId, Guid contactId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            CustomerContactDto? contact = await _businessCustomerService.RevokePortalAccessAsync(organizationId, customerId, contactId);
            if (contact is null)
            {
                return NotFound(new { message = "Contact not found." });
            }

            return Ok(contact);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
