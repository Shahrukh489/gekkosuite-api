using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mime;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Extensions;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Services;

namespace GekkoSuite.Api.Controllers;

[ApiController]
[Route("organization")]
public class OrganizationController : BaseController
{
    private readonly ILogger<OrganizationController> _logger;
    private readonly IOrganizationService _organizationService;

    public OrganizationController(ILogger<OrganizationController> logger, IOrganizationService organizationService) : base(logger)
    {
        _logger = logger;
        _organizationService = organizationService;
    }

    /// <summary>
    /// Returns the caller's organization record. The organizationId is taken from the validated token.
    /// </summary>
    [HttpGet("")]
    [EndpointName("GetOrganization")]
    [HasPermission(MembershipScope.ORGANIZATION, "organization:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OrganizationDto>> GetOrganizationByIdAsync()
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            OrganizationDto? organization = await _organizationService.GetOrganizationByIdAsync(organizationId);
            if (organization is null)
            {
                return NotFound(new { message = "Organization not found." });
            }

            return Ok(organization);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Summarizes the org across every store for the given period (TODAY, WEEK, or MONTH — defaults to
    /// TODAY) — sales/transactions/items, a bucketed sales trend, and its most recent completed sales,
    /// each naming its store, derived from every store's sales_order rows.
    /// </summary>
    [HttpGet("dashboard")]
    [EndpointName("GetOrganizationDashboardSummary")]
    [HasPermission(MembershipScope.ORGANIZATION, "dashboard:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OrganizationDashboardSummaryDto>> GetDashboardSummaryAsync(string? period)
    {
        try
        {
            if (!Enum.TryParse(period ?? nameof(DashboardPeriod.TODAY), out DashboardPeriod parsedPeriod))
            {
                return BadRequest(new { message = $"'{period}' is not a valid period." });
            }

            var organizationId = User.GetOrganizationId();

            OrganizationDashboardSummaryDto summary = await _organizationService.GetDashboardSummaryAsync(organizationId, parsedPeriod);

            return Ok(summary);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the users in the caller's organization, each with their memberships (role names and details).
    /// </summary>
    [HttpGet("users")]
    [EndpointName("GetOrganizationUsers")]
    [HasPermission(MembershipScope.ORGANIZATION, "user:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<UserDto>>> GetUsersAsync()
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<UserDto> users = await _organizationService.GetUsersAsync(organizationId);

            return Ok(users);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one user in the caller's organization — their record plus their memberships (org or store).
    /// </summary>
    [HttpGet("users/{userId}")]
    [EndpointName("GetOrganizationUserById")]
    [HasPermission(MembershipScope.ORGANIZATION, "user:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UserDto>> GetUserByIdAsync(Guid userId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            UserDto? user = await _organizationService.GetUserByIdAsync(organizationId, userId);
            if (user is null)
            {
                return NotFound(new { message = "User not found." });
            }

            return Ok(user);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Creates a user in the caller's organization: a login plus a live ORGANIZATION membership under
    /// the given role. There is no invite-email flow yet, so the response carries a one-time temporary
    /// password — it is never shown again after this call.
    /// </summary>
    [HttpPost("users")]
    [EndpointName("CreateOrganizationUser")]
    [HasPermission(MembershipScope.ORGANIZATION, "user:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CreateUserResponse>> CreateUserAsync(CreateUserRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var createdByUserId = User.GetUserId();

            CreateUserResponse response = await _organizationService.CreateUserAsync(organizationId, createdByUserId, request);

            return Ok(response);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Updates the given fields on a user in the caller's organization (unset fields are left unchanged).
    /// </summary>
    [HttpPatch("users/{userId}")]
    [EndpointName("UpdateOrganizationUser")]
    [HasPermission(MembershipScope.ORGANIZATION, "user:update")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UserDto>> UpdateUserAsync(Guid userId, UpdateUserRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            UserDto? user = await _organizationService.UpdateUserAsync(organizationId, userId, request);
            if (user is null)
            {
                return NotFound(new { message = "User not found." });
            }

            return Ok(user);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Emails a user a new one-time set-password link ("Resend invite"; also how an admin resets someone's
    /// password). Their older links stop working. If the email can't be sent, the link is returned so the
    /// admin can pass it on.
    /// </summary>
    /// <param name="userId">The user to invite.</param>
    /// <returns>How the email went.</returns>
    [HttpPost("users/{userId}/invite")]
    [EndpointName("SendOrganizationUserInvite")]
    [HasPermission(MembershipScope.ORGANIZATION, "user:update")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<InviteResultDto>> SendUserInviteAsync(Guid userId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();
            var sentByUserId = User.GetUserId();

            InviteResultDto? invite = await _organizationService.SendUserInviteAsync(organizationId, userId, sentByUserId);
            if (invite is null)
            {
                return NotFound(new { message = "No active user found to invite." });
            }

            return Ok(invite);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the roles assignable in the caller's org — managed roles plus the org's own custom roles.
    /// Pass ?scope=ORGANIZATION or ?scope=STORE to return only roles valid for that membership kind.
    /// </summary>
    [HttpGet("roles")]
    [EndpointName("GetOrganizationRoles")]
    [HasPermission(MembershipScope.ORGANIZATION, "role:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<RoleDto>>> GetRolesAsync(string? scope)
    {
        try
        {
            MembershipScope? scopeFilter = null;
            if (scope is not null)
            {
                if (!Enum.TryParse(scope, out MembershipScope parsedScope))
                {
                    return BadRequest(new { message = $"'{scope}' is not a valid scope." });
                }

                scopeFilter = parsedScope;
            }

            var organizationId = User.GetOrganizationId();
            List<RoleDto> roles = await _organizationService.GetRolesAsync(organizationId, scopeFilter);

            return Ok(roles);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one role and the permissions it grants. Visible only if it is managed or owned by the caller's org.
    /// </summary>
    [HttpGet("roles/{roleId}")]
    [EndpointName("GetOrganizationRoleById")]
    [HasPermission(MembershipScope.ORGANIZATION, "role:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RoleDto>> GetRoleByIdAsync(Guid roleId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            RoleDto? role = await _organizationService.GetRoleByIdAsync(organizationId, roleId);
            if (role is null)
            {
                return NotFound(new { message = "Role not found." });
            }

            return Ok(role);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the stores in the caller's organization (the org's roster).
    /// </summary>
    [HttpGet("stores")]
    [EndpointName("GetOrganizationStores")]
    [HasPermission(MembershipScope.ORGANIZATION, "store:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<StoreDto>>> GetStoresAsync()
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<StoreDto> stores = await _organizationService.GetStoresAsync(organizationId);

            return Ok(stores);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Lists the org's live suppliers, by name.
    /// </summary>
    [HttpGet("suppliers")]
    [EndpointName("GetSuppliers")]
    [HasPermission(MembershipScope.ORGANIZATION, "supplier:list")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<SupplierDto>>> GetSuppliersAsync()
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            List<SupplierDto> suppliers = await _organizationService.GetSuppliersAsync(organizationId);

            return Ok(suppliers);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Returns one supplier in the caller's org, or 404 if not found.
    /// </summary>
    [HttpGet("suppliers/{supplierId}")]
    [EndpointName("GetSupplierById")]
    [HasPermission(MembershipScope.ORGANIZATION, "supplier:read")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SupplierDto>> GetSupplierByIdAsync(Guid supplierId)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            SupplierDto? supplier = await _organizationService.GetSupplierByIdAsync(organizationId, supplierId);
            if (supplier is null)
            {
                return NotFound(new { message = "Supplier not found." });
            }

            return Ok(supplier);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Creates a supplier in the caller's org.
    /// </summary>
    [HttpPost("suppliers")]
    [EndpointName("CreateSupplier")]
    [HasPermission(MembershipScope.ORGANIZATION, "supplier:create")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SupplierDto>> CreateSupplierAsync(CreateSupplierRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            SupplierDto supplier = await _organizationService.CreateSupplierAsync(organizationId, request);

            return Ok(supplier);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }

    /// <summary>
    /// Updates the given fields on a live supplier in the caller's org (unset fields are left unchanged).
    /// </summary>
    [HttpPatch("suppliers/{supplierId}")]
    [EndpointName("UpdateSupplier")]
    [HasPermission(MembershipScope.ORGANIZATION, "supplier:edit")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SupplierDto>> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request)
    {
        try
        {
            var organizationId = User.GetOrganizationId();

            SupplierDto? supplier = await _organizationService.UpdateSupplierAsync(organizationId, supplierId, request);
            if (supplier is null)
            {
                return NotFound(new { message = "Supplier not found." });
            }

            return Ok(supplier);
        }
        catch (Exception ex)
        {
            return ErrorResponse(ex);
        }
    }
}
