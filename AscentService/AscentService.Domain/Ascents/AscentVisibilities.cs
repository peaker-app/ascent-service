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

    public static bool RequiresPublicProfile(AscentVisibility visibility, AscentAudience audience) =>
        audience is AscentAudience.Stranger && visibility is AscentVisibility.Public;
}
