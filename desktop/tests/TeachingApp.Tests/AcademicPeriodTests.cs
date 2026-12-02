using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeachingApp.Application.Interfaces;
using TeachingApp.Application.DTOs;
using TeachingApp.Integrations;
using TeachingApp.Application.Services;
using TeachingApp.Desktop.Features.Dashboard;
using TeachingApp.Desktop.Features.Periods;
using TeachingApp.Desktop.Services;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Tests;

public sealed class AcademicPeriodTests : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "TeachingApp-period-test-" + Guid.NewGuid().ToString("N"));
    private ServiceProvider _provider = null!;
    private IDbContextFactory<TeachingAppDbContext> Factory => _provider.GetRequiredService<IDbContextFactory<TeachingAppDbContext>>();
    private AcademicYearService Years => _provider.GetRequiredService<AcademicYearService>();
    private AcademicSemesterService Semesters => _provider.GetRequiredService<AcademicSemesterService>();
    private CourseEditionService Editions => _provider.GetRequiredService<CourseEditionService>();
    private ICourseEditionCopyService Copy => _provider.GetRequiredService<ICourseEditionCopyService>();
    private SettingsService Settings => _provider.GetRequiredService<SettingsService>();
    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        var settings = new SettingsService(_directory); settings.Load();
        var services = new ServiceCollection();
        services.AddTeachingAppInfrastructure(new SqliteConnectionStringBuilder { DataSource = settings.Current.DatabasePath, Pooling = false }.ToString());
        services.AddTransient<AcademicYearService>(); services.AddTransient<AcademicSemesterService>();
        services.AddTransient<CourseService>(); services.AddTransient<CourseEditionService>();
        services.AddSingleton(settings);
        _provider = services.BuildServiceProvider();
        await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
    }
    public async Task DisposeAsync() { await _provider.DisposeAsync(); Directory.Delete(_directory, true); }

    [Fact]
    public async Task Duplicate_names_are_rejected_on_create_and_edit_including_archived_years()
    {
        var first = await Years.CreateAsync("2026/2027", new(2026, 9, 1), new(2027, 8, 31));
        await Years.SetArchivedAsync(first.Id, true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Years.CreateAsync(" 2026/2027 ", first.StartsOn, first.EndsOn));
        var second = await Years.CreateAsync("2027/2028", new(2027, 9, 1), new(2028, 8, 31));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Years.UpdateAsync(second.Id, first.Name, second.StartsOn, second.EndsOn));
        var named = await Years.CreateAsync("Test Year", first.StartsOn, first.EndsOn);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Years.CreateAsync("test year", named.StartsOn, named.EndsOn));
    }

    [Fact]
    public async Task Archive_preserves_editions_lessons_and_can_be_reversed()
    {
        var (year, edition, lesson) = await SeedAsync();
        await Years.DeleteAsync(year.Id);
        Assert.True((await Years.GetByIdAsync(year.Id))!.Archived);
        Assert.NotNull(await Editions.GetByIdAsync(edition.Id));
        await using var db = await Factory.CreateDbContextAsync();
        Assert.True(await db.Lessons.AnyAsync(l => l.Id == lesson.Id));
        await Years.SetArchivedAsync(year.Id, false);
        Assert.False((await Years.GetByIdAsync(year.Id))!.Archived);
    }

    [Fact]
    public async Task Semesters_validate_dates_and_upsert_without_duplicates()
    {
        var (year, _, _) = await SeedAsync();
        await Semesters.SaveAsync(year.Id, SemesterType.Winter, new(2026, 9, 15), new(2026, 12, 20), new(2027, 1, 2), new(2027, 2, 10));
        await Semesters.SaveAsync(year.Id, SemesterType.Winter, new(2026, 9, 16), new(2026, 12, 21), new(2027, 1, 3), new(2027, 2, 11));
        var stored = Assert.Single(await Semesters.GetByYearAsync(year.Id));
        Assert.Equal(new DateOnly(2026, 9, 16), stored.TeachingStart);
        await Semesters.SaveAsync(year.Id, SemesterType.Summer, new(2027, 2, 15), new(2027, 5, 15), new(2027, 5, 16), new(2027, 6, 30));
        Assert.Equal(2, (await Semesters.GetByYearAsync(year.Id)).Count);
        await Assert.ThrowsAsync<ArgumentException>(() => Semesters.SaveAsync(year.Id, SemesterType.Summer, new(2027, 2, 10), new(2027, 5, 15), new(2027, 5, 16), new(2027, 6, 30)));
        await Assert.ThrowsAsync<ArgumentException>(() => Semesters.SaveAsync(year.Id, SemesterType.Winter, new(2026, 8, 1), new(2026, 12, 20), new(2027, 1, 1), new(2027, 2, 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => Semesters.SaveAsync(year.Id, SemesterType.Winter, new(2026, 9, 15), new(2026, 12, 20), new(2026, 12, 10), new(2027, 2, 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => Semesters.SaveAsync(year.Id, (SemesterType)100, new(2026, 9, 15), new(2026, 12, 20), new(2027, 1, 1), new(2027, 2, 1)));
        Assert.Equal(2, (await Semesters.GetByYearAsync(year.Id)).Count);
    }

    [Fact]
    public async Task Year_cannot_exclude_a_saved_semester_and_archived_semesters_cannot_be_edited()
    {
        var (year, _, _) = await SeedAsync();
        await Semesters.SaveAsync(year.Id, SemesterType.Winter, new(2026, 9, 15), new(2026, 12, 20), new(2027, 1, 1), new(2027, 2, 1));
        await Assert.ThrowsAsync<ArgumentException>(() => Years.UpdateAsync(year.Id, year.Name, new(2026, 10, 1), year.EndsOn));
        await Years.SetArchivedAsync(year.Id, true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Years.UpdateAsync(year.Id, "Changed", year.StartsOn, year.EndsOn));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Semesters.SaveAsync(year.Id, SemesterType.Winter, new(2026, 9, 15), new(2026, 12, 20), new(2027, 1, 1), new(2027, 2, 1)));
        Assert.Single(await Semesters.GetByYearAsync(year.Id));
    }

    [Fact]
    public async Task Period_selection_survives_restart_and_filters_dashboard_lists()
    {
        var (year, winter, _) = await SeedAsync();
        var summer = await Editions.CreateAsync(winter.CourseId, year.Id, SemesterType.Summer, "Letní verze");
        var nextYear = await Years.CreateAsync("2027/2028", new(2027, 9, 1), new(2028, 8, 31));
        await Editions.CreateAsync(winter.CourseId, nextYear.Id, SemesterType.Summer, "Jiný rok");
        var period = new PeriodSelectionService(Years, Settings);
        await period.ReloadAsync();
        period.SelectedYear = period.Years.Single(y => y.Id == year.Id);
        period.SelectedSemester = PeriodSelectionService.Semesters[1];
        var reloadedSettings = new SettingsService(_directory); reloadedSettings.Load();
        var restarted = new PeriodSelectionService(Years, reloadedSettings);
        await restarted.ReloadAsync();
        Assert.Equal(year.Id, restarted.SelectedYear!.Id);
        Assert.Equal(SemesterType.Summer, restarted.SelectedSemester.Value);
        var dashboard = new DashboardViewModel(Years, _provider.GetRequiredService<CourseService>(), Editions,
            _provider.GetRequiredService<ILessonRepository>(), restarted);
        await dashboard.LoadAsync();
        Assert.Equal(summer.Id, Assert.Single(dashboard.Editions).Id);
        Assert.Equal(1, dashboard.CourseCount);
        Assert.Equal(0, dashboard.LessonCount);
        restarted.SelectedSemester = PeriodSelectionService.Semesters[0];
        await dashboard.LoadAsync();
        Assert.Equal(winter.Id, Assert.Single(dashboard.Editions).Id);
        Assert.Equal(1, dashboard.LessonCount);
    }

    [Fact]
    public async Task Archived_period_can_stay_selected_for_historical_review()
    {
        var (year, _, _) = await SeedAsync();
        var period = new PeriodSelectionService(Years, Settings); await period.ReloadAsync();
        period.SelectedYear = period.Years.Single(y => y.Id == year.Id);
        await Years.SetArchivedAsync(year.Id, true); await period.ReloadAsync();
        Assert.Equal(year.Id, period.SelectedYear!.Id);
        Assert.True(period.SelectedYear.Archived);
    }

    [Fact]
    public async Task Wizard_copies_only_selected_versions_and_lessons_with_new_ids()
    {
        var (sourceYear, source, lesson) = await SeedAsync();
        await Editions.CreateAsync(source.CourseId, sourceYear.Id, SemesterType.Summer, "Nevybraná verze");
        await using (var db = await Factory.CreateDbContextAsync())
        {
            await db.Database.OpenConnectionAsync();
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                INSERT INTO students(id,stag_id,first_name,last_name) VALUES('student','stag','A','B');
                INSERT INTO course_enrollments(id,edition_id,student_id) VALUES('enrollment',@edition,'student');
                INSERT INTO point_categories(id,edition_id,code,name) VALUES('category',@edition,'TEST','Test');
                INSERT INTO point_entries(id,edition_id,enrollment_id,category_id,points) VALUES('points',@edition,'enrollment','category',100);
                INSERT INTO teaching_groups(id,edition_id,title,kind) VALUES('group',@edition,'Group','seminar');
                INSERT INTO teaching_sessions(id,group_id,edition_id,starts_at,ends_at) VALUES('session','group',@edition,'2026-10-01T08:00:00Z','2026-10-01T09:00:00Z');
                INSERT INTO group_enrollments(id,group_id,edition_id,enrollment_id) VALUES('group-enrollment','group',@edition,'enrollment');
                INSERT INTO attendance(id,session_id,group_enrollment_id,group_id,status) VALUES('attendance','session','group-enrollment','group','present');
                INSERT INTO course_results(id,enrollment_id,grade) VALUES('result','enrollment','A');
                """;
            var parameter = command.CreateParameter(); parameter.ParameterName = "@edition"; parameter.Value = source.Id.ToString(); command.Parameters.Add(parameter);
            await command.ExecuteNonQueryAsync();
        }
        var created = await Copy.CreateYearAsync("2027/2028", new(2027, 9, 1), new(2028, 8, 31), [source.Id]);
        var target = Assert.Single(await Editions.GetAllAsync(academicYearId: created.Id));
        Assert.NotEqual(source.Id, target.Id); Assert.Equal(source.CourseId, target.CourseId); Assert.False(target.Archived);
        await using var verification = await Factory.CreateDbContextAsync();
        var copiedLesson = await verification.Lessons.SingleAsync(l => l.EditionId == target.Id);
        Assert.NotEqual(lesson.Id, copiedLesson.Id); Assert.Equal(lesson.Outline, copiedLesson.Outline);
        Assert.True(await verification.Lessons.AnyAsync(l => l.Id == lesson.Id));
        await verification.Database.OpenConnectionAsync();
        using var counts = verification.Database.GetDbConnection().CreateCommand();
        counts.CommandText = "SELECT (SELECT COUNT(*) FROM course_enrollments), (SELECT COUNT(*) FROM point_entries), (SELECT COUNT(*) FROM attendance), (SELECT COUNT(*) FROM course_results);";
        using var reader = await counts.ExecuteReaderAsync(); Assert.True(await reader.ReadAsync());
        for (var i = 0; i < 4; i++) Assert.Equal(1L, reader.GetInt64(i));
        Assert.Empty(await Semesters.GetByYearAsync(created.Id));
    }

    [Fact]
    public async Task Failed_copy_rolls_back_new_year_and_all_versions()
    {
        var (_, source, _) = await SeedAsync();
        await using (var db = await Factory.CreateDbContextAsync())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_copied_lesson BEFORE INSERT ON lessons BEGIN SELECT RAISE(ABORT, 'test failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => Copy.CreateYearAsync("2027/2028", new(2027, 9, 1), new(2028, 8, 31), [source.Id]));
        Assert.Single(await Years.GetAllAsync());
        Assert.Single(await Editions.GetAllAsync());
    }

    [Fact]
    public async Task Wizard_rejects_duplicate_or_missing_sources_without_partial_year()
    {
        var (_, source, _) = await SeedAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => Copy.CreateYearAsync("2027/2028", new(2027, 9, 1), new(2028, 8, 31), [source.Id, source.Id]));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Copy.CreateYearAsync("2027/2028", new(2027, 9, 1), new(2028, 8, 31), [Guid.NewGuid()]));
        Assert.Single(await Years.GetAllAsync());
    }

    [Fact]
    public async Task Old_schema_migrates_repeatably_without_losing_editions_or_inventing_term_dates()
    {
        var oldPath = Path.Combine(_directory, "legacy.db");
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = oldPath, Pooling = false }.ToString());
        await connection.OpenAsync();
        foreach (var resource in new[] { "0001_initial.sql", "0002_local.sql" })
        {
            await using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream("TeachingApp.Infrastructure.Migrations." + resource)!;
            using var reader = new StreamReader(stream);
            using var command = connection.CreateCommand(); command.CommandText = await reader.ReadToEndAsync(); await command.ExecuteNonQueryAsync();
        }
        var id = Guid.NewGuid(); var courseId = Guid.NewGuid(); var editionId = Guid.NewGuid();
        using (var seed = connection.CreateCommand())
        {
            seed.CommandText = "INSERT INTO academic_years VALUES(@year,'Legacy','2025-09-01','2026-08-31'); INSERT INTO courses VALUES(@course,'KMI','LEG','Legacy course',NULL); INSERT INTO course_editions VALUES(@edition,@course,@year,'ZS','Legacy edition',0);";
            seed.Parameters.AddWithValue("@year", id.ToString()); seed.Parameters.AddWithValue("@course", courseId.ToString()); seed.Parameters.AddWithValue("@edition", editionId.ToString()); await seed.ExecuteNonQueryAsync();
        }
        var services = new ServiceCollection(); services.AddTeachingAppInfrastructure(connection.ConnectionString);
        await using var provider = services.BuildServiceProvider();
        var initializer = provider.GetRequiredService<IDatabaseInitializer>(); await initializer.InitializeAsync(); await initializer.InitializeAsync();
        var factory = provider.GetRequiredService<IDbContextFactory<TeachingAppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        Assert.False((await db.AcademicYears.SingleAsync()).Archived);
        Assert.Equal(editionId, (await db.CourseEditions.SingleAsync()).Id);
        Assert.Empty(await db.AcademicSemesters.ToListAsync());
    }

    [Fact]
    public async Task Database_constraints_reject_duplicates_and_semesters_outside_the_year()
    {
        var (year, _, _) = await SeedAsync();
        await using (var db = await Factory.CreateDbContextAsync())
        {
            db.AcademicYears.Add(new AcademicYear(Guid.NewGuid(), year.Name, year.StartsOn, year.EndsOn));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        await using (var db = await Factory.CreateDbContextAsync())
        {
            db.AcademicSemesters.Add(new AcademicSemester(year.Id, SemesterType.Winter,
                new(2026, 8, 1), new(2026, 12, 1), new(2027, 1, 1), new(2027, 2, 1)));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        Assert.Empty(await Semesters.GetByYearAsync(year.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Wizard_confirmation_controls_creation_and_selects_the_created_year(bool confirmed)
    {
        var period = new PeriodSelectionService(Years, Settings); await period.ReloadAsync();
        var dialogs = new TestDialogs(confirmed);
        var wizard = new AcademicPeriodsViewModel(Years, Semesters, Editions, Copy, period, dialogs)
        {
            NewYearName = "2027/2028", NewYearStart = new DateTime(2027, 9, 1), NewYearEnd = new DateTime(2028, 8, 31)
        };
        await wizard.FinishWizardCommand.ExecuteAsync(null);
        Assert.Contains("2027/2028", dialogs.LastMessage);
        if (confirmed)
        {
            var created = Assert.Single(await Years.GetAllAsync());
            Assert.Equal(created.Id, period.SelectedYear!.Id);
            Assert.Equal(created.Id, Settings.Current.SelectedAcademicYearId);
        }
        else
        {
            Assert.Empty(await Years.GetAllAsync());
            Assert.Equal("2027/2028", wizard.NewYearName);
        }
    }

    [Fact]
    public async Task Invalid_wizard_dates_do_not_create_a_year_or_ask_for_confirmation()
    {
        var dialogs = new TestDialogs(true);
        var wizard = new AcademicPeriodsViewModel(Years, Semesters, Editions, Copy,
            new PeriodSelectionService(Years, Settings), dialogs) { NewYearName = "2027/2028" };
        await wizard.FinishWizardCommand.ExecuteAsync(null);
        Assert.Empty(await Years.GetAllAsync());
        Assert.Null(dialogs.LastMessage);
        Assert.Contains("Vyplňte", wizard.Status);
    }

    private sealed class TestDialogs(bool result) : IDialogService
    {
        public string? LastMessage { get; private set; }
        public bool Confirm(string title, string message) { LastMessage = message; return result; }
        public void ShowError(string title, string message) { }
        public void ShowInformation(string title, string message) { }
    }

    [Fact]
    public async Task Course_archive_preserves_history_and_copy_preserves_completion_and_lessons()
    {
        var (year, source, lesson) = await SeedAsync();
        var courses = _provider.GetRequiredService<CourseService>();
        await Editions.UpdateAsync(source.Id, source.Name, false, completion: CompletionType.CreditExam);
        await courses.DeleteAsync(source.CourseId);
        Assert.True((await courses.GetByIdAsync(source.CourseId))!.Archived);
        Assert.NotNull(await Editions.GetByIdAsync(source.Id));
        await courses.SetArchivedAsync(source.CourseId, false);
        Assert.False((await courses.GetByIdAsync(source.CourseId))!.Archived);
        var target = await Years.CreateAsync("2028/2029", new(2028, 9, 1), new(2029, 8, 31));
        var copied = await Copy.CopyAsync(source.Id, target.Id, SemesterType.Summer);
        Assert.NotEqual(source.Id, copied.Id);
        Assert.Equal(CompletionType.CreditExam, copied.Completion);
        await using var db = await Factory.CreateDbContextAsync();
        var newLesson = await db.Lessons.SingleAsync(l => l.EditionId == copied.Id);
        Assert.NotEqual(lesson.Id, newLesson.Id);
        Assert.Equal(lesson.Title, newLesson.Title);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Copy.CopyAsync(source.Id, target.Id, SemesterType.Summer));
        Assert.Equal(2, await db.CourseEditions.CountAsync());
    }

    [Fact]
    public async Task Database_rejects_invalid_courses_completion_and_duplicate_periods()
    {
        var (year, edition, _) = await SeedAsync();
        await using var db = await Factory.CreateDbContextAsync();
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE courses SET code='   '"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE courses SET name='   '"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE course_editions SET completion_type='bad'"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO courses(id,department,code,name) SELECT 'duplicate', department, code, 'Duplicate' FROM courses LIMIT 1"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO course_editions(id,course_id,academic_year_id,semester,name) SELECT 'duplicate',course_id,academic_year_id,semester,'Duplicate' FROM course_editions LIMIT 1"));
        Assert.Equal(CompletionType.None, (await Editions.GetByIdAsync(edition.Id))!.Completion);
    }

    [Fact]
    public async Task Directory_mapping_persists_for_selected_edition_and_cannot_escape_root()
    {
        var (_, edition, _) = await SeedAsync();
        var root = Path.Combine(_directory, "teaching"); var folder = Path.Combine(root, "ALG");
        Directory.CreateDirectory(folder);
        Settings.Save(Settings.Current with { TeachingRoot = root });
        var paths = new CourseDirectoryService(Factory, Settings);
        await paths.SaveAsync(edition.Id, folder);
        Assert.Equal("ALG", await paths.GetAsync(edition.Id));
        Assert.Equal(folder, paths.Resolve("ALG"));
        await Assert.ThrowsAsync<ArgumentException>(() => paths.SaveAsync(edition.Id, _directory));
        Assert.Throws<InvalidOperationException>(() => paths.Resolve(".."));
    }
    [Fact]
    public async Task Permanent_deletion_requires_no_history_and_keeps_directory_on_disk()
    {
        var (year, source, _) = await SeedAsync();
        var courses = _provider.GetRequiredService<CourseService>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => courses.DeletePermanentlyAsync(source.CourseId));
        var root = Path.Combine(_directory, "teaching"); var folder = Path.Combine(root, "ALG"); Directory.CreateDirectory(folder);
        Settings.Save(Settings.Current with { TeachingRoot = root });
        var paths = new CourseDirectoryService(Factory, Settings);
        await paths.SaveAsync(source.Id, folder);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Editions.DeletePermanentlyAsync(source.Id));
        Assert.Equal("ALG", await paths.GetAsync(source.Id));
        Assert.NotNull(await Editions.GetByIdAsync(source.Id));
        var clean = await Editions.CreateAsync(source.CourseId, year.Id, SemesterType.Summer, "Čistá verze");
        await paths.SaveAsync(clean.Id, folder);
        await Editions.DeletePermanentlyAsync(clean.Id);
        Assert.Null(await Editions.GetByIdAsync(clean.Id));
        Assert.Null(await paths.GetAsync(clean.Id));
        Assert.True(Directory.Exists(folder));
        var empty = await courses.CreateAsync("KMI", "EMPTY", "Prázdný");
        await courses.DeletePermanentlyAsync(empty.Id);
        Assert.Null(await courses.GetByIdAsync(empty.Id));
    }

    [Fact]
    public async Task Semester_can_change_but_duplicate_and_invalid_values_are_rejected()
    {
        var (year, source, lesson) = await SeedAsync();
        await Editions.ChangeSemesterAsync(source.Id, SemesterType.Summer);
        Assert.Equal(SemesterType.Summer, (await Editions.GetByIdAsync(source.Id))!.Semester);
        await using (var db = await Factory.CreateDbContextAsync()) Assert.True(await db.Lessons.AnyAsync(l => l.Id == lesson.Id));
        var other = await Editions.CreateAsync(source.CourseId, year.Id, SemesterType.Winter, "Další verze");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Editions.ChangeSemesterAsync(source.Id, SemesterType.Winter));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Editions.ChangeSemesterAsync(source.Id, (SemesterType)100));
        Assert.Equal(SemesterType.Summer, (await Editions.GetByIdAsync(source.Id))!.Semester);
        Assert.NotNull(await Editions.GetByIdAsync(other.Id));
    }
    [Fact]
    public async Task Editing_course_and_edition_saves_all_fields_and_rejects_duplicate_period_atomically()
    {
        var (year, source, _) = await SeedAsync();
        var courses = _provider.GetRequiredService<CourseService>();
        var updatedCourse = await courses.UpdateAsync(source.CourseId, "kmi", "new", "Nový název", "STAG", archived: true);
        Assert.True(updatedCourse.Archived);
        Assert.Equal("NEW", (await courses.GetByIdAsync(source.CourseId))!.Code);
        var target = await Years.CreateAsync("2028/2029", new(2028, 9, 1), new(2029, 8, 31));
        var updated = await Editions.UpdateAsync(source.Id, "Nová verze", true, completion: CompletionType.Exam, academicYearId: target.Id, semester: SemesterType.Summer);
        Assert.Equal(target.Id, updated.AcademicYearId);
        Assert.Equal(SemesterType.Summer, updated.Semester);
        Assert.True(updated.Archived);
        Assert.Equal(CompletionType.Exam, updated.Completion);
        await Editions.CreateAsync(source.CourseId, year.Id, SemesterType.Winter, "Obsazená verze");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Editions.UpdateAsync(source.Id, "Neuložit", false, completion: CompletionType.Credit, academicYearId: year.Id, semester: SemesterType.Winter));
        Assert.Equal(updated, await Editions.GetByIdAsync(source.Id));
    }
    [Fact]
    public async Task Course_validation_is_enforced_by_services_and_sqlite_for_unicode_whitespace_duplicates_and_references()
    {
        var (year, edition, _) = await SeedAsync();
        var courses = _provider.GetRequiredService<CourseService>();
        await Assert.ThrowsAnyAsync<ArgumentException>(() => courses.CreateAsync("KMI", "X", "\u00a0\u2003"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => courses.CreateAsync("KMI", "X", "Bad\0name"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => courses.CreateAsync("KMI", "číslo", "Name"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Editions.CreateAsync(edition.CourseId, year.Id, SemesterType.Summer, "\u2003"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Editions.CreateAsync(edition.CourseId, year.Id, SemesterType.Summer, "Name", completion: (CompletionType)99));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Editions.CreateAsync(Guid.NewGuid(), year.Id, SemesterType.Summer, "Name"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Editions.CreateAsync(edition.CourseId, Guid.NewGuid(), SemesterType.Summer, "Name"));
        await using var db = await Factory.CreateDbContextAsync();
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE courses SET name=char(160,8195)"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE course_editions SET name=char(11,12)"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE courses SET name='bad'||char(0)||'name'"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("UPDATE courses SET stag_id=char(160,8195)"));
        await db.Database.ExecuteSqlRawAsync("UPDATE courses SET stag_id=char(160)||'STAG-1'||char(8195)");
        await Assert.ThrowsAsync<InvalidOperationException>(() => courses.CreateAsync("KMI", "OTHER", "Other", "STAG-1"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO courses(id,department,code,name,stag_id) VALUES('new','KMI','OTHER','Other','STAG-1')"));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO course_editions(id,course_id,academic_year_id,semester,name) VALUES('bad','missing','missing','ZS','Bad')"));
    }
    [Fact]
    public async Task Directory_candidates_follow_semester_and_mapping_survives_root_change_and_removal()
    {
        var (_, edition, _) = await SeedAsync();
        var root = Path.Combine(_directory, "Výuka s mezerami");
        var winter = Path.Combine(root, "ZS", "ALG"); var summer = Path.Combine(root, "LS", "ALG");
        Directory.CreateDirectory(winter); Directory.CreateDirectory(summer);
        var sourceFile = Path.Combine(winter, "lesson.txt"); await File.WriteAllTextAsync(sourceFile, "data");
        Settings.Save(Settings.Current with { TeachingRoot = root });
        var paths = new CourseDirectoryService(Factory, Settings);
        Assert.Equal(Path.Combine("ZS", "ALG"), Assert.Single(paths.FindCandidates(SemesterType.Winter, "alg")));
        Assert.Equal(Path.Combine("LS", "ALG"), Assert.Single(paths.FindCandidates(SemesterType.Summer, "ALG")));
        Assert.Empty(paths.FindCandidates(SemesterType.Winter, "MISSING"));
        Assert.Throws<ArgumentException>(() => paths.FindCandidates(SemesterType.Winter, "../ALG"));
        await paths.SaveAsync(edition.Id, winter);
        var root2 = Path.Combine(_directory, "Nový kořen"); var winter2 = Path.Combine(root2, "ZS", "ALG"); Directory.CreateDirectory(winter2);
        Settings.Save(Settings.Current with { TeachingRoot = root2 });
        var relative = await paths.GetAsync(edition.Id);
        Assert.Equal(Path.Combine("ZS", "ALG"), relative);
        Assert.Equal(winter2, paths.Resolve(relative!));
        Directory.Delete(winter2);
        Assert.Throws<DirectoryNotFoundException>(() => paths.Resolve(relative!));
        await paths.ClearAsync(edition.Id);
        Assert.Null(await paths.GetAsync(edition.Id));
        Assert.True(File.Exists(sourceFile));
        Assert.Throws<InvalidOperationException>(() => paths.Resolve("../escape"));
    }

    [Fact]
    public async Task Launch_arguments_keep_spaces_and_missing_vscode_is_reported()
    {
        var (_, edition, _) = await SeedAsync();
        var root = Path.Combine(_directory, "Výuka s mezerami"); var folder = Path.Combine(root, "ZS", "ALG"); Directory.CreateDirectory(folder);
        Settings.Save(Settings.Current with { TeachingRoot = root, VsCodePath = "" });
        var paths = new CourseDirectoryService(Factory, Settings);
        await paths.SaveAsync(edition.Id, folder);
        var relative = (await paths.GetAsync(edition.Id))!;
        var explorer = paths.CreateExplorerStartInfo(relative);
        Assert.False(explorer.UseShellExecute); Assert.Equal(folder, Assert.Single(explorer.ArgumentList));
        Assert.Throws<InvalidOperationException>(() => paths.CreateVsCodeStartInfo(relative));
        var editor = Path.Combine(_directory, "VS Code", "Code.exe"); Directory.CreateDirectory(Path.GetDirectoryName(editor)!); await File.WriteAllTextAsync(editor, "");
        Settings.Save(Settings.Current with { VsCodePath = editor });
        var start = paths.CreateVsCodeStartInfo(relative);
        Assert.Equal(editor, start.FileName); Assert.False(start.UseShellExecute); Assert.Equal(folder, Assert.Single(start.ArgumentList));
    }
    [Fact]
    public async Task Test_import_is_idempotent_preserves_mapping_and_rejects_stale_preview()
    {
        var year = await Years.CreateAsync("2026/2027", new(2026, 9, 1), new(2027, 8, 31));
        var courses = _provider.GetRequiredService<CourseService>();
        var original = await courses.CreateAsync("KMI", "ALG", "Původní", "synthetic-1");
        var edition = await Editions.CreateAsync(original.Id, year.Id, SemesterType.Winter, "Verze");
        var root = Path.Combine(_directory, "vyuka"); var folder = Path.Combine(root, "ZS", "ALG"); Directory.CreateDirectory(folder);
        Settings.Save(Settings.Current with { TeachingRoot = root }); var paths = new CourseDirectoryService(Factory, Settings);
        await paths.SaveAsync(edition.Id, folder);
        var fixture = Path.Combine(_directory, "fixture.json");
        await File.WriteAllTextAsync(fixture, "[{\"ExternalId\":\"synthetic-1\",\"Department\":\"kmi\",\"Code\":\"alg\",\"Name\":\"Nový název\"}]");
        IStagService source = new TestStagService(fixture);
        var importer = new StagCourseImportService(Factory);
        var items = await source.GetCoursesAsync(); var preview = await importer.PreviewAsync(items);
        Assert.Equal("Upravit", Assert.Single(preview.Rows).Action);
        await importer.ApplyAsync(preview);
        Assert.Equal("Nový název", (await courses.GetByIdAsync(original.Id))!.Name);
        Assert.Equal(Path.Combine("ZS", "ALG"), await paths.GetAsync(edition.Id));
        var second = await importer.PreviewAsync(items); Assert.Equal("Beze změny", Assert.Single(second.Rows).Action);
        await importer.ApplyAsync(second); Assert.Single(await courses.GetAllAsync());
        await courses.UpdateAsync(original.Id, "KMI", "ALG", "Místní úprava", "synthetic-1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => importer.ApplyAsync(second));
        Assert.Equal("Místní úprava", (await courses.GetByIdAsync(original.Id))!.Name);
    }

    [Fact]
    public async Task Test_import_rejects_conflicts_without_partial_writes()
    {
        var courses = _provider.GetRequiredService<CourseService>();
        await courses.CreateAsync("KMI", "ALG", "Existing", "id-1");
        var importer = new StagCourseImportService(Factory);
        var conflicting = new[] { new StagCourseDto("id-2", "KMI", "NEW", "New"), new StagCourseDto("id-3", "KMI", "ALG", "Conflict") };
        await Assert.ThrowsAsync<InvalidOperationException>(() => importer.PreviewAsync(conflicting));
        await Assert.ThrowsAsync<InvalidOperationException>(() => importer.PreviewAsync(new[] { conflicting[0], conflicting[0] }));
        Assert.Single(await courses.GetAllAsync());
    }
    [Fact]
    public async Task Lesson_reordering_is_transactional_and_preserves_identifiers()
    {
        var (year, first, lesson) = await SeedAsync();
        var repo = _provider.GetRequiredService<ILessonRepository>();
        var second = new Lesson(Guid.NewGuid(), first.Id, 2, "Další"); await repo.AddAsync(second);
        await repo.ReorderAsync(first.Id, new[] { second.Id, lesson.Id });
        var ordered = await repo.GetByEditionAsync(first.Id);
        Assert.Equal(new[] { second.Id, lesson.Id }, ordered.Select(l => l.Id));
        Assert.Equal(new[] { 1, 2 }, ordered.Select(l => l.Position));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.ReorderAsync(first.Id, new[] { lesson.Id, lesson.Id }));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.ReorderAsync(first.Id, new[] { lesson.Id, Guid.NewGuid() }));
        Assert.Equal(new[] { second.Id, lesson.Id }, (await repo.GetByEditionAsync(first.Id)).Select(l => l.Id));
    }

    [Fact]
    public async Task Materials_and_local_metadata_enforce_edition_boundaries_and_do_not_publish()
    {
        var (year, edition, lesson) = await SeedAsync();
        var repo = _provider.GetRequiredService<IContentRepository>();
        var main = await repo.AddMaterialAsync(edition.Id, lesson.Id, "notebook", "Hlavní", "01/uvod.ipynb", isMain: true);
        var another = await repo.AddMaterialAsync(edition.Id, lesson.Id, "notebook", "Druhý", "01/dalsi.ipynb", sourceMaterialId: main.Id);
        Assert.Equal(2, (await repo.GetMaterialsAsync(lesson.Id)).Count);
        Assert.False((await repo.GetMetadataAsync(main.Id))!.PublishRequested);
        await Assert.ThrowsAsync<SqliteException>(() => repo.AddMaterialAsync(edition.Id, lesson.Id, "notebook", "Další hlavní", null, isMain: true));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.AddMaterialAsync(edition.Id, lesson.Id, "other", "Soubor", "../mimo"));
        var otherEdition = await Editions.CreateAsync(edition.CourseId, year.Id, SemesterType.Summer, "Jiná verze");
        var otherLesson = new Lesson(Guid.NewGuid(), otherEdition.Id, 1, "Jiná"); await _provider.GetRequiredService<ILessonRepository>().AddAsync(otherLesson);
        await Assert.ThrowsAsync<SqliteException>(() => repo.AddMaterialAsync(edition.Id, otherLesson.Id, "notebook", "Špatná lekce", null));
        await Assert.ThrowsAsync<SqliteException>(() => repo.AddMaterialAsync(otherEdition.Id, otherLesson.Id, "notebook", "Špatný zdroj", null, sourceMaterialId: main.Id));
        var hash = new string('a', 64); var revision = await repo.AddRevisionAsync(main.Id, hash);
        Assert.Single(await repo.GetRevisionsAsync(main.Id));
        await repo.SaveMetadataAsync(new(main.Id, "available", hash, DateTimeOffset.UtcNow, true));
        Assert.True((await repo.GetMetadataAsync(main.Id))!.PublishRequested);
        await repo.AddExportAsync(new(Guid.NewGuid(), main.Id, revision.Id, "student-pdf", hash, "succeeded", "export/studium.pdf", DateTimeOffset.UtcNow));
        Assert.Single(await repo.GetExportsAsync(main.Id));
        await Assert.ThrowsAsync<SqliteException>(() => repo.AddExportAsync(new(Guid.NewGuid(), another.Id, revision.Id, "student-pdf", hash, "succeeded", null, DateTimeOffset.UtcNow)));
        await repo.SetLessonPathAsync(lesson.Id, "01_uvod"); Assert.Equal("01_uvod", await repo.GetLessonPathAsync(lesson.Id));
        await using var db = await Factory.CreateDbContextAsync();
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM publications").SingleAsync());
    }
    [Fact]
    public async Task Content_migration_upgrades_existing_data_and_preserves_local_paths_and_settings()
    {
        var (_, edition, lesson) = await SeedAsync();
        var repo = _provider.GetRequiredService<IContentRepository>();
        var material = await repo.AddMaterialAsync(edition.Id, lesson.Id, "notebook", "Existující", "01/old.ipynb");
        await using (var db = await Factory.CreateDbContextAsync())
        {
            await db.Database.ExecuteSqlRawAsync("INSERT INTO local_settings(key,value) VALUES('example','keep'); DROP TABLE local_material_state; DELETE FROM __teachingapp_migrations WHERE migration_id='0008_material_state'; DROP TABLE local_export_records; DROP TABLE local_material_metadata; DROP TABLE local_lesson_paths; DROP TRIGGER materials_no_self_source_insert; DROP TRIGGER materials_no_self_source_update; DROP INDEX ux_material_main_notebook; ALTER TABLE materials DROP COLUMN is_main; DELETE FROM __teachingapp_migrations WHERE migration_id='0006_content_model';");
        }
        await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        var persisted = Assert.Single(await repo.GetMaterialsAsync(lesson.Id));
        Assert.Equal(material.Id, persisted.Id); Assert.Equal("01/old.ipynb", persisted.RelativePath); Assert.False(persisted.IsMain);
        await using var check = await Factory.CreateDbContextAsync();
        Assert.True(await check.Lessons.AnyAsync(x => x.Id == lesson.Id));
        Assert.Equal(1, await check.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM local_settings WHERE key='example' AND value='keep'").SingleAsync());
        Assert.Equal(0, await check.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM pragma_foreign_key_check").SingleAsync());
        Assert.False((await repo.GetMetadataAsync(material.Id))!.PublishRequested);
        Assert.Equal(material.Id, (await check.Materials.SingleAsync()).Id);
    }
    [Fact]
    public async Task Publication_migration_upgrades_existing_database_without_losing_materials()
    {
        var (_, edition, lesson) = await SeedAsync();
        var content = _provider.GetRequiredService<IContentRepository>();
        var material = await content.AddMaterialAsync(edition.Id, lesson.Id, "notebook", "Stávající", "01/zdroj.ipynb");
        await using (var db = await Factory.CreateDbContextAsync())
            await db.Database.ExecuteSqlRawAsync("DROP TABLE local_publication_approvals; DROP TABLE local_export_output_hashes; DELETE FROM __teachingapp_migrations WHERE migration_id='0009_publication_approvals';");
        await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        Assert.Equal(material.Id, Assert.Single(await content.GetMaterialsAsync(lesson.Id)).Id);
        await using var check = await Factory.CreateDbContextAsync();
        Assert.Equal(0, await check.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM pragma_foreign_key_check").SingleAsync());
        Assert.Equal(1, await check.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM __teachingapp_migrations WHERE migration_id='0009_publication_approvals'").SingleAsync());
    }
    [Fact]
    public async Task Lesson_insert_edit_reorder_and_delete_preserve_paths_and_boundaries()
    {
        var (_, edition, original) = await SeedAsync();
        var service = _provider.GetRequiredService<LessonService>();
        var content = _provider.GetRequiredService<IContentRepository>();
        var inserted = await service.InsertAsync(edition.Id, 0, "Nová", "První řádek\nDruhý řádek", "lekce/01", "Úvod");
        var list = await service.GetByEditionAsync(edition.Id);
        Assert.Equal(new[] { inserted.Id, original.Id }, list.Select(x => x.Id));
        Assert.Equal("lekce/01", list[0].RelativePath); Assert.Equal("Úvod", list[0].Summary);
        await service.SaveAsync(inserted.Id, "Změněná", "# Osnova\n- První\n- **Druhý**", "**Stručně**\nDalší řádek", "lekce/02");
        var updated = (await service.GetByEditionAsync(edition.Id))[0];
        Assert.Equal("Změněná", updated.Title); Assert.Equal("**Stručně**\nDalší řádek", updated.Summary); Assert.Equal("# Osnova\n- První\n- **Druhý**", updated.Outline); Assert.Equal("lekce/02", updated.RelativePath);
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync(inserted.Id, "Neuložit", "", "", "../mimo"));
        Assert.Equal(updated, (await service.GetByEditionAsync(edition.Id))[0]);
        await content.AddMaterialAsync(edition.Id, inserted.Id, "notebook", "Obsazený", "lekce/02/test.ipynb");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(inserted.Id));
        Assert.Equal("lekce/02", await content.GetLessonPathAsync(inserted.Id));
        var root = Path.Combine(_directory, "lessons"); Directory.CreateDirectory(root); var file = Path.Combine(root, "keep.txt"); await File.WriteAllTextAsync(file, "unchanged");
        await service.DeleteAsync(original.Id); Assert.True(File.Exists(file));
        Assert.Equal(inserted.Id, Assert.Single(await service.GetByEditionAsync(edition.Id)).Id);
    }
    [Fact]
    public async Task Independent_content_copy_uses_new_folder_and_keeps_original_unchanged()
    {
        var (_, source, lesson) = await SeedAsync();
        var root = Path.Combine(_directory, "copy-root"); var original = Path.Combine(root, "předmět", "01 lekce");
        Directory.CreateDirectory(original);
        var input = Path.Combine(original, "ukázka.ipynb"); await File.WriteAllTextAsync(input, "original");
        Settings.Save(Settings.Current with { TeachingRoot = root });
        var paths = new CourseDirectoryService(Factory, Settings); await paths.SaveAsync(source.Id, Path.GetDirectoryName(original)!);
        var content = _provider.GetRequiredService<IContentRepository>();
        var material = await content.AddMaterialAsync(source.Id, lesson.Id, "notebook", "Notebook", "01 lekce/ukázka.ipynb", isMain: true);
        var relative = await paths.CopyToNewFolderAsync("předmět", root);
        var target = await Years.CreateAsync("2032/2033", new(2032, 9, 1), new(2033, 8, 31));
        var edition = await Copy.CopyToFolderAsync(source.Id, target.Id, SemesterType.Winter, relative);
        Assert.Equal(relative.Replace('\\', '/'), (await paths.GetAsync(edition.Id))!.Replace('\\', '/'));
        var copiedLesson = Assert.Single(await _provider.GetRequiredService<ILessonRepository>().GetByEditionAsync(edition.Id));
        var copied = Assert.Single(await content.GetMaterialsAsync(copiedLesson.Id));
        Assert.NotEqual(material.Id, copied.Id);
        var copiedFile = paths.ResolveCourseFile(relative, copied.RelativePath!);
        Assert.Equal("original", await File.ReadAllTextAsync(copiedFile));
        await File.WriteAllTextAsync(copiedFile, "změněná kopie");
        Assert.Equal("original", await File.ReadAllTextAsync(input));
        var wizardRelative = await paths.CopyToNewFolderAsync("předmět", root);
        var year = await Copy.CreateYearWithFoldersAsync("2033/2034", new(2033, 9, 1), new(2034, 8, 31), [source.Id], new Dictionary<Guid, string> { [source.Id] = wizardRelative });
        var wizardEdition = Assert.Single(await Editions.GetAllAsync(academicYearId: year.Id));
        Assert.Equal(wizardRelative.Replace('\\', '/'), (await paths.GetAsync(wizardEdition.Id))!.Replace('\\', '/'));
        await Assert.ThrowsAsync<ArgumentException>(() => paths.CopyToNewFolderAsync("předmět", original));
    }
    [Fact]
    public async Task Shared_content_copy_remaps_ids_and_paths_without_publication_or_exports()
    {
        var (_, source, lesson) = await SeedAsync();
        var content = _provider.GetRequiredService<IContentRepository>();
        var root = Path.Combine(_directory, "teaching"); var folder = Path.Combine(root, "ZS", "ALG"); Directory.CreateDirectory(folder);
        Settings.Save(Settings.Current with { TeachingRoot = root }); var paths = new CourseDirectoryService(Factory, Settings); await paths.SaveAsync(source.Id, folder);
        await content.SetLessonPathAsync(lesson.Id, "ZS/ALG/01");
        var main = await content.AddMaterialAsync(source.Id, lesson.Id, "notebook", "Zdroj", "ZS/ALG/01/source.ipynb", isMain: true);
        var other = await content.AddMaterialAsync(source.Id, lesson.Id, "other", "Výstup", "ZS/ALG/01/output.pdf", sourceMaterialId: main.Id);
        var hash = new string('a', 64); var revision = await content.AddRevisionAsync(main.Id, hash);
        await content.SaveMetadataAsync(new(main.Id, "available", hash, DateTimeOffset.UtcNow, true));
        await content.AddExportAsync(new(Guid.NewGuid(), main.Id, revision.Id, "pdf", hash, "succeeded", null, DateTimeOffset.UtcNow));
        var target = await Years.CreateAsync("2030/2031", new(2030, 9, 1), new(2031, 8, 31));
        var copy = await Copy.CopyAsync(source.Id, target.Id, SemesterType.Winter);
        var copiedLesson = Assert.Single(await _provider.GetRequiredService<ILessonRepository>().GetByEditionAsync(copy.Id));
        Assert.NotEqual(lesson.Id, copiedLesson.Id);
        Assert.Equal("ZS/ALG/01", await content.GetLessonPathAsync(copiedLesson.Id));
        Assert.Equal(await paths.GetAsync(source.Id), await paths.GetAsync(copy.Id));
        var materials = await content.GetMaterialsAsync(copiedLesson.Id); Assert.Equal(2, materials.Count);
        var copiedMain = materials.Single(m => m.IsMain); var copiedOther = materials.Single(m => !m.IsMain);
        Assert.NotEqual(main.Id, copiedMain.Id); Assert.NotEqual(other.Id, copiedOther.Id);
        Assert.Equal(copiedMain.Id, copiedOther.SourceMaterialId); Assert.Equal(main.RelativePath, copiedMain.RelativePath);
        Assert.False((await content.GetMetadataAsync(copiedMain.Id))!.PublishRequested);
        Assert.Empty(await content.GetRevisionsAsync(copiedMain.Id)); Assert.Empty(await content.GetExportsAsync(copiedMain.Id));
        var newYear = await Copy.CreateYearAsync("2031/2032", new(2031, 9, 1), new(2032, 8, 31), new[] { source.Id });
        var wizardCopy = Assert.Single(await Editions.GetAllAsync(academicYearId: newYear.Id));
        var wizardLesson = Assert.Single(await _provider.GetRequiredService<ILessonRepository>().GetByEditionAsync(wizardCopy.Id));
        Assert.Equal(2, (await content.GetMaterialsAsync(wizardLesson.Id)).Count);
        Assert.Equal(await paths.GetAsync(source.Id), await paths.GetAsync(wizardCopy.Id));
    }
    private async Task<(TeachingApp.Application.DTOs.AcademicYearDto Year, TeachingApp.Application.DTOs.CourseEditionDto Edition, Lesson Lesson)> SeedAsync()
    {
        var year = await Years.CreateAsync("2026/2027", new(2026, 9, 1), new(2027, 8, 31));
        var course = await _provider.GetRequiredService<CourseService>().CreateAsync("KMI", "ALG", "Algoritmy");
        var edition = await Editions.CreateAsync(course.Id, year.Id, SemesterType.Winter, "Algoritmy ZS");
        var lesson = new Lesson(Guid.NewGuid(), edition.Id, 1, "Úvod", "Osnova");
        await using var db = await Factory.CreateDbContextAsync(); db.Lessons.Add(lesson); await db.SaveChangesAsync();
        return (year, edition, lesson);
    }
}


