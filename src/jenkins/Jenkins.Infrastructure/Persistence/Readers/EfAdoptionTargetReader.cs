using Jenkins.Application.Features.Adoption;
using Jenkins.Contracts.Adoption;
using Jenkins.Domain.Adoption;
using Microsoft.EntityFrameworkCore;

namespace Jenkins.Infrastructure.Persistence.Readers;

/// <summary>Read-model reader for migration plans: flat, untracked projections to <see cref="AdoptionTargetDto"/>.</summary>
public sealed class EfAdoptionTargetReader : IAdoptionTargetReader
{
    private readonly JenkinsCiDbContext _db;

    public EfAdoptionTargetReader(JenkinsCiDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<AdoptionTargetDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var query =
            from t in _db.AdoptionTargets.AsNoTracking()
            orderby t.CreatedAtUtc
            select Project(t);

        return await query.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<AdoptionTargetDto?> GetByRepositoryIdAsync(Guid repositoryId, CancellationToken cancellationToken = default)
    {
        return await _db.AdoptionTargets.AsNoTracking()
            .Where(t => t.RepositoryId == repositoryId)
            .Select(t => Project(t))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static AdoptionTargetDto Project(AdoptionTarget t) => new(
        t.Id,
        t.RepositoryId,
        t.Owner,
        t.TargetDate,
        (AdoptionPhaseDto)(int)t.Phase,
        t.Notes,
        t.CreatedAtUtc,
        t.UpdatedAtUtc);
}
