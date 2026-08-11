using CodeMigration.Application.Abstractions;
using CodeMigration.Contracts.Runs;

namespace CodeMigration.Application.Features.Migrations;

public sealed record ListMigrationRunsQuery(Guid? RepositoryId);

public sealed class ListMigrationRunsHandler
{
    private readonly IMigrationRunReader _reader;
    public ListMigrationRunsHandler(IMigrationRunReader reader) => _reader = reader;

    public Task<IReadOnlyList<MigrationRunSummaryDto>> HandleAsync(ListMigrationRunsQuery query, CancellationToken cancellationToken = default)
        => _reader.ListAsync(query.RepositoryId, cancellationToken);
}

public sealed record GetMigrationRunQuery(Guid Id);

public sealed class GetMigrationRunHandler
{
    private readonly IMigrationRunReader _reader;
    public GetMigrationRunHandler(IMigrationRunReader reader) => _reader = reader;

    public Task<MigrationRunDto?> HandleAsync(GetMigrationRunQuery query, CancellationToken cancellationToken = default)
        => _reader.GetByIdAsync(query.Id, cancellationToken);
}
