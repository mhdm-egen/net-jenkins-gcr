using Jenkins.Contracts.Adoption;
using Jenkins.Domain.Adoption;

namespace Jenkins.Application.Features.Adoption;

/// <summary>DTO ⇄ domain mappers for the adoption-plan slice (mirrors <c>RepositoryMapping</c>).</summary>
internal static class AdoptionMapping
{
    public static AdoptionPhase ToDomain(this AdoptionPhaseDto phase) => (AdoptionPhase)(int)phase;

    public static AdoptionPhaseDto ToDto(this AdoptionPhase phase) => (AdoptionPhaseDto)(int)phase;

    public static AdoptionTargetDto ToDto(this AdoptionTarget t) => new(
        t.Id,
        t.RepositoryId,
        t.Owner,
        t.TargetDate,
        t.Phase.ToDto(),
        t.Notes,
        t.CreatedAtUtc,
        t.UpdatedAtUtc);
}
