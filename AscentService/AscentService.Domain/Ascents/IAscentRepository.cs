namespace AscentService.Domain.Ascents;

public interface IAscentRepository
{
    Task<Ascent?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Ascent?> GetByPhotoIdAsync(Guid photoId, CancellationToken cancellationToken);

    Task<Ascent?> GetByClientAscentIdAsync(Guid userId, Guid clientAscentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Ascent>> GetByPeakIdAsync(Guid peakId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Ascent>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Ascent>> GetTaggingAsync(Guid companionId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Ascent>> GetBatchAfterAsync(Guid? lastId, int size, CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> GetKnownPhotoPublicIdsAsync(
        IReadOnlyCollection<string> candidates,
        CancellationToken cancellationToken);

    void Add(Ascent ascent);

    void Remove(Ascent ascent);
}
