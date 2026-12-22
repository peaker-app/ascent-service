using Common.Domain.Results;

namespace AscentService.Application.Abstractions;

public interface IRelationshipDirectory
{
    Task<Result<OwnerRelationship>> GetAsync(Guid viewerId, Guid ownerId, CancellationToken cancellationToken);
}
