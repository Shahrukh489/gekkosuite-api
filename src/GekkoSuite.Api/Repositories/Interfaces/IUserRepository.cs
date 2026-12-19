using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;


public interface IUserRepository
{
    /// <summary>
    /// Finds a live user by their login email
    /// </summary>
    public Task<UserEntity?> GetUserByEmailAsync(string email);

    /// <summary>
    /// Resolves a live user's home organization id from their id alone (no tenant known yet). Used to
    /// establish the caller's org from the token's userId; null if not found.
    /// </summary>
    public Task<Guid?> GetUserOrganizationIdAsync(Guid userId);

    /// <summary>
    /// Finds a live user by id within the given organization, or null if not found there.
    /// </summary>
    public Task<UserEntity?> GetUserByIdAsync(Guid organizationId, Guid userId);

    /// <summary>
    /// Lists the users in the org, each with their memberships folded in; users with no membership included.
    /// </summary>
    public Task<IEnumerable<UserEntity>> GetUsersWithMembershipsAsync(Guid organizationId);

    /// <summary>
    /// Lists the users with a live store membership at the given store, each with their store membership(s).
    /// </summary>
    public Task<IEnumerable<UserEntity>> GetUsersByStoreIdWithMembershipsAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Returns the user's live ORGANIZATION membership rows (one per role held), empty if they have none.
    /// </summary>
    public Task<IEnumerable<MembershipEntity>> GetUserOrganizationMembershipsByOrganizationIdAsync(Guid organizationId, Guid userId);

    /// <summary>
    /// Returns the user's live STORE memberships (each with its store name and role), oldest-first.
    /// </summary>
    public Task<IEnumerable<MembershipEntity>> GetUserStoresMembershipsAsync(Guid organizationId, Guid userId);

    /// <summary>
    /// Returns the user's live STORE membership rows (one per role) at the given store, empty if none.
    /// </summary>
    public Task<IEnumerable<MembershipEntity>> GetUserStoreMembershipsByStoreIdAsync(Guid organizationId, Guid userId, Guid storeId);

    /// <summary>
    /// Creates a user_account plus its live membership (ORGANIZATION or STORE, per dto.Scope) and role
    /// assignment in one statement, so a partial failure can't leave a login with no membership. Throws
    /// ConflictException if the email is already taken.
    /// </summary>
    public Task CreateUserAsync(CreateUserDto dto, Guid userId, string passwordHash, Guid membershipId, Guid assignmentId, DateTimeOffset now);

    /// <summary>
    /// Updates the given fields on a live user_account (null fields are left unchanged), scoped to the
    /// caller's org. Returns the updated row, or null if no live user matches both ids. Throws
    /// ConflictException if the new email is already taken.
    /// </summary>
    public Task<UserEntity?> UpdateUserAsync(UpdateUserDto dto, DateTimeOffset now);

    /// <summary>
    /// Stamps a staff sign-in time (usage insight for the platform console).
    /// </summary>
    /// <param name="organizationId">The user's org.</param>
    /// <param name="userId">The user.</param>
    public Task RecordLoginAsync(Guid organizationId, Guid userId);
}
