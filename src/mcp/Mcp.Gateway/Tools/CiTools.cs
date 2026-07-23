using System.ComponentModel;
using Jenkins.Contracts.Builds;
using Jenkins.Contracts.Pipelines;
using Jenkins.Contracts.PipelineRuns;
using Jenkins.Contracts.Repositories;
using Mcp.Gateway.Services;
using ModelContextProtocol.Server;

namespace Mcp.Gateway.Tools;

/// <summary>Read-only CI (Jenkins) tools exposed to MCP clients.</summary>
[McpServerToolType]
public static class CiTools
{
    [McpServerTool, Description("List all CI pipelines (name, active flag, stage count).")]
    public static Task<IReadOnlyList<PipelineSummaryDto>> ListPipelines(CiClient ci, CancellationToken ct)
        => ci.ListPipelinesAsync(ct);

    [McpServerTool, Description("List recent pipeline runs, most recent first, with status and failure reason.")]
    public static Task<IReadOnlyList<PipelineRunSummaryDto>> ListPipelineRuns(
        CiClient ci,
        [Description("Optional pipeline id (GUID) to filter runs.")] Guid? pipelineId = null,
        [Description("Max runs to return (default 25).")] int take = 25,
        CancellationToken ct = default)
        => ci.ListPipelineRunsAsync(pipelineId, take, ct);

    [McpServerTool, Description("Get one pipeline run with its per-step results and failure reason.")]
    public static Task<PipelineRunDto?> GetPipelineRun(
        CiClient ci,
        [Description("Pipeline run id (GUID).")] Guid id,
        CancellationToken ct)
        => ci.GetPipelineRunAsync(id, ct);

    [McpServerTool, Description("List source repositories tracked by CI. Optionally only active ones.")]
    public static Task<IReadOnlyList<RepositoryDto>> ListRepositories(
        CiClient ci,
        [Description("Only active repositories when true.")] bool? onlyActive = null,
        CancellationToken ct = default)
        => ci.ListRepositoriesAsync(onlyActive, ct);

    [McpServerTool, Description("List recent builds for a repository (status, commit, version, timestamps).")]
    public static Task<IReadOnlyList<BuildSummaryDto>> ListBuilds(
        CiClient ci,
        [Description("Repository id (GUID).")] Guid repositoryId,
        [Description("Max builds to return (default 25).")] int take = 25,
        CancellationToken ct = default)
        => ci.ListBuildsAsync(repositoryId, take, ct);
}
