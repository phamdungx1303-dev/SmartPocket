using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Data.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(c => c.Name)
            .HasMaxLength(CategoryPresets.NameMaxLength)
            .IsRequired();

        builder.Property(c => c.NormalizedName)
            .HasMaxLength(CategoryPresets.NameMaxLength)
            .IsRequired();

        builder.Property(c => c.Type)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(c => c.Icon)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(c => c.Color)
            .HasMaxLength(16)
            .IsRequired();

        builder.HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.UserId, c.Type, c.NormalizedName })
            .IsUnique()
            .HasDatabaseName("IX_Categories_UserId_Type_NormalizedName");
    }
}
