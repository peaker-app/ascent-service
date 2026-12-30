namespace AscentService.Application.Abstractions;

public sealed record OwnerRelationship(bool Follows, bool Blocked)
{
    public static readonly OwnerRelationship None = new(false, false);
}
