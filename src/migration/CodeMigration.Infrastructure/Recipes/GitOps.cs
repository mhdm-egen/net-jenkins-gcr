using LibGit2Sharp;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>Shared git operations for the recipe + publisher clones.</summary>
internal static class GitOps
{
    /// <summary>
    /// Clone <paramref name="url"/> into <paramref name="dest"/> at <paramref name="branch"/>. If the
    /// requested branch doesn't exist (or none was requested), falls back to the remote's default
    /// branch. Returns the branch actually checked out — used as the PR base and for the run log.
    /// </summary>
    public static string CloneWithFallback(string url, string dest, string? token, string? branch)
    {
        try
        {
            Repository.Clone(url, dest, GitAuth.Clone(token, branch));
        }
        catch when (!string.IsNullOrWhiteSpace(branch))
        {
            // Requested branch not found on the remote — clone the default branch instead.
            TryDeleteDir(dest);
            Repository.Clone(url, dest, GitAuth.Clone(token, null));
        }

        using var repo = new Repository(dest);
        return repo.Head.FriendlyName;
    }

    private static void TryDeleteDir(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(dir, recursive: true);
        }
        catch { /* best-effort */ }
    }
}
