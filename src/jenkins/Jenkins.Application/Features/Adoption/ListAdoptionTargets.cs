using Jenkins.Contracts.Adoption;

namespace Jenkins.Application.Features.Adoption;

/// <summary>
/// Read-model port for migration plans. The handler delegates to the reader so
/// projections run as flat SELECTs without materializing aggregates.
/// </summary>
public interface IAdoptionTargetReader
{
    Task<IReadOnlyList<AdoptionTargetDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<AdoptionTargetDto?> GetByRepositoryIdAsync(Guid repositoryId, CancellationToken cancellationToken = default);
}

public sealed record ListAdoptionTargetsQuery();

public sealed class ListAdoptionTargetsHandler
{
    private readonly IAdoptionTargetReader _reader;
    public ListAdoptionTargetsHandler(IAdoptionTargetReader reader) => _reader = reader;

    public Task<IReadOnlyList<AdoptionTargetDto>> HandleAsync(ListAdoptionTargetsQuery query, CancellationToken cancellationToken = default)
        => _reader.ListAsync(cancellationToken);
}

public sealed record GetAdoptionTargetQuery(Guid RepositoryId);

public sealed class GetAdoptionTargetHandler
{
    private readonly IAdoptionTargetReader _reader;
    public GetAdoptionTargetHandler(IAdoptionTargetReader reader) => _reader = reader;

    public Task<AdoptionTargetDto?> HandleAsync(GetAdoptionTargetQuery query, CancellationToken cancellationToken = default)
        => _reader.GetByRepositoryIdAsync(query.RepositoryId, cancellationToken);
}
