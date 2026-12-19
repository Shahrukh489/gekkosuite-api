using Microsoft.AspNetCore.Authorization;

using GekkoSuite.Api.Auth;

namespace GekkoSuite.Api.Policies;

/// <summary>
/// Marks a platform-console endpoint: authenticated by the platform bearer scheme only (staff and dealer tokens
/// are rejected), and the token's admin must resolve, live, to an active platform_admin whose password hasn't
/// changed since the token was issued.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class PlatformAuthenticatedAttribute : AuthorizeAttribute
{
    /// <summary>
    /// Binds the endpoint to the platform scheme and policy.
    /// </summary>
    public PlatformAuthenticatedAttribute()
    {
        AuthenticationSchemes = PlatformAuth.Scheme;
        Policy = PlatformAuth.Policy;
    }
}
