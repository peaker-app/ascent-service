namespace AscentService.Infrastructure.ExternalServices;

internal sealed record RelationshipResource(Guid OwnerId, bool Follows, bool Blocked);
