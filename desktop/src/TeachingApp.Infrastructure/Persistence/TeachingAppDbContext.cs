using Microsoft.EntityFrameworkCore;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class TeachingAppDbContext(DbContextOptions<TeachingAppDbContext> options) : DbContext(options)
{
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<AcademicSemester> AcademicSemesters => Set<AcademicSemester>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<CourseEdition> CourseEditions => Set<CourseEdition>();

    public DbSet<Lesson> Lessons => Set<Lesson>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TeachingAppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
