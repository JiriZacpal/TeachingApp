using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Configurations;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses");

        builder.HasKey(course => course.Id);
        builder.Property(course => course.Id)
            .HasColumnName("id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .ValueGeneratedNever();
        builder.Property(course => course.Department).HasColumnName("department").IsRequired();
        builder.Property(course => course.Code).HasColumnName("code").IsRequired();
        builder.Property(course => course.Name).HasColumnName("name").IsRequired();
        builder.Property(course => course.StagId).HasColumnName("stag_id");
        builder.Property(course => course.Archived).HasColumnName("archived").HasDefaultValue(false);
        builder.HasIndex(course => new { course.Department, course.Code }).IsUnique();
        builder.HasIndex(course => course.StagId).IsUnique();
    }
}
