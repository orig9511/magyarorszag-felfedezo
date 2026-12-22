using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Momap.Application.Abstractions;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Administration;

public sealed class FirstAdminProvisioner(
    MomapDbContext dbContext,
    UserManager<MomapUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IClock clock,
    ILogger<FirstAdminProvisioner> logger)
{
    public async Task<Guid> ProvisionAsync(
        string email,
        string password,
        bool emailVerifiedByOperator,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim();
        if (!emailVerifiedByOperator ||
            string.IsNullOrWhiteSpace(normalizedEmail) ||
            normalizedEmail.Length > 256 ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Provisioning requires a valid email, a strong password, and operator confirmation that the address is verified.");
        }

        if ((await userManager.GetUsersInRoleAsync("system_admin")).Count > 0)
        {
            throw new InvalidOperationException(
                "A system administrator already exists; bootstrap provisioning is limited to the first administrator.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (!await roleManager.RoleExistsAsync("system_admin"))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>("system_admin"));
            EnsureSucceeded(roleResult, "System administrator role creation failed.");
        }

        var user = new MomapUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            Status = "active",
            CreatedAt = clock.UtcNow
        };
        var createResult = await userManager.CreateAsync(user, password);
        EnsureSucceeded(createResult, "Administrator account creation failed.");

        var roleAssignment = await userManager.AddToRoleAsync(user, "system_admin");
        EnsureSucceeded(roleAssignment, "System administrator role assignment failed.");

        dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = user.Id,
            Action = "system_admin_bootstrap_provisioned",
            EntityKind = "user",
            EntityId = user.Id,
            OccurredAt = clock.UtcNow,
            CorrelationId = Guid.NewGuid().ToString("N")
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("The initial system administrator was provisioned. UserId: {UserId}", user.Id);
        return user.Id;
    }

    private static void EnsureSucceeded(IdentityResult result, string failureMessage)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"{failureMessage} Identity error codes: {string.Join(", ", result.Errors.Select(error => error.Code))}");
        }
    }
}
