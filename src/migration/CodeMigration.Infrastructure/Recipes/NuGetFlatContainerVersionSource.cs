using System.Text.Json;
using System.Text.Json.Serialization;
using CodeMigration.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// <see cref="INuGetVersionSource"/> over a NuGet flat-container feed: <c>GET {base}/{id}/index.json</c>
/// (nuget.org by default; a Nexus nuget proxy exposes the same path, so point the base URL there to
/// constrain upgrades to your feed). Soft-fails to an empty list on any error — an unreachable feed
/// means "propose nothing", never a run failure.
/// </summary>
public sealed class NuGetFlatContainerVersionSource : INuGetVersionSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly ILogger<NuGetFlatContainerVersionSource> _logger;

    public NuGetFlatContainerVersionSource(HttpClient http, ILogger<NuGetFlatContainerVersionSource> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> GetVersionsAsync(string packageId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var resp = await _http.GetAsync($"{packageId.ToLowerInvariant()}/index.json", cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return Array.Empty<string>();
            await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var doc = await JsonSerializer.DeserializeAsync<FlatContainerIndex>(stream, Json, cancellationToken).ConfigureAwait(false);
            return doc?.Versions ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[migration] NuGet feed lookup for '{Package}' failed; proposing no upgrade for it.", packageId);
            return Array.Empty<string>();
        }
    }

    private sealed record FlatContainerIndex([property: JsonPropertyName("versions")] List<string>? Versions);
}
