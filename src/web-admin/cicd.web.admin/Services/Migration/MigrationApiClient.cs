using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodeMigration.Contracts.Runs;

namespace Cicd.Web.Admin.Services.Migration;

/// <summary>
/// Typed HttpClient over the code-migration engine (CodeMigration.Api). Drives migration runs from
/// the admin UI cockpit: list, detail, request, and the AwaitingReview decisions (approve/reject).
/// </summary>
public sealed class MigrationApiClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly HttpClient _http;
    public MigrationApiClient(HttpClient http) => _http = http;

    /// <summary>False when no BaseUrl is configured — the cockpit page shows a banner and no-ops.</summary>
    public bool IsConfigured => _http.BaseAddress is not null;

    public async Task<IReadOnlyList<MigrationRunSummaryDto>> ListRunsAsync(Guid? repositoryId = null, CancellationToken ct = default)
    {
        var url = repositoryId is { } r ? $"api/migration/runs?repositoryId={r}" : "api/migration/runs";
        var list = await _http.GetFromJsonAsync<List<MigrationRunSummaryDto>>(url, Json, ct).ConfigureAwait(false);
        return list ?? new List<MigrationRunSummaryDto>();
    }

    public async Task<MigrationRunDto?> GetRunAsync(Guid id, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync($"api/migration/runs/{id}", ct).ConfigureAwait(false);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<MigrationRunDto>(Json, ct).ConfigureAwait(false);
    }

    public async Task<MigrationRunDto> RequestAsync(RequestMigrationRequest body, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsJsonAsync("api/migration/runs", body, Json, ct).ConfigureAwait(false);
        await EnsureOkAsync(resp, ct).ConfigureAwait(false);
        return (await resp.Content.ReadFromJsonAsync<MigrationRunDto>(Json, ct).ConfigureAwait(false))!;
    }

    public async Task ApproveAsync(Guid id, string? by, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsJsonAsync($"api/migration/runs/{id}/approve", new MigrationDecisionRequest(by, null), Json, ct).ConfigureAwait(false);
        await EnsureOkAsync(resp, ct).ConfigureAwait(false);
    }

    public async Task RejectAsync(Guid id, string? by, string? reason, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsJsonAsync($"api/migration/runs/{id}/reject", new MigrationDecisionRequest(by, reason), Json, ct).ConfigureAwait(false);
        await EnsureOkAsync(resp, ct).ConfigureAwait(false);
    }

    private static async Task EnsureOkAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode) return;
        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        throw new MigrationApiException(resp.StatusCode, Extract(body) ?? resp.ReasonPhrase ?? "Unknown error");
    }

    private static string? Extract(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String) return d.GetString();
            if (doc.RootElement.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String) return t.GetString();
        }
        catch (JsonException) { /* fall through */ }
        return body.Length > 500 ? body[..500] : body;
    }
}

public sealed class MigrationApiException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public MigrationApiException(HttpStatusCode statusCode, string message) : base(message) => StatusCode = statusCode;
}
