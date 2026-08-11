namespace CodeMigration.Application.Abstractions;

/// <summary>A single compiler error parsed from build output (file/line/code/message).</summary>
public sealed record BuildError(string File, int Line, string Code, string Message);

/// <summary>
/// Outcome of a build attempt. <see cref="Ran"/> distinguishes "the build ran and we know the
/// result" from "we couldn't run a build at all" (no SDK, no single target, timeout) — the latter
/// is annotated, never treated as a compile failure.
/// </summary>
public sealed record BuildResult(bool Ran, bool Succeeded, IReadOnlyList<BuildError> Errors, string Note)
{
    public static BuildResult NotRun(string note) => new(false, false, Array.Empty<BuildError>(), note);
}

/// <summary>
/// Compiles a checked-out worktree so a recipe can tell whether its edits still build. Best-effort:
/// shells out to <c>dotnet build</c>, bounded by a timeout; a failure to <em>run</em> is reported via
/// <see cref="BuildResult.Ran"/>=false, not as a compile error.
/// </summary>
public interface IBuildVerifier
{
    Task<BuildResult> BuildAsync(string workingDirectory, CancellationToken cancellationToken = default);
}
