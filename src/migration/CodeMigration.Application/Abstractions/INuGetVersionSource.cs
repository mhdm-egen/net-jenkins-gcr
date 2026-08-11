namespace CodeMigration.Application.Abstractions;

/// <summary>
/// Source of the available versions for a package id. The v0 implementation queries a NuGet
/// flat-container feed (nuget.org by default; point it at a Nexus proxy via config to constrain
/// upgrades to versions actually in your feed). Soft-fails to an empty list when unreachable, so
/// an unavailable feed means "propose nothing", never a run failure.
/// </summary>
public interface INuGetVersionSource
{
    Task<IReadOnlyList<string>> GetVersionsAsync(string packageId, CancellationToken cancellationToken = default);
}
