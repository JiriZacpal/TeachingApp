using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using TeachingApp.Application.Interfaces;
using TeachingApp.Application.Services;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Persistence.Repositories;

namespace TeachingApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTeachingAppInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var sqliteConnectionString = new SqliteConnectionStringBuilder(connectionString)
        {
            ForeignKeys = true
        }.ToString();

        services.AddDbContextFactory<TeachingAppDbContext>(options => options.UseSqlite(sqliteConnectionString));
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddTransient<IAcademicYearRepository, AcademicYearRepository>();
        services.AddTransient<IAcademicSemesterRepository, AcademicSemesterRepository>();
        services.AddTransient<ICourseEditionCopyService, CourseEditionCopyService>();
        services.AddTransient<ICourseRepository, CourseRepository>();
        services.AddTransient<ICourseEditionRepository, CourseEditionRepository>();
        services.AddTransient<ILessonRepository, LessonRepository>();
        services.AddTransient<IContentRepository, ContentRepository>();
        services.AddTransient<LessonService>();
        services.AddTransient<CourseScanImportService>();

        return services;
    }
}

