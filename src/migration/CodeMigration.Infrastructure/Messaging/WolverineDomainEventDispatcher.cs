using CodeMigration.Domain.Common;
using CodeMigration.Infrastructure.Persistence;
using Wolverine;

namespace CodeMigration.Infrastructure.Messaging;

/// <summary>
/// Adapts the Domain-blind <see cref="IDomainEventDispatcher"/> to Wolverine's in-process
/// bus. UnitOfWork holds the event snapshot; this hands each one to <see cref="IMessageBus.PublishAsync"/>,
/// where the <c>MigrationRunExecutor</c> (a local handler) consumes <c>MigrationRunRequested</c>.
/// </summary>
public sealed class WolverineDomainEventDispatcher : IDomainEventDispatcher
{
    private readonly IMessageBus _bus;

    public WolverineDomainEventDispatcher(IMessageBus bus) => _bus = bus;

    public Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
        => _bus.PublishAsync(domainEvent).AsTask();
}
