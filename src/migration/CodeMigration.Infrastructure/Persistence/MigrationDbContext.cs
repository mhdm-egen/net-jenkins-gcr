using CodeMigration.Domain.Runs;
using Microsoft.EntityFrameworkCore;

namespace CodeMigration.Infrastructure.Persistence;

public sealed class MigrationDbContext : DbContext
{
    public MigrationDbContext(DbContextOptions<MigrationDbContext> options) : base(options) { }

    public DbSet<MigrationRun> MigrationRuns => Set<MigrationRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MigrationDbContext).Assembly);
    }
}
