namespace Cicd.Web.Admin.Services.Mcp;

/// <summary>
/// Points web-admin at the mcp-gateway. <see cref="BaseUrl"/> is the internal URL web-admin
/// calls (injected by the Aspire host / compose); <see cref="PublicUrl"/> is the host-facing
/// endpoint shown in the connection snippets an MCP client would use.
/// </summary>
public sealed record McpGatewayOptions
{
    public const string SectionName = "Mcp:Gateway";

    public string BaseUrl { get; init; } = string.Empty;

    public string PublicUrl { get; init; } = "http://localhost:7231/mcp";
}
