using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.Api.Security;

public sealed class MomapMfaRequirement : IAuthorizationRequirement
{
}

public sealed class MomapMfaHandler(UserManager<MomapUser> userManager)
    : AuthorizationHandler<MomapMfaRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MomapMfaRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return;
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is { Status: "active", TwoFactorEnabled: true, MfaConfiguredAt: not null })
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class OrganizationAdminRequirement : IAuthorizationRequirement
{
}

public sealed class OrganizationAdminHandler(MomapDbContext dbContext)
    : AuthorizationHandler<OrganizationAdminRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OrganizationAdminRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext ||
            !Guid.TryParse(
                Convert.ToString(httpContext.Request.RouteValues["organizationId"]),
                out var organizationId) ||
            !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return;
        }

        var hasActiveMembership = await dbContext.Memberships.AsNoTracking()
            .AnyAsync(membership =>
                membership.UserId == userId &&
                membership.OrganizationId == organizationId &&
                membership.Status == "active" &&
                (membership.Role == "owner" || membership.Role == "admin") &&
                dbContext.Organizations.Any(organization =>
                    organization.Id == organizationId && organization.Status == "active"));
        if (hasActiveMembership)
        {
            context.Succeed(requirement);
        }
    }
}
