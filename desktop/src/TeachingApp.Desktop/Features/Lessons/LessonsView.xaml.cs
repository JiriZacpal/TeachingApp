using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Application.Services;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Desktop.Features.Lessons;

public partial class LessonsView : UserControl
{
    private readonly LessonService lessons;
    private readonly IContentRepository content;
    private readonly CourseDirectoryService directories;
    private readonly CourseScanImportService scanner;
    private readonly MaterialOverviewService materialOverview;
    private readonly MaterialManagementService materialManagement;
    private readonly NotebookExportService exports;
    private readonly PublicationService publication;
    private readonly SettingsService settings;
    private Guid? editionId;
    private int request;
    private int detailRequest;
    private NotebookEditor? notebookEditor;
    private LessonRow? activeLesson;
    private MaterialDto? activeNotebook;
    private string? activeCoursePath;
    private bool changingSelection;
    private bool lessonListCollapsed;
    private void ToggleLessonList(object sender, RoutedEventArgs e)
    {
        lessonListCollapsed = !lessonListCollapsed;
        LessonListColumn.Width = new GridLength(lessonListCollapsed ? 60 : 260);
        LessonListTitle.Visibility = lessonListCollapsed ? Visibility.Collapsed : Visibility.Visible;
        LessonNameColumn.Binding = new System.Windows.Data.Binding(lessonListCollapsed ? "Lesson.Position" : "DisplayName");
        LessonMaterialsColumn.Visibility = lessonListCollapsed ? Visibility.Collapsed : Visibility.Visible;
        LessonReadinessColumn.Visibility = lessonListCollapsed ? Visibility.Collapsed : Visibility.Visible;
        var label = lessonListCollapsed ? "Rozbalit seznam lekcí" : "Sbalit seznam lekcí";
        LessonListToggle.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(LessonListToggle, label);
        LessonListToggleIcon.Text = lessonListCollapsed ? "\uE76C" : "\uE76B";
    }
    public LessonsView(LessonService lessons, IContentRepository content, CourseDirectoryService directories, CourseScanImportService scanner, MaterialOverviewService materialOverview, MaterialManagementService materialManagement, NotebookExportService exports, PublicationService publication, SettingsService settings) { this.settings = settings; this.publication = publication; this.exports = exports; this.lessons = lessons; this.content = content; this.directories = directories; this.scanner = scanner; this.materialOverview = materialOverview; this.materialManagement = materialManagement; InitializeComponent(); }
    private void OpenPresenter(object? sender, EventArgs e)
    {
        try
        {
            if (notebookEditor?.IsDirty == true) throw new InvalidOperationException("Před spuštěním uložte změny notebooku.");
            if (activeCoursePath == null || activeNotebook?.RelativePath == null) throw new InvalidOperationException("Lekce nemá přiřazený notebook.");
            var path = directories.ResolveCourseFile(activeCoursePath, activeNotebook.RelativePath);
            new PresenterWindow(path, settings) { Owner = Window.GetWindow(this) }.Show();
        }
        catch (Exception ex) { Message.Text = ex.Message; }
    }
    public bool CanLeave() => notebookEditor?.CanLeave() ?? true;
    public void DiscardEditor() { notebookEditor = null; NotebookContent.Content = null; }
    public async Task SelectEditionAsync(Guid? id) { editionId = id; await RefreshAsync(); }
    private async Task RefreshAsync(Guid? selected = null)
    {
        if (!CanLeave()) return;
        var token = ++request; var edition = editionId;
        ++detailRequest; DetailPanel.Visibility = Visibility.Collapsed; DetailEmpty.Text = "Načítání detailu…"; DetailEmpty.Visibility = Visibility.Visible; MaterialsContent.Content = null;
        changingSelection = true; GridLessons.ItemsSource = null; changingSelection = false;
        notebookEditor = null; activeLesson = null; NotebookContent.Content = null;
        Message.Text = edition == null ? "" : "Načítání lekcí…";
        if (edition == null) { DetailEmpty.Text = "Vyberte verzi předmětu."; Message.Text = "Vyberte verzi předmětu."; return; }
        try
        {
            var result = new List<LessonRow>();
            var coursePath = await directories.GetAsync(edition.Value);
            foreach (var lesson in await lessons.GetByEditionAsync(edition.Value))
            {
                var materials = await materialOverview.GetAsync(lesson.Id, coursePath, true);
                var readiness = materials.Count == 0 ? "Bez materiálů" : coursePath == null ? "Bez složky" : materials.All(x => x.Availability == "available" && !x.ExportStatus.StartsWith("zastaralý", StringComparison.Ordinal)) ? "Dostupné" : "Ke kontrole";
                result.Add(new(lesson, materials.Count, readiness));
                if (token != request) return;
            }
            if (token != request) return;
            changingSelection = true; GridLessons.ItemsSource = result; GridLessons.SelectedItem = result.FirstOrDefault(x => x.Lesson.Id == selected) ?? result.FirstOrDefault(); changingSelection = false;
            await LoadSelectedLessonAsync(); Message.Text = "";
        }
        catch (Exception ex) { if (token == request) { DetailEmpty.Text = "Lekce se nepodařilo načíst."; Message.Text = ex.Message; } }
    }
    private async void LessonSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, GridLessons) || changingSelection) return;
        await LoadSelectedLessonAsync();
    }
    private async Task LoadSelectedLessonAsync()
    {
        if (DetailPanel == null || changingSelection) return;
        if (activeLesson != null && GridLessons.SelectedItem is LessonRow next && next.Lesson.Id != activeLesson.Lesson.Id && !CanLeave())
        {
            changingSelection = true; GridLessons.SelectedItem = activeLesson; changingSelection = false; return;
        }
        var token = ++detailRequest;
        if (GridLessons.SelectedItem is not LessonRow row)
        {
            activeLesson = null; DetailPanel.Visibility = Visibility.Collapsed; DetailEmpty.Text = "Vyberte lekci."; DetailEmpty.Visibility = Visibility.Visible;
            return;
        }
        DetailPanel.Visibility = Visibility.Collapsed; DetailEmpty.Text = "Načítání detailu…"; DetailEmpty.Visibility = Visibility.Visible;
        try
        {
            var materials = await content.GetMaterialsAsync(row.Lesson.Id);
            var inherited = await directories.GetAsync(row.Lesson.EditionId);
            if (token != detailRequest) return;
            activeLesson = row; activeCoursePath = inherited;
            DetailTitle.Text = row.Lesson.Title;
            DetailSummary.Text = string.IsNullOrWhiteSpace(row.Lesson.Summary) ? "—" : row.Lesson.Summary;
            DetailOutline.Text = string.IsNullOrWhiteSpace(row.Lesson.Outline) ? "—" : row.Lesson.Outline;
            DetailDirectory.Text = row.Lesson.RelativePath != null ? row.Lesson.RelativePath + " (vlastní)" : inherited != null ? inherited + " (zděděná od předmětu)" : "Není přiřazena.";
            var coursePath = inherited;
            var materialsView = new MaterialsView(row.Lesson, coursePath, directories, materialOverview, materialManagement, lessons, publication, exports, () => notebookEditor?.IsDirty != true, () =>
            {
                if (coursePath == null) throw new InvalidOperationException("Nejprve namapujte složku verze předmětu.");
                var root = directories.ResolveLessonDirectory(coursePath, row.Lesson.RelativePath);
                new CourseScanDialog(root, row.Lesson.EditionId, scanner, row.Lesson) { Owner = Window.GetWindow(this) }.ShowDialog();
                return Task.CompletedTask;
            });
            materialsView.Changed += async (_, _) =>
            {
                try
                {
                    var updated = await content.GetMaterialsAsync(row.Lesson.Id);
                    if (activeLesson?.Lesson.Id != row.Lesson.Id) return;
                    if (notebookEditor?.IsDirty == true) { Message.Text = "Materiály se změnily. Po uložení nebo zahození změn znovu vyberte lekci pro aktualizaci prezentace."; return; }
                    var candidates = updated.Where(m => m.Kind == "notebook" && m.RelativePath != null).ToArray();
                    activeNotebook = candidates.FirstOrDefault(m => m.IsMain) ?? candidates.FirstOrDefault();
                    OpenSelectedNotebook();
                }
                catch (Exception ex) { Message.Text = "Prezentaci nelze obnovit: " + ex.Message; }
            };
            MaterialsContent.Content = materialsView;
            var notebooks = materials.Where(m => m.Kind == "notebook" && m.RelativePath != null).ToArray();
            activeNotebook = notebooks.FirstOrDefault(m => m.IsMain) ?? notebooks.FirstOrDefault();
            OpenSelectedNotebook();
            DetailEmpty.Visibility = Visibility.Collapsed; DetailPanel.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { if (token == detailRequest) { DetailEmpty.Text = "Detail se nepodařilo načíst: " + ex.Message; DetailEmpty.Visibility = Visibility.Visible; } }
    }
    private void OpenSelectedNotebook()
    {
        notebookEditor = null;
        if (activeNotebook == null) { NotebookContent.Content = new TextBlock { Text = "Lekce nemá přiřazený notebook. Přidejte jej na kartě Materiály.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8) }; return; }
        try
        {
            if (activeCoursePath == null || activeLesson == null || activeNotebook.RelativePath == null) throw new InvalidOperationException("Nejprve namapujte složku verze předmětu a cestu notebooku.");
            var course = activeCoursePath; var lesson = activeLesson.Lesson; var material = activeNotebook;
            var path = directories.ResolveCourseFile(course, material.RelativePath);
            notebookEditor = new NotebookEditor(path, () => directories.CreateVsCodeFileStartInfo(course, lesson.RelativePath, material.RelativePath), showPresenter: true);
            notebookEditor.PresenterRequested += OpenPresenter;
            notebookEditor.ExportRequested += (_, _) => { if (notebookEditor.IsDirty) { Message.Text = "Před exportem uložte změny notebooku."; return; } var dialog = new NotebookExportDialog(exports, material, course) { Owner = Window.GetWindow(this) }; dialog.Completed += async (_, _) => { if (activeLesson?.Lesson.Id == lesson.Id && MaterialsContent.Content is MaterialsView view) await view.RefreshAsync(); }; dialog.Show(); };
            notebookEditor.Saved += async (_, _) => { try { await materialOverview.GetAsync(lesson.Id, course, true); } catch (Exception ex) { Message.Text = "Stav materiálů se nepodařilo obnovit: " + ex.Message; } };
            NotebookContent.Content = notebookEditor;
        }
        catch (Exception ex) { NotebookContent.Content = new TextBlock { Text = "Notebook nelze otevřít: " + ex.Message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8) }; }
    }
    private async void ScanCourse(object sender, RoutedEventArgs e)
    {
        if (editionId is not { } edition) { Message.Text = "Vyberte verzi předmětu."; return; }
        try
        {
            var relative = await directories.GetAsync(edition);
            if (relative == null) { Message.Text = "Nejprve namapujte složku verze předmětu."; return; }
            var selected = (GridLessons.SelectedItem as LessonRow)?.Lesson.Id;
            var root = directories.Resolve(relative);
            var dialog = new CourseScanDialog(root, edition, scanner, null) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog(); await RefreshAsync(selected);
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




















