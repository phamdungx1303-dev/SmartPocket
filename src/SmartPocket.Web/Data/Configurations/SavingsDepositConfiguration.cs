using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Data.Configurations;

public sealed class SavingsDepositConfiguration : IEntityTypeConfiguration<SavingsDeposit>
{
    public void Configure(EntityTypeBuilder<SavingsDeposit> builder)
    {
        builder.ToTable("SavingsDeposits", table =>
        {
            table.HasCheckConstraint("CK_SavingsDeposits_Amount", "CAST(Amount AS NUMERIC) > 0");
            table.HasCheckConstraint("CK_SavingsDeposits_RequestKey", "length(trim(RequestKey)) > 0");
        });

        builder.HasKey(deposit => deposit.Id);

        builder.Property(deposit => deposit.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(deposit => deposit.SavingsGoalId)
            .IsRequired();

        builder.Property(deposit => deposit.Amount)
            .IsRequired();

        builder.Property(deposit => deposit.CreatedAt)
            .IsRequired();

        builder.Property(deposit => deposit.RequestKey)
            .HasMaxLength(64)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(deposit => deposit.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<SavingsGoal>()
            .WithMany()
            .HasForeignKey(deposit => new { deposit.SavingsGoalId, deposit.UserId })
            .HasPrincipalKey(goal => new { goal.Id, goal.UserId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(deposit => new { deposit.UserId, deposit.RequestKey })
            .IsUnique()
            .HasDatabaseName("IX_SavingsDeposits_UserId_RequestKey");

        builder.HasIndex(deposit => new { deposit.UserId, deposit.SavingsGoalId })
            .HasDatabaseName("IX_SavingsDeposits_UserId_SavingsGoalId");
    }
}
