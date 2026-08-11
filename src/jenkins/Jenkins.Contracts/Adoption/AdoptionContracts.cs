namespace Jenkins.Contracts.Adoption;

/// <summary>Wire mirror of <c>AdoptionPhase</c> (serialized as a string via the host's enum converter).</summary>
public enum AdoptionPhaseDto
{
    Planned = 0,
    CiOnly = 1,
    DevTest = 2,
    Promotion = 3,
    Production = 4,
    Autonomous = 5,
    Modularized = 6,
}

// --- Read-side DTO ---

public sealed record AdoptionTargetDto(
    Guid Id,
    Guid RepositoryId,
    string? Owner,
    DateOnly? TargetDate,
    AdoptionPhaseDto Phase,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

// --- Write-side request ---

/// <summary>Upsert a repo's migration plan (create if absent, update if present — keyed by repo id).</summary>
public sealed record UpsertAdoptionTargetRequest(
    Guid RepositoryId,
    string? Owner,
    DateOnly? TargetDate,
    AdoptionPhaseDto Phase,
    string? Notes);
