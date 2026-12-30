namespace AscentService.Domain.Ascents;

public sealed class AscentCompanion
{
    private AscentCompanion()
    {
    }

    private AscentCompanion(Guid userId)
    {
        UserId = userId;
    }

    public Guid UserId { get; private set; }

    internal static AscentCompanion Of(Guid userId) => new(userId);
}
