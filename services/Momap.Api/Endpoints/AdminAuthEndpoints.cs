using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Antiforgery;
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
public sealed record AdminMfaEnableRequest(string Code);

public static class AdminAuthEndpoints
{
    public static IEndpointRouteBuilder MapAdminAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var routes = endpoints.MapGroup("/api/admin/auth").WithTags("Admin authentication");
        routes.MapGet("/antiforgery", GetAntiforgeryToken)
            .AllowAnonymous()
            .Produces<AntiforgeryTokenResponse>();
        routes.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting("admin-auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        routes.MapPost("/totp", VerifyTotpAsync)
            .AllowAnonymous()
            .RequireRateLimiting("admin-auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        routes.MapPost("/mfa/setup", SetupMfaAsync)
            .RequireAuthorization()
            .RequireRateLimiting("admin-auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        routes.MapPost("/mfa/enable", EnableMfaAsync)
            .RequireAuthorization()
            .RequireRateLimiting("admin-auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        routes.MapPost("/logout", LogoutAsync)
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status400BadRequest);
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
        CancellationToken cancellationToken)
    {
        var invalidAntiforgery = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalidAntiforgery is not null)
        {
            return invalidAntiforgery;
        }

        if (string.IsNullOrWhiteSpace(request.Email) ||
            request.Email.Length > 256 ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest();
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.Status != "active")
        {
            return Results.Unauthorized();
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        if (!result.Succeeded && !result.RequiresTwoFactor)
        {
            return Results.Unauthorized();
        }

        if (!await userManager.IsInRoleAsync(user, "system_admin"))
        {
            await signInManager.SignOutAsync();
            await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
            return Results.Unauthorized();
        }

        if (result.RequiresTwoFactor)
        {
            return Results.Accepted(value: new { twoFactorRequired = true });
        }

        var persistedUser = await userManager.FindByIdAsync(user.Id.ToString());
        return Results.Ok(new
        {
            authenticated = true,
            mfaSetupRequired = persistedUser is null ||
                               !persistedUser.TwoFactorEnabled ||
                               persistedUser.MfaConfiguredAt is null
        });
    }

    private static async Task<IResult> VerifyTotpAsync(
        AdminTotpRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager,
        SignInManager<MomapUser> signInManager)
    {
        var invalidAntiforgery = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalidAntiforgery is not null)
        {
            return invalidAntiforgery;
        }

        var code = NormalizeCode(request.Code);
        if (code is null)
        {
            return Results.BadRequest();
        }

        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null ||
            user.Status != "active" ||
            !await userManager.IsInRoleAsync(user, "system_admin"))
        {
            await context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
            return Results.Unauthorized();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        var result = await signInManager.TwoFactorSignInAsync(
            TokenOptions.DefaultAuthenticatorProvider,
            code,
            isPersistent: false,
            rememberClient: false);
        if (result.IsLockedOut)
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        if (result.Succeeded)
        {
            await userManager.ResetAccessFailedCountAsync(user);
            return Results.Ok(new { authenticated = true });
        }

        await userManager.AccessFailedAsync(user);
        return await userManager.IsLockedOutAsync(user)
            ? Results.StatusCode(StatusCodes.Status429TooManyRequests)
            : Results.Unauthorized();
    }

    private static async Task<IResult> SetupMfaAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager)
    {
        var invalidAntiforgery = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalidAntiforgery is not null)
        {
            return invalidAntiforgery;
        }

        var user = await userManager.GetUserAsync(context.User);
        if (user is null || user.Status != "active" ||
            !await userManager.IsInRoleAsync(user, "system_admin"))
        {
            return Results.Forbid();
        }

        if (user.TwoFactorEnabled || user.MfaConfiguredAt is not null)
        {
            return Results.Conflict();
        }

        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
        {
            var resetResult = await userManager.ResetAuthenticatorKeyAsync(user);
            if (!resetResult.Succeeded)
            {
                return Results.Problem("Authenticator setup could not be initialized.");
            }

            key = await userManager.GetAuthenticatorKeyAsync(user);
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return Results.Problem("Authenticator setup could not be initialized.");
        }

        var email = user.Email ?? user.UserName ?? user.Id.ToString();
        var escapedIssuer = Uri.EscapeDataString("Momap");
        var escapedEmail = Uri.EscapeDataString(email);
        var authenticatorUri =
            $"otpauth://totp/{escapedIssuer}:{escapedEmail}?secret={key}&issuer={escapedIssuer}&digits=6&period=30";
        return Results.Ok(new AuthenticatorSetupResponse(key, authenticatorUri));
    }

    private static async Task<IResult> EnableMfaAsync(
        AdminMfaEnableRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        UserManager<MomapUser> userManager,
        MomapDbContext dbContext,
        IClock clock,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var invalidAntiforgery = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalidAntiforgery is not null)
        {
            return invalidAntiforgery;
        }

        var user = await userManager.GetUserAsync(context.User);
        var code = NormalizeCode(request.Code);
        if (code is null)
        {
            return Results.BadRequest();
        }

        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (user.Status != "active" || !await userManager.IsInRoleAsync(user, "system_admin"))
        {
            return Results.Forbid();
        }

        if (user.TwoFactorEnabled ||
            !await userManager.VerifyTwoFactorTokenAsync(
                user,
                TokenOptions.DefaultAuthenticatorProvider,
                code))
        {
            return Results.Unauthorized();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        user.TwoFactorEnabled = true;
        user.MfaConfiguredAt = clock.UtcNow;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            var logger = loggerFactory.CreateLogger("Momap.AdminMfa");
            logger.LogWarning(
                "MFA enable failed for user {UserId}; Identity error codes: {ErrorCodes}",
                user.Id,
                updateResult.Errors.Select(error => error.Code));
            return Results.Problem("MFA configuration could not be saved.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext dbContext,
        SignInManager<MomapUser> signInManager,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalidAntiforgery = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalidAntiforgery is not null)
        {
            return invalidAntiforgery;
        }

        var sessionId = context.User.FindFirstValue("momap_session_id");
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(sessionId, out var sessionGuid) &&
            Guid.TryParse(userId, out var userGuid))
        {
            var session = await dbContext.AdminSessions.SingleOrDefaultAsync(
                item => item.Id == sessionGuid && item.UserId == userGuid,
                cancellationToken);
            if (session is not null && session.RevokedAt is null)
            {
                session.RevokedAt = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        await signInManager.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult?> ValidateAntiforgeryAsync(
        HttpContext context,
        IAntiforgery antiforgery)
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
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var normalized = code.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);
        return normalized.Length == 6 && normalized.All(char.IsAsciiDigit) ? normalized : null;
    }
}

public sealed record AntiforgeryTokenResponse(string RequestToken);
public sealed record AuthenticatorSetupResponse(string SharedKey, string AuthenticatorUri);
