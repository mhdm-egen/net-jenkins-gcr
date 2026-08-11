using CodeMigration.Domain.Common;

namespace CodeMigration.Domain.Runs.Events;

/// <summary>
/// Raised when a run enters <see cref="MigrationRunStatus.Pending"/> — the in-process
/// signal that drives the <c>MigrationRunExecutor</c>. A run parked in
/// <see cref="MigrationRunStatus.AwaitingReview"/> does NOT raise this, so the executor
/// never re-picks it up while it waits for a human decision.
/// </summary>
public sealed record MigrationRunRequested(Guid RunId, DateTimeOffset OccurredAtUtc) : IDomainEvent;
