using System.Text;
using Cicd.Ai;
using CodeMigration.Application.Abstractions;
using CodeMigration.Domain.Runs;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// The source-touching recipe runner. For <see cref="MigrationRecipeKind.NuGetModernization"/>:
/// clone into an isolated worktree, scan project files for NuGet references, resolve the newest
/// stable version from the feed, rewrite versions in place, then — when build verification is
/// enabled — compile and (if AI is configured) run a bounded AI fix-the-breaks pass, and finally
/// return a real unified diff (LibGit2Sharp) for human review. Advisory: no push/merge here.
/// </summary>
public sealed class MigrationRecipeRunner : IMigrationRecipeRunner
{
    private const int MaxDistinctPackages = 300;
    private const int MaxDiffChars = 200_000;
    private const long MaxChangedFileBytes = 400_000; // skip capturing huge/binary files for re-apply

    private const string FixSystemPrompt =
        "You are a .NET code-migration assistant. A NuGet package upgrade broke the build. Given a source " +
        "file and its compiler errors, return the COMPLETE corrected file content that fixes those errors " +
        "with the smallest reasonable change. Output ONLY the raw file content — no explanation, no commentary, " +
        "and no markdown code fences.";

    private readonly INuGetVersionSource _versions;
    private readonly IBuildVerifier _build;
    private readonly IAiInsightService _ai;
    private readonly RecipeOptions _options;
    private readonly MigrationGitOptions _git;
    private readonly TimeProvider _clock;
    private readonly ILogger<MigrationRecipeRunner> _logger;

    public MigrationRecipeRunner(
        INuGetVersionSource versions,
        IBuildVerifier build,
        IAiInsightService ai,
        RecipeOptions options,
        MigrationGitOptions git,
        TimeProvider clock,
        ILogger<MigrationRecipeRunner> logger)
    {
        _versions = versions;
        _build = build;
        _ai = ai;
        _options = options;
        _git = git;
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
            return new RecipeOutcome(false, null, $"Recipe {context.Recipe} is not implemented yet.", log.ToString(), Array.Empty<ChangedFile>());
        }

        var workRoot = Path.Combine(Path.GetTempPath(), "cicd-migration", context.RunId.ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(workRoot)!);
            Step($"Cloning {context.GitUrl} into an isolated worktree…");
            var checkedOut = GitOps.CloneWithFallback(context.GitUrl, workRoot, _git.Token, context.Branch);
            Step($"Clone complete (branch '{checkedOut}'). Scanning for NuGet references…");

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
                return new RecipeOutcome(false, null, $"{context.RepositoryName}: no applicable NuGet upgrades found.", log.ToString(), Array.Empty<ChangedFile>());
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

            // Optional: verify the bumps compile, and (if AI is configured) fix the breaks.
            var buildNote = await VerifyAndRepairAsync(workRoot, context, Step, cancellationToken).ConfigureAwait(false);

            // The verify build produces bin/ + obj/; drop them so the proposed diff is source-only.
            CleanBuildOutput(workRoot, Step);

            string diff;
            var changedFiles = new List<ChangedFile>();
            using (var repo = new Repository(workRoot))
            {
                var head = repo.Head.Tip.Tree;
                var patch = repo.Diff.Compare<Patch>(head, DiffTargets.WorkingDirectory);
                diff = patch.Content ?? string.Empty;

                // Capture each changed file's new content so the publish step re-applies exactly this.
                foreach (var change in repo.Diff.Compare<TreeChanges>(head, DiffTargets.WorkingDirectory))
                {
                    if (change.Status == ChangeKind.Deleted) continue;
                    var full = Path.Combine(workRoot, change.Path);
                    if (!File.Exists(full) || new FileInfo(full).Length > MaxChangedFileBytes) continue;
                    try { changedFiles.Add(new ChangedFile(change.Path.Replace('\\', '/'), File.ReadAllText(full))); }
                    catch { /* unreadable/binary — leave it out of the re-apply set */ }
                }
            }
            if (diff.Length > MaxDiffChars)
                diff = diff[..MaxDiffChars] + $"\n… (diff truncated at {MaxDiffChars} chars)";

            var majors = changes.Count(c => NuGetProjectScanner.Major(c.Old) != NuGetProjectScanner.Major(c.New));
            var summary = $"{context.RepositoryName}: propose upgrading {changes.Count} package(s)"
                          + (majors > 0 ? $", incl. {majors} major-version bump(s) — review carefully" : "")
                          + (buildNote is { Length: > 0 } ? $" [{buildNote}]" : "") + ".";
            Step("Proposed diff ready — parking for human review.");
            SafeDelete(workRoot, Step);

            var hasDiff = !string.IsNullOrWhiteSpace(diff);
            return new RecipeOutcome(hasDiff, hasDiff ? diff : null, summary, log.ToString(), changedFiles);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[migration] Run {Run} recipe threw.", context.RunId);
            SafeDelete(workRoot, Step);
            throw new InvalidOperationException($"NuGet-modernization recipe failed: {ex.Message}", ex);
        }
    }

    /// <summary>Compile the bumped worktree and, when it fails and AI is configured, iterate fixes.
    /// Returns a short status phrase for the run summary (empty when verification is disabled).</summary>
    private async Task<string> VerifyAndRepairAsync(string workRoot, MigrationRunContext context, Action<string> step, CancellationToken ct)
    {
        if (!_options.VerifyBuild) return string.Empty;

        step("Verifying the upgrade compiles (dotnet build)…");
        var build = await _build.BuildAsync(workRoot, ct).ConfigureAwait(false);
        if (!build.Ran) { step($"Build not verified: {build.Note}."); return $"build not verified: {build.Note}"; }
        if (build.Succeeded) { step("Build succeeded after upgrades."); return "builds clean"; }

        step($"Build failed after upgrades: {build.Errors.Count} error(s).");
        if (!_ai.IsConfigured)
        {
            step($"AI fix unavailable ({_ai.ConfigurationError ?? "no Ai:ApiKey"}) — leaving the breaks for a human.");
            return $"BUILD FAILS ({build.Errors.Count} errors) — AI fix unavailable, manual fixes needed";
        }

        var round = 0;
        while (build.Ran && !build.Succeeded && round < _options.MaxRepairRounds)
        {
            round++;
            var failing = build.Errors.Select(e => e.File).Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(_options.MaxRepairFilesPerRound).ToList();
            var anyChanged = false;

            foreach (var rel in failing)
            {
                var full = Path.Combine(workRoot, rel);
                if (!File.Exists(full)) continue;
                var content = await File.ReadAllTextAsync(full, ct).ConfigureAwait(false);
                if (content.Length > _options.MaxRepairFileChars) { step($"{rel}: too large for automated fix — skipped."); continue; }

                var errs = build.Errors.Where(e => string.Equals(e.File, rel, StringComparison.OrdinalIgnoreCase)).ToList();
                var repaired = await TryFixFileAsync(rel, content, errs, context, ct).ConfigureAwait(false);
                if (repaired is not null && !string.Equals(repaired, content, StringComparison.Ordinal))
                {
                    await File.WriteAllTextAsync(full, repaired, ct).ConfigureAwait(false);
                    anyChanged = true;
                    step($"AI fix round {round}: rewrote {rel} for {errs.Count} error(s).");
                }
            }

            if (!anyChanged) { step("AI produced no further changes — stopping repair."); break; }
            build = await _build.BuildAsync(workRoot, ct).ConfigureAwait(false);
            step($"Rebuild after round {round}: {(build.Succeeded ? "succeeded" : $"still {build.Errors.Count} error(s)")}.");
        }

        return build.Succeeded
            ? $"builds clean after {round} AI fix round(s)"
            : $"BUILD STILL FAILS ({build.Errors.Count} errors) after {round} AI round(s) — needs a human";
    }

    private async Task<string?> TryFixFileAsync(string relFile, string content, IReadOnlyList<BuildError> errors, MigrationRunContext context, CancellationToken ct)
    {
        try
        {
            var prompt = new StringBuilder();
            prompt.AppendLine($"File: {relFile}").AppendLine().AppendLine("Compiler errors:");
            foreach (var e in errors) prompt.AppendLine($"- ({e.Code}) line {e.Line}: {e.Message}");
            prompt.AppendLine().AppendLine("Current file content:").AppendLine(content);

            var insight = await _ai.GetInsightAsync(new AiInsightRequest(
                Feature: "migration_fix_breaks",
                SystemPrompt: FixSystemPrompt,
                GroundedPrompt: prompt.ToString(),
                Model: AiModelKind.Synthesis,
                Dimensions: new Dictionary<string, string> { ["repository"] = context.RepositoryName }), ct).ConfigureAwait(false);

            return StripFences(insight.Text);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[migration] Run {Run}: AI fix for {File} failed.", context.RunId, relFile);
            return null;
        }
    }

    /// <summary>Strip a leading ```lang / trailing ``` fence if the model added one despite instructions.</summary>
    private static string StripFences(string text)
    {
        var t = text.Trim();
        if (!t.StartsWith("```", StringComparison.Ordinal)) return text;
        var firstNewline = t.IndexOf('\n');
        if (firstNewline < 0) return text;
        t = t[(firstNewline + 1)..];
        var lastFence = t.LastIndexOf("```", StringComparison.Ordinal);
        if (lastFence >= 0) t = t[..lastFence];
        return t.TrimEnd('\n');
    }

    /// <summary>Remove build output (bin/ + obj/ dirs) the verify build produced, so the proposed
    /// diff reflects only source changes. Best-effort; materializes the list before deleting.</summary>
    private static void CleanBuildOutput(string root, Action<string> step)
    {
        try
        {
            var dirs = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                .Where(d => Path.GetFileName(d) is { } n
                    && (n.Equals("bin", StringComparison.OrdinalIgnoreCase) || n.Equals("obj", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) continue; // already removed as a child of an earlier delete
                foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
                    File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(d, recursive: true);
            }
        }
        catch (Exception ex)
        {
            step($"(build-output cleanup warning: {ex.Message})");
        }
    }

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
