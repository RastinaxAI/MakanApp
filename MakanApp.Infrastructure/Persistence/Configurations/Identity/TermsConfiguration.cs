using MakanApp.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MakanApp.Infrastructure.Persistence.Configurations.Identity;

public sealed class TermsConfiguration : IEntityTypeConfiguration<TermsRelease>, IEntityTypeConfiguration<TermsAcceptance>
{
    public void Configure(EntityTypeBuilder<TermsRelease> b)
    {
        b.ToTable("TermsReleases", "identity", t => t.HasCheckConstraint("CK_TermsReleases_Published",
            "[PublishedAtUtc] IS NULL OR [PublishedAtUtc] >= [CreatedAtUtc]"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TermsVersion).HasMaxLength(64);
        b.Property(x => x.PrivacyVersion).HasMaxLength(64);
        b.Property(x => x.TermsText).HasMaxLength(100000);
        b.Property(x => x.PrivacyText).HasMaxLength(100000);
        b.HasIndex(x => new { x.TermsVersion, x.PrivacyVersion }).IsUnique();
        b.HasIndex(x => x.EffectiveAtUtc).IsUnique().HasFilter("[PublishedAtUtc] IS NOT NULL");
    }

    public void Configure(EntityTypeBuilder<TermsAcceptance> b)
    {
        b.ToTable("TermsAcceptances", "identity");
        b.HasKey(x => new { x.UserId, x.ReleaseId });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TermsRelease>().WithMany().HasForeignKey(x => x.ReleaseId).OnDelete(DeleteBehavior.Restrict);
    }
}
