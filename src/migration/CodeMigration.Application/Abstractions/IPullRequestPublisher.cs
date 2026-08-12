using CodeMigration.Domain.Runs;

namespace CodeMigration.Application.Abstractions;

/// <summary>What to deliver: the reviewed changes for a repo, plus display metadata for the PR.</summary>
public sealed record PublishRequest(
    Guid RunId,
    string RepositoryName,
    string GitUrl,
    string? Branch,
    MigrationRecipeKind Recipe,
    string Summary,
    string? Diff,
    IReadOnlyList<ChangedFile> ChangedFiles);

/// <summary>Outcome of a delivery attempt. <see cref="Delivered"/> is false when nothing could be
/// pushed (e.g. no changed files); <see cref="PrUrl"/> is null when the remote isn't a PR host but
/// the branch was still pushed — <see cref="Note"/> explains which happened.</summary>
public sealed record PublishResult(bool Delivered, string? PrUrl, string? BranchName, string Note);

/// <summary>
/// Delivers a reviewed migration as a pull request: clone fresh, write the reviewed files onto a new
/// branch, push, and open a PR. Advisory delivery — it opens a PR for humans to merge, never merges.
/// Soft-fails (Delivered=false + Note) when unconfigured (no token) or the provider is unsupported,
/// rather than throwing, so an approval without git credentials still completes the run cleanly.
/// </summary>
public interface IPullRequestPublisher
{
    Task<PublishResult> PublishAsync(PublishRequest request, CancellationToken cancellationToken = default);
}
