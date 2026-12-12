using MakanApp.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MakanApp.Infrastructure.Persistence.Configurations.Identity;

public sealed class OtpDispatchReservationConfiguration : IEntityTypeConfiguration<OtpDispatchReservation>
{
    public void Configure(EntityTypeBuilder<OtpDispatchReservation> builder)
    {
        builder.ToTable("OtpDispatchReservations", "identity", t =>
            t.HasCheckConstraint("CK_OtpDispatchReservations_Window", "[ExpiresAtUtc] > [ReservedAtUtc]"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.RecipientKey).HasColumnType("char(64)").IsRequired();
        builder.HasIndex(r => new { r.RecipientKey, r.ReservedAtUtc });
        builder.HasIndex(r => r.ExpiresAtUtc);
    }
}
