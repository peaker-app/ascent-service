namespace AscentService.Domain.Ascents;

public static class AscentVisibilities
{
    private static readonly AscentVisibility[] Public = [AscentVisibility.Public];

    private static readonly AscentVisibility[] FollowerVisible =
        [AscentVisibility.Public, AscentVisibility.FollowersOnly];

    public static IReadOnlyCollection<AscentVisibility> ListedFor(AscentAudience audience) => audience switch
    {
        AscentAudience.Follower => FollowerVisible,
        AscentAudience.Blocked => [],
        _ => Public
    };

    public static bool IsVisibleTo(AscentVisibility visibility, AscentAudience audience) => audience switch
    {
        AscentAudience.Owner => true,
        AscentAudience.Follower => visibility is not AscentVisibility.Private,
        AscentAudience.Stranger => visibility is AscentVisibility.Public,
        _ => false
    };

    public static bool RequiresOwnerProfile(AscentVisibility visibility, AscentAudience audience) => audience switch
    {
        AscentAudience.Follower => visibility is not AscentVisibility.Private,
        AscentAudience.Stranger => visibility is AscentVisibility.Public,
        _ => false
    };

    public static bool IsAllowedBy(OwnerProfileExposure exposure, AscentVisibility visibility, AscentAudience audience) =>
        exposure switch
        {
            OwnerProfileExposure.Public => true,
            OwnerProfileExposure.Private => !(audience is AscentAudience.Stranger && visibility is AscentVisibility.Public),
            _ => false
        };
}
