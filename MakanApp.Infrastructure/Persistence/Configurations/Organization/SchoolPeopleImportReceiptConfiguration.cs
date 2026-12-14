using MakanApp.Domain.Identity;
using MakanApp.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using School = MakanApp.Domain.Organization.Organization;

namespace MakanApp.Infrastructure.Persistence.Configurations.Organization;

public sealed class SchoolPeopleImportReceiptConfiguration : IEntityTypeConfiguration<SchoolPeopleImportReceipt>
{
    public void Configure(EntityTypeBuilder<SchoolPeopleImportReceipt> builder)
    {
        builder.ToTable("SchoolPeopleImportReceipts", "organization");
        builder.HasKey(r => new { r.OrganizationId, r.ActorUserId, r.ClientOperationId });
        builder.Property(r => r.RequestHash).HasMaxLength(64).IsFixedLength();
        builder.HasOne<School>().WithMany().HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
