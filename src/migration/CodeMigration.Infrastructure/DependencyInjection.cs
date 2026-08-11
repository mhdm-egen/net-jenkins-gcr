using CodeMigration.Application.Abstractions;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using CodeMigration.Infrastructure.Messaging;
using CodeMigration.Infrastructure.Persistence;
using CodeMigration.Infrastructure.Persistence.Readers;
using CodeMigration.Infrastructure.Persistence.Repositories;
using CodeMigration.Infrastructure.Recipes;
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

        // NuGet-modernization recipe: version source (nuget.org flat-container by default; point at a
        // Nexus nuget proxy via Migration:NuGet:FlatContainerBaseUrl to constrain to your feed) + the
        // clone/analyze/edit/diff runner.
        var flatBase = configuration["Migration:NuGet:FlatContainerBaseUrl"]
                       ?? "https://api.nuget.org/v3-flatcontainer/";
        services.AddHttpClient<INuGetVersionSource, NuGetFlatContainerVersionSource>(c =>
        {
            c.BaseAddress = new Uri(flatBase.EndsWith('/') ? flatBase : flatBase + "/");
            c.Timeout = TimeSpan.FromSeconds(20);
        });

        // Build verification + fix-the-breaks tuning (off by default). The AI service itself
        // (IAiInsightService) is registered by the host's AddCicdAi.
        var recipeOptions = configuration.GetSection(RecipeOptions.SectionName).Get<RecipeOptions>() ?? new RecipeOptions();
        services.AddSingleton(recipeOptions);
        services.AddScoped<IBuildVerifier, DotnetBuildVerifier>();

        services.AddScoped<IMigrationRecipeRunner, MigrationRecipeRunner>();

        // Delivery: open a PR from an approved run. Token via Migration:Git:Token (env only).
        var gitOptions = configuration.GetSection(MigrationGitOptions.SectionName).Get<MigrationGitOptions>() ?? new MigrationGitOptions();
        services.AddSingleton(gitOptions);
        services.AddHttpClient<IPullRequestPublisher, GitHubPullRequestPublisher>();

        return services;
    }
}
