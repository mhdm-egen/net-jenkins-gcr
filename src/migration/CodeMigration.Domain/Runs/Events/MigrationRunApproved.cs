using CodeMigration.Domain.Common;

namespace CodeMigration.Domain.Runs.Events;

/// <summary>
/// Raised when a reviewer approves a run (AwaitingReview → Publishing) — the in-process signal that
/// drives the <c>MigrationPublishExecutor</c> (clone → re-apply the reviewed changes → branch →
/// push → open PR). Mirrors <see cref="MigrationRunRequested"/>: a parked run raises nothing, so the
/// publish executor only runs after an explicit human approval.
/// </summary>
public sealed record MigrationRunApproved(Guid RunId, DateTimeOffset OccurredAtUtc) : IDomainEvent;
