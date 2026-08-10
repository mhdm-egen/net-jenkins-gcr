using System.Net.Http.Json;

namespace Cicd.Web.Admin.Services.Mcp;

/// <summary>Reads the mcp-gateway's health + tool catalog for the MCP hub page. No-ops when unconfigured.</summary>
public sealed class McpGatewayClient
{
    private readonly HttpClient _http;
    private readonly McpGatewayOptions _options;

    public McpGatewayClient(HttpClient http, McpGatewayOptions options)
    {
        _http = http;
        _options = options;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.BaseUrl);

    /// <summary>Host-facing endpoint an MCP client connects to (shown in the snippets).</summary>
    public string PublicUrl => _options.PublicUrl;

    public async Task<bool> IsReachableAsync(CancellationToken ct = default)
    {
        if (!IsConfigured) return false;
        try
        {
            using var resp = await _http.GetAsync("", ct);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<McpToolInfo>> GetToolsAsync(CancellationToken ct = default)
    {
        if (!IsConfigured) return [];
        return await _http.GetFromJsonAsync<List<McpToolInfo>>("tools", ct) ?? [];
    }
}
