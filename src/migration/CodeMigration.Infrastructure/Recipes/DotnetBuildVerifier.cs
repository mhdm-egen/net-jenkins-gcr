using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using CodeMigration.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// <see cref="IBuildVerifier"/> that shells out to <c>dotnet build</c> on a worktree. Best-effort:
/// picks a single build target (a .sln if present, else a lone .csproj); if it can't choose one, or
/// the SDK/network isn't available, it reports <c>Ran=false</c> with a note rather than failing.
/// Requires the .NET SDK at runtime (the service image is SDK-based for exactly this reason).
/// </summary>
public sealed class DotnetBuildVerifier : IBuildVerifier
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(8);

    // MSBuild error line: "path\File.cs(12,5): error CS0246: message [project]".
    private static readonly Regex ErrorLine = new(
        @"^(?<file>.+?)\((?<line>\d+),\d+\):\s+error\s+(?<code>[A-Za-z]+\d+):\s+(?<msg>.+?)(?:\s+\[[^\]]+\])?\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly ILogger<DotnetBuildVerifier> _logger;

    public DotnetBuildVerifier(ILogger<DotnetBuildVerifier> logger) => _logger = logger;

    public async Task<BuildResult> BuildAsync(string workingDirectory, CancellationToken cancellationToken = default)
    {
        var target = ChooseTarget(workingDirectory, out var note);
        if (target is null) return BuildResult.NotRun(note);

        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("build");
        psi.ArgumentList.Add(target);
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("Debug");
        psi.ArgumentList.Add("--nologo");
        // Deterministic, non-interactive, no telemetry noise.
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["DOTNET_NOLOGO"] = "1";

        try
        {
            using var proc = new Process { StartInfo = psi };
            var output = new StringBuilder();
            proc.OutputDataReceived += (_, e) => { if (e.Data is not null) output.AppendLine(e.Data); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) output.AppendLine(e.Data); };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Timeout);
            try { await proc.WaitForExitAsync(cts.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); } catch { /* already gone */ }
                return BuildResult.NotRun($"build did not finish within {Timeout.TotalMinutes:0} min — not verified");
            }

            var text = output.ToString();
            var errors = ParseErrors(text, workingDirectory);
            return new BuildResult(Ran: true, Succeeded: proc.ExitCode == 0, Errors: errors,
                Note: proc.ExitCode == 0 ? "build succeeded" : $"build failed with {errors.Count} error(s)");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[migration] dotnet build could not run in {Dir}.", workingDirectory);
            return BuildResult.NotRun($"could not run dotnet build: {ex.Message}");
        }
    }

    private static string? ChooseTarget(string root, out string note)
    {
        note = string.Empty;
        var slns = Directory.EnumerateFiles(root, "*.sln", SearchOption.AllDirectories)
            .OrderBy(p => p.Length).ToList();
        if (slns.Count > 0) return slns[0];

        var csprojs = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories).ToList();
        if (csprojs.Count == 1) return csprojs[0];

        note = csprojs.Count == 0
            ? "no .sln or .csproj found — build not verified"
            : $"{csprojs.Count} projects and no .sln — build not verified (needs a single target)";
        return null;
    }

    private static IReadOnlyList<BuildError> ParseErrors(string output, string root)
    {
        var seen = new HashSet<string>();
        var errors = new List<BuildError>();
        foreach (var raw in output.Split('\n'))
        {
            var m = ErrorLine.Match(raw.Trim());
            if (!m.Success) continue;
            var file = m.Groups["file"].Value.Trim();
            var rel = TryRelative(root, file);
            var key = $"{rel}:{m.Groups["line"].Value}:{m.Groups["code"].Value}";
            if (!seen.Add(key)) continue;
            errors.Add(new BuildError(rel, int.Parse(m.Groups["line"].Value), m.Groups["code"].Value, m.Groups["msg"].Value.Trim()));
        }
        return errors;
    }

    private static string TryRelative(string root, string file)
    {
        try { return Path.IsPathRooted(file) ? Path.GetRelativePath(root, file) : file; }
        catch { return file; }
    }
}
