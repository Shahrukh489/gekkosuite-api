namespace GekkoSuite.Api.Dtos;

/// <summary>
/// The API-out shape for a just-created user: UserDto's client-safe fields plus how the set-password
/// invite went. No password is ever returned — the user chooses their own through the emailed link.
/// </summary>
public class CreateUserResponse : UserDto
{
    /// <summary>
    /// The invite email's outcome. Null if it couldn't even be attempted (e.g. the app URL isn't
    /// configured); staff can retry with "Resend invite".
    /// </summary>
    public InviteResultDto? Invite { get; set; }

    /// <summary>Builds the response from the created user's safe Dto plus the invite outcome.</summary>
    /// <param name="user">The created user.</param>
    /// <param name="invite">How the invite went, or null if it wasn't attempted.</param>
    /// <returns>The response.</returns>
    public static CreateUserResponse FromUserDto(UserDto user, InviteResultDto? invite)
    {
        return new CreateUserResponse
        {
            UserId = user.UserId,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            OrganizationId = user.OrganizationId,
            IsActive = user.IsActive,
            UserType = user.UserType,
            Memberships = user.Memberships,
            Invite = invite,
        };
    }
}
