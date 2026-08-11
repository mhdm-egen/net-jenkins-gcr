using Jenkins.Domain.Adoption;
using Microsoft.EntityFrameworkCore;

namespace Jenkins.Infrastructure.Persistence.Repositories;

public sealed class AdoptionTargetStore : EfRepository<AdoptionTarget, Guid>, IAdoptionTargetStore
{
    public AdoptionTargetStore(JenkinsCiDbContext db) : base(db) { }

    public Task<AdoptionTarget?> FindByRepositoryIdAsync(Guid repositoryId, CancellationToken cancellationToken = default)
        => Set.FirstOrDefaultAsync(t => t.RepositoryId == repositoryId, cancellationToken);
}
