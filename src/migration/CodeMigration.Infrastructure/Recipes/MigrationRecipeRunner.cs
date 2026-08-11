using System.Text;
using CodeMigration.Application.Abstractions;
using CodeMigration.Domain.Runs;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// The source-touching recipe runner. For <see cref="MigrationRecipeKind.NuGetModernization"/>:
/// clone the repo into an isolated worktree, scan project files for NuGet references, resolve the
/// newest stable version from the feed, rewrite versions in place, and return a real unified diff
/// (computed by LibGit2Sharp) for human review. Deterministic — no AI and no push in this slice;
/// the AI "fix the breaks" pass and PR creation are the next increments.
/// </summary>
public sealed class MigrationRecipeRunner : IMigrationRecipeRunner
{
    // Guardrails so a huge repo can't hammer the feed or overflow the stored diff.
    private const int MaxDistinctPackages = 300;
    private const int MaxDiffChars = 200_000;

    private readonly INuGetVersionSource _versions;
    private readonly TimeProvider _clock;
    private readonly ILogger<MigrationRecipeRunner> _logger;

    public MigrationRecipeRunner(INuGetVersionSource versions, TimeProvider clock, ILogger<MigrationRecipeRunner> logger)
    {
        _versions = versions;
        _clock = clock;
        _logger = logger;
    }

    public async Task<RecipeOutcome> RunAsync(MigrationRunContext context, CancellationToken cancellationToken = default)
    {
        var log = new StringBuilder();
        void Step(string message)
        {
            log.AppendLine($"[{_clock.GetUtcNow():HH:mm:ss}] {message}");
            _logger.LogInformation("[migration] Run {Run}: {Message}", context.RunId, message);
        }

        if (context.Recipe != MigrationRecipeKind.NuGetModernization)
        {
            Step($"Recipe {context.Recipe} is not implemented yet.");
            return new RecipeOutcome(false, null, $"Recipe {context.Recipe} is not implemented yet.", log.ToString());
        }

        var workRoot = Path.Combine(Path.GetTempPath(), "cicd-migration", context.RunId.ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(workRoot)!);
            Step($"Cloning {context.GitUrl} into an isolated worktree…");
            Repository.Clone(context.GitUrl, workRoot);
            Step($"Clone complete (operating on the default branch). Scanning for NuGet references…");

            var refs = NuGetProjectScanner.ScanPackageRefs(workRoot);
            Step($"Found {refs.Count} package reference(s) across the project files.");

            var groups = refs.GroupBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase).ToList();
            if (groups.Count > MaxDistinctPackages)
            {
                Step($"Capping at {MaxDistinctPackages} distinct packages (repo has {groups.Count}); the rest are skipped this run.");
                groups = groups.Take(MaxDistinctPackages).ToList();
            }

            var changes = new List<(string File, string Id, string Old, string New)>();
            foreach (var grp in groups)
            {
                var available = await _versions.GetVersionsAsync(grp.Key, cancellationToken).ConfigureAwait(false);
                foreach (var pr in grp)
                    if (NuGetProjectScanner.TryPickUpgrade(pr.CurrentVersion, available, out var target) && target is not null)
                        changes.Add((pr.File, pr.PackageId, pr.CurrentVersion, target));
            }

            if (changes.Count == 0)
            {
                Step("No applicable stable upgrades found.");
                SafeDelete(workRoot, Step);
                return new RecipeOutcome(false, null, $"{context.RepositoryName}: no applicable NuGet upgrades found.", log.ToString());
            }

            foreach (var byFile in changes.GroupBy(c => c.File))
            {
                var text = await File.ReadAllTextAsync(byFile.Key, cancellationToken).ConfigureAwait(false);
                foreach (var c in byFile)
                {
                    var (updated, ok) = NuGetProjectScanner.ApplyUpgrade(text, c.Id, c.Old, c.New);
                    text = updated;
                    Step($"{Path.GetRelativePath(workRoot, c.File)}: {c.Id} {c.Old} → {c.New}{(ok ? "" : " (no textual match — skipped)")}");
                }
                await File.WriteAllTextAsync(byFile.Key, text, cancellationToken).ConfigureAwait(false);
            }

            string diff;
            using (var repo = new Repository(workRoot))
            {
                var patch = repo.Diff.Compare<Patch>(repo.Head.Tip.Tree, DiffTargets.WorkingDirectory);
                diff = patch.Content ?? string.Empty;
            }
            if (diff.Length > MaxDiffChars)
                diff = diff[..MaxDiffChars] + $"\n… (diff truncated at {MaxDiffChars} chars)";

            var majors = changes.Count(c => NuGetProjectScanner.Major(c.Old) != NuGetProjectScanner.Major(c.New));
            var summary = $"{context.RepositoryName}: propose upgrading {changes.Count} package(s)"
                          + (majors > 0 ? $", incl. {majors} major-version bump(s) — review carefully" : "") + ".";
            Step("Proposed diff ready — parking for human review.");
            SafeDelete(workRoot, Step);

            var hasDiff = !string.IsNullOrWhiteSpace(diff);
            return new RecipeOutcome(hasDiff, hasDiff ? diff : null, summary, log.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[migration] Run {Run} recipe threw.", context.RunId);
            SafeDelete(workRoot, Step);
            throw new InvalidOperationException($"NuGet-modernization recipe failed: {ex.Message}", ex);
        }
    }

    /// <summary>Recursive delete that clears read-only attributes (git pack files) first. Best-effort.</summary>
    private static void SafeDelete(string dir, Action<string> step)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(dir, recursive: true);
        }
        catch (Exception ex)
        {
            step($"(worktree cleanup warning: {ex.Message})");
        }
    }
}
