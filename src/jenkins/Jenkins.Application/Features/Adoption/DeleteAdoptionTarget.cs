using Jenkins.Domain.Abstractions;
using Jenkins.Domain.Adoption;
using FluentValidation;

namespace Jenkins.Application.Features.Adoption;

/// <summary>Remove a repository's migration plan (idempotent — returns whether a row was deleted).</summary>
public sealed record DeleteAdoptionTargetCommand(Guid RepositoryId);

public sealed class DeleteAdoptionTargetValidator : AbstractValidator<DeleteAdoptionTargetCommand>
{
    public DeleteAdoptionTargetValidator()
    {
        RuleFor(x => x.RepositoryId).NotEmpty();
    }
}

public sealed class DeleteAdoptionTargetHandler
{
    private readonly IAdoptionTargetStore _targets;
    private readonly IUnitOfWork _uow;

    public DeleteAdoptionTargetHandler(IAdoptionTargetStore targets, IUnitOfWork uow)
    {
        _targets = targets;
        _uow = uow;
    }

    public async Task<bool> HandleAsync(DeleteAdoptionTargetCommand cmd, CancellationToken cancellationToken = default)
    {
        var existing = await _targets.FindByRepositoryIdAsync(cmd.RepositoryId, cancellationToken).ConfigureAwait(false);
        if (existing is null) return false;

        _targets.Remove(existing);
        await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
