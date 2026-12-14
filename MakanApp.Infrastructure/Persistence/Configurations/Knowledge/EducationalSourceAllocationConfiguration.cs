using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Knowledge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using School = MakanApp.Domain.Organization.Organization;

namespace MakanApp.Infrastructure.Persistence.Configurations.Knowledge;

public sealed class EducationalSourceAllocationConfiguration : IEntityTypeConfiguration<EducationalSourceAllocation>
{
    public void Configure(EntityTypeBuilder<EducationalSourceAllocation> b)
    {
        b.ToTable("EducationalSourceAllocations", "knowledge", t =>
        {
            t.HasCheckConstraint("CK_SourceAllocation_OneTarget",
                "([ClassId] IS NOT NULL AND [CourseId] IS NULL) OR ([ClassId] IS NULL AND [CourseId] IS NOT NULL)");
            t.HasCheckConstraint("CK_SourceAllocation_Revocation",
                "[SourceVersion]>0 AND (([RevokedAtUtc] IS NULL AND [RevokedByUserId] IS NULL) OR " +
                "([RevokedAtUtc] IS NOT NULL AND [RevokedByUserId] IS NOT NULL AND [RevokedAtUtc]>=[AssignedAtUtc]))");
        });
        b.HasKey(a => a.Id);
        b.Property(a => a.RowVersion).IsRowVersion();
        b.HasIndex(a => new { a.SourceId, a.ClassId }).IsUnique().HasFilter("[ClassId] IS NOT NULL");
        b.HasIndex(a => new { a.SourceId, a.CourseId }).IsUnique().HasFilter("[CourseId] IS NOT NULL");
        b.HasIndex(a => new { a.OrganizationId, a.ClassId, a.SourceId }).HasFilter("[ClassId] IS NOT NULL AND [RevokedAtUtc] IS NULL");
        b.HasOne<EducationalSourceVersion>().WithMany().HasForeignKey(a => new { a.SourceId, Number = a.SourceVersion })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<School>().WithMany().HasForeignKey(a => a.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Class>().WithMany().HasForeignKey(a => new { a.OrganizationId, a.ClassId })
            .HasPrincipalKey(c => new { c.OrganizationId, c.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Course>().WithMany().HasForeignKey(a => new { a.OrganizationId, a.CourseId })
            .HasPrincipalKey(c => new { c.OrganizationId, c.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(a => a.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(a => a.RevokedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
