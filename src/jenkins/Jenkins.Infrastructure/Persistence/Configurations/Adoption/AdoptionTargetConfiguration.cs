using Jenkins.Domain.Adoption;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jenkins.Infrastructure.Persistence.Configurations.Adoption;

/// <summary>
/// The migration-plan aggregate. One plan per repository (unique index on
/// <see cref="AdoptionTarget.RepositoryId"/>); the phase enum is stored as an int.
/// Not FK-constrained to <c>SourceRepository</c> — a plan can be authored before the
/// repo is registered (Planned phase) and the board tolerates orphans.
/// </summary>
public sealed class AdoptionTargetConfiguration : IEntityTypeConfiguration<AdoptionTarget>
{
    public void Configure(EntityTypeBuilder<AdoptionTarget> b)
    {
        b.ToTable("AdoptionTarget");
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).ValueGeneratedNever();
        b.Property(t => t.RepositoryId).IsRequired();
        b.Property(t => t.Owner).HasMaxLength(200);
        b.Property(t => t.TargetDate);
        b.Property(t => t.Phase).HasConversion<int>().IsRequired();
        b.Property(t => t.Notes).HasMaxLength(2000);
        b.Property(t => t.CreatedAtUtc).IsRequired();
        b.Property(t => t.UpdatedAtUtc).IsRequired();

        b.HasIndex(t => t.RepositoryId).IsUnique();
    }
}
