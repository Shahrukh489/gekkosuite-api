using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class OrganizationService : IOrganizationService
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IUserService _userService;
    private readonly IRoleService _roleService;
    private readonly IStoreService _storeService;
    private readonly IOrderService _orderService;
    private readonly ISupplierService _supplierService;
    private readonly IAccountSetupService _accountSetupService;
    private readonly ILogger<OrganizationService> _logger;

    public OrganizationService(IOrganizationRepository organizationRepository, IUserService userService, IRoleService roleService, IStoreService storeService, IOrderService orderService, ISupplierService supplierService, IAccountSetupService accountSetupService, ILogger<OrganizationService> logger)
    {
        _organizationRepository = organizationRepository;
        _userService = userService;
        _roleService = roleService;
        _storeService = storeService;
        _orderService = orderService;
        _supplierService = supplierService;
        _accountSetupService = accountSetupService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<OrganizationDto?> GetOrganizationByIdAsync(Guid organizationId)
    {
        OrganizationEntity? organizationEntity = await _organizationRepository.GetOrganizationByIdAsync(organizationId);
        if (organizationEntity == null)
        {
            return null;
        }

        return OrganizationDto.FromEntity(organizationEntity);
    }

    /// <inheritdoc />
    public async Task<List<UserDto>> GetUsersAsync(Guid organizationId)
    {
        return await _userService.GetUsersWithMembershipsAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<UserDto?> GetUserByIdAsync(Guid organizationId, Guid userId)
    {
        return await _userService.GetUserByIdWithMembershipsAsync(organizationId, userId);
    }

    /// <inheritdoc />
    public async Task<CreateUserResponse> CreateUserAsync(Guid organizationId, Guid createdByUserId, CreateUserRequest request)
    {
        var dto = new CreateUserDto
        {
            OrganizationId = organizationId,
            CreatedByUserId = createdByUserId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = request.Email,
            Scope = request.Scope ?? MembershipScope.ORGANIZATION,
            StoreId = request.StoreId,
            RoleId = request.RoleId ?? Guid.Empty,
        };

        UserDto user = await _userService.CreateUserAsync(dto);

        // The account exists either way; a failed invite is retried from the user's page (Resend invite).
        InviteResultDto? invite = null;
        try
        {
            invite = await _accountSetupService.SendStaffInviteAsync(organizationId, user.UserId, createdByUserId);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "User {UserId} was created but their invite couldn't be issued.", user.UserId);
        }

        return CreateUserResponse.FromUserDto(user, invite);
    }

    /// <inheritdoc />
    public async Task<InviteResultDto?> SendUserInviteAsync(Guid organizationId, Guid userId, Guid sentByUserId)
    {
        return await _accountSetupService.SendStaffInviteAsync(organizationId, userId, sentByUserId);
    }

    /// <inheritdoc />
    public async Task<UserDto?> UpdateUserAsync(Guid organizationId, Guid userId, UpdateUserRequest request)
    {
        var dto = new UpdateUserDto
        {
            OrganizationId = organizationId,
            UserId = userId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = request.Email,
            IsActive = request.IsActive,
        };

        return await _userService.UpdateUserAsync(dto);
    }

    /// <inheritdoc />
    public async Task<List<RoleDto>> GetRolesAsync(Guid organizationId, MembershipScope? scope)
    {
        return await _roleService.GetRolesAsync(organizationId, scope);
    }

    /// <inheritdoc />
    public async Task<RoleDto?> GetRoleByIdAsync(Guid organizationId, Guid roleId)
    {
        return await _roleService.GetRoleByIdAsync(organizationId, roleId);
    }

    /// <inheritdoc />
    public async Task<List<StoreDto>> GetStoresAsync(Guid organizationId)
    {
        return await _storeService.GetStoresAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<OrganizationDashboardSummaryDto> GetDashboardSummaryAsync(Guid organizationId, DashboardPeriod period)
    {
        return await _orderService.GetOrganizationDashboardSummaryAsync(organizationId, period);
    }

    /// <inheritdoc />
    public async Task<List<SupplierDto>> GetSuppliersAsync(Guid organizationId)
    {
        return await _supplierService.GetSuppliersAsync(organizationId);
    }

    /// <inheritdoc />
    public async Task<SupplierDto?> GetSupplierByIdAsync(Guid organizationId, Guid supplierId)
    {
        return await _supplierService.GetSupplierByIdAsync(organizationId, supplierId);
    }

    /// <inheritdoc />
    public async Task<SupplierDto> CreateSupplierAsync(Guid organizationId, CreateSupplierRequest request)
    {
        return await _supplierService.CreateSupplierAsync(organizationId, request);
    }

    /// <inheritdoc />
    public async Task<SupplierDto?> UpdateSupplierAsync(Guid organizationId, Guid supplierId, UpdateSupplierRequest request)
    {
        return await _supplierService.UpdateSupplierAsync(organizationId, supplierId, request);
    }
}
