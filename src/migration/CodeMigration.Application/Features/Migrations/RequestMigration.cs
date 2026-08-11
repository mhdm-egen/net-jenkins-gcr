using CodeMigration.Contracts.Runs;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using FluentValidation;

namespace CodeMigration.Application.Features.Migrations;

/// <summary>
/// Kick off a migration job. Persists a <see cref="MigrationRun"/> (status Pending) and,
/// on save, raises <c>MigrationRunRequested</c> which drives the executor. Returns the run.
/// </summary>
public sealed record RequestMigrationCommand(
    Guid Id,
    Guid RepositoryId,
    string RepositoryName,
    string GitUrl,
    string Branch,
    MigrationRecipeKindDto Recipe,
    string TriggeredBy);

public sealed class RequestMigrationValidator : AbstractValidator<RequestMigrationCommand>
{
    public RequestMigrationValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RepositoryId).NotEmpty();
        RuleFor(x => x.GitUrl).NotEmpty().MaximumLength(500);
        RuleFor(x => x.RepositoryName).MaximumLength(200);
        RuleFor(x => x.Branch).MaximumLength(200);
    }
}

public sealed class RequestMigrationHandler
{
    private readonly IMigrationRunStore _runs;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;

    public RequestMigrationHandler(IMigrationRunStore runs, IUnitOfWork uow, TimeProvider clock)
    {
        _runs = runs;
        _uow = uow;
        _clock = clock;
    }

    public async Task<MigrationRunDto> HandleAsync(RequestMigrationCommand cmd, CancellationToken cancellationToken = default)
    {
        var run = new MigrationRun(
            id: cmd.Id,
            repositoryId: cmd.RepositoryId,
            repositoryName: cmd.RepositoryName,
            gitUrl: cmd.GitUrl,
            branch: cmd.Branch,
            recipe: cmd.Recipe.ToDomain(),
            triggeredBy: cmd.TriggeredBy,
            requestedAtUtc: _clock.GetUtcNow());

        await _runs.AddAsync(run, cancellationToken).ConfigureAwait(false);
        await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false); // raises MigrationRunRequested → executor
        return run.ToDto();
    }
}
