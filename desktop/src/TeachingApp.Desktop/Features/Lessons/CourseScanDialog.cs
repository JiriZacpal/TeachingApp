using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Application.DTOs;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class CourseScanDialog : Window
{
    private readonly CancellationTokenSource cancellation = new();
    private readonly TextBlock status = new() { Text = "Prohledávám složku…", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
    private readonly DataGrid grid = new() { AutoGenerateColumns = false, CanUserAddRows = false };
    private readonly Button import = new() { Content = "Importovat vybrané", Padding = new Thickness(12, 6, 12, 6), IsEnabled = false, Margin = new Thickness(0, 8, 8, 0) };
    private readonly List<Row> rows = [];
    public CourseScanDialog(string root, Guid editionId, CourseScanImportService service, LessonDto? lesson)
    {
        Title = lesson == null ? "Import lekcí a materiálů kurzu" : "Import materiálů: " + lesson.Title; Width = 1100; Height = 650; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(16) }; Content = panel;
        DockPanel.SetDock(status, Dock.Top); panel.Children.Add(status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var remap = new Button { Content = "Přemapovat chybějící", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 8, 8, 0) };
        var close = new Button { Content = "Zavřít / zrušit sken", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 8, 0, 0) };
        close.Click += (_, _) => Close(); buttons.Children.Add(import); buttons.Children.Add(remap); buttons.Children.Add(close); DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Import", Binding = new Binding("Selected") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Stav", Binding = new Binding("State"), IsReadOnly = true });
        grid.Columns.Add(new DataGridTextColumn { Header = "Soubor", Binding = new Binding("Path"), IsReadOnly = true, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Název materiálu", Binding = new Binding("Title") });
        grid.Columns.Add(new DataGridComboBoxColumn { Header = "Typ", ItemsSource = new[] { "notebook", "slides_html", "slides_pdf", "handout_pdf", "example", "assignment", "other" }, SelectedItemBinding = new Binding("Kind") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Cílová lekce", Binding = new Binding("Lesson"), IsReadOnly = lesson != null });
        grid.Columns.Add(new DataGridTextColumn { Header = "Pořadí importu", Binding = new Binding("Position") });
        
        panel.Children.Add(grid);
        Closed += (_, _) => cancellation.Cancel();
        remap.Click += async (_, _) =>
        {
            var selected = grid.SelectedItems.Cast<Row>().ToArray();
            var old = selected.FirstOrDefault(r => r.State == "Chybějící");
            var target = selected.FirstOrDefault(r => r.State.StartsWith("Nový", StringComparison.Ordinal));
            if (selected.Length != 2 || old?.MaterialId == null || target == null) { status.Text = "Označte v tabulce jeden chybějící a jeden nový soubor (Ctrl+kliknutí)."; return; }
            try { await service.RemapAsync(editionId, old.MaterialId.Value, target.Path, cancellation.Token); MessageBox.Show(this, "Cesta byla změněna. Znovu otevřete sken pro aktualizaci přehledu."); DialogResult = true; }
            catch (Exception ex) { status.Text = "Přemapování se nezdařilo: " + ex.Message; }
        };
        import.Click += async (_, _) =>
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true);
            try
            {
                import.IsEnabled = false;
                var selected = rows.Where(r => r.Selected && r.State.StartsWith("Nový", StringComparison.Ordinal)).ToArray();
                if (selected.Length == 0) { status.Text = "Vyberte nové položky k importu."; import.IsEnabled = true; return; }
                if (MessageBox.Show(this, $"Importovat {selected.Length} vybraných materiálů?", "Potvrzení importu", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { import.IsEnabled = true; return; }
                await service.ImportAsync(editionId, selected.Select(r => new ScanImportItem(r.Path, r.Hash, r.Kind, r.Title, lesson?.Id, lesson == null ? r.Lesson : null, r.Position)).ToArray(), cancellation.Token);
                DialogResult = true;
            }
            catch (Exception ex) { status.Text = "Import se nezdařil: " + ex.Message; import.IsEnabled = true; }
        };
        Loaded += async (_, _) =>
        {
            try
            {
                var scan = await Task.Run(() => new CourseScanner().ScanAsync(root, cancellation.Token));
                var inventory = await service.InventoryAsync(editionId, cancellation.Token);
                if (cancellation.IsCancellationRequested) return;
                var existing = inventory.Materials.Where(m => m.Material.RelativePath != null).GroupBy(m => m.Material.RelativePath!.Replace('\\', '/'), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var position = 0;
                var prefix = string.IsNullOrWhiteSpace(lesson?.RelativePath) ? "" : lesson.RelativePath.Replace('\\', '/').TrimEnd('/') + "/";
                foreach (var file in scan.Materials)
                {
                    var coursePath = prefix + file.RelativePath;
                    found.Add(coursePath);
                    if (existing.TryGetValue(coursePath, out var old))
                        rows.Add(new(false, old.Hash != null && old.Hash != file.Sha256 ? "Změněný" : "Evidovaný", coursePath, old.Material.Title, old.Material.Kind, inventory.Lessons.First(l => l.Id == old.Material.LessonId).Title, ++position, file.Sha256));
                    else
                        rows.Add(new(!file.NeedsReview && (lesson != null || file.SuggestedLesson != null), file.NeedsReview ? "Nový – ke kontrole" : "Nový", coursePath, Path.GetFileNameWithoutExtension(file.RelativePath), file.Kind, lesson?.Title ?? file.SuggestedLesson ?? "", ++position, file.Sha256));
                }
                foreach (var old in existing.Where(x => (lesson == null || x.Value.Material.LessonId == lesson.Id) && x.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !found.Contains(x.Key)))
                    rows.Add(new(false, scan.Errors.Count == 0 ? "Chybějící" : "Nelze ověřit", old.Key, old.Value.Material.Title, old.Value.Material.Kind, inventory.Lessons.First(l => l.Id == old.Value.Material.LessonId).Title, ++position, old.Value.Hash ?? "", old.Value.Material.Id));
                grid.ItemsSource = rows;
                status.Text = $"Nalezeno souborů: {scan.Materials.Count}. Vyberte materiály a zkontrolujte cílové lekce. Nejednoznačné položky jsou předem nezaškrtnuté." + (scan.Errors.Count == 0 ? "" : "\nChyby přístupu:\n" + string.Join("\n", scan.Errors));
                import.IsEnabled = true;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { status.Text = "Sken se nezdařil: " + ex.Message; }
        };
    }
    private sealed class Row(bool selected, string state, string path, string title, string kind, string lesson, int position, string hash, Guid? materialId = null)
    {
        public bool Selected { get; set; } = selected;
        public string State { get; } = state;
        public string Path { get; } = path;
        public string Title { get; set; } = title;
        public string Kind { get; set; } = kind;
        public string Lesson { get; set; } = lesson;
        public int Position { get; set; } = position;
        public string Hash { get; } = hash;
        public Guid? MaterialId { get; } = materialId;
    }
}




