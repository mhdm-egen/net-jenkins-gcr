using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Cicd.Web.Admin.Services.Mcp;

/// <summary>A tool as seen through the live MCP connection, with its parsed input params.</summary>
public sealed record McpToolDescriptor(string Name, string? Description, string Group, IReadOnlyList<McpToolParam> Params);

/// <summary>One input parameter parsed from a tool's JSON input schema.</summary>
public sealed record McpToolParam(string Name, string JsonType, bool Required, string? Description);

/// <summary>Result of invoking a tool: the (pretty) JSON payload + whether it was an error.</summary>
public sealed record McpCallResult(string Json, bool IsError);

/// <summary>
/// web-admin acting as a real MCP client: connects to the gateway's Streamable-HTTP endpoint,
/// lists tools (with input schemas), and invokes them — the same path an external agent uses.
/// Connects per operation (short-lived client). No-ops when the gateway isn't configured.
/// </summary>
public sealed class McpPlaygroundClient
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly McpGatewayOptions _options;

    public McpPlaygroundClient(McpGatewayOptions options) => _options = options;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.BaseUrl);

    private Uri Endpoint() => new(_options.BaseUrl.TrimEnd('/') + "/mcp");

    private async Task<McpClient> ConnectAsync(CancellationToken ct)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = Endpoint(),
            TransportMode = HttpTransportMode.StreamableHttp,
            Name = "web-admin",
        });
        return await McpClient.CreateAsync(transport, cancellationToken: ct);
    }

    public async Task<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken ct = default)
    {
        if (!IsConfigured) return [];
        await using var client = await ConnectAsync(ct);
        var tools = await client.ListToolsAsync(cancellationToken: ct);
        return tools
            .Select(t => new McpToolDescriptor(t.Name, t.Description, GroupOf(t.Name), ParseParams(t.JsonSchema)))
            .OrderBy(t => t.Group)
            .ThenBy(t => t.Name)
            .ToList();
    }

    public async Task<McpCallResult> CallToolAsync(string name, IReadOnlyDictionary<string, object?> args, CancellationToken ct = default)
    {
        if (!IsConfigured) return new McpCallResult("(mcp gateway not configured)", IsError: true);
        await using var client = await ConnectAsync(ct);
        var result = await client.CallToolAsync(name, args, cancellationToken: ct);
        return new McpCallResult(ExtractJson(result), result.IsError == true);
    }

    private static string ExtractJson(CallToolResult result)
    {
        if (result.StructuredContent is { } structured)
            return JsonSerializer.Serialize(structured, Indented);

        var text = string.Join("\n", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
        if (string.IsNullOrWhiteSpace(text)) return "(no content)";
        try
        {
            using var doc = JsonDocument.Parse(text);
            return JsonSerializer.Serialize(doc, Indented);
        }
        catch
        {
            return text;
        }
    }

    private static IReadOnlyList<McpToolParam> ParseParams(JsonElement schema)
    {
        var list = new List<McpToolParam>();
        if (schema.ValueKind != JsonValueKind.Object) return list;

        var required = new HashSet<string>(StringComparer.Ordinal);
        if (schema.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.Array)
            foreach (var r in req.EnumerateArray())
                if (r.ValueKind == JsonValueKind.String) required.Add(r.GetString()!);

        if (schema.TryGetProperty("properties", out var props) && props.ValueKind == JsonValueKind.Object)
            foreach (var p in props.EnumerateObject())
            {
                var desc = p.Value.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String
                    ? d.GetString() : null;
                list.Add(new McpToolParam(p.Name, JsonTypeOf(p.Value), required.Contains(p.Name), desc));
            }

        return list;
    }

    // "type" may be a string, or an array like ["integer","null"] for optionals.
    private static string JsonTypeOf(JsonElement prop)
    {
        if (!prop.TryGetProperty("type", out var type)) return "string";
        if (type.ValueKind == JsonValueKind.String) return type.GetString() ?? "string";
        if (type.ValueKind == JsonValueKind.Array)
            foreach (var t in type.EnumerateArray())
                if (t.ValueKind == JsonValueKind.String && t.GetString() is { } s && s != "null") return s;
        return "string";
    }

    private static string GroupOf(string name) =>
        name.Contains("pipeline") || name.Contains("build") || name.Contains("repositor") ? "CI"
        : name.Contains("usage") || name.Contains("meter") ? "Metering"
        : name.Contains("deploy") || name.Contains("service") || name.Contains("environment") || name.Contains("aspire") ? "Deployment"
        : "Other";
}
