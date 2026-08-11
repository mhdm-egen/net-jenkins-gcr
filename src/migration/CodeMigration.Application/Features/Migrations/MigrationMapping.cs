using CodeMigration.Contracts.Runs;
using CodeMigration.Domain.Runs;

namespace CodeMigration.Application.Features.Migrations;

/// <summary>DTO ⇄ domain mappers for the migration-run slice.</summary>
internal static class MigrationMapping
{
    public static MigrationRecipeKind ToDomain(this MigrationRecipeKindDto recipe) => (MigrationRecipeKind)(int)recipe;

    public static MigrationRunDto ToDto(this MigrationRun r) => new(
        r.Id,
        r.RepositoryId,
        r.RepositoryName,
        r.GitUrl,
        r.Branch,
        (MigrationRecipeKindDto)(int)r.Recipe,
        (MigrationRunStatusDto)(int)r.Status,
        r.TriggeredBy,
        r.Summary,
        r.Diff,
        r.Log,
        r.FailureReason,
        r.DecisionBy,
        r.PrUrl,
        r.RequestedAtUtc,
        r.StartedAtUtc,
        r.CompletedAtUtc);
}
