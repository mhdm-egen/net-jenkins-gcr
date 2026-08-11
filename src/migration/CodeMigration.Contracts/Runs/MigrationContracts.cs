namespace CodeMigration.Contracts.Runs;

/// <summary>Wire mirror of <c>MigrationRecipeKind</c> (integer values must match one-for-one).</summary>
public enum MigrationRecipeKindDto
{
    NuGetModernization = 0,
    FrameworkUpgrade = 1,
    StranglerExtraction = 2,
}

/// <summary>Wire mirror of <c>MigrationRunStatus</c>.</summary>
public enum MigrationRunStatusDto
{
    Pending = 0,
    Running = 1,
    AwaitingReview = 2,
    Succeeded = 3,
    Failed = 4,
    Rejected = 5,
    Publishing = 6,
}

// --- Read-side DTOs ---

public sealed record MigrationRunDto(
    Guid Id,
    Guid RepositoryId,
    string RepositoryName,
    string GitUrl,
    string Branch,
    MigrationRecipeKindDto Recipe,
    MigrationRunStatusDto Status,
    string TriggeredBy,
    string? Summary,
    string? Diff,
    string? Log,
    string? FailureReason,
    string? DecisionBy,
    string? PrUrl,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record MigrationRunSummaryDto(
    Guid Id,
    Guid RepositoryId,
    string RepositoryName,
    MigrationRecipeKindDto Recipe,
    MigrationRunStatusDto Status,
    string TriggeredBy,
    string? Summary,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? CompletedAtUtc);

// --- Write-side requests ---

/// <summary>Kick off a migration job against a repository.</summary>
public sealed record RequestMigrationRequest(
    Guid RepositoryId,
    string RepositoryName,
    string GitUrl,
    string? Branch,
    MigrationRecipeKindDto Recipe,
    string? TriggeredBy);

/// <summary>Approve or reject a run parked in <c>AwaitingReview</c>.</summary>
public sealed record MigrationDecisionRequest(string? By, string? Reason);
