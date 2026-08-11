using CodeMigration.Contracts.Runs;

namespace CodeMigration.Application.Abstractions;

/// <summary>
/// Read-model port for migration runs. Handlers delegate to the reader so list/detail
/// projections run as flat, untracked SELECTs without materializing aggregates.
/// </summary>
public interface IMigrationRunReader
{
    Task<IReadOnlyList<MigrationRunSummaryDto>> ListAsync(Guid? repositoryId, CancellationToken cancellationToken = default);
    Task<MigrationRunDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
