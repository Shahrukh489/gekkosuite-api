namespace GekkoSuite.Api.Dtos;

/// <summary>
/// The API-out shape for granting (or resetting) a contact's dealer-portal login: the contact plus how the
/// set-password email went. No password is ever returned — the dealer chooses their own through the link.
/// </summary>
public class GrantPortalAccessResponse
{
    /// <summary>The contact, now with portal access.</summary>
    public CustomerContactDto Contact { get; set; } = new();

    /// <summary>The invite email's outcome; carries the link itself only if the email couldn't be sent.</summary>
    public InviteResultDto Invite { get; set; } = new();
}
