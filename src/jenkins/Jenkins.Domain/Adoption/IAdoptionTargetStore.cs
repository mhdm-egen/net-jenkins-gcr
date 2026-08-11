using Jenkins.Domain.Abstractions;

namespace Jenkins.Domain.Adoption;

/// <summary>
/// Persistence seam for the <see cref="AdoptionTarget"/> aggregate. Concrete impl lives
/// in <c>Jenkins.Infrastructure.Persistence.Repositories</c>.
/// </summary>
public interface IAdoptionTargetStore : IRepository<AdoptionTarget, Guid>
{
    /// <summary>Resolve the (at most one) plan for a repository — the upsert lookup.</summary>
    Task<AdoptionTarget?> FindByRepositoryIdAsync(Guid repositoryId, CancellationToken cancellationToken = default);
}
