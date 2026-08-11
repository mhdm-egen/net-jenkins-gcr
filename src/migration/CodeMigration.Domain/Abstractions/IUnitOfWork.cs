namespace CodeMigration.Domain.Abstractions;

/// <summary>
/// Transactional save boundary. The Infrastructure implementation flushes the EF Core
/// change tracker and dispatches collected domain events through Wolverine's in-process bus.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
