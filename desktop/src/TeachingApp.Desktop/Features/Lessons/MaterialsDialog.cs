using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TeachingApp.Application.DTOs;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class MaterialsDialog : Window
{
    private readonly DataGrid grid = new() { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single };
    private readonly TextBlock message = new() { Margin = new Thickness(0, 6, 0, 6), TextWrapping = TextWrapping.Wrap };
    private readonly TextBox filter = new() { MinWidth = 200, Margin = new Thickness(8, 0, 0, 0) };
    private IReadOnlyList<MaterialOverview> rows = [];
    public MaterialsDialog(LessonDto lesson, string? coursePath, CourseDirectoryService directories, MaterialOverviewService overview, MaterialManagementService management, TeachingApp.Application.Services.LessonService lessonService, Func<Task> import)
    {
        Title = "Materiály – " + lesson.Title; Width = 1100; Height = 650; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(14) }; Content = panel;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var barScroll = new ScrollViewer { Content = bar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        DockPanel.SetDock(barScroll, Dock.Top); panel.Children.Add(barScroll);
        Button Button(string label, string tip) { var button = new Button { Content = label, ToolTip = tip, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 0) }; bar.Children.Add(button); return button; }
        var refresh = Button("Obnovit", "Zkontrolovat dostupnost, hash a revize");
        var add = Button("Importovat", "Vybrat materiály ze složky lekce");
        var manual = Button("Přidat", "Ručně vybrat soubor");
        var edit = Button("Upravit", "Upravit materiál či přemapovat soubor");
        var remove = Button("Odebrat", "Odebrat z evidence, soubor zůstane zachován");
        var open = Button("Otevřít soubor", "Otevřít ve výchozí aplikaci");
        var folder = Button("Složka lekce", "Otevřít složku v Průzkumníku");
        var code = Button("VS Code", "Otevřít složku lekce ve VS Code; vybraný notebook se otevře také");
        var examples = Button("Příklady", "Otevřít složku příkladů lekce");
        var package = Button("Obsah ZIP", "Zobrazit soubory v balíčku bez rozbalení a spuštění");
        bar.Children.Add(filter);
        DockPanel.SetDock(message, Dock.Bottom); panel.Children.Add(message);
        AddColumn("Typ", "Material.Kind"); AddColumn("Název", "Material.Title"); AddColumn("Cesta", "Material.RelativePath", true);
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Řešení", Binding = new Binding("IsSolution"), IsReadOnly = true });
        AddColumn("Velikost (B)", "Size"); AddColumn("Dostupnost", "Availability"); AddColumn("Export", "ExportStatus"); AddColumn("Revize", "Revisions");
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Požadavek zveřejnění", Binding = new Binding("PublishRequested"), IsReadOnly = true });
        var groupHeader = new FrameworkElementFactory(typeof(TextBlock)); groupHeader.SetBinding(TextBlock.TextProperty, new Binding("Name")); groupHeader.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); groupHeader.SetValue(TextBlock.MarginProperty, new Thickness(4, 8, 0, 3));
        grid.GroupStyle.Add(new GroupStyle { HeaderTemplate = new DataTemplate { VisualTree = groupHeader } });
        panel.Children.Add(grid);
        void AddColumn(string header, string path, bool star = false) => grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(path), Width = star ? new DataGridLength(1, DataGridLengthUnitType.Star) : DataGridLength.Auto });
        void ApplyFilter() { var term = filter.Text.Trim(); var view = new ListCollectionView(rows.Where(r => string.IsNullOrEmpty(term) || r.Material.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) || r.Material.Kind.Contains(term, StringComparison.OrdinalIgnoreCase) || r.Group.Contains(term, StringComparison.CurrentCultureIgnoreCase) || (r.Material.RelativePath?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false)).ToList()); view.GroupDescriptions.Add(new PropertyGroupDescription("Group")); grid.ItemsSource = view; }
        async Task Load(bool check) { try { message.Text = "Načítání…"; rows = await overview.GetAsync(lesson.Id, coursePath, check); ApplyFilter(); message.Text = $"Materiálů: {rows.Count}."; } catch (Exception ex) { message.Text = ex.Message; } }
        filter.TextChanged += (_, _) => ApplyFilter();
        Loaded += async (_, _) => await Load(false);
        refresh.Click += async (_, _) => await Load(true);
        add.Click += async (_, _) => { try { await import(); await Load(false); } catch (Exception ex) { message.Text = ex.Message; } };
        manual.Click += async (_, _) => await EditAsync(null);
        edit.Click += async (_, _) => { if (grid.SelectedItem is MaterialOverview item) await EditAsync(item); else message.Text = "Vyberte materiál."; };
        remove.Click += async (_, _) =>
        {
            if (grid.SelectedItem is not MaterialOverview item) { message.Text = "Vyberte materiál."; return; }
            if (MessageBox.Show(this, "Odebrat materiál z evidence? Soubor a historie zůstanou zachovány.", "Odebrání materiálu", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { await management.RemoveAsync(lesson.EditionId, item.Material.Id); await Load(false); }
            catch (Exception ex) { message.Text = ex.Message; }
        };
        async Task EditAsync(MaterialOverview? item)
        {
            try
            {
                if (coursePath == null) throw new InvalidOperationException("Nejprve namapujte složku verze předmětu.");
                var allLessons = await lessonService.GetByEditionAsync(lesson.EditionId);
                var isSolution = item != null && await management.IsSolutionAsync(item.Material.Id);
                var dialog = new MaterialEditDialog(lesson.EditionId, lesson, allLessons, coursePath, directories, management, item, isSolution) { Owner = this };
                if (dialog.ShowDialog() == true) await Load(true);
            }
            catch (Exception ex) { message.Text = ex.Message; }
        }
        open.Click += (_, _) =>
        {
            try
            {
                if (grid.SelectedItem is not MaterialOverview item || item.Material.RelativePath == null) throw new InvalidOperationException("Vyberte materiál s přiřazeným souborem.");
                if (coursePath == null) throw new InvalidOperationException("Verze předmětu nemá přiřazenou složku.");
                var path = directories.ResolveCourseFile(coursePath, item.Material.RelativePath);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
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
                if (coursePath == null || grid.SelectedItem is not MaterialOverview item || item.Material.RelativePath == null || !item.Material.RelativePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Vyberte evidovaný ZIP balíček.");
                var path = directories.ResolveCourseFile(coursePath, item.Material.RelativePath);
                var entries = await Task.Run(() =>
                {
                    using var archive = System.IO.Compression.ZipFile.OpenRead(path);
                    var names = archive.Entries.Take(1000).Select(e => e.FullName).ToList();
                    if (archive.Entries.Count > 1000) names.Add("… další položky nejsou v náhledu zobrazeny");
                    return names.ToArray();
                });
                var dialog = new Window { Title = "Obsah balíčku – zkontrolujte také případná řešení", Owner = this, Width = 650, Height = 500, WindowStartupLocation = WindowStartupLocation.CenterOwner };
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
                if (editor && grid.SelectedItem is MaterialOverview selected && selected.Material.Kind == "notebook" && selected.Material.RelativePath != null)
                    Process.Start(directories.CreateVsCodeFileStartInfo(coursePath, lesson.RelativePath, selected.Material.RelativePath));
                else Process.Start(editor ? directories.CreateVsCodeStartInfo(relative) : directories.CreateExplorerStartInfo(relative));
            }
            catch (Exception ex) { message.Text = "Složku nelze otevřít: " + ex.Message; }
        }
    }
}






