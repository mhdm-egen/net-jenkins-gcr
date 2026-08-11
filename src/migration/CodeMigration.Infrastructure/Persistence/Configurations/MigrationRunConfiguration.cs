using CodeMigration.Domain.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CodeMigration.Infrastructure.Persistence.Configurations;

/// <summary>
/// The migration-run aggregate. Enums stored as ints; <see cref="MigrationRun.Diff"/> and
/// <see cref="MigrationRun.Log"/> are unbounded (nvarchar(max)) — an agent diff/log can be large.
/// </summary>
public sealed class MigrationRunConfiguration : IEntityTypeConfiguration<MigrationRun>
{
    public void Configure(EntityTypeBuilder<MigrationRun> b)
    {
        b.ToTable("MigrationRun");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.RepositoryId).IsRequired();
        b.Property(r => r.RepositoryName).HasMaxLength(200).IsRequired();
        b.Property(r => r.GitUrl).HasMaxLength(500).IsRequired();
        b.Property(r => r.Branch).HasMaxLength(200).IsRequired();
        b.Property(r => r.Recipe).HasConversion<int>().IsRequired();
        b.Property(r => r.Status).HasConversion<int>().IsRequired();
        b.Property(r => r.TriggeredBy).HasMaxLength(200).IsRequired();
        b.Property(r => r.Summary).HasMaxLength(1000);
        b.Property(r => r.Diff);   // nvarchar(max)
        b.Property(r => r.Log);    // nvarchar(max)
        b.Property(r => r.FailureReason).HasMaxLength(2000);
        b.Property(r => r.DecisionBy).HasMaxLength(200);
        b.Property(r => r.PrUrl).HasMaxLength(500);
        b.Property(r => r.ChangedFilesJson);   // nvarchar(max) — captured file snapshot for re-apply
        b.Property(r => r.RequestedAtUtc).IsRequired();

        b.HasIndex(r => r.RepositoryId);
        b.HasIndex(r => r.Status);
    }
}
