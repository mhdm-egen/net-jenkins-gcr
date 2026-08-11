using CodeMigration.Domain.Runs;

namespace CodeMigration.Application.Abstractions;

/// <summary>What a recipe run resolved to: a proposed diff (or none) + a human summary + the step log.</summary>
public sealed record RecipeOutcome(bool Proposed, string? Diff, string Summary, string Log);

/// <summary>The snapshot a recipe operates on (from the <c>MigrationRun</c> aggregate).</summary>
public sealed record MigrationRunContext(
    Guid RunId,
    string RepositoryName,
    string GitUrl,
    string Branch,
    MigrationRecipeKind Recipe);

/// <summary>
/// Runs the source-touching work for a migration run: clone into an isolated worktree, apply the
/// recipe, and return a reviewable diff. The executor calls this; the impl lives in Infrastructure
/// (git + file IO + network are infrastructure concerns). Never merges — advisory output only.
/// </summary>
public interface IMigrationRecipeRunner
{
    Task<RecipeOutcome> RunAsync(MigrationRunContext context, CancellationToken cancellationToken = default);
}
