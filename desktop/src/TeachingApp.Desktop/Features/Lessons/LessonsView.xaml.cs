using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Application.Services;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public partial class LessonsView : UserControl
{
    private readonly LessonService lessons;
    private readonly IContentRepository content;
    private readonly CourseDirectoryService directories;
    private readonly CourseScanImportService scanner;
    private readonly MaterialOverviewService materialOverview;
    private readonly MaterialManagementService materialManagement;
    private Guid? editionId;
    private int request;
    private int detailRequest;
    public LessonsView(LessonService lessons, IContentRepository content, CourseDirectoryService directories, CourseScanImportService scanner, MaterialOverviewService materialOverview, MaterialManagementService materialManagement) { this.lessons = lessons; this.content = content; this.directories = directories; this.scanner = scanner; this.materialOverview = materialOverview; this.materialManagement = materialManagement; InitializeComponent(); }
    public async Task SelectEditionAsync(Guid? id) { editionId = id; await RefreshAsync(); }
    private async Task RefreshAsync(Guid? selected = null)
    {
        var token = ++request; var edition = editionId;
        GridLessons.ItemsSource = null;
        Message.Text = edition == null ? "" : "Načítání lekcí…";
        if (edition == null) { GridLessons.ItemsSource = null; Message.Text = "Vyberte verzi předmětu."; return; }
        try
        {
            var result = new List<LessonRow>();
            foreach (var lesson in await lessons.GetByEditionAsync(edition.Value))
            {
                var materials = await content.GetMaterialsAsync(lesson.Id);
                var states = new List<string>();
                foreach (var item in materials) states.Add((await content.GetMetadataAsync(item.Id))?.Availability ?? "unknown");
                var readiness = materials.Count == 0 ? "Bez materiálů" : states.All(x => x == "available") ? "Dostupné" : "Ke kontrole";
                result.Add(new(lesson, materials.Count, readiness));
            }
            if (token != request) return;
            GridLessons.ItemsSource = result; GridLessons.SelectedItem = result.FirstOrDefault(x => x.Lesson.Id == selected) ?? result.FirstOrDefault(); Message.Text = "";
        }
        catch (Exception ex) { if (token == request) Message.Text = ex.Message; }
    }
    private async void LessonSelected(object sender, SelectionChangedEventArgs e)
    {
        var token = ++detailRequest;
        if (DetailPanel == null) return;
        if (GridLessons.SelectedItem is not LessonRow row)
        {
            DetailPanel.Visibility = Visibility.Collapsed; DetailEmpty.Text = "Vyberte lekci."; DetailEmpty.Visibility = Visibility.Visible;
            return;
        }
        DetailPanel.Visibility = Visibility.Collapsed; DetailEmpty.Text = "Načítání detailu…"; DetailEmpty.Visibility = Visibility.Visible;
        try
        {
            var materials = await content.GetMaterialsAsync(row.Lesson.Id);
            var inherited = await directories.GetAsync(row.Lesson.EditionId);
            if (token != detailRequest) return;
            DetailTitle.Text = row.Lesson.Title;
            DetailSummary.Text = string.IsNullOrWhiteSpace(row.Lesson.Summary) ? "—" : row.Lesson.Summary;
            DetailOutline.Text = string.IsNullOrWhiteSpace(row.Lesson.Outline) ? "—" : row.Lesson.Outline;
            DetailDirectory.Text = row.Lesson.RelativePath != null ? row.Lesson.RelativePath + " (vlastní)" : inherited != null ? inherited + " (zděděná od předmětu)" : "Není přiřazena.";
            DetailMaterials.ItemsSource = materials; NoMaterials.Visibility = materials.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            DetailEmpty.Visibility = Visibility.Collapsed; DetailPanel.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { if (token == detailRequest) { DetailEmpty.Text = "Detail se nepodařilo načíst: " + ex.Message; DetailEmpty.Visibility = Visibility.Visible; } }
    }
    private async void ScanCourse(object sender, RoutedEventArgs e)
    {
        if (editionId is not { } edition) { Message.Text = "Vyberte verzi předmětu."; return; }
        if (GridLessons.SelectedItem is not LessonRow selectedLesson) { Message.Text = "Vyberte lekci, do které chcete importovat materiály."; return; }
        try
        {
            var relative = await directories.GetAsync(edition);
            if (relative == null) { Message.Text = "Nejprve namapujte složku verze předmětu."; return; }
            var root = directories.ResolveLessonDirectory(relative, selectedLesson.Lesson.RelativePath);
            var dialog = new CourseScanDialog(root, edition, scanner, selectedLesson.Lesson) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog(); await RefreshAsync(selectedLesson.Lesson.Id);
        }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    private async void ManageMaterials(object sender, RoutedEventArgs e)
    {
        if (GridLessons.SelectedItem is not LessonRow row) return;
        try
        {
            var coursePath = await directories.GetAsync(row.Lesson.EditionId);
            var dialog = new MaterialsDialog(row.Lesson, coursePath, directories, materialOverview, materialManagement, lessons, () =>
            {
                if (coursePath == null) throw new InvalidOperationException("Nejprve namapujte složku verze předmětu.");
                var root = directories.ResolveLessonDirectory(coursePath, row.Lesson.RelativePath);
                new CourseScanDialog(root, row.Lesson.EditionId, scanner, row.Lesson) { Owner = Window.GetWindow(this) }.ShowDialog();
                return Task.CompletedTask;
            }) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog(); await RefreshAsync(row.Lesson.Id);
        }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    private async void AddLesson(object sender, RoutedEventArgs e)
    {
        if (editionId is not { } edition) { Message.Text = "Vyberte verzi předmětu."; return; }
        var index = GridLessons.Items.Count;
        try
        {
            var dialog = new LessonDialog(null, await directories.GetAsync(edition), directories) { Owner = Window.GetWindow(this) }; LessonDto? saved = null;
            dialog.SaveAsync = async () => saved = await lessons.InsertAsync(edition, index, dialog.LessonTitle, dialog.Outline, dialog.Directory, dialog.Summary);
            if (dialog.ShowDialog() == true) await RefreshAsync(saved?.Id);
        }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    private async void EditLesson(object sender, RoutedEventArgs e)
    {
        if (GridLessons.SelectedItem is not LessonRow row) return;
        try
        {
            var dialog = new LessonDialog(row.Lesson, await directories.GetAsync(row.Lesson.EditionId), directories) { Owner = Window.GetWindow(this) };
            dialog.SaveAsync = () => lessons.SaveAsync(row.Lesson.Id, dialog.LessonTitle, dialog.Outline, dialog.Summary, dialog.Directory);
            if (dialog.ShowDialog() == true) await RefreshAsync(row.Lesson.Id);
        }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    private async void DeleteLesson(object sender, RoutedEventArgs e)
    {
        if (GridLessons.SelectedItem is not LessonRow row) return;
        if (MessageBox.Show(Window.GetWindow(this), $"Odstranit evidenci lekce {row.Lesson.Title}? Soubory na disku zůstanou zachovány.", "Odstranit lekci", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try { await lessons.DeleteAsync(row.Lesson.Id); await RefreshAsync(); }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    private async void MoveUp(object sender, RoutedEventArgs e) => await MoveAsync(-1);
    private async void MoveDown(object sender, RoutedEventArgs e) => await MoveAsync(1);
    private async Task MoveAsync(int direction)
    {
        if (editionId is not { } edition || GridLessons.SelectedItem is not LessonRow row) return;
        var items = GridLessons.Items.Cast<LessonRow>().ToList(); var index = items.FindIndex(x => x.Lesson.Id == row.Lesson.Id); var target = index + direction;
        if (target < 0 || target >= items.Count) return;
        (items[index], items[target]) = (items[target], items[index]);
        try { await lessons.ReorderAsync(edition, items.Select(x => x.Lesson.Id).ToArray()); await RefreshAsync(row.Lesson.Id); }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    public sealed record LessonRow(LessonDto Lesson, int MaterialCount, string Readiness)
    {
        public string DisplayName => $"{Lesson.Position}. {Lesson.Title}";
        public string Summary => string.IsNullOrWhiteSpace(Lesson.Summary) ? (Lesson.Outline.Length > 80 ? Lesson.Outline[..80] + "…" : Lesson.Outline).Replace('\n', ' ').Replace('\r', ' ') : Lesson.Summary;
    }
}








