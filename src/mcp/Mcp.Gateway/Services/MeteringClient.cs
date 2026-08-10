using System.Net.Http.Json;
using Metering.Contracts.Usage;

namespace Mcp.Gateway.Services;

/// <summary>Thin read-only client over metering-api.</summary>
public sealed class MeteringClient
{
    private readonly HttpClient _http;
    public MeteringClient(HttpClient http) => _http = http;

    public Task<UsageSummaryDto?> GetUsageSummaryAsync(int days, CancellationToken ct)
        => _http.GetFromJsonAsync<UsageSummaryDto>($"api/metering/usage/summary?fromUtc={From(days)}", CiClient.Json, ct);

    public async Task<IReadOnlyList<MeterTotalDto>> GetMeterTotalsAsync(int days, CancellationToken ct)
        => await _http.GetFromJsonAsync<List<MeterTotalDto>>($"api/metering/usage/meters?fromUtc={From(days)}", CiClient.Json, ct) ?? [];

    private static string From(int days) =>
        Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-Math.Abs(days)).ToString("O"));
}
