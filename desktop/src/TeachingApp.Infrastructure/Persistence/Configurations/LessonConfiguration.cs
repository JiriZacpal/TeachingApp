using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Configurations;

public sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("lessons", table =>
            table.HasCheckConstraint("CK_lessons_position", "position > 0"));

        builder.HasKey(lesson => lesson.Id);
        builder.Property(lesson => lesson.Id)
            .HasColumnName("id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .ValueGeneratedNever();
        builder.Property(lesson => lesson.EditionId)
            .HasColumnName("edition_id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .IsRequired();
        builder.Property(lesson => lesson.Position).HasColumnName("position").IsRequired();
        builder.Property(lesson => lesson.Title).HasColumnName("title").IsRequired();
        builder.Property(lesson => lesson.Outline).HasColumnName("outline").HasDefaultValue("").IsRequired();
        builder.Property(lesson => lesson.Summary).HasColumnName("summary").HasDefaultValue("").IsRequired();
        builder.HasIndex(lesson => new { lesson.EditionId, lesson.Position }).IsUnique();
        builder.HasIndex(lesson => new { lesson.Id, lesson.EditionId }).IsUnique();
        builder.HasOne(lesson => lesson.Edition)
            .WithMany()
            .HasForeignKey(lesson => lesson.EditionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
