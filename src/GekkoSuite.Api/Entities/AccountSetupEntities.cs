namespace GekkoSuite.Api.Entities;

/// <summary>
/// Who a set-password link is for, read when the link is issued: enough to address the email.
/// </summary>
public class AccountSetupTargetEntity
{
    /// <summary>The account's email (where the link is sent).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>How to greet them.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The inviting organization's name.</summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>For a dealer contact: the business they buy for. Null for staff.</summary>
    public string? BusinessName { get; set; }
}

/// <summary>
/// A live (unused, unexpired) set-password link and the account it opens, read when someone uses it.
/// Only the link's hash is ever stored or compared.
/// </summary>
public class AccountSetupTokenEntity
{
    /// <summary>The link's row id.</summary>
    public Guid AccountSetupTokenId { get; set; }

    /// <summary>STAFF_INVITE or DEALER_INVITE.</summary>
    public string Purpose { get; set; } = string.Empty;

    /// <summary>The tenant.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The account's email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The account holder's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The organization's name.</summary>
    public string OrganizationName { get; set; } = string.Empty;
}
