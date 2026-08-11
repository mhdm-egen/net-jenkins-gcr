using CodeMigration.Domain.Runs;

namespace CodeMigration.Infrastructure.Persistence.Repositories;

public sealed class MigrationRunStore : EfRepository<MigrationRun, Guid>, IMigrationRunStore
{
    public MigrationRunStore(MigrationDbContext db) : base(db) { }
}
