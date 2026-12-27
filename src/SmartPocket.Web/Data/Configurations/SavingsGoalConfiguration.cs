using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Data.Configurations;

public sealed class SavingsGoalConfiguration : IEntityTypeConfiguration<SavingsGoal>
{
    public void Configure(EntityTypeBuilder<SavingsGoal> builder)
    {
        builder.ToTable("SavingsGoals", table =>
        {
            table.HasCheckConstraint("CK_SavingsGoals_Name", "length(trim(Name)) > 0");
            table.HasCheckConstraint("CK_SavingsGoals_TargetAmount", "CAST(TargetAmount AS NUMERIC) > 0");
        });

        builder.Property(goal => goal.UserId).HasMaxLength(450);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(goal => goal.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasAlternateKey(goal => new { goal.Id, goal.UserId });
        builder.HasIndex(goal => new { goal.UserId, goal.Deadline });
    }
}
