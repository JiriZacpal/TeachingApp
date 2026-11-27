using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Repositories;

public sealed class LessonRepository(IDbContextFactory<TeachingAppDbContext> contextFactory) : ILessonRepository
{
    public async Task<Lesson?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Lessons.AsNoTracking().FirstOrDefaultAsync(
            lesson => lesson.Id == id,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Lesson>> GetByEditionAsync(
        Guid editionId,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Lessons.AsNoTracking()
            .Where(lesson => lesson.EditionId == editionId)
            .OrderBy(lesson => lesson.Position)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Lesson lesson, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.Lessons.Add(lesson);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Lesson lesson, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await context.Lessons.FindAsync(new object[] { lesson.Id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Lekce {lesson.Id} nebyla nalezena.");
        context.Entry(existing).CurrentValues.SetValues(lesson);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var lesson = await context.Lessons.FindAsync(new object[] { id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Lekce {id} nebyla nalezena.");
        context.Lessons.Remove(lesson);
        await context.SaveChangesAsync(cancellationToken);
    }
}
