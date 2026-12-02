using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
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
        await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_lesson_paths WHERE lesson_id={id.ToString()}", cancellationToken);
        context.Lessons.Remove(lesson);
        try { await context.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 787 })
        { throw new InvalidOperationException("Lekce obsahuje navázané materiály či jiná data a nelze ji odstranit.", ex); }
    }
    public async Task SaveDetailsAsync(Guid id, string title, string outline, string summary, string? relativePath, CancellationToken cancellationToken = default)
    {
        var path = ContentRepository.ValidatePath(relativePath);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var lesson = await db.Lessons.FindAsync(new object[] { id }, cancellationToken) ?? throw new KeyNotFoundException("Lekce neexistuje.");
        lesson.Update(lesson.Position, title, outline, summary); await db.SaveChangesAsync(cancellationToken);
        if (path == null) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_lesson_paths WHERE lesson_id={id.ToString()}", cancellationToken);
        else await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_lesson_paths(lesson_id,relative_path) VALUES({id.ToString()},{path}) ON CONFLICT(lesson_id) DO UPDATE SET relative_path=excluded.relative_path", cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }
    public async Task InsertAtAsync(Lesson lesson, int index, string? relativePath = null, CancellationToken cancellationToken = default)
    {
        var path = ContentRepository.ValidatePath(relativePath);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var current = await db.Lessons.AsNoTracking().Where(x => x.EditionId == lesson.EditionId).OrderBy(x => x.Position).ToListAsync(cancellationToken);
        if (index < 0 || index > current.Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (!await db.CourseEditions.AnyAsync(x => x.Id == lesson.EditionId, cancellationToken)) throw new KeyNotFoundException("Verze neexistuje.");
        var offset = (long)current.Select(x => x.Position).DefaultIfEmpty(0).Max() + current.Count + 2;
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE lessons SET position=position+{offset} WHERE edition_id={lesson.EditionId.ToString()}", cancellationToken);
        var ordered = current.Select(x => x.Id).ToList(); ordered.Insert(index, lesson.Id);
        lesson.Update(index + 1, lesson.Title, lesson.Outline); db.Lessons.Add(lesson); await db.SaveChangesAsync(cancellationToken);
        for (var i = 0; i < ordered.Count; i++) if (ordered[i] != lesson.Id)
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE lessons SET position={i + 1} WHERE id={ordered[i].ToString()} AND edition_id={lesson.EditionId.ToString()}", cancellationToken);
        if (path != null) await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_lesson_paths(lesson_id,relative_path) VALUES({lesson.Id.ToString()},{path})", cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }
    public async Task ReorderAsync(Guid editionId, IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(orderedIds);
        if (orderedIds.Count != orderedIds.Distinct().Count()) throw new ArgumentException("Seznam obsahuje duplicitní lekce.");
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var lessons = await db.Lessons.AsNoTracking().Where(l => l.EditionId == editionId).ToListAsync(cancellationToken);
        if (lessons.Count != orderedIds.Count || !lessons.Select(l => l.Id).ToHashSet().SetEquals(orderedIds))
            throw new ArgumentException("Pořadí musí obsahovat právě všechny lekce vybrané verze.");
        if (lessons.Count == 0)
        {
            if (!await db.CourseEditions.AnyAsync(e => e.Id == editionId, cancellationToken)) throw new KeyNotFoundException("Verze neexistuje.");
            await transaction.CommitAsync(cancellationToken); return;
        }
        var offset = (long)lessons.Max(l => l.Position) + lessons.Count + 1;
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE lessons SET position=position+{offset} WHERE edition_id={editionId.ToString()}", cancellationToken);
        for (var i = 0; i < orderedIds.Count; i++)
        {
            var position = i + 1;
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE lessons SET position={position} WHERE id={orderedIds[i].ToString()} AND edition_id={editionId.ToString()}", cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }}
