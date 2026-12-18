using Microsoft.AspNetCore.Authorization;

using GekkoSuite.Api.Auth;

namespace GekkoSuite.Api.Policies;

/// <summary>
/// Marks a dealer-portal endpoint: authenticated by the dealer bearer scheme only (a staff token is
/// rejected), and the token's contact must resolve, live, to an active contact with portal access on an
/// active business customer. Deliberately not RBAC — a dealer's authority is fixed and small
/// (docs/dealer-portal.md), so every dealer endpoint scopes its own queries by the resolved customer.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class DealerAuthenticatedAttribute : AuthorizeAttribute
{
    /// <summary>
    /// Binds the endpoint to the dealer scheme and policy.
    /// </summary>
    public DealerAuthenticatedAttribute()
    {
        AuthenticationSchemes = DealerAuth.Scheme;
        Policy = DealerAuth.Policy;
    }
}
