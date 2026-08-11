using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using Microsoft.Extensions.Logging;

namespace CodeMigration.Application.Features.Migrations;

/// <summary>Approve or reject a run parked in <see cref="MigrationRunStatus.AwaitingReview"/>.
/// Approve accepts the proposed diff (→ Succeeded; PR creation is a planned later step);
/// Reject discards it (→ Rejected). Returns <c>Applied=false</c> with a reason when the run
/// isn't in a decidable state.</summary>
public sealed record MigrationDecisionResult(bool Applied, string Outcome);

public sealed record ApproveMigrationCommand(Guid RunId, string? ApprovedBy);
public sealed record RejectMigrationCommand(Guid RunId, string? RejectedBy, string? Reason);

public sealed class ApproveMigrationHandler
{
    private readonly IMigrationRunStore _runs;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;
    private readonly ILogger<ApproveMigrationHandler> _logger;

    public ApproveMigrationHandler(IMigrationRunStore runs, IUnitOfWork uow, TimeProvider clock, ILogger<ApproveMigrationHandler> logger)
    {
        _runs = runs; _uow = uow; _clock = clock; _logger = logger;
    }

    public async Task<MigrationDecisionResult> HandleAsync(ApproveMigrationCommand cmd, CancellationToken ct = default)
    {
        var run = await _runs.GetByIdAsync(cmd.RunId, ct).ConfigureAwait(false);
        if (run is null) return new MigrationDecisionResult(false, "run-not-found");
        if (run.Status != MigrationRunStatus.AwaitingReview) return new MigrationDecisionResult(false, "run-not-awaiting-review");

        run.Approve(cmd.ApprovedBy ?? "unknown", _clock.GetUtcNow());
        await _uow.SaveChangesAsync(ct).ConfigureAwait(false);
        _logger.LogInformation("[migration] Run {Run} approved by {By}.", run.Id, run.DecisionBy);
        return new MigrationDecisionResult(true, "approved");
    }
}

public sealed class RejectMigrationHandler
{
    private readonly IMigrationRunStore _runs;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;
    private readonly ILogger<RejectMigrationHandler> _logger;

    public RejectMigrationHandler(IMigrationRunStore runs, IUnitOfWork uow, TimeProvider clock, ILogger<RejectMigrationHandler> logger)
    {
        _runs = runs; _uow = uow; _clock = clock; _logger = logger;
    }

    public async Task<MigrationDecisionResult> HandleAsync(RejectMigrationCommand cmd, CancellationToken ct = default)
    {
        var run = await _runs.GetByIdAsync(cmd.RunId, ct).ConfigureAwait(false);
        if (run is null) return new MigrationDecisionResult(false, "run-not-found");
        if (run.Status != MigrationRunStatus.AwaitingReview) return new MigrationDecisionResult(false, "run-not-awaiting-review");

        run.Reject(cmd.RejectedBy ?? "unknown", cmd.Reason, _clock.GetUtcNow());
        await _uow.SaveChangesAsync(ct).ConfigureAwait(false);
        _logger.LogInformation("[migration] Run {Run} rejected by {By}.", run.Id, run.DecisionBy);
        return new MigrationDecisionResult(true, "rejected");
    }
}
