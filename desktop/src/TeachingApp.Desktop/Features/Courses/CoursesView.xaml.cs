using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure.Persistence;
using Microsoft.Win32;
using System.Diagnostics;
using TeachingApp.Application.Services;
using TeachingApp.Integrations;
using TeachingApp.Desktop.Services;

namespace TeachingApp.Desktop.Features.Courses;

public partial class CoursesView : UserControl
{
    private readonly CourseService courses;
    private readonly CourseEditionService editions;
    private readonly PeriodSelectionService period;
    private readonly ICourseEditionCopyService copy;
    private readonly CourseDirectoryService directories;
    private readonly StagCourseImportService importer;
    private IReadOnlyList<CourseDto> allCourses = [];
    private IReadOnlyList<CourseEditionDto> allEditions = [];

    public CoursesView(CourseService courses, CourseEditionService editions, PeriodSelectionService period, ICourseEditionCopyService copy, CourseDirectoryService directories, StagCourseImportService importer)
    {
        this.courses = courses; this.editions = editions; this.period = period; this.copy = copy; this.directories = directories; this.importer = importer;
        InitializeComponent();
        Loaded += (_, _) => period.Changed += PeriodChanged;
        Unloaded += (_, _) => period.Changed -= PeriodChanged;
    }
    private async void OnLoaded(object sender, RoutedEventArgs e) => await Reload();
    private async void PeriodChanged(object? sender, EventArgs e) => await Reload();
    private async Task Reload(Guid? selected = null)
    {
        try
        {
            selected ??= (CourseGrid.SelectedItem as CourseDto)?.Id;
            allCourses = await courses.GetAllAsync(); allEditions = await editions.GetAllAsync();
            ApplyFilter(selected);
            Status.Text = "";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private void FilterChanged(object sender, RoutedEventArgs e) => ApplyFilter();
    private void ApplyFilter(Guid? selected = null)
    {
        if (CourseGrid == null || Search == null || PeriodOnly == null) return;
        selected ??= (CourseGrid.SelectedItem as CourseDto)?.Id;
        var query = allCourses.AsEnumerable();
        var term = Search.Text.Trim();
        if (term.Length > 0) query = query.Where(c => ($"{c.Department} {c.Code} {c.Name} {c.StagId}").Contains(term, StringComparison.CurrentCultureIgnoreCase));
        if (PeriodOnly.IsChecked == true) query = query.Where(c => allEditions.Any(x => x.CourseId == c.Id && x.AcademicYearId == period.SelectedYear?.Id && x.Semester == period.SelectedSemester.Value));
        var visible = query.OrderBy(c => c.Archived).ThenBy(c => c.Department).ThenBy(c => c.Code).ToArray();
        CourseGrid.ItemsSource = visible;
        CourseGrid.SelectedItem = visible.FirstOrDefault(c => c.Id == selected) ?? visible.FirstOrDefault();
        if (visible.Length == 0) ShowDetails();
    }
    private void CourseSelected(object sender, SelectionChangedEventArgs e) => ShowDetails();
    private void ShowDetails()
    {
        if (Details == null || EditionGrid == null) return;
        var course = CourseGrid.SelectedItem as CourseDto;
        Details.Text = course == null ? "" : $"{course.Department}/{course.Code} – {course.Name}\nSTAG: {course.StagId ?? "–"}";
        var rows = course == null ? [] : allEditions.Where(x => x.CourseId == course.Id)
            .OrderBy(x => x.Archived)
            .ThenByDescending(x => period.Years.FirstOrDefault(y => y.Id == x.AcademicYearId)?.StartsOn)
            .ThenBy(x => x.Semester)
            .Select(x => new EditionRow(x, period.Years.FirstOrDefault(y => y.Id == x.AcademicYearId)?.Name ?? "?", x.Semester == SemesterType.Winter ? "ZS" : "LS", CompletionLabel(x.Completion))).ToArray();
        EditionGrid.ItemsSource = rows;
        EditionGrid.SelectedItem = rows.FirstOrDefault();
    }
    private async void ImportTestCourses(object sender, RoutedEventArgs e)
    {
        var file = new OpenFileDialog { Title = "Vyberte JSON s výhradně testovacími předměty", Filter = "Testovací JSON|*.json" };
        if (file.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            IStagService source = new TestStagService(file.FileName);
            var preview = await importer.PreviewAsync(await source.GetCoursesAsync());
            var dialog = new StagPreviewDialog(preview) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() != true) return;
            await importer.ApplyAsync(preview);
            await Reload(); Status.Text = "Testovací import byl dokončen.";
        }
        catch (Exception ex) { Status.Text = "Testovací import selhal: " + ex.Message; }
    }    private async void NewCourse(object sender, RoutedEventArgs e) => await Edit(null);
    private async void EditCourse(object sender, RoutedEventArgs e) { if (CourseGrid.SelectedItem is CourseDto course) await Edit(course); }
    private async Task Edit(CourseDto? course)
    {
        var dialog = new CourseDialog(course) { Owner = Window.GetWindow(this) };
        CourseDto? saved = null;
        dialog.SaveAsync = async () => saved = course == null
            ? await courses.CreateAsync(dialog.Department, dialog.Code, dialog.CourseName, dialog.StagId, archived: dialog.Archived)
            : await courses.UpdateAsync(course.Id, dialog.Department, dialog.Code, dialog.CourseName, dialog.StagId, archived: dialog.Archived);
        if (dialog.ShowDialog() == true && saved != null) await Reload(saved.Id);
    }
    private async void NewEdition(object sender, RoutedEventArgs e)
    {
        if (CourseGrid.SelectedItem is not CourseDto course || period.SelectedYear is null) { Status.Text = "Vyberte předmět a akademický rok."; return; }
        var dialog = new EditionDialog(period.Years, null, period.SelectedYear.Id, period.SelectedSemester.Value, course.Name) { Owner = Window.GetWindow(this) };
        dialog.SaveAsync = async () => { await editions.CreateAsync(course.Id, dialog.AcademicYearId, dialog.Semester, dialog.EditionName, completion: dialog.Completion, archived: dialog.Archived); };
        if (dialog.ShowDialog() == true) await Reload(course.Id);
    }
    private async void EditEdition(object sender, RoutedEventArgs e)
    {
        if (EditionGrid.SelectedItem is not EditionRow row) { Status.Text = "Vyberte verzi předmětu."; return; }
        var dialog = new EditionDialog(period.Years, row.Edition, row.Edition.AcademicYearId, row.Edition.Semester, row.Edition.Name) { Owner = Window.GetWindow(this) };
        dialog.SaveAsync = async () => { await editions.UpdateAsync(row.Edition.Id, dialog.EditionName, dialog.Archived, completion: dialog.Completion, academicYearId: dialog.AcademicYearId, semester: dialog.Semester); };
        if (dialog.ShowDialog() == true) await Reload(row.Edition.CourseId);
    }
    private async void DeleteCourse(object sender, RoutedEventArgs e)
    {
        if (CourseGrid.SelectedItem is not CourseDto course) { Status.Text = "Vyberte předmět."; return; }
        if (MessageBox.Show(Window.GetWindow(this), $"Opravdu trvale odstranit předmět {course.Department}/{course.Code}?", "Odstranit předmět", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try { await courses.DeletePermanentlyAsync(course.Id); await Reload(); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private async void DeleteEdition(object sender, RoutedEventArgs e)
    {
        if (EditionGrid.SelectedItem is not EditionRow row) { Status.Text = "Vyberte verzi předmětu."; return; }
        if (MessageBox.Show(Window.GetWindow(this), $"Opravdu trvale odstranit verzi {row.Year}, {row.Semester}? Přiřazení adresáře se odstraní, soubory zůstanou zachované.", "Odstranit verzi", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try { await editions.DeletePermanentlyAsync(row.Edition.Id); await Reload(row.Edition.CourseId); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private async void CopyEdition(object sender, RoutedEventArgs e)
    {
        if (EditionGrid.SelectedItem is not EditionRow row || period.SelectedYear is null) { Status.Text = "Vyberte zdrojovou verzi a cílové období v záhlaví."; return; }
        var choice = MessageBox.Show(Window.GetWindow(this), "Ano: vytvořit samostatnou kopii souborů v nové složce.\nNe: sdílet původní soubory.\nZrušit: nic nekopírovat.", "Kopírování verze", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (choice == MessageBoxResult.Cancel) return;
        string? copiedPath = null;
        try
        {
            if (choice == MessageBoxResult.Yes)
            {
                var source = await directories.GetAsync(row.Edition.Id) ?? throw new InvalidOperationException("Zdrojová verze nemá namapovanou složku.");
                var picker = new OpenFolderDialog { Title = "Vyberte nadřazenou složku pro novou kopii", InitialDirectory = directories.Root };
                if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
                Status.Text = "Kopírování souborů…";
                copiedPath = await Task.Run(() => directories.CopyToNewFolderAsync(source, picker.FolderName));
                await copy.CopyToFolderAsync(row.Edition.Id, period.SelectedYear.Id, period.SelectedSemester.Value, copiedPath);
            }
            else await copy.CopyAsync(row.Edition.Id, period.SelectedYear.Id, period.SelectedSemester.Value);
            await Reload(row.Edition.CourseId);
            Status.Text = copiedPath == null ? "Nová verze sdílí původní soubory." : "Samostatná kopie byla vytvořena ve složce " + copiedPath;
        }
        catch (Exception ex) { Status.Text = ex.Message + (copiedPath == null ? "" : " Zkopírované soubory zůstaly ve složce " + copiedPath + "."); }
    }
    private async void EditionSelected(object sender, SelectionChangedEventArgs e)
    {
        await RefreshDirectoryAsync();
    }
    private async Task RefreshDirectoryAsync()
    {
        if (DirectoryText == null) return;
        if (EditionGrid.SelectedItem is not EditionRow row) { DirectoryText.Text = "Vyberte verzi předmětu."; return; }
        try
        {
            var path = await directories.GetAsync(row.Edition.Id);
            if (!ReferenceEquals(EditionGrid.SelectedItem, row)) return;
            if (path != null)
            {
                try { directories.Resolve(path); DirectoryText.Text = "Přiřazený adresář: " + path + " (dostupný)"; }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
                { DirectoryText.Text = "Přiřazený adresář: " + path + " — nedostupný: " + ex.Message; }
                return;
            }
            var course = allCourses.FirstOrDefault(c => c.Id == row.Edition.CourseId);
            if (course == null) { DirectoryText.Text = "Adresář není přiřazen."; return; }
            var candidates = directories.FindCandidates(row.Edition.Semester, course.Code);
            DirectoryText.Text = candidates.Count switch
            {
                0 => "Adresář není přiřazen; odpovídající složka nebyla nalezena.",
                1 => "Adresář není přiřazen; nalezen návrh: " + candidates[0] + ". Použijte tlačítko Najít adresář.",
                _ => $"Adresář není přiřazen; nalezeno {candidates.Count} možností. Použijte tlačítko Najít adresář."
            };
        }
        catch (Exception ex) { if (ReferenceEquals(EditionGrid.SelectedItem, row)) DirectoryText.Text = "Adresář nelze ověřit: " + ex.Message; }
    }
    private async void FindDirectory(object sender, RoutedEventArgs e)
    {
        if (EditionGrid.SelectedItem is not EditionRow row || CourseGrid.SelectedItem is not CourseDto course) { Status.Text = "Vyberte verzi předmětu."; return; }
        try
        {
            var candidates = directories.FindCandidates(row.Edition.Semester, course.Code);
            if (candidates.Count == 0) { DirectoryText.Text = "Odpovídající složka nebyla nalezena."; return; }
            var dialog = new DirectoryCandidatesDialog(candidates) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() != true) return;
            await directories.SaveAsync(row.Edition.Id, directories.Resolve(dialog.SelectedPath));
            await RefreshDirectoryAsync(); Status.Text = "";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private async void ChooseDirectory(object sender, RoutedEventArgs e)
    {
        if (EditionGrid.SelectedItem is not EditionRow row) { Status.Text = "Vyberte verzi předmětu."; return; }
        var dialog = new OpenFolderDialog { Title = "Vyberte adresář pod složkou výuky" };
        if (System.IO.Directory.Exists(directories.Root)) dialog.InitialDirectory = directories.Root;
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try { await directories.SaveAsync(row.Edition.Id, dialog.FolderName); await RefreshDirectoryAsync(); Status.Text = ""; }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private async void ClearDirectory(object sender, RoutedEventArgs e)
    {
        if (EditionGrid.SelectedItem is not EditionRow row) { Status.Text = "Vyberte verzi předmětu."; return; }
        try { await directories.ClearAsync(row.Edition.Id); await RefreshDirectoryAsync(); Status.Text = ""; }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    private async void OpenDirectory(object sender, RoutedEventArgs e) => await OpenMappedDirectoryAsync(false);
    private async void OpenVsCode(object sender, RoutedEventArgs e) => await OpenMappedDirectoryAsync(true);
    private async Task OpenMappedDirectoryAsync(bool editor)
    {
        if (EditionGrid.SelectedItem is not EditionRow row) { Status.Text = "Vyberte verzi předmětu."; return; }
        try
        {
            var relative = await directories.GetAsync(row.Edition.Id) ?? throw new InvalidOperationException("Nejprve přiřaďte adresář.");
            Process.Start(editor ? directories.CreateVsCodeStartInfo(relative) : directories.CreateExplorerStartInfo(relative));
            Status.Text = "";
        }
        catch (Exception ex) { Status.Text = ex.Message; await RefreshDirectoryAsync(); }
    }
    private static string CompletionLabel(CompletionType value) => value switch { CompletionType.Credit => "Zápočet", CompletionType.Exam => "Zkouška", CompletionType.CreditExam => "Zápočet a zkouška", _ => "Neurčeno" };
    private sealed record EditionRow(CourseEditionDto Edition, string Year, string Semester, string Completion);
}
