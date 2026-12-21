namespace Momap.Application.Abstractions;

public interface IRequestActor
{
    Guid? UserId { get; }
    Guid? OrganizationId { get; }
    IReadOnlySet<string> Roles { get; }
    bool IsAuthenticated { get; }
}
