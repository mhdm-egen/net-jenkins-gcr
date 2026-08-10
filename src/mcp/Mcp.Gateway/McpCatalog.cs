using System.ComponentModel;
using System.Reflection;
using System.Text;
using ModelContextProtocol.Server;

namespace Mcp.Gateway;

public sealed record McpToolInfo(string Name, string Description, string Group);

/// <summary>
/// Reflects the <c>[McpServerTool]</c> methods in this assembly into a friendly catalog for a
/// plain REST <c>GET /tools</c> endpoint, so the web-admin MCP page can show what's available
/// without performing the MCP JSON-RPC handshake. Names match the SDK's snake_case convention.
/// </summary>
public static class McpCatalog
{
    public static IReadOnlyList<McpToolInfo> Describe()
    {
        var tools = new List<McpToolInfo>();
        foreach (var type in typeof(McpCatalog).Assembly.GetTypes()
                     .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null))
        {
            var group = type.Name.EndsWith("Tools", StringComparison.Ordinal)
                ? type.Name[..^"Tools".Length]
                : type.Name;

            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Static |
                                              BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.GetCustomAttribute<McpServerToolAttribute>() is null) continue;
                var desc = m.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty;
                tools.Add(new McpToolInfo(ToSnakeCase(m.Name), desc, group));
            }
        }
        return tools.OrderBy(t => t.Group).ThenBy(t => t.Name).ToList();
    }

    private static string ToSnakeCase(string name)
    {
        var sb = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
