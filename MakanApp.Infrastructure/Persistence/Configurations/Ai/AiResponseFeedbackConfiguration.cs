using MakanApp.Domain.Intelligence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MakanApp.Infrastructure.Persistence.Configurations.Ai;

public sealed class AiResponseFeedbackConfiguration : IEntityTypeConfiguration<AiResponseFeedback>
{
    public void Configure(EntityTypeBuilder<AiResponseFeedback> b)
    {
        b.ToTable("AiResponseFeedback", "intelligence", t =>
            t.HasCheckConstraint("CK_AiResponseFeedback_Rating", "[Rating] IN (1, 2)"));
        // هر پاسخ فقط یک مالک دارد. کلید خود پاسخ هم‌زمان کلید یکتا و FK است.
        b.HasKey(x => x.ResponseId);
        b.Property(x => x.ResponseId).ValueGeneratedNever();
        b.Property(x => x.Comment).HasMaxLength(1000);
        b.HasOne<AiConversationTurn>().WithOne().HasForeignKey<AiResponseFeedback>(x => x.ResponseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
