namespace CodeMigration.Domain.Runs;

/// <summary>
/// Lifecycle of a migration job. The pause is <see cref="AwaitingReview"/>: after the
/// agent produces a proposed diff the run parks as a passive DB row (restart-durable)
/// until a human approves or rejects — mirroring deployment-api's durable HITL pattern,
/// but the pause sits <em>after</em> the work (a diff to review) rather than before it.
/// </summary>
public enum MigrationRunStatus
{
    /// <summary>Requested; the executor has not picked it up yet.</summary>
    Pending = 0,

    /// <summary>The agent is running (clone → analyze → edit → verify).</summary>
    Running = 1,

    /// <summary>A proposed diff is ready; parked for human review (approve/reject).</summary>
    AwaitingReview = 2,

    /// <summary>Approved — the reviewed change is being delivered (branch + push + PR).</summary>
    Succeeded = 3,

    /// <summary>The run errored before producing a reviewable diff (or delivery failed).</summary>
    Failed = 4,

    /// <summary>A reviewer rejected the proposed diff — terminal, nothing applied.</summary>
    Rejected = 5,

    /// <summary>Approved; the publish executor is creating the branch/PR. Transient (→ Succeeded/Failed).</summary>
    Publishing = 6,
}
