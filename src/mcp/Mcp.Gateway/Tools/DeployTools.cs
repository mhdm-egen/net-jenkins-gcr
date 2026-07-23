using System.ComponentModel;
using Deployment.Contracts.AspireApps;
using Deployment.Contracts.Catalog;
using Deployment.Contracts.Runs;
using Mcp.Gateway.Services;
using ModelContextProtocol.Server;

namespace Mcp.Gateway.Tools;

/// <summary>Read-only deployment tools exposed to MCP clients.</summary>
[McpServerToolType]
public static class DeployTools
{
    [McpServerTool, Description("List deployable services (name, container, active flag).")]
    public static Task<IReadOnlyList<ServiceDto>> ListServices(DeployClient deploy, CancellationToken ct)
        => deploy.ListServicesAsync(ct);

    [McpServerTool, Description("List deployment environments (project, region, protected flag).")]
    public static Task<IReadOnlyList<EnvironmentDto>> ListEnvironments(DeployClient deploy, CancellationToken ct)
        => deploy.ListEnvironmentsAsync(ct);

    [McpServerTool, Description("List deployment runs, most recent first, with status, version, and failure reason. Optionally filter by serviceId.")]
    public static Task<IReadOnlyList<DeploymentRunDto>> ListDeployRuns(
        DeployClient deploy,
        [Description("Optional service id (GUID) to filter runs.")] Guid? serviceId = null,
        CancellationToken ct = default)
        => deploy.ListRunsAsync(serviceId, ct);

    [McpServerTool, Description("Get one deployment run with per-step results, rollout state, and failure reason.")]
    public static Task<DeploymentRunDto?> GetDeployRun(
        DeployClient deploy,
        [Description("Deployment run id (GUID).")] Guid id,
        CancellationToken ct)
        => deploy.GetRunAsync(id, ct);

    [McpServerTool, Description("List Aspire applications and their target environments.")]
    public static Task<IReadOnlyList<AspireApplicationDto>> ListAspireApps(DeployClient deploy, CancellationToken ct)
        => deploy.ListAspireAppsAsync(ct);
}
