using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CodeMigration.Infrastructure.Persistence;

/// <summary>Lets <c>dotnet ef</c> build the context without a running host (design-time only).</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MigrationDbContext>
{
    public MigrationDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("MIGRATION_CONNECTIONSTRING")
            ?? "Server=localhost;Database=Migration;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True;";
        var opts = new DbContextOptionsBuilder<MigrationDbContext>()
            .UseSqlServer(connection, b => b.MigrationsAssembly(typeof(MigrationDbContext).Assembly.GetName().Name))
            .Options;
        return new MigrationDbContext(opts);
    }
}
