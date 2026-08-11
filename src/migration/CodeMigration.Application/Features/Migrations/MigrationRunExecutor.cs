using System.Text;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using CodeMigration.Domain.Runs.Events;
using Microsoft.Extensions.Logging;
using Wolverine.Attributes;

namespace CodeMigration.Application.Features.Migrations;

/// <summary>
/// Executes a requested migration run and parks it in <see cref="MigrationRunStatus.AwaitingReview"/>
/// with a proposed diff for a human to approve/reject. Discovered by Wolverine as a handler for
/// <see cref="MigrationRunRequested"/>.
///
/// [WolverineHandler] is REQUIRED — Wolverine only auto-discovers types whose names end in
/// "Handler"/"Consumer", so a "*Executor" is invisible without it and the run stays Pending.
///
/// STUB (v0): this proves the durable job spine end-to-end (request → Running → AwaitingReview →
/// approve/reject) by emitting a placeholder diff. The real NuGet-modernization recipe replaces the
/// marked section: clone into an isolated worktree, read project files, resolve candidate versions
/// constrained to the Nexus feed, drive the Cicd.Ai agent to edit, run `dotnet build` to verify,
/// and capture the real unified diff. The idempotent guard + status transitions stay as-is.
/// </summary>
[WolverineHandler]
public sealed class MigrationRunExecutor
{
    public async Task Handle(
        MigrationRunRequested evt,
        IMigrationRunStore runs,
        IUnitOfWork uow,
        TimeProvider clock,
        ILogger<MigrationRunExecutor> logger,
        CancellationToken ct)
    {
        var run = await runs.GetByIdAsync(evt.RunId, ct).ConfigureAwait(false);
        if (run is null || run.Status != MigrationRunStatus.Pending) return; // idempotent under retries

        run.Start(clock.GetUtcNow());
        await uow.SaveChangesAsync(ct).ConfigureAwait(false); // persist Running so a polling UI sees progress

        var log = new StringBuilder();
        void Step(string message)
        {
            var line = $"[{clock.GetUtcNow():HH:mm:ss}] {message}";
            log.AppendLine(line);
            logger.LogInformation("[migration] Run {Run}: {Message}", run.Id, message);
        }

        try
        {
            Step($"Starting {run.Recipe} for {run.RepositoryName} ({run.GitUrl} @ {run.Branch}).");

            // ── STUB RECIPE (replace with the real NuGet-modernization recipe) ──────────────────
            Step("Clone into isolated worktree — NOT YET IMPLEMENTED (stub).");
            Step("Resolve candidate package versions from Nexus — NOT YET IMPLEMENTED (stub).");
            Step("AI agent edits + `dotnet build` verify — NOT YET IMPLEMENTED (stub).");

            var diff =
                "# Proposed changes (stub — no real edits yet)\n" +
                "# The real recipe emits a unified diff here, e.g.:\n" +
                "--- a/Directory.Packages.props\n" +
                "+++ b/Directory.Packages.props\n" +
                "@@\n" +
                "-  <PackageVersion Include=\"Example.Package\" Version=\"1.0.0\" />\n" +
                "+  <PackageVersion Include=\"Example.Package\" Version=\"2.0.0\" />\n";
            var summary = $"Dry-run stub: 0 real changes. The {run.Recipe} spine works end-to-end.";
            // ────────────────────────────────────────────────────────────────────────────────────

            Step("Proposed diff ready — parking for human review.");
            run.AwaitReview(diff, summary, log.ToString(), clock.GetUtcNow());
            await uow.SaveChangesAsync(ct).ConfigureAwait(false);
            logger.LogInformation("[migration] Run {Run} -> AwaitingReview.", run.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[migration] Run {Run} threw.", run.Id);
            Step($"ERROR: {ex.Message}");
            run.Fail(ex.Message, log.ToString(), clock.GetUtcNow());
            await uow.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }
}
