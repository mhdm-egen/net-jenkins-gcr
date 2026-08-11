using Jenkins.Domain.Common;

namespace Jenkins.Domain.Adoption;

/// <summary>
/// The persisted migration plan for a single tracked <c>SourceRepository</c> — the
/// human-authored metadata (owner, target date, declared <see cref="AdoptionPhase"/>,
/// notes) that the strangler-fig board overlays on the live, derived onboarding stage.
///
/// One target per repository (the repo id is unique). The plan carries <em>intent</em>;
/// it never gates anything — the actual rung a repo has reached is computed by the UI
/// from real build/deploy state, not read from <see cref="Phase"/>.
///
/// A pure config aggregate: no domain events are raised (nothing downstream reacts to a
/// plan edit), unlike <c>SourceRepository</c>.
/// </summary>
public sealed class AdoptionTarget : AggregateRoot<Guid>
{
    /// <summary>The tracked repository this plan is for (unique — one plan per repo).</summary>
    public Guid RepositoryId { get; private set; }

    /// <summary>Who owns driving this repo up the ladder (free text — name/team/email).</summary>
    public string? Owner { get; private set; }

    /// <summary>The date the team is aiming to reach the target phase by.</summary>
    public DateOnly? TargetDate { get; private set; }

    /// <summary>The declared/target migration phase (intent, not derived state).</summary>
    public AdoptionPhase Phase { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private AdoptionTarget() { }

    public AdoptionTarget(
        Guid id,
        Guid repositoryId,
        string? owner,
        DateOnly? targetDate,
        AdoptionPhase phase,
        string? notes,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty) throw new ArgumentException("Id cannot be empty.", nameof(id));
        if (repositoryId == Guid.Empty)
            throw new ArgumentException("RepositoryId cannot be empty.", nameof(repositoryId));

        Id = id;
        RepositoryId = repositoryId;
        Owner = Clean(owner);
        TargetDate = targetDate;
        Phase = phase;
        Notes = Clean(notes);
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    /// <summary>Update the editable plan fields (the repo binding is immutable).</summary>
    public void Update(
        string? owner,
        DateOnly? targetDate,
        AdoptionPhase phase,
        string? notes,
        DateTimeOffset occurredAtUtc)
    {
        Owner = Clean(owner);
        TargetDate = targetDate;
        Phase = phase;
        Notes = Clean(notes);
        UpdatedAtUtc = occurredAtUtc;
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
