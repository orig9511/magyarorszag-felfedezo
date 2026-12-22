using System.Security.Claims;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Momap.Application.Abstractions;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.Api.Endpoints;

public sealed record AdminLoginRequest(string Email, string Password);
public sealed record AdminTotpRequest(string Code);
public sealed record AdminRecoveryRequest(string Code);
public sealed record AdminMfaEnableRequest(string Code);
public sealed record AntiforgeryTokenResponse(string RequestToken);
public sealed record AuthenticatorSetupResponse(string SharedKey, string AuthenticatorUri);
public sealed record RecoveryCodesResponse(string[] RecoveryCodes);
public sealed record AdminSessionResponse(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, bool Revoked);

public static class AdminAuthEndpoints
{
    public static IEndpointRouteBuilder MapAdminAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/api/admin/auth").WithTags("Admin authentication");
        auth.MapGet("/antiforgery", GetAntiforgeryToken).AllowAnonymous();
        auth.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting("admin-auth");
        auth.MapPost("/totp", VerifyTotpAsync).AllowAnonymous().RequireRateLimiting("admin-auth");
        auth.MapPost("/recovery", VerifyRecoveryAsync).AllowAnonymous().RequireRateLimiting("admin-auth");
        auth.MapPost("/mfa/setup", SetupMfaAsync).RequireAuthorization();
        auth.MapPost("/mfa/enable", EnableMfaAsync).RequireAuthorization();
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization();

        var admin = endpoints.MapGroup("/api/admin").WithTags("Admin");
        admin.MapGet("/session", GetSessionAsync).RequireAuthorization("MomapAdminMfa");
        admin.MapGet("/sessions", ListSessionsAsync).RequireAuthorization("MomapAdminMfa");
        admin.MapPost("/sessions/{sessionId:guid}/revoke", RevokeSessionAsync).RequireAuthorization("MomapAdminMfa");
        admin.MapGet("/organizations/{organizationId:guid}/access", OrganizationAccess)
            .RequireAuthorization("MomapOrganizationAdmin");
        return endpoints;
    }

    private static IResult GetAntiforgeryToken(HttpContext context, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        return Results.Ok(new AntiforgeryTokenResponse(tokens.RequestToken ?? string.Empty));
    }

    private static async Task<IResult> LoginAsync(
        AdminLoginRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager,
        SignInManager<MomapUser> signInManager,
        MomapDbContext db,
        IClock clock)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 256 ||
            string.IsNullOrWhiteSpace(request.Password)) return Results.BadRequest();

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.Status != "active")
        {
            await AuditAuthenticationAsync(db, null, "admin_login_failed", context, clock);
            return Results.Unauthorized();
        }

        var result = await signInManager.PasswordSignInAsync(
            user, request.Password, false, true);
        if (result.IsLockedOut)
        {
            await AuditAuthenticationAsync(db, user.Id, "admin_login_locked", context, clock);
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }
        if (!result.Succeeded && !result.RequiresTwoFactor)
        {
            await AuditAuthenticationAsync(db, user.Id, "admin_login_failed", context, clock);
            return Results.Unauthorized();
        }
        if (!await userManager.IsInRoleAsync(user, "system_admin"))
        {
            await AuditAuthenticationAsync(db, user.Id, "admin_login_role_denied", context, clock);
            await signInManager.SignOutAsync();
            await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
            return Results.Unauthorized();
        }
        if (result.RequiresTwoFactor)
        {
            await AuditAuthenticationAsync(db, user.Id, "admin_password_verified_mfa_pending", context, clock);
            return Results.Accepted("/api/admin/auth/totp", new { twoFactorRequired = true });
        }

        await AuditAuthenticationAsync(db, user.Id, "admin_login_succeeded", context, clock);
        return Results.Ok(new
        {
            authenticated = true,
            mfaSetupRequired = !user.TwoFactorEnabled || user.MfaConfiguredAt is null
        });
    }

    private static async Task<IResult> VerifyTotpAsync(
        AdminTotpRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager,
        SignInManager<MomapUser> signInManager)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var code = NormalizeCode(request.Code);
        if (code is null) return Results.BadRequest();

        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.Status != "active" ||
            !await userManager.IsInRoleAsync(user, "system_admin"))
        {
            await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
            return Results.Unauthorized();
        }
        if (await userManager.VerifyTwoFactorTokenAsync(
            user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            await userManager.ResetAccessFailedCountAsync(user);
            await signInManager.SignInWithClaimsAsync(
                user,
                isPersistent: false,
                additionalClaims: [new Claim("momap_mfa_assured", "true")]);
            await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
            return Results.Ok(new { authenticated = true });
        }
        await userManager.AccessFailedAsync(user);
        return await userManager.IsLockedOutAsync(user)
            ? Results.StatusCode(StatusCodes.Status429TooManyRequests)
            : Results.Unauthorized();
    }

    private static async Task<IResult> VerifyRecoveryAsync(
        AdminRecoveryRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        SignInManager<MomapUser> signInManager,
        UserManager<MomapUser> userManager)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 128)
            return Results.BadRequest();

        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.Status != "active" ||
            !await userManager.IsInRoleAsync(user, "system_admin"))
        {
            await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
            return Results.Unauthorized();
        }

        var result = await signInManager.TwoFactorRecoveryCodeSignInAsync(request.Code.Trim());
        if (result.IsLockedOut)
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        if (!result.Succeeded)
        {
            await userManager.AccessFailedAsync(user);
            return await userManager.IsLockedOutAsync(user)
                ? Results.StatusCode(StatusCodes.Status429TooManyRequests)
                : Results.Unauthorized();
        }

        await userManager.ResetAccessFailedCountAsync(user);
        await signInManager.SignInWithClaimsAsync(
            user,
            isPersistent: false,
            additionalClaims: [new Claim("momap_mfa_assured", "true")]);
        await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        return Results.Ok(new { authenticated = true, recoveryCodeUsed = true });
    }

    private static async Task<IResult> SetupMfaAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var user = await userManager.GetUserAsync(context.User);
        if (user is null || user.Status != "active" ||
            !await userManager.IsInRoleAsync(user, "system_admin")) return Results.Forbid();
        if (user.TwoFactorEnabled || user.MfaConfiguredAt is not null) return Results.Conflict();

        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
        {
            var reset = await userManager.ResetAuthenticatorKeyAsync(user);
            if (!reset.Succeeded) return Results.Problem("Authenticator setup could not be initialized.");
            key = await userManager.GetAuthenticatorKeyAsync(user);
        }
        if (string.IsNullOrWhiteSpace(key)) return Results.Problem("Authenticator setup could not be initialized.");

        var email = user.Email ?? user.UserName ?? user.Id.ToString();
        var issuer = Uri.EscapeDataString("Momap");
        var account = Uri.EscapeDataString(email);
        var uri = $"otpauth://totp/{issuer}:{account}?secret={key}&issuer={issuer}&digits=6&period=30";
        return Results.Ok(new AuthenticatorSetupResponse(key, uri));
    }

    private static async Task<IResult> EnableMfaAsync(
        AdminMfaEnableRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager,
        MomapDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var code = NormalizeCode(request.Code);
        if (code is null) return Results.BadRequest();
        var user = await userManager.GetUserAsync(context.User);
        if (user is null) return Results.Unauthorized();
        if (user.Status != "active" || !await userManager.IsInRoleAsync(user, "system_admin")) return Results.Forbid();
        if (user.TwoFactorEnabled ||
            !await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
            return Results.Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        user.TwoFactorEnabled = true;
        user.MfaConfiguredAt = clock.UtcNow;
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Results.Problem("MFA configuration could not be saved.");
        }
        await transaction.CommitAsync(cancellationToken);
        var recoveryCodes = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        return Results.Ok(new RecoveryCodesResponse(recoveryCodes?.ToArray() ?? []));
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext db,
        SignInManager<MomapUser> signInManager,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var sessionValue = context.User.FindFirstValue("momap_session_id");
        var userValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(sessionValue, out var sessionId) && Guid.TryParse(userValue, out var userId))
        {
            var session = await db.AdminSessions.SingleOrDefaultAsync(
                item => item.Id == sessionId && item.UserId == userId, cancellationToken);
            if (session is not null && session.RevokedAt is null)
            {
                session.RevokedAt = clock.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        await signInManager.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> GetSessionAsync(HttpContext context, UserManager<MomapUser> userManager)
    {
        var user = await userManager.GetUserAsync(context.User);
        if (user is null) return Results.Unauthorized();
        var roles = await userManager.GetRolesAsync(user);
        return Results.Ok(new { userId = user.Id, roles });
    }

    private static async Task<IResult> ListSessionsAsync(
        HttpContext context,
        MomapDbContext db,
        UserManager<MomapUser> userManager,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(context.User);
        if (user is null) return Results.Unauthorized();
        var sessions = await db.AdminSessions.AsNoTracking()
            .Where(item => item.UserId == user.Id)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new AdminSessionResponse(
                item.Id, item.CreatedAt, item.ExpiresAt, item.RevokedAt != null))
            .ToListAsync(cancellationToken);
        return Results.Ok(sessions);
    }

    private static async Task<IResult> RevokeSessionAsync(
        Guid sessionId,
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext db,
        UserManager<MomapUser> userManager,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var user = await userManager.GetUserAsync(context.User);
        if (user is null) return Results.Unauthorized();
        var session = await db.AdminSessions.SingleOrDefaultAsync(
            item => item.Id == sessionId && item.UserId == user.Id, cancellationToken);
        if (session is null) return Results.NotFound();
        if (session.RevokedAt is null)
        {
            session.RevokedAt = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        return Results.NoContent();
    }

    private static IResult OrganizationAccess() => Results.Ok(new { allowed = true });

    private static async Task<IResult?> ValidateAntiforgeryAsync(HttpContext context, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
            return null;
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest("Invalid or missing anti-forgery token.");
        }
    }

    private static string? NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var normalized = code.Replace(" ", "").Replace("-", "");
        return normalized.Length == 6 && normalized.All(char.IsAsciiDigit) ? normalized : null;
    }

    private static async Task AuditAuthenticationAsync(
        MomapDbContext db,
        Guid? actorId,
        string action,
        HttpContext context,
        IClock clock)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString();
        var ipHash = string.IsNullOrWhiteSpace(ip)
            ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ip))).ToLowerInvariant();
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            Action = action,
            EntityKind = "authentication",
            EntityId = actorId ?? Guid.Empty,
            OccurredAt = clock.UtcNow,
            CorrelationId = context.TraceIdentifier,
            IpHash = ipHash
        });
        await db.SaveChangesAsync(context.RequestAborted);
    }
}
