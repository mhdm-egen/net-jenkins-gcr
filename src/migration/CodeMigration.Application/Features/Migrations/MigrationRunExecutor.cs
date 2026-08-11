using System.Text.Json;
using CodeMigration.Application.Abstractions;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using CodeMigration.Domain.Runs.Events;
using Microsoft.Extensions.Logging;
using Wolverine.Attributes;

namespace CodeMigration.Application.Features.Migrations;

/// <summary>
/// Executes a requested migration run via <see cref="IMigrationRecipeRunner"/> and parks it in
/// <see cref="MigrationRunStatus.AwaitingReview"/> with the proposed diff for a human to approve/reject.
/// Discovered by Wolverine as a handler for <see cref="MigrationRunRequested"/>.
///
/// [WolverineHandler] is REQUIRED — Wolverine only auto-discovers types whose names end in
/// "Handler"/"Consumer", so a "*Executor" is invisible without it and the run stays Pending.
/// The idempotent <c>Status != Pending</c> guard makes at-least-once redelivery safe.
/// </summary>
[WolverineHandler]
public sealed class MigrationRunExecutor
{
    public async Task Handle(
        MigrationRunRequested evt,
        IMigrationRunStore runs,
        IMigrationRecipeRunner recipe,
        IUnitOfWork uow,
        TimeProvider clock,
        ILogger<MigrationRunExecutor> logger,
        CancellationToken ct)
    {
        var run = await runs.GetByIdAsync(evt.RunId, ct).ConfigureAwait(false);
        if (run is null || run.Status != MigrationRunStatus.Pending) return; // idempotent under retries

        run.Start(clock.GetUtcNow());
        await uow.SaveChangesAsync(ct).ConfigureAwait(false); // persist Running so a polling UI sees progress

        try
        {
            var context = new MigrationRunContext(run.Id, run.RepositoryName, run.GitUrl, run.Branch, run.Recipe);
            var outcome = await recipe.RunAsync(context, ct).ConfigureAwait(false);

            var changedFilesJson = outcome.ChangedFiles.Count > 0
                ? JsonSerializer.Serialize(outcome.ChangedFiles)
                : null;
            run.AwaitReview(outcome.Diff, outcome.Summary, outcome.Log, changedFilesJson, clock.GetUtcNow());
            await uow.SaveChangesAsync(ct).ConfigureAwait(false);
            logger.LogInformation("[migration] Run {Run} -> AwaitingReview (proposed={Proposed}).", run.Id, outcome.Proposed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[migration] Run {Run} failed.", run.Id);
            run.Fail(ex.Message, ex.ToString(), clock.GetUtcNow());
            await uow.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }
}
