using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Data.Configurations;

public sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("Budgets", table =>
        {
            table.HasCheckConstraint("CK_Budgets_LimitAmount", "CAST(LimitAmount AS NUMERIC) > 0");
            table.HasCheckConstraint("CK_Budgets_CategoryType", "CategoryType = 'Expense'");
            table.HasCheckConstraint("CK_Budgets_MonthStart", "substr(MonthStart, 9, 2) = '01'");
        });

        builder.HasKey(b => b.Id);

        builder.Property(b => b.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(b => b.CategoryType)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(b => b.MonthStart)
            .IsRequired();

        builder.Property(b => b.LimitAmount)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Category)
            .WithMany()
            .HasForeignKey(b => new { b.CategoryId, b.UserId, b.CategoryType })
            .HasPrincipalKey(c => new { c.Id, c.UserId, c.Type })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.UserId, b.CategoryId, b.MonthStart })
            .IsUnique()
            .HasDatabaseName("IX_Budgets_UserId_CategoryId_MonthStart");
    }
}
