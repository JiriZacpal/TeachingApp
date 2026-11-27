using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Repositories;

public sealed class CourseRepository(IDbContextFactory<TeachingAppDbContext> contextFactory) : ICourseRepository
{
    public async Task<Course?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Courses.AsNoTracking().FirstOrDefaultAsync(
            course => course.Id == id,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Courses.AsNoTracking()
            .OrderBy(course => course.Department)
            .ThenBy(course => course.Code)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsWithDepartmentAndCodeAsync(
        string department,
        string code,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Courses.AnyAsync(
            course => course.Department == department &&
                      course.Code == code &&
                      (!exceptId.HasValue || course.Id != exceptId.Value),
            cancellationToken);
    }

    public async Task<bool> ExistsWithStagIdAsync(
        string stagId,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Courses.AnyAsync(
            course => course.StagId == stagId && (!exceptId.HasValue || course.Id != exceptId.Value),
            cancellationToken);
    }

    public async Task AddAsync(Course course, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.Courses.Add(course);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Course course, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await context.Courses.FindAsync(new object[] { course.Id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Předmět {course.Id} nebyl nalezen.");
        context.Entry(existing).CurrentValues.SetValues(course);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var course = await context.Courses.FindAsync(new object[] { id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Předmět {id} nebyl nalezen.");
        context.Courses.Remove(course);
        await context.SaveChangesAsync(cancellationToken);
    }
}
