namespace Cicd.Web.Admin.Services.Mcp;

/// <summary>One MCP tool as reported by the gateway's REST catalog (GET /tools).</summary>
public sealed record McpToolInfo(string Name, string Description, string Group);
