using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Jenkins.Contracts.Builds;
using Jenkins.Contracts.Pipelines;
using Jenkins.Contracts.PipelineRuns;
using Jenkins.Contracts.Repositories;

namespace Mcp.Gateway.Services;

/// <summary>Thin read-only client over jenkins-api (CI). Matches the API's Web+enum-string JSON.</summary>
public sealed class CiClient
{
    internal static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _http;
    public CiClient(HttpClient http) => _http = http;

    public async Task<IReadOnlyList<PipelineSummaryDto>> ListPipelinesAsync(CancellationToken ct)
        => await _http.GetFromJsonAsync<List<PipelineSummaryDto>>("api/jenkins/pipelines", Json, ct) ?? [];

    public async Task<IReadOnlyList<PipelineRunSummaryDto>> ListPipelineRunsAsync(Guid? pipelineId, int take, CancellationToken ct)
    {
        var url = $"api/jenkins/pipeline-runs?take={take}" + (pipelineId is { } p ? $"&pipelineId={p}" : "");
        return await _http.GetFromJsonAsync<List<PipelineRunSummaryDto>>(url, Json, ct) ?? [];
    }

    public Task<PipelineRunDto?> GetPipelineRunAsync(Guid id, CancellationToken ct)
        => _http.GetFromJsonAsync<PipelineRunDto>($"api/jenkins/pipeline-runs/{id}", Json, ct);

    public async Task<IReadOnlyList<RepositoryDto>> ListRepositoriesAsync(bool? onlyActive, CancellationToken ct)
    {
        var url = "api/jenkins/repositories" + (onlyActive is { } a ? $"?onlyActive={(a ? "true" : "false")}" : "");
        return await _http.GetFromJsonAsync<List<RepositoryDto>>(url, Json, ct) ?? [];
    }

    public async Task<IReadOnlyList<BuildSummaryDto>> ListBuildsAsync(Guid repositoryId, int take, CancellationToken ct)
        => await _http.GetFromJsonAsync<List<BuildSummaryDto>>($"api/jenkins/builds?repositoryId={repositoryId}&take={take}", Json, ct) ?? [];
}
