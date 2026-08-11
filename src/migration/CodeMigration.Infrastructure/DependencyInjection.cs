using CodeMigration.Application.Abstractions;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using CodeMigration.Infrastructure.Messaging;
using CodeMigration.Infrastructure.Persistence;
using CodeMigration.Infrastructure.Persistence.Readers;
using CodeMigration.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeMigration.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Infrastructure DI: EF Core DbContext (SQL Server, connection key <c>Migration</c>),
    /// the UnitOfWork + Wolverine domain-event dispatcher, and the run store + reader.
    /// </summary>
    public static IServiceCollection AddMigrationInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Migration")
            ?? throw new InvalidOperationException("ConnectionStrings:Migration is required by CodeMigration.Infrastructure.");

        services.AddDbContext<MigrationDbContext>(opts => opts.UseSqlServer(connection));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IDomainEventDispatcher, WolverineDomainEventDispatcher>();
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IMigrationRunStore, MigrationRunStore>();
        services.AddScoped<IMigrationRunReader, EfMigrationRunReader>();

        return services;
    }
}
