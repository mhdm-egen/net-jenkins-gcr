namespace Cicd.Web.Admin.Services.Migration;

/// <summary>Options for the CodeMigration.Api typed HttpClient. Bound from <c>"Migration:Api"</c>.</summary>
public sealed class MigrationApiOptions
{
    public const string SectionName = "Migration:Api";

    /// <summary>Fallback matches migration-api's pinned Aspire http endpoint, so the admin UI still
    /// reaches it if the injected <c>Migration:Api:BaseUrl</c> is ever absent. Empty => the cockpit
    /// page shows an "unconfigured" banner and no-ops.</summary>
    public string BaseUrl { get; set; } = "http://localhost:7232";
}
