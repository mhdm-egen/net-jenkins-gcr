using CodeMigration.Domain.Abstractions;

namespace CodeMigration.Domain.Runs;

/// <summary>
/// Persistence seam for the <see cref="MigrationRun"/> aggregate (the write side).
/// Concrete impl lives in <c>CodeMigration.Infrastructure.Persistence.Repositories</c>.
/// </summary>
public interface IMigrationRunStore : IRepository<MigrationRun, Guid>
{
}
