using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Data.Configurations;

public sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions", table =>
            table.HasCheckConstraint("CK_Transactions_Amount", "CAST(Amount AS NUMERIC) > 0"));
        builder.Property(t => t.UserId).HasMaxLength(450);
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(t => new { t.UserId, t.OccurredOn });

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Category)
            .WithMany()
            .HasForeignKey(t => new { t.CategoryId, t.UserId, t.Type })
            .HasPrincipalKey(c => new { c.Id, c.UserId, c.Type })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
