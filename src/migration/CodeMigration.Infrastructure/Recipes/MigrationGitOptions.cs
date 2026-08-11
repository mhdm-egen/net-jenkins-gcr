namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// Git delivery config, bound from <c>Migration:Git</c>. The token is a provider PAT used to push
/// the migration branch and open the PR — supply via env (<c>Migration__Git__Token</c>), never
/// committed (CLAUDE.md). Empty token ⇒ PRs against a real host soft-fail with a note; pushes to a
/// local/credential-less remote still work.
/// </summary>
public sealed record MigrationGitOptions
{
    public const string SectionName = "Migration:Git";

    public string Token { get; init; } = string.Empty;
    public string AuthorName { get; init; } = "cicd-migration";
    public string AuthorEmail { get; init; } = "migration@cicd.local";
}
