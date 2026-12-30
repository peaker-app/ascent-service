using AscentService.Domain.Ascents;

namespace AscentService.Application.Ascents.ListUserAscents;

public sealed record UserAscentsFilter(Guid UserId, IReadOnlyCollection<AscentVisibility> Visibilities);
