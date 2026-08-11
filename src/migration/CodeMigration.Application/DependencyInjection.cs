using CodeMigration.Application.Features.Migrations;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CodeMigration.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Application layer: FluentValidation registrations + handlers (registered explicitly
    /// so the list reads as a catalog of capabilities). The Wolverine-discovered
    /// <see cref="Features.Migrations.MigrationRunExecutor"/> is wired by the host's Program.cs.
    /// </summary>
    public static IServiceCollection AddMigrationApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<RequestMigrationHandler>();
        services.AddScoped<ApproveMigrationHandler>();
        services.AddScoped<RejectMigrationHandler>();
        services.AddScoped<ListMigrationRunsHandler>();
        services.AddScoped<GetMigrationRunHandler>();

        return services;
    }
}
