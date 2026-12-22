using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Momap.Application.Abstractions;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.Api.Security;

public sealed class AdminCookieEvents(MomapDbContext dbContext, IClock clock) : CookieAuthenticationEvents
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);
    private const string SessionClaim = "momap_session_id";

    public override async Task SigningIn(CookieSigningInContext context)
    {
        var identity = context.Principal?.Identities.FirstOrDefault(item => item.IsAuthenticated);
        if (identity is null ||
            identity.HasClaim(claim => claim.Type == SessionClaim) ||
            !Guid.TryParse(identity.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return;
        }

        var now = clock.UtcNow;
        var session = new AdminSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = now,
            ExpiresAt = now.Add(SessionLifetime)
        };
        identity.AddClaim(new Claim(SessionClaim, session.Id.ToString("D")));
        dbContext.AdminSessions.Add(session);
        await dbContext.SaveChangesAsync(context.HttpContext.RequestAborted);
        context.Properties.ExpiresUtc = session.ExpiresAt;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var sessionValue = context.Principal?.FindFirstValue(SessionClaim);
        if (!Guid.TryParse(sessionValue, out var sessionId))
        {
            await RejectSessionAsync(context);
            return;
        }

        var session = await dbContext.AdminSessions.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == sessionId, context.HttpContext.RequestAborted);
        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= clock.UtcNow)
        {
            await RejectSessionAsync(context);
        }
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static async Task RejectSessionAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
    }
}
