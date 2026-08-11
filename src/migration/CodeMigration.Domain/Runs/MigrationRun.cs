using CodeMigration.Domain.Common;
using CodeMigration.Domain.Runs.Events;

namespace CodeMigration.Domain.Runs;

/// <summary>
/// One code-migration job against a repository. Created <see cref="MigrationRunStatus.Pending"/>
/// (raises <see cref="MigrationRunRequested"/> to drive the executor), then Running → a proposed
/// diff → <see cref="MigrationRunStatus.AwaitingReview"/> (durable pause), then Approve → Succeeded
/// or Reject → Rejected. Snapshots the repo coordinates so the executor needs no catalog re-read,
/// and captures the agent's output as <see cref="Log"/> + the proposed <see cref="Diff"/>.
///
/// Advisory by design: the run produces a diff for human review; it never merges. PR creation is a
/// planned executor step after approval.
/// </summary>
public sealed class MigrationRun : AggregateRoot<Guid>
{
    // Target snapshot.
    public Guid RepositoryId { get; private set; }
    public string RepositoryName { get; private set; }
    public string GitUrl { get; private set; }
    public string Branch { get; private set; }
    public MigrationRecipeKind Recipe { get; private set; }

    public MigrationRunStatus Status { get; private set; }
    public string TriggeredBy { get; private set; }

    /// <summary>Human-readable one-liner of what the run proposes (set at AwaitingReview).</summary>
    public string? Summary { get; private set; }

    /// <summary>The proposed unified diff (set at AwaitingReview). Null until then.</summary>
    public string? Diff { get; private set; }

    /// <summary>The agent's step-by-step progress log (final snapshot).</summary>
    public string? Log { get; private set; }

    public string? FailureReason { get; private set; }

    /// <summary>Who approved or rejected the proposed diff.</summary>
    public string? DecisionBy { get; private set; }

    public DateTimeOffset RequestedAtUtc { get; private set; }
    public DateTimeOffset? StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    private MigrationRun()
    {
        RepositoryName = string.Empty;
        GitUrl = string.Empty;
        Branch = string.Empty;
        TriggeredBy = string.Empty;
    }

    public MigrationRun(
        Guid id,
        Guid repositoryId,
        string repositoryName,
        string gitUrl,
        string branch,
        MigrationRecipeKind recipe,
        string triggeredBy,
        DateTimeOffset requestedAtUtc)
    {
        if (id == Guid.Empty) throw new ArgumentException("Id cannot be empty.", nameof(id));
        if (repositoryId == Guid.Empty) throw new ArgumentException("RepositoryId cannot be empty.", nameof(repositoryId));
        if (string.IsNullOrWhiteSpace(gitUrl)) throw new ArgumentException("GitUrl cannot be empty.", nameof(gitUrl));

        Id = id;
        RepositoryId = repositoryId;
        RepositoryName = repositoryName?.Trim() ?? string.Empty;
        GitUrl = gitUrl.Trim();
        Branch = string.IsNullOrWhiteSpace(branch) ? "main" : branch.Trim();
        Recipe = recipe;
        TriggeredBy = string.IsNullOrWhiteSpace(triggeredBy) ? "manual" : triggeredBy.Trim();
        Status = MigrationRunStatus.Pending;
        RequestedAtUtc = requestedAtUtc;

        RaiseEvent(new MigrationRunRequested(Id, requestedAtUtc));
    }

    /// <summary>Pending → Running (executor picked it up).</summary>
    public void Start(DateTimeOffset occurredAtUtc)
    {
        if (Status != MigrationRunStatus.Pending) return;
        Status = MigrationRunStatus.Running;
        StartedAtUtc = occurredAtUtc;
    }

    /// <summary>Running → AwaitingReview: a proposed diff is ready and parked for a human.</summary>
    public void AwaitReview(string? diff, string? summary, string? log, DateTimeOffset occurredAtUtc)
    {
        if (Status != MigrationRunStatus.Running) return;
        Status = MigrationRunStatus.AwaitingReview;
        Diff = Trim(diff);
        Summary = Trim(summary);
        Log = Trim(log);
    }

    /// <summary>Pending/Running → Failed (errored before producing a reviewable diff).</summary>
    public void Fail(string reason, string? log, DateTimeOffset occurredAtUtc)
    {
        if (Status is MigrationRunStatus.Succeeded or MigrationRunStatus.Failed or MigrationRunStatus.Rejected) return;
        Status = MigrationRunStatus.Failed;
        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Unknown error." : reason.Trim();
        Log = Trim(log) ?? Log;
        CompletedAtUtc = occurredAtUtc;
    }

    /// <summary>AwaitingReview → Succeeded (the reviewer accepted the diff). PR creation is a later step.</summary>
    public void Approve(string approvedBy, DateTimeOffset occurredAtUtc)
    {
        if (Status != MigrationRunStatus.AwaitingReview) return;
        Status = MigrationRunStatus.Succeeded;
        DecisionBy = string.IsNullOrWhiteSpace(approvedBy) ? "unknown" : approvedBy.Trim();
        CompletedAtUtc = occurredAtUtc;
    }

    /// <summary>AwaitingReview → Rejected — terminal, the proposed diff is discarded.</summary>
    public void Reject(string rejectedBy, string? reason, DateTimeOffset occurredAtUtc)
    {
        if (Status != MigrationRunStatus.AwaitingReview) return;
        Status = MigrationRunStatus.Rejected;
        DecisionBy = string.IsNullOrWhiteSpace(rejectedBy) ? "unknown" : rejectedBy.Trim();
        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Rejected." : reason.Trim();
        CompletedAtUtc = occurredAtUtc;
    }

    private static string? Trim(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
