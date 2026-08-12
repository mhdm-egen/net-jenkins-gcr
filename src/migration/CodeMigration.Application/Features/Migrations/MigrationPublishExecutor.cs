using System.Text.Json;
using CodeMigration.Application.Abstractions;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using CodeMigration.Domain.Runs.Events;
using Microsoft.Extensions.Logging;
using Wolverine.Attributes;

namespace CodeMigration.Application.Features.Migrations;

/// <summary>
/// Delivers an approved run: re-applies the reviewed changes onto a fresh clone, pushes a branch, and
/// opens a PR (via <see cref="IPullRequestPublisher"/>), then settles the run Succeeded (with the PR
/// URL) or Failed. Discovered by Wolverine as a handler for <see cref="MigrationRunApproved"/>.
///
/// [WolverineHandler] is REQUIRED (see the run executor). Idempotent on <c>Status == Publishing</c>.
/// </summary>
[WolverineHandler]
public sealed class MigrationPublishExecutor
{
    public async Task Handle(
        MigrationRunApproved evt,
        IMigrationRunStore runs,
        IPullRequestPublisher publisher,
        IUnitOfWork uow,
        TimeProvider clock,
        ILogger<MigrationPublishExecutor> logger,
        CancellationToken ct)
    {
        var run = await runs.GetByIdAsync(evt.RunId, ct).ConfigureAwait(false);
        if (run is null || run.Status != MigrationRunStatus.Publishing) return; // idempotent under retries

        try
        {
            var changed = string.IsNullOrWhiteSpace(run.ChangedFilesJson)
                ? Array.Empty<ChangedFile>()
                : JsonSerializer.Deserialize<ChangedFile[]>(run.ChangedFilesJson) ?? Array.Empty<ChangedFile>();

            var result = await publisher.PublishAsync(new PublishRequest(
                run.Id, run.RepositoryName, run.GitUrl, run.Branch, run.Recipe, run.Summary ?? string.Empty, run.Diff, changed), ct).ConfigureAwait(false);

            run.PublishSucceeded(result.PrUrl, result.Note, clock.GetUtcNow());
            await uow.SaveChangesAsync(ct).ConfigureAwait(false);
            logger.LogInformation("[migration] Run {Run} published: {Note} (pr={Pr}).", run.Id, result.Note, result.PrUrl ?? "none");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[migration] Run {Run} publish failed.", run.Id);
            run.PublishFailed(ex.Message, clock.GetUtcNow());
            await uow.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }
}
