using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Configurations;

public sealed class AcademicYearConfiguration : IEntityTypeConfiguration<AcademicYear>
{
    public void Configure(EntityTypeBuilder<AcademicYear> builder)
    {
        builder.ToTable("academic_years", table =>
            table.HasCheckConstraint("CK_academic_years_dates", "starts_on <= ends_on"));

        builder.HasKey(year => year.Id);
        builder.Property(year => year.Id)
            .HasColumnName("id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .ValueGeneratedNever();
        builder.Property(year => year.Name).HasColumnName("name").IsRequired();
        builder.Property(year => year.Archived).HasColumnName("archived").HasDefaultValue(false);
        builder.Property(year => year.StartsOn)
            .HasColumnName("starts_on")
            .HasColumnType("TEXT")
            .HasConversion(
                value => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                value => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .IsRequired();
        builder.Property(year => year.EndsOn)
            .HasColumnName("ends_on")
            .HasColumnType("TEXT")
            .HasConversion(
                value => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                value => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .IsRequired();
        builder.HasIndex(year => year.Name).IsUnique();
    }
}
