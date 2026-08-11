using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CodeMigration.Infrastructure.Persistence;

/// <summary>
/// Wraps <see cref="MigrationDbContext.SaveChangesAsync"/> with domain-event dispatch.
/// Events raised on tracked aggregates are snapshotted, the change tracker is flushed,
/// then events are published via the in-process bus.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly MigrationDbContext _db;
    private readonly IDomainEventDispatcher _events;

    public UnitOfWork(MigrationDbContext db, IDomainEventDispatcher events)
    {
        _db = db;
        _events = events;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var pendingEvents = _db.ChangeTracker
            .Entries()
            .Select(e => e.Entity)
            .OfType<AggregateRoot<Guid>>()
            .SelectMany(a =>
            {
                var events = a.DomainEvents.ToArray();
                a.ClearDomainEvents();
                return events;
            })
            .ToArray();

        var written = await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var evt in pendingEvents)
        {
            await _events.DispatchAsync(evt, cancellationToken).ConfigureAwait(false);
        }
        return written;
    }
}

/// <summary>Abstraction over the bus (Wolverine in production). Infrastructure-internal.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default);
}
