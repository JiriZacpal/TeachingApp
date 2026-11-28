using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Infrastructure.Persistence.Configurations;

public sealed class AcademicSemesterConfiguration : IEntityTypeConfiguration<AcademicSemester>
{
    public void Configure(EntityTypeBuilder<AcademicSemester> builder)
    {
        builder.ToTable("academic_semesters");
        builder.HasKey(s => new { s.AcademicYearId, s.Semester });
        builder.Property(s => s.AcademicYearId).HasColumnName("academic_year_id").HasConversion<GuidToStringConverter>();
        builder.Property(s => s.Semester).HasColumnName("semester_type")
            .HasConversion(v => v == SemesterType.Winter ? "ZS" : "LS", v => v == "ZS" ? SemesterType.Winter : SemesterType.Summer);
        builder.Property(s => s.TeachingStart).HasColumnName("teaching_start");
        builder.Property(s => s.TeachingEnd).HasColumnName("teaching_end");
        builder.Property(s => s.ExamStart).HasColumnName("exam_start");
        builder.Property(s => s.ExamEnd).HasColumnName("exam_end");
        builder.HasOne<AcademicYear>().WithMany().HasForeignKey(s => s.AcademicYearId).OnDelete(DeleteBehavior.Restrict);
    }
}
