namespace Momap.Infrastructure.Persistence.Entities;

public sealed class MomapUser : Microsoft.AspNetCore.Identity.IdentityUser<Guid>
{
    public string? IdentitySubject { get; set; }
    public string Status { get; set; } = "active";
    public DateTimeOffset? MfaConfiguredAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AdminSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class Organization
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Membership
{
    public Guid UserId { get; set; }
    public Guid OrganizationId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Status { get; set; } = "active";
}
