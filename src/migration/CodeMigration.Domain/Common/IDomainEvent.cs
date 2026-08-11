namespace CodeMigration.Domain.Common;

/// <summary>
/// Marker for things-that-happened in the code-migration domain. Concrete events are
/// records under the relevant aggregate's <c>Events/</c> folder. Dispatched by the
/// Infrastructure's UnitOfWork after SaveChangesAsync via Wolverine's in-process bus
/// (same pattern as the jenkins/deployment services).
/// </summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAtUtc { get; }
}
