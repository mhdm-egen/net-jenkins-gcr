using Mcp.Gateway;
using Mcp.Gateway.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Base URLs of the services the gateway reads from (injected by the Aspire host / compose).
string BaseUrl(string key, string fallback)
{
    var v = builder.Configuration[key] ?? fallback;
    return v.EndsWith('/') ? v : v + "/";
}

builder.Services.AddHttpClient<CiClient>(c =>
{
    c.BaseAddress = new Uri(BaseUrl("JenkinsApi:BaseUrl", "http://localhost:5310"));
    c.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHttpClient<DeployClient>(c =>
{
    c.BaseAddress = new Uri(BaseUrl("Deployment:Api:BaseUrl", "http://localhost:7228"));
    c.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHttpClient<MeteringClient>(c =>
{
    c.BaseAddress = new Uri(BaseUrl("Metering:Api:BaseUrl", "http://localhost:7230"));
    c.Timeout = TimeSpan.FromSeconds(30);
});

// MCP server over Streamable HTTP. Tools are the [McpServerToolType] classes in this assembly.
// Tier-0 = read-only; auth (OAuth scopes) + write tiers are the next hardening step.
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

var app = builder.Build();

app.MapDefaultEndpoints();
app.MapGet("/", () => Results.Ok(new { name = "Mcp.Gateway", status = "ready", mcp = "/mcp (streamable http, read-only)" }));

// Friendly REST catalog of the MCP tools (for the web-admin MCP page / quick inspection).
app.MapGet("/tools", () => Results.Ok(McpCatalog.Describe()));

// MCP endpoint (JSON-RPC over Streamable HTTP).
app.MapMcp("/mcp");

app.Run();
