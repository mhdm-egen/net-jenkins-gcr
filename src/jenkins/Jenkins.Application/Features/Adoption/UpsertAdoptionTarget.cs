using Jenkins.Contracts.Adoption;
using Jenkins.Domain.Abstractions;
using Jenkins.Domain.Adoption;
using FluentValidation;

namespace Jenkins.Application.Features.Adoption;

/// <summary>
/// Create-or-update a repository's migration plan. Keyed by <see cref="RepositoryId"/>
/// (one plan per repo); the supplied <see cref="Id"/> is only used when a new row is
/// created — an update reuses the existing aggregate's id.
/// </summary>
public sealed record UpsertAdoptionTargetCommand(
    Guid Id,
    Guid RepositoryId,
    string? Owner,
    DateOnly? TargetDate,
    AdoptionPhaseDto Phase,
    string? Notes);

public sealed class UpsertAdoptionTargetValidator : AbstractValidator<UpsertAdoptionTargetCommand>
{
    public UpsertAdoptionTargetValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RepositoryId).NotEmpty();
        RuleFor(x => x.Owner).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class UpsertAdoptionTargetHandler
{
    private readonly IAdoptionTargetStore _targets;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;

    public UpsertAdoptionTargetHandler(IAdoptionTargetStore targets, IUnitOfWork uow, TimeProvider clock)
    {
        _targets = targets;
        _uow = uow;
        _clock = clock;
    }

    public async Task<AdoptionTargetDto> HandleAsync(UpsertAdoptionTargetCommand cmd, CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow();
        var existing = await _targets.FindByRepositoryIdAsync(cmd.RepositoryId, cancellationToken).ConfigureAwait(false);

        if (existing is null)
        {
            var target = new AdoptionTarget(
                id: cmd.Id,
                repositoryId: cmd.RepositoryId,
                owner: cmd.Owner,
                targetDate: cmd.TargetDate,
                phase: cmd.Phase.ToDomain(),
                notes: cmd.Notes,
                createdAtUtc: now);

            await _targets.AddAsync(target, cancellationToken).ConfigureAwait(false);
            await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return target.ToDto();
        }

        existing.Update(cmd.Owner, cmd.TargetDate, cmd.Phase.ToDomain(), cmd.Notes, now);
        await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return existing.ToDto();
    }
}
