using System.Net.Http.Json;
using Deployment.Contracts.AspireApps;
using Deployment.Contracts.Catalog;
using Deployment.Contracts.Runs;

namespace Mcp.Gateway.Services;

/// <summary>Thin read-only client over deployment-api.</summary>
public sealed class DeployClient
{
    private readonly HttpClient _http;
    public DeployClient(HttpClient http) => _http = http;

    public async Task<IReadOnlyList<ServiceDto>> ListServicesAsync(CancellationToken ct)
        => await _http.GetFromJsonAsync<List<ServiceDto>>("api/deployment/services", CiClient.Json, ct) ?? [];

    public async Task<IReadOnlyList<EnvironmentDto>> ListEnvironmentsAsync(CancellationToken ct)
        => await _http.GetFromJsonAsync<List<EnvironmentDto>>("api/deployment/environments", CiClient.Json, ct) ?? [];

    public async Task<IReadOnlyList<DeploymentRunDto>> ListRunsAsync(Guid? serviceId, CancellationToken ct)
    {
        var url = "api/deployment/runs" + (serviceId is { } s ? $"?serviceId={s}" : "");
        return await _http.GetFromJsonAsync<List<DeploymentRunDto>>(url, CiClient.Json, ct) ?? [];
    }

    public Task<DeploymentRunDto?> GetRunAsync(Guid id, CancellationToken ct)
        => _http.GetFromJsonAsync<DeploymentRunDto>($"api/deployment/runs/{id}", CiClient.Json, ct);

    public async Task<IReadOnlyList<AspireApplicationDto>> ListAspireAppsAsync(CancellationToken ct)
        => await _http.GetFromJsonAsync<List<AspireApplicationDto>>("api/deployment/aspire-apps", CiClient.Json, ct) ?? [];
}
