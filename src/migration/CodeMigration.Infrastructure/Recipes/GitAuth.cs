using LibGit2Sharp;
using LibGit2Sharp.Handlers;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// Token-based git credentials for clone/fetch/push. GitHub HTTPS accepts a PAT as the password with
/// any username (we use <c>x-access-token</c>). A null/empty token yields no credentials — public and
/// local remotes still work; private remotes need the token.
/// </summary>
internal static class GitAuth
{
    /// <summary>Clone options carrying the token credentials (so private repos can be cloned), and an
    /// optional branch to check out (null/empty => the remote's default branch).</summary>
    public static CloneOptions Clone(string? token, string? branch = null)
    {
        var options = new CloneOptions();
        if (Handler(token) is { } handler)
            options.FetchOptions.CredentialsProvider = handler;
        if (!string.IsNullOrWhiteSpace(branch))
            options.BranchName = branch.Trim();
        return options;
    }

    /// <summary>Credentials callback for push (and fetch), or null when no token is configured.</summary>
    public static CredentialsHandler? Handler(string? token) =>
        string.IsNullOrWhiteSpace(token)
            ? null
            : (_, _, _) => new UsernamePasswordCredentials { Username = "x-access-token", Password = token };
}
