using CodeMigration.Application.Abstractions;
using CodeMigration.Contracts.Runs;
using Microsoft.EntityFrameworkCore;

namespace CodeMigration.Infrastructure.Persistence.Readers;

/// <summary>
/// Read-model reader for migration runs. Projects to lightweight columns for the list
/// (no Diff/Log) and maps enums client-side after materialization (keeps the SQL a plain
/// column read — no untranslatable enum-to-enum casts in the query tree).
/// </summary>
public sealed class EfMigrationRunReader : IMigrationRunReader
{
    private readonly MigrationDbContext _db;

    public EfMigrationRunReader(MigrationDbContext db) => _db = db;

    public async Task<IReadOnlyList<MigrationRunSummaryDto>> ListAsync(Guid? repositoryId, CancellationToken cancellationToken = default)
    {
        var rows = await _db.MigrationRuns.AsNoTracking()
            .Where(r => !repositoryId.HasValue || r.RepositoryId == repositoryId.Value)
            .OrderByDescending(r => r.RequestedAtUtc)
            .Select(r => new
            {
                r.Id, r.RepositoryId, r.RepositoryName, r.Recipe, r.Status,
                r.TriggeredBy, r.Summary, r.RequestedAtUtc, r.CompletedAtUtc,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(r => new MigrationRunSummaryDto(
            r.Id, r.RepositoryId, r.RepositoryName,
            (MigrationRecipeKindDto)(int)r.Recipe, (MigrationRunStatusDto)(int)r.Status,
            r.TriggeredBy, r.Summary, r.RequestedAtUtc, r.CompletedAtUtc)).ToList();
    }

    public async Task<MigrationRunDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var r = await _db.MigrationRuns.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            .ConfigureAwait(false);
        if (r is null) return null;

        return new MigrationRunDto(
            r.Id, r.RepositoryId, r.RepositoryName, r.GitUrl, r.Branch,
            (MigrationRecipeKindDto)(int)r.Recipe, (MigrationRunStatusDto)(int)r.Status,
            r.TriggeredBy, r.Summary, r.Diff, r.Log, r.FailureReason, r.DecisionBy, r.PrUrl,
            r.RequestedAtUtc, r.StartedAtUtc, r.CompletedAtUtc);
    }
}
