using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TeachingApp.Application.DTOs;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class MaterialsView : UserControl
{
    private readonly DataGrid grid = new() { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Extended };
    private readonly TextBlock message = new() { Margin = new Thickness(0, 6, 0, 6), TextWrapping = TextWrapping.Wrap };
    private readonly TextBox filter = new() { MinWidth = 200, Margin = new Thickness(8, 0, 0, 0) };
    private IReadOnlyList<MaterialOverview> rows = [];
    private Func<Task>? reload;
    public Task RefreshAsync() => reload?.Invoke() ?? Task.CompletedTask;
    private IReadOnlyDictionary<Guid, PublicationItem> publicationRows = new Dictionary<Guid, PublicationItem>();
    public MaterialsView(LessonDto lesson, string? coursePath, CourseDirectoryService directories, MaterialOverviewService overview, MaterialManagementService management, TeachingApp.Application.Services.LessonService lessonService, PublicationService publication, NotebookExportService exports, Func<bool> editorIsSaved, Func<Task> import)
    {

        var panel = new DockPanel { Margin = new Thickness(4) }; Content = panel;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var barScroll = new ScrollViewer { Content = bar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        DockPanel.SetDock(barScroll, Dock.Top); panel.Children.Add(barScroll);
        Button Button(string glyph, string tip, string color) { var button = new Button { Style = (Style)FindResource("ActionBarButton"), Background = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(color)!, Content = new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 17 }, ToolTip = tip }; System.Windows.Automation.AutomationProperties.SetName(button, tip); bar.Children.Add(button); return button; }
        var refresh = Button("\uE72C", "Zkontrolovat dostupnost, hash a revize", "#0878C9");
        var add = Button("\uE896", "Importovat materiály ze složky lekce", "#0878C9");
        var manual = Button("\uE710", "Přidat soubor", "#0878C9");
        var edit = Button("\uE70F", "Upravit materiál či přemapovat soubor", "#19863A");
        var notebook = Button("\uE8A5", "Zobrazit a upravit metadata buněk", "#19863A");
        var remove = Button("\uE74D", "Odebrat z evidence, soubor zůstane zachován", "#D92E43");
        var open = Button("\uE8A7", "Otevřít ve výchozí aplikaci", "#126E7C");
        var folder = Button("\uE8B7", "Otevřít složku lekce", "#126E7C");
        var code = Button("\uE943", "Otevřít složku lekce ve VS Code; vybraný notebook se otevře také", "#126E7C");
        var examples = Button("\uE8F1", "Otevřít složku příkladů lekce", "#126E7C");
        var package = Button("\uE8B8", "Zobrazit obsah ZIP", "#126E7C");
        var approve = Button("\uE73E", "Označit vybrané jako připravené ke zveřejnění", "#19863A");
        var revoke = Button("\uE711", "Vybrané nezveřejňovat", "#D92E43");
        var present = Button("\uE8A7", "Otevřít prezentaci samostatně v prohlížeči", "#126E7C");
        var bundle = Button("\uE896", "Zkontrolovat a připravit studentský balíček", "#0878C9");
        var exportAll = Button("\uE898", "Exportovat vybrané profily notebooku", "#0878C9");
        bar.Children.Add(filter);
        DockPanel.SetDock(message, Dock.Bottom); panel.Children.Add(message);
        var typeIcon = new FrameworkElementFactory(typeof(TextBlock));
        typeIcon.SetValue(TextBlock.FontFamilyProperty, new System.Windows.Media.FontFamily("Segoe MDL2 Assets"));
        typeIcon.SetValue(TextBlock.FontSizeProperty, 16d);
        typeIcon.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        typeIcon.SetBinding(TextBlock.TextProperty, new Binding("TypeIcon"));
        typeIcon.SetBinding(TextBlock.ForegroundProperty, new Binding("TypeColor"));
        typeIcon.SetBinding(TextBlock.ToolTipProperty, new Binding("TypeLabel"));
        typeIcon.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty, new Binding("TypeLabel"));
        grid.Columns.Add(new DataGridTemplateColumn { Header = "Typ", CellTemplate = new DataTemplate { VisualTree = typeIcon }, Width = 48 });
        AddColumn("Název", "Material.Title"); AddColumn("Cesta", "Material.RelativePath", true);
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Řešení", Binding = new Binding("Item.IsSolution"), IsReadOnly = true });
        AddColumn("Velikost (B)", "Size"); AddColumn("Dostupnost", "Availability"); AddColumn("Export", "ExportStatus"); AddColumn("Revize", "Revisions");
        grid.Columns.Add(new DataGridTextColumn { Header = "Zveřejnění", Binding = new Binding("PublicationStatus"), IsReadOnly = true, Width = 180 });
        var groupHeader = new FrameworkElementFactory(typeof(TextBlock)); groupHeader.SetBinding(TextBlock.TextProperty, new Binding("Name")); groupHeader.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); groupHeader.SetValue(TextBlock.MarginProperty, new Thickness(4, 8, 0, 3));
        grid.GroupStyle.Add(new GroupStyle { HeaderTemplate = new DataTemplate { VisualTree = groupHeader } });
        panel.Children.Add(grid);
        void AddColumn(string header, string path, bool star = false) => grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding("Item." + path), Width = star ? new DataGridLength(1, DataGridLengthUnitType.Star) : DataGridLength.Auto });
        MaterialOverview? Selected() => (grid.SelectedItem as MaterialRow)?.Item;
        void ApplyFilter()
        {
            var term = filter.Text.Trim();
            var matching = rows.Where(r => string.IsNullOrEmpty(term) || r.Material.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) || r.Material.Kind.Contains(term, StringComparison.OrdinalIgnoreCase) || (r.Material.RelativePath?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false)).ToArray();
            var display = new List<MaterialRow>();
            void Add(string group, Func<MaterialOverview, bool> predicate) => display.AddRange(matching.Where(predicate).Select(r => new MaterialRow(group, r, publicationRows.TryGetValue(r.Material.Id, out var state) ? state.Status : "Nezveřejňovat")));
            Add("1  Prezentace", r => r.Material.Kind is "notebook" or "slides_html");
            Add("2  Pro studenty (příklady bez řešení)", r => r.Material.Kind is "slides_pdf" or "handout_pdf" || r.Material.Kind == "example" && !r.IsSolution);
            Add("3  Příklady", r => r.Material.Kind == "example");
            Add("4  Ostatní materiály", r => r.Material.Kind is not ("notebook" or "slides_html" or "slides_pdf" or "handout_pdf" or "example"));
            var view = new ListCollectionView(display); view.GroupDescriptions.Add(new PropertyGroupDescription("Group")); grid.ItemsSource = view;
        }
        async Task Load(bool check) { try { message.Text = "Načítání…"; rows = await overview.GetAsync(lesson.Id, coursePath, check); publicationRows = coursePath == null ? new Dictionary<Guid, PublicationItem>() : (await publication.InspectAsync(lesson.Id, coursePath)).ToDictionary(x => x.Material.Id); ApplyFilter(); message.Text = $"Materiálů: {rows.Count}."; } catch (Exception ex) { message.Text = ex.Message; } }
        reload = () => Load(true);
        filter.TextChanged += (_, _) => ApplyFilter();
        Loaded += async (_, _) => await Load(false);
        refresh.Click += async (_, _) => await Load(true);
        async Task Approve(bool value)
        {
            try
            {
                if (coursePath == null) throw new InvalidOperationException("Nejprve namapujte složku předmětu.");
                var ids = grid.SelectedItems.Cast<MaterialRow>().Select(r => r.Item.Material.Id).Distinct().ToArray();
                if (ids.Length == 0) throw new InvalidOperationException("Vyberte materiály v tabulce.");
                await publication.SetApprovalAsync(lesson.Id, coursePath, ids, value); await Load(false);
                message.Text = value ? "Vybrané materiály jsou připravené ke zveřejnění." : "Vybrané materiály se nebudou zveřejňovat.";
            }
            catch (Exception ex) { message.Text = ex.Message; }
        }
        approve.Click += async (_, _) => await Approve(true);
        revoke.Click += async (_, _) => await Approve(false);
        present.Click += (_, _) => { try { if (coursePath == null) throw new InvalidOperationException("Nejprve namapujte složku předmětu."); var material = rows.Select(r => r.Material).FirstOrDefault(m => m.Kind == "slides_html" && m.RelativePath != null) ?? throw new InvalidOperationException("Lekce nemá HTML prezentaci. Nejprve ji exportujte."); var path = directories.ResolveCourseFile(coursePath, material.RelativePath!); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { message.Text = ex.Message; } };
        bundle.Click += (_, _) => { if (coursePath == null) { message.Text = "Nejprve namapujte složku předmětu."; return; } new StudentPackageDialog(publication, lesson.Id, coursePath) { Owner = Window.GetWindow(this) }.Show(); };
        exportAll.Click += (_, _) => { if (!editorIsSaved()) { message.Text = "Před exportem uložte změny notebooku na kartě Prezentace."; return; } var source = rows.Select(r => r.Material).FirstOrDefault(m => m.Kind == "notebook" && m.IsMain) ?? rows.Select(r => r.Material).FirstOrDefault(m => m.Kind == "notebook"); if (coursePath == null || source == null) { message.Text = "Lekce nemá dostupný zdrojový notebook."; return; } var dialog = new NotebookExportDialog(exports, source, coursePath) { Owner = Window.GetWindow(this) }; dialog.Completed += async (_, _) => await Load(true); dialog.Show(); };
        add.Click += async (_, _) => { try { await import(); await Load(false); Changed?.Invoke(this, EventArgs.Empty); } catch (Exception ex) { message.Text = ex.Message; } };
        manual.Click += async (_, _) => await EditAsync(null);
        edit.Click += async (_, _) => { if (Selected() is MaterialOverview item) await EditAsync(item); else message.Text = "Vyberte materiál."; };
        notebook.Click += async (_, _) => { try { if (!editorIsSaved()) throw new InvalidOperationException("Nejprve uložte změny notebooku na kartě Prezentace."); if (coursePath == null || Selected() is not MaterialOverview item || item.Material.Kind != "notebook" || item.Material.RelativePath == null) throw new InvalidOperationException("Vyberte notebook s přiřazeným souborem."); var path = directories.ResolveCourseFile(coursePath, item.Material.RelativePath); new NotebookDialog(path, () => directories.CreateVsCodeFileStartInfo(coursePath, lesson.RelativePath, item.Material.RelativePath)) { Owner = Window.GetWindow(this) }.ShowDialog(); await Load(true); } catch (Exception ex) { message.Text = ex.Message; } };
        remove.Click += async (_, _) =>
        {
            if (Selected() is not MaterialOverview item) { message.Text = "Vyberte materiál."; return; }
            if (MessageBox.Show(Window.GetWindow(this), "Odebrat materiál z evidence? Soubor a historie zůstanou zachovány.", "Odebrání materiálu", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { await management.RemoveAsync(lesson.EditionId, item.Material.Id); await Load(false); Changed?.Invoke(this, EventArgs.Empty); }
            catch (Exception ex) { message.Text = ex.Message; }
        };
        async Task EditAsync(MaterialOverview? item)
        {
            try
            {
                if (coursePath == null) throw new InvalidOperationException("Nejprve namapujte složku verze předmětu.");
                var allLessons = await lessonService.GetByEditionAsync(lesson.EditionId);
                var isSolution = item != null && await management.IsSolutionAsync(item.Material.Id);
                var dialog = new MaterialEditDialog(lesson.EditionId, lesson, allLessons, coursePath, directories, management, item, isSolution) { Owner = Window.GetWindow(this) };
                if (dialog.ShowDialog() == true) { await Load(true); Changed?.Invoke(this, EventArgs.Empty); }
            }
            catch (Exception ex) { message.Text = ex.Message; }
        }
        open.Click += (_, _) =>
        {
            try
            {
                if (Selected() is not MaterialOverview item || item.Material.RelativePath == null) throw new InvalidOperationException("Vyberte materiál s přiřazeným souborem.");
                if (coursePath == null) throw new InvalidOperationException("Verze předmětu nemá přiřazenou složku.");
                var path = directories.ResolveCourseFile(coursePath, item.Material.RelativePath);
                if (item.Material.Kind == "notebook")
                {
                    if (!editorIsSaved()) throw new InvalidOperationException("Nejprve uložte změny notebooku na kartě Prezentace.");
                    new NotebookDialog(path, () => directories.CreateVsCodeFileStartInfo(coursePath, lesson.RelativePath, item.Material.RelativePath)) { Owner = Window.GetWindow(this) }.ShowDialog();
                }
                else if (path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    var edge = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
                    if (!File.Exists(edge)) throw new FileNotFoundException("Pro bezpečný náhled PDF nebyl nalezen Microsoft Edge.");
                    var start = new ProcessStartInfo(edge) { UseShellExecute = false }; start.ArgumentList.Add(new Uri(path).AbsoluteUri); Process.Start(start);
                }
                else Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { message.Text = "Soubor nelze otevřít: " + ex.Message; }
        };
        folder.Click += (_, _) => Launch(false);
        code.Click += (_, _) => Launch(true);
        examples.Click += (_, _) => OpenExamples();
        package.Click += async (_, _) =>
        {
            try
            {
                if (coursePath == null || Selected() is not MaterialOverview item || item.Material.RelativePath == null || !item.Material.RelativePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Vyberte evidovaný ZIP balíček.");
                var path = directories.ResolveCourseFile(coursePath, item.Material.RelativePath);
                var entries = await Task.Run(() =>
                {
                    using var archive = System.IO.Compression.ZipFile.OpenRead(path);
                    var names = archive.Entries.Take(1000).Select(e => e.FullName).ToList();
                    if (archive.Entries.Count > 1000) names.Add("… další položky nejsou v náhledu zobrazeny");
                    return names.ToArray();
                });
                var dialog = new Window { Title = "Obsah balíčku – zkontrolujte také případná řešení", Owner = Window.GetWindow(this), Width = 650, Height = 500, WindowStartupLocation = WindowStartupLocation.CenterOwner };
                dialog.Content = new ListBox { ItemsSource = entries, Margin = new Thickness(12) }; dialog.ShowDialog();
            }
            catch (Exception ex) { message.Text = "Balíček nelze načíst: " + ex.Message; }
        };
        void OpenExamples()
        {
            try
            {
                if (coursePath == null) throw new InvalidOperationException("Verze předmětu nemá přiřazenou složku.");
                var baseRelative = string.IsNullOrEmpty(lesson.RelativePath) ? coursePath : Path.Combine(coursePath, lesson.RelativePath);
                var baseDirectory = directories.Resolve(baseRelative);
                var examplesDirectory = Directory.EnumerateDirectories(baseDirectory).FirstOrDefault(p => string.Equals(Path.GetFileName(p), "priklady", StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileName(p), "příklady", StringComparison.OrdinalIgnoreCase));
                if (examplesDirectory == null) throw new DirectoryNotFoundException("Ve složce lekce nebyla nalezena složka priklady.");
                var relative = Path.Combine(baseRelative, Path.GetFileName(examplesDirectory));
                Process.Start(directories.CreateExplorerStartInfo(relative));
            }
            catch (Exception ex) { message.Text = "Složku příkladů nelze otevřít: " + ex.Message; }
        }
        void Launch(bool editor)
        {
            try
            {
                if (coursePath == null) throw new InvalidOperationException("Verze předmětu nemá přiřazenou složku.");
                directories.ResolveLessonDirectory(coursePath, lesson.RelativePath);
                var relative = string.IsNullOrEmpty(lesson.RelativePath) ? coursePath : Path.Combine(coursePath, lesson.RelativePath);
                if (editor && Selected() is MaterialOverview selected && selected.Material.Kind == "notebook" && selected.Material.RelativePath != null)
                    Process.Start(directories.CreateVsCodeFileStartInfo(coursePath, lesson.RelativePath, selected.Material.RelativePath));
                else Process.Start(editor ? directories.CreateVsCodeStartInfo(relative) : directories.CreateExplorerStartInfo(relative));
            }
            catch (Exception ex) { message.Text = "Složku nelze otevřít: " + ex.Message; }
        }
    }
    public event EventHandler? Changed;
    private sealed record MaterialRow(string Group, MaterialOverview Item, string PublicationStatus)
    {
        public string TypeIcon => Item.Material.Kind switch { "notebook" => "\uE8A5", "slides_html" => "\uE756", "slides_pdf" => "\uE8A5", "handout_pdf" => "\uE8A5", "example" => "\uE943", _ => "\uE8A5" };
        public string TypeColor => Item.Material.Kind switch { "notebook" => "#E07822", "slides_html" => "#0878C9", "slides_pdf" or "handout_pdf" => "#D92E43", "example" => "#19863A", _ => "#687786" };
        public string TypeLabel => Item.Material.Kind switch { "notebook" => "Notebook", "slides_html" => "HTML prezentace", "slides_pdf" => "PDF prezentace", "handout_pdf" => "PDF studijní materiál", "example" => "Příklad", _ => "Ostatní materiál" };
    }
}














