using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Infrastructure.Persistence.Configurations;

public sealed class CourseEditionConfiguration : IEntityTypeConfiguration<CourseEdition>
{
    public void Configure(EntityTypeBuilder<CourseEdition> builder)
    {
        builder.ToTable("course_editions", table =>
        {
            table.HasCheckConstraint("CK_course_editions_semester", "semester IN ('LS','ZS')");
            table.HasCheckConstraint("CK_course_editions_archived", "archived IN (0,1)");
        });

        builder.HasKey(edition => edition.Id);
        builder.Property(edition => edition.Id)
            .HasColumnName("id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .ValueGeneratedNever();
        builder.Property(edition => edition.CourseId)
            .HasColumnName("course_id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .IsRequired();
        builder.Property(edition => edition.AcademicYearId)
            .HasColumnName("academic_year_id")
            .HasColumnType("TEXT")
            .HasConversion<GuidToStringConverter>()
            .IsRequired();
        builder.Property(edition => edition.Semester)
            .HasColumnName("semester")
            .HasConversion(new ValueConverter<SemesterType, string>(
                value => ToDatabaseValue(value),
                value => FromDatabaseValue(value)))
            .IsRequired();
        builder.Property(edition => edition.Name).HasColumnName("name").IsRequired();
        builder.Property(edition => edition.Completion).HasColumnName("completion_type").HasConversion(new ValueConverter<CompletionType, string>(
            value => CompletionToDatabase(value), value => CompletionFromDatabase(value))).HasDefaultValue(CompletionType.None).IsRequired();
        builder.Property(edition => edition.Archived)
            .HasColumnName("archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasIndex(edition => new { edition.CourseId, edition.AcademicYearId, edition.Semester })
            .IsUnique();
        builder.HasIndex(edition => new { edition.AcademicYearId, edition.Semester })
            .HasDatabaseName("ix_editions_year");
        builder.HasOne(edition => edition.Course)
            .WithMany()
            .HasForeignKey(edition => edition.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(edition => edition.AcademicYear)
            .WithMany()
            .HasForeignKey(edition => edition.AcademicYearId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static string CompletionToDatabase(CompletionType value) => value switch
    {
        CompletionType.None => "none", CompletionType.Credit => "credit", CompletionType.Exam => "exam",
        CompletionType.CreditExam => "credit_exam", _ => throw new InvalidOperationException("Neznámé zakončení.")
    };
    private static CompletionType CompletionFromDatabase(string value) => value switch
    {
        "none" => CompletionType.None, "credit" => CompletionType.Credit, "exam" => CompletionType.Exam,
        "credit_exam" => CompletionType.CreditExam, _ => throw new InvalidOperationException("Neznámé zakončení.")
    };
    private static string ToDatabaseValue(SemesterType value) => value switch
    {
        SemesterType.Winter => "ZS",
        SemesterType.Summer => "LS",
        _ => throw new InvalidOperationException("Neznámý typ semestru.")
    };

    private static SemesterType FromDatabaseValue(string value) => value switch
    {
        "ZS" => SemesterType.Winter,
        "LS" => SemesterType.Summer,
        _ => throw new InvalidOperationException("Databáze obsahuje neznámý typ semestru.")
    };
}
