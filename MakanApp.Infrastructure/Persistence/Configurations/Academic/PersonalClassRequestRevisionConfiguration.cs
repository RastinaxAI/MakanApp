using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MakanApp.Infrastructure.Persistence.Configurations.Academic;

public sealed class PersonalClassRequestRevisionConfiguration : IEntityTypeConfiguration<PersonalClassRequestRevision>
{
    public void Configure(EntityTypeBuilder<PersonalClassRequestRevision> b)
    {
        b.ToTable("PersonalClassRequestRevisions", "academic", t =>
        {
            t.HasCheckConstraint("CK_PersonalClassRequestRevisions_Number", "[RevisionNumber] > 0");
            t.HasCheckConstraint("CK_PersonalClassRequestRevisions_Capacity", "[SuggestedCapacity] > 0");
        });
        b.HasKey(x => new { x.RequestId, x.RevisionNumber });
        b.Property(x => x.Title).HasMaxLength(PersonalClassRequest.MaximumTitleLength);
        b.Property(x => x.Purpose).HasMaxLength(PersonalClassRequest.MaximumPurposeLength);
        b.Property(x => x.Description).HasMaxLength(PersonalClassRequest.MaximumDescriptionLength);
        b.Property(x => x.Rules).HasMaxLength(PersonalClass.MaximumRulesLength);
        b.HasOne<PersonalClassRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SuggestedManagerUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SuggestedTeacherUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PersonalClassRequestRevisionEventConfiguration : IEntityTypeConfiguration<PersonalClassRequestRevisionEvent>
{
    public void Configure(EntityTypeBuilder<PersonalClassRequestRevisionEvent> b)
    {
        b.ToTable("PersonalClassRequestRevisionEvents", "academic");
        b.HasKey(x => x.AuditId);
        b.Property(x => x.InputVersion).HasColumnType("binary(8)");
        b.HasOne<AdminAuditLog>().WithMany().HasForeignKey(x => x.AuditId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PersonalClassRequestRevision>().WithMany().HasForeignKey(x => new { x.RequestId, x.RevisionNumber })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RequestId, x.RevisionNumber, x.InputVersion }).IsUnique();
    }
}
