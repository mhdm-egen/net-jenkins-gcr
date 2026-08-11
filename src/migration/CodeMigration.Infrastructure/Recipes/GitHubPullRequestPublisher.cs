using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodeMigration.Application.Abstractions;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// Delivers a reviewed migration as a branch + pull request. Re-applies the captured file contents
/// onto a fresh clone (so the PR matches exactly what was reviewed), commits on a
/// <c>migration/&lt;recipe&gt;-&lt;id&gt;</c> branch, pushes via LibGit2Sharp, and opens a GitHub PR via the
/// REST API. A non-GitHub remote (e.g. a local bare repo) still gets the branch pushed, with a note.
/// Advisory: it opens a PR for a human to merge — it never merges.
/// </summary>
public sealed class GitHubPullRequestPublisher : IPullRequestPublisher
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly MigrationGitOptions _options;
    private readonly ILogger<GitHubPullRequestPublisher> _logger;

    public GitHubPullRequestPublisher(HttpClient http, MigrationGitOptions options, ILogger<GitHubPullRequestPublisher> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public async Task<PublishResult> PublishAsync(PublishRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ChangedFiles.Count == 0)
            return new PublishResult(false, null, null, "nothing to deliver (no changed files captured)");

        var isGitHub = TryParseGitHub(request.GitUrl, out var owner, out var repoName);
        var hasToken = !string.IsNullOrWhiteSpace(_options.Token);
        if (isGitHub && !hasToken)
            return new PublishResult(false, null, null, "no git token configured — set Migration:Git:Token to open PRs");

        var branch = $"migration/{request.Recipe.ToString().ToLowerInvariant()}-{request.RunId.ToString("N")[..8]}";
        var work = Path.Combine(Path.GetTempPath(), "cicd-migration-pr", request.RunId.ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(work)!);
            Repository.Clone(request.GitUrl, work);

            string baseBranch;
            using (var repo = new Repository(work))
            {
                baseBranch = repo.Head.FriendlyName;
                Commands.Checkout(repo, repo.CreateBranch(branch));

                foreach (var f in request.ChangedFiles)
                {
                    var full = Path.Combine(work, f.Path.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                    await File.WriteAllTextAsync(full, f.Content, cancellationToken).ConfigureAwait(false);
                }

                Commands.Stage(repo, "*");
                var sig = new Signature(_options.AuthorName, _options.AuthorEmail, DateTimeOffset.UtcNow);
                repo.Commit($"chore(migration): {request.Recipe} for {request.RepositoryName}", sig, sig);

                var push = new PushOptions();
                if (hasToken)
                    push.CredentialsProvider = (_, _, _) =>
                        new UsernamePasswordCredentials { Username = "x-access-token", Password = _options.Token };
                repo.Network.Push(repo.Network.Remotes["origin"], $"refs/heads/{branch}:refs/heads/{branch}", push);
            }

            if (!isGitHub)
                return new PublishResult(true, null, branch, $"branch '{branch}' pushed (non-GitHub remote — no PR opened)");

            var prUrl = await CreateGitHubPrAsync(owner!, repoName!, branch, baseBranch, request, cancellationToken).ConfigureAwait(false);
            return prUrl is null
                ? new PublishResult(true, null, branch, $"branch '{branch}' pushed; PR creation failed (open it manually)")
                : new PublishResult(true, prUrl, branch, "PR opened");
        }
        finally
        {
            SafeDelete(work);
        }
    }

    private async Task<string?> CreateGitHubPrAsync(string owner, string repo, string head, string baseBranch, PublishRequest request, CancellationToken ct)
    {
        try
        {
            using var msg = new HttpRequestMessage(HttpMethod.Post, $"https://api.github.com/repos/{owner}/{repo}/pulls");
            msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.Token);
            msg.Headers.UserAgent.ParseAdd("cicd-migration");
            msg.Headers.Accept.ParseAdd("application/vnd.github+json");
            msg.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            msg.Content = JsonContent.Create(new
            {
                title = $"chore(migration): {request.Recipe} for {request.RepositoryName}",
                head,
                @base = baseBranch,
                body = BuildBody(request),
            });

            using var resp = await _http.SendAsync(msg, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("[migration] GitHub PR create returned {Status}: {Body}",
                    resp.StatusCode, await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                return null;
            }
            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var pr = await JsonSerializer.DeserializeAsync<GitHubPr>(stream, Json, ct).ConfigureAwait(false);
            return pr?.HtmlUrl;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[migration] GitHub PR create failed for {Owner}/{Repo}.", owner, repo);
            return null;
        }
    }

    private static string BuildBody(PublishRequest request) =>
        $"{request.Summary}\n\n" +
        "_Proposed by the CI/CD **migration engine** (advisory). Review before merging — the change was " +
        "generated automatically and, where build-verify is on, an AI pass fixed post-upgrade breaks._";

    /// <summary>Parse owner/repo from an https or ssh GitHub URL. False for non-GitHub remotes (e.g. local paths).</summary>
    private static bool TryParseGitHub(string gitUrl, out string owner, out string repo)
    {
        owner = repo = string.Empty;
        if (string.IsNullOrWhiteSpace(gitUrl)) return false;
        var s = gitUrl.Trim();

        string path;
        if (s.StartsWith("git@github.com:", StringComparison.OrdinalIgnoreCase))
            path = s["git@github.com:".Length..];
        else if (Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Host.EndsWith("github.com", StringComparison.OrdinalIgnoreCase))
            path = u.AbsolutePath.TrimStart('/');
        else
            return false;

        path = path.TrimEnd('/');
        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) path = path[..^4];
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        owner = parts[0];
        repo = parts[1];
        return owner.Length > 0 && repo.Length > 0;
    }

    private static void SafeDelete(string dir)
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

    private sealed record GitHubPr([property: JsonPropertyName("html_url")] string? HtmlUrl);
}
