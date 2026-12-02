using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Infrastructure.Persistence;

// Shared by the new-year wizard and future course-version UI (TA-31).
public sealed class CourseEditionCopyService(IDbContextFactory<TeachingAppDbContext> factory) : ICourseEditionCopyService
{
    public Task<CourseEditionDto> CopyAsync(Guid sourceId, Guid targetYearId, SemesterType semester, CancellationToken cancellationToken = default)
        => CopyCoreAsync(sourceId, targetYearId, semester, null, cancellationToken);
    public Task<CourseEditionDto> CopyToFolderAsync(Guid sourceId, Guid targetYearId, SemesterType semester, string targetRelativePath, CancellationToken cancellationToken = default)
        => CopyCoreAsync(sourceId, targetYearId, semester, Repositories.ContentRepository.ValidatePath(targetRelativePath) ?? throw new ArgumentException("Chybí cesta cílové složky."), cancellationToken);
    private async Task<CourseEditionDto> CopyCoreAsync(Guid sourceId, Guid targetYearId, SemesterType semester, string? targetRelativePath, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(semester)) throw new ArgumentOutOfRangeException(nameof(semester));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var source = await db.CourseEditions.AsNoTracking().SingleOrDefaultAsync(e => e.Id == sourceId, cancellationToken)
            ?? throw new KeyNotFoundException("Zdrojová verze neexistuje.");
        var year = await db.AcademicYears.AsNoTracking().SingleOrDefaultAsync(y => y.Id == targetYearId, cancellationToken)
            ?? throw new KeyNotFoundException("Cílový akademický rok neexistuje.");
        if (year.Archived) throw new InvalidOperationException("Cílový akademický rok je archivovaný.");
        if (await db.CourseEditions.AnyAsync(e => e.CourseId == source.CourseId && e.AcademicYearId == targetYearId && e.Semester == semester, cancellationToken))
            throw new InvalidOperationException("Verze předmětu v cílovém období již existuje.");
        var copy = new CourseEdition(Guid.NewGuid(), source.CourseId, targetYearId, semester, source.Name, completion: source.Completion);
        db.CourseEditions.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        await CopySharedContentAsync(db, source.Id, copy.Id, cancellationToken);
        if (targetRelativePath != null)
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_course_paths(edition_id,relative_path) VALUES({copy.Id.ToString()},{targetRelativePath}) ON CONFLICT(edition_id) DO UPDATE SET relative_path=excluded.relative_path", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(copy.Id, copy.CourseId, copy.AcademicYearId, copy.Semester, copy.Name, copy.Archived, copy.Completion);
    }
    public Task<AcademicYearDto> CreateYearAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, CancellationToken cancellationToken = default)
        => CreateYearCoreAsync(name, startsOn, endsOn, sourceEditionIds, null, cancellationToken);
    public Task<AcademicYearDto> CreateYearWithFoldersAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, IReadOnlyDictionary<Guid, string> targetFolders, CancellationToken cancellationToken = default)
        => CreateYearCoreAsync(name, startsOn, endsOn, sourceEditionIds, targetFolders, cancellationToken);
    private async Task<AcademicYearDto> CreateYearCoreAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, IReadOnlyDictionary<Guid, string>? targetFolders, CancellationToken cancellationToken)
    {
        var year = new AcademicYear(Guid.NewGuid(), name, startsOn, endsOn);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.AcademicYears.AnyAsync(y => y.Name.ToUpper() == year.Name.ToUpper(), cancellationToken))
            throw new InvalidOperationException("Akademický rok s tímto názvem již existuje.");
        if (sourceEditionIds.Count != sourceEditionIds.Distinct().Count())
            throw new ArgumentException("Zdrojová verze byla vybrána vícekrát.");
        if (targetFolders != null && (targetFolders.Count != sourceEditionIds.Count || sourceEditionIds.Any(id => !targetFolders.ContainsKey(id))))
            throw new ArgumentException("Pro každou verzi musí být určena cílová složka.");
        var sources = await db.CourseEditions.AsNoTracking().Where(e => sourceEditionIds.Contains(e.Id)).ToListAsync(cancellationToken);
        if (sources.Count != sourceEditionIds.Count) throw new KeyNotFoundException("Některá zdrojová verze již neexistuje.");
        if (sources.Select(s => s.AcademicYearId).Distinct().Count() > 1)
            throw new ArgumentException("Vybírejte verze z jednoho zdrojového akademického roku.");
        if (sources.GroupBy(s => new { s.CourseId, s.Semester }).Any(g => g.Count() > 1))
            throw new ArgumentException("Výběr obsahuje duplicitní předmět a semestr.");
        db.AcademicYears.Add(year);
        foreach (var source in sources)
        {
            var edition = new CourseEdition(Guid.NewGuid(), source.CourseId, year.Id, source.Semester, source.Name, completion: source.Completion);
            db.CourseEditions.Add(edition);
            await db.SaveChangesAsync(cancellationToken);
            await CopySharedContentAsync(db, source.Id, edition.Id, cancellationToken);
            if (targetFolders != null)
            {
                var relative = Repositories.ContentRepository.ValidatePath(targetFolders[source.Id]) ?? throw new ArgumentException("Chybí cílová složka.");
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_course_paths(edition_id,relative_path) VALUES({edition.Id.ToString()},{relative}) ON CONFLICT(edition_id) DO UPDATE SET relative_path=excluded.relative_path", cancellationToken);
            }
        }
        // Deliberately whitelist configuration: no enrollments, attendance, points or results.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AcademicYearDto(year.Id, year.Name, year.StartsOn, year.EndsOn);
    }
    private static async Task CopySharedContentAsync(TeachingAppDbContext db, Guid sourceId, Guid targetId, CancellationToken cancellationToken)
    {
        var sourceLessons = await db.Lessons.AsNoTracking().Where(x => x.EditionId == sourceId).ToListAsync(cancellationToken);
        var lessonIds = sourceLessons.ToDictionary(x => x.Id, _ => Guid.NewGuid());
        db.Lessons.AddRange(sourceLessons.Select(x => new Lesson(lessonIds[x.Id], targetId, x.Position, x.Title, x.Outline, x.Summary)));
        await db.SaveChangesAsync(cancellationToken);
        var sourceKey = sourceId.ToString(); var targetKey = targetId.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_course_paths(edition_id,relative_path) SELECT {targetKey},relative_path FROM local_course_paths WHERE edition_id={sourceKey}", cancellationToken);
        foreach (var pair in lessonIds)
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_lesson_paths(lesson_id,relative_path) SELECT {pair.Value.ToString()},relative_path FROM local_lesson_paths WHERE lesson_id={pair.Key.ToString()}", cancellationToken);
        var materials = await db.Materials.AsNoTracking().Where(x => x.EditionId == sourceId).ToListAsync(cancellationToken);
        var materialIds = materials.ToDictionary(x => x.Id, _ => Guid.NewGuid());
        foreach (var material in materials)
        {
            if (!lessonIds.TryGetValue(material.LessonId, out var lessonId)) throw new InvalidOperationException("Materiál odkazuje na lekci mimo zdrojovou verzi.");
            if (material.SourceMaterialId is { } sourceMaterial && !materialIds.ContainsKey(sourceMaterial)) throw new InvalidOperationException("Zdroj materiálu není součástí kopírované verze.");
            var id = materialIds[material.Id].ToString(); var newLesson = lessonId.ToString();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO materials(id,edition_id,lesson_id,kind,title,source_material_id,is_main) VALUES({id},{targetKey},{newLesson},{material.Kind},{material.Title},NULL,{material.IsMain})", cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_paths(material_id,relative_path) SELECT {id},relative_path FROM local_material_paths WHERE material_id={material.Id.ToString()}", cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_metadata(material_id) VALUES({id})", cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_state(material_id,removed,is_solution) SELECT {id},removed,is_solution FROM local_material_state WHERE material_id={material.Id.ToString()}", cancellationToken);
        }
        foreach (var material in materials.Where(x => x.SourceMaterialId.HasValue))
        {
            var id = materialIds[material.Id].ToString(); var source = materialIds[material.SourceMaterialId!.Value].ToString();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE materials SET source_material_id={source} WHERE id={id}", cancellationToken);
        }
    }}

