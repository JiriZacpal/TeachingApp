using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeachingApp.Application.Interfaces;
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
