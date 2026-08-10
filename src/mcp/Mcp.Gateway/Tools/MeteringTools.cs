using System.ComponentModel;
using Mcp.Gateway.Services;
using Metering.Contracts.Usage;
using ModelContextProtocol.Server;

namespace Mcp.Gateway.Tools;

/// <summary>Read-only metering / cost tools exposed to MCP clients.</summary>
[McpServerToolType]
public static class MeteringTools
{
    [McpServerTool, Description("AI token usage + cost rollup over the last N days (tokens, cost, cache-hit rate, by-model, by-feature).")]
    public static Task<UsageSummaryDto?> GetAiUsageSummary(
        MeteringClient metering,
        [Description("Window in days (default 30).")] int days = 30,
        CancellationToken ct = default)
        => metering.GetUsageSummaryAsync(days, ct);

    [McpServerTool, Description("Totals per meter kind (AI tokens, build activity, deploy runs) over the last N days.")]
    public static Task<IReadOnlyList<MeterTotalDto>> GetMeterTotals(
        MeteringClient metering,
        [Description("Window in days (default 30).")] int days = 30,
        CancellationToken ct = default)
        => metering.GetMeterTotalsAsync(days, ct);
}
