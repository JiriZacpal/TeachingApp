using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Text.RegularExpressions;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class NotebookEditor : UserControl
{
    private readonly NotebookService service = new();
    private NotebookDocument document = null!;
    private readonly string path;
    private readonly Func<ProcessStartInfo> code;
    private readonly DataGrid grid = new() { AutoGenerateColumns = false, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Extended };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox filter = new() { Width = 160, ToolTip = "Filtrovat obsah, typ nebo tagy" };
    private List<CellRow> rows = [];
    private bool dirty;
    public NotebookEditor(string path, Func<ProcessStartInfo> code, bool showPresenter = false)
    {
        this.path = path; this.code = code;
        var panel = new DockPanel { Margin = new Thickness(12) }; Content = panel;
        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(bar, Dock.Top); panel.Children.Add(bar);
        Button Button(Panel parent, string glyph, string tooltip, string color) { var b = new Button { Style = (Style)FindResource("ActionBarButton"), Background = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(color)!, Content = new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 17 }, ToolTip = tooltip, Margin = new Thickness(0, 0, 8, 4) }; System.Windows.Automation.AutomationProperties.SetName(b, tooltip); parent.Children.Add(b); return b; }
        var save = Button(bar, "\uE74E", "Uložit změny notebooku", "#19863A"); var reload = Button(bar, "\uE72C", "Načíst nový obsah notebooku", "#0878C9"); var vscode = Button(bar, "\uE8A7", "Otevřít notebook ve VS Code", "#126E7C"); var check = Button(bar, "\uE73E", "Zkontrolovat strukturu slides", "#126E7C"); var export = Button(bar, "\uE896", "Exportovat notebook", "#0878C9");
        if (showPresenter) { var present = Button(bar, "\uE768", "Spustit živou prezentaci TeachingPresenter", "#126E7C"); present.Click += (_, _) => PresenterRequested?.Invoke(this, EventArgs.Empty); }
        bar.Children.Add(filter);
        var bulk = new WrapPanel { Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed }; DockPanel.SetDock(bulk, Dock.Top); panel.Children.Add(bulk);
        var bulkSlide = new ComboBox { ItemsSource = CellRow.Slides, SelectedIndex = 0, Width = 100, Margin = new Thickness(0, 0, 4, 4) }; bulk.Children.Add(bulkSlide);
        var applySlide = Button(bulk, "\uE8FB", "Nastavit typ slide označeným buňkám", "#0878C9"); var include = Button(bulk, "\uE8FA", "Zahrnout označené buňky studentům", "#19863A"); var exclude = Button(bulk, "\uE72E", "Označené buňky jen pro učitele", "#D92E43");
        grid.SelectionChanged += (_, _) => bulk.Visibility = grid.SelectedItems.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        DockPanel.SetDock(status, Dock.Bottom); panel.Children.Add(status); panel.Children.Add(grid);
        grid.Columns.Add(new DataGridTextColumn { Header = "#", Binding = new Binding(nameof(CellRow.Number)), IsReadOnly = true });
        var iconStyle = new Style(typeof(TextBlock)); iconStyle.Setters.Add(new Setter(TextBlock.FontFamilyProperty, new FontFamily("Segoe MDL2 Assets"))); iconStyle.Setters.Add(new Setter(TextBlock.FontSizeProperty, 17d)); iconStyle.Setters.Add(new Setter(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center)); iconStyle.Setters.Add(new Setter(TextBlock.ToolTipProperty, new Binding(nameof(CellRow.TypeLabel))));
        grid.Columns.Add(new DataGridTextColumn { Header = "Typ", Binding = new Binding(nameof(CellRow.TypeIcon)), ElementStyle = iconStyle, IsReadOnly = true, Width = 48 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Název", Binding = new Binding(nameof(CellRow.Preview)), IsReadOnly = true, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        var slideStyle = new Style(typeof(TextBlock)); slideStyle.Setters.Add(new Setter(TextBlock.BackgroundProperty, new Binding(nameof(CellRow.SlideColor)))); slideStyle.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(6, 3, 6, 3))); slideStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Stretch));
        var slideDisplay = new FrameworkElementFactory(typeof(TextBlock)); slideDisplay.SetBinding(TextBlock.TextProperty, new Binding(nameof(CellRow.Slide))); slideDisplay.SetValue(FrameworkElement.StyleProperty, slideStyle);
        var slideEdit = new FrameworkElementFactory(typeof(ComboBox)); slideEdit.SetValue(ItemsControl.ItemsSourceProperty, CellRow.Slides); slideEdit.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(CellRow.Slide)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        grid.Columns.Add(new DataGridTemplateColumn { Header = "Slide", CellTemplate = new DataTemplate { VisualTree = slideDisplay }, CellEditingTemplate = new DataTemplate { VisualTree = slideEdit }, Width = 100 });
        var studentIcon = new FrameworkElementFactory(typeof(Button)); studentIcon.SetValue(Control.FontFamilyProperty, new FontFamily("Segoe MDL2 Assets")); studentIcon.SetValue(Control.FontSizeProperty, 18d); studentIcon.SetValue(Control.PaddingProperty, new Thickness(8, 2, 8, 2)); studentIcon.SetBinding(ContentControl.ContentProperty, new Binding(nameof(CellRow.StudentIcon))); studentIcon.SetBinding(Control.ForegroundProperty, new Binding(nameof(CellRow.StudentColor))); studentIcon.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(CellRow.StudentLabel))); studentIcon.AddHandler(System.Windows.Controls.Button.ClickEvent, new RoutedEventHandler((sender, _) => { if (((Button)sender).DataContext is CellRow row) row.Student = !row.Student; }));
        grid.Columns.Add(new DataGridTemplateColumn { Header = "Studentům", CellTemplate = new DataTemplate { VisualTree = studentIcon }, IsReadOnly = true, Width = 88 });
        void Refresh() { var term = filter.Text.Trim(); grid.ItemsSource = rows.Where(r => (r.Type + " " + r.Preview + " " + r.Tags).Contains(term, StringComparison.CurrentCultureIgnoreCase)).ToList(); }
        filter.TextChanged += (_, _) => Refresh();
        grid.MouseDoubleClick += (_, e) => { if (e.OriginalSource is DependencyObject origin && FindAncestor<DataGridRow>(origin) is { Item: CellRow row }) { ShowDetail(row); Refresh(); } };
        void Load() { document = service.Load(path); rows = document.Cells.Select((c, i) => new CellRow((JsonObject)c!, i + 1)).ToList(); foreach (var row in rows) row.PropertyChanged += (_, _) => { dirty = true; status.Text = "Neuložené změny notebooku."; }; dirty = false; Refresh(); status.Text = $"Buněk: {rows.Count}."; }
        bool Discard() { grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true); return !dirty || MessageBox.Show(Window.GetWindow(this), "Zahodit neuložené změny?", "Notebook", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes; }
        var initialized = false;
        Loaded += (_, _) => { if (initialized) return; initialized = true; try { Load(); } catch (Exception ex) { status.Text = ex.Message; } };
        reload.Click += (_, _) => { if (!Discard()) return; try { Load(); } catch (Exception ex) { status.Text = ex.Message; } };
        CanLeave = Discard;
        save.Click += (_, _) => { try { grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true); if (!dirty) { status.Text = "Žádné změny k uložení."; return; } foreach (var row in rows) row.Apply(); service.Save(document); dirty = false; Saved?.Invoke(this, EventArgs.Empty); status.Text = "Uloženo. Předchozí verze je v souboru .bak; export je zastaralý."; } catch (NotebookConflictException ex) { if (MessageBox.Show(Window.GetWindow(this), ex.Message + "\nNačíst znovu a zahodit změny?", "Externí změna", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes) { try { Load(); } catch (Exception loadError) { status.Text = loadError.Message; } } } catch (Exception ex) { status.Text = "Uložení selhalo: " + ex.Message; } };
        export.Click += (_, _) => { if (ExportRequested == null) status.Text = "Export otevřete z karty Prezentace."; else ExportRequested.Invoke(this, EventArgs.Empty); };
        vscode.Click += (_, _) => { try { Process.Start(code()); } catch (Exception ex) { status.Text = ex.Message; } };
        applySlide.Click += (_, _) => { foreach (CellRow r in grid.SelectedItems.Cast<CellRow>().ToArray()) r.Slide = (string)bulkSlide.SelectedItem; grid.Items.Refresh(); };
        include.Click += (_, _) => { foreach (CellRow r in grid.SelectedItems.Cast<CellRow>().ToArray()) r.Student = true; grid.Items.Refresh(); };
        exclude.Click += (_, _) => { foreach (CellRow r in grid.SelectedItems.Cast<CellRow>().ToArray()) r.Student = false; grid.Items.Refresh(); };
        check.Click += (_, _) => { var first = rows.FirstOrDefault(r => r.Slide != "-" && r.Slide != "skip" && r.Slide != "notes"); status.Text = first == null ? "Notebook nemá žádný slide." : first.Slide != "slide" ? $"První viditelná buňka #{first.Number} nezačíná slide." : "Základní kontrola: první viditelná buňka začíná slide."; };
    }

    public bool IsDirty { get { grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true); return dirty; } }
    public Func<bool> CanLeave { get; private set; } = () => true;
    public event EventHandler? Saved;
    public event EventHandler? ExportRequested;
    public event EventHandler? PresenterRequested;

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    { while (element != null) { if (element is T found) return found; element = VisualTreeHelper.GetParent(element); } return null; }

    private void ShowDetail(CellRow row)
    {
        var window = new Window { Title = $"Buňka {row.Number} – {row.TypeLabel}", Owner = Window.GetWindow(this), Width = 850, Height = 650, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new DockPanel { Margin = new Thickness(12) }; window.Content = panel;
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); panel.Children.Add(header);
        header.Children.Add(new TextBlock { Text = $"Typ: {row.TypeLabel}   ID: {row.Id}", Margin = new Thickness(0, 0, 0, 8) });
        var slide = new ComboBox { ItemsSource = CellRow.Slides, SelectedItem = row.Slide, Width = 150, HorizontalAlignment = HorizontalAlignment.Left }; header.Children.Add(new TextBlock { Text = "Typ slide" }); header.Children.Add(slide);
        header.Children.Add(new TextBlock { Text = "Typ obsahu prezentace", Margin = new Thickness(0, 8, 0, 0) }); var presentationType = new ComboBox { ItemsSource = new[] { "", "title", "section", "theory", "example", "practice", "exercise", "solution", "summary", "assignment", "study", "pdf_only", "teacher_notes", "trace" }, IsEditable = true, IsEnabled = row.CanEditPresentationType, ToolTip = row.CanEditPresentationType ? null : "Původní metadata teacherapp nemají podobu objektu a nelze je bezpečně upravit.", Text = row.PresentationType, Width = 180, HorizontalAlignment = HorizontalAlignment.Left }; header.Children.Add(presentationType);
        header.Children.Add(new TextBlock { Text = "Tagy (oddělené čárkou)", Margin = new Thickness(0, 8, 0, 0) }); var tags = new TextBox { Text = row.Tags }; header.Children.Add(tags);
        var student = new CheckBox { Content = "Zahrnout studentům", IsChecked = row.Student, Margin = new Thickness(0, 8, 0, 8) }; header.Children.Add(student);
        var initialStudent = row.Student;
        var warning = new TextBlock { Foreground = Brushes.DarkRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) }; header.Children.Add(warning);
        void RefreshWarning() { var effectiveTags = tags.Text; if ((student.IsChecked == true) != initialStudent) { var list = effectiveTags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(t => t != "teacher-only").ToList(); if (student.IsChecked != true) list.Add("teacher-only"); effectiveTags = string.Join(", ", list); } var value = CellRow.WarningFor(effectiveTags, slide.SelectedItem as string ?? row.Slide); warning.Text = string.IsNullOrEmpty(value) ? "" : "Upozornění: " + value; warning.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible; }
        tags.TextChanged += (_, _) => RefreshWarning(); slide.SelectionChanged += (_, _) => RefreshWarning(); student.Checked += (_, _) => RefreshWarning(); student.Unchecked += (_, _) => RefreshWarning(); RefreshWarning();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        var accept = new Button { Content = "Potvrdit změny", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) }; var cancel = new Button { Content = "Zrušit", Padding = new Thickness(12, 5, 12, 5), IsCancel = true }; buttons.Children.Add(accept); buttons.Children.Add(cancel);
        var tabs = new TabControl(); panel.Children.Add(tabs);
        var body = new TextBox { Text = row.Source, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas") };
        tabs.Items.Add(new TabItem { Header = "Obsah buňky", Content = body });
        tabs.Items.Add(new TabItem { Header = "Metadata a výstupy", Content = new TextBox { Text = row.Details, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas") } });
        accept.Click += (_, _) => { if (body.Text.Replace("\r\n", "\n") != row.Source.Replace("\r\n", "\n")) row.Source = body.Text; row.Tags = tags.Text; if (slide.SelectedItem is string value) row.Slide = value; if (row.CanEditPresentationType) row.PresentationType = presentationType.Text; if ((student.IsChecked == true) != initialStudent) row.Student = student.IsChecked == true; window.DialogResult = true; };
        window.ShowDialog();
    }

    private sealed class CellRow : INotifyPropertyChanged
    {
        public static readonly string[] Slides = ["-", "slide", "subslide", "fragment", "skip", "notes"];
        private readonly JsonObject cell; private string tags; private string slide; private bool student; private string source; private string presentationType;
        private bool tagsChanged, slideChanged, studentChanged, sourceChanged, presentationTypeChanged;
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Changed(string name) { PropertyChanged?.Invoke(this, new(name)); PropertyChanged?.Invoke(this, new(nameof(Warning))); }
        public CellRow(JsonObject cell, int number) { this.cell = cell; Number = number; Type = cell["cell_type"]!.GetValue<string>(); source = cell["source"] is JsonArray a ? string.Concat(a.Select(n => n!.GetValue<string>())) : cell["source"]!.GetValue<string>(); var meta = (JsonObject)cell["metadata"]!; tags = meta["tags"] is JsonArray t ? string.Join(", ", t.Select(x => x?.ToString())) : ""; slide = meta["slideshow"] is JsonObject s ? s["slide_type"]?.ToString() ?? "-" : "-"; presentationType = meta["teacherapp"] is JsonObject teacher ? teacher["type"]?.ToString() ?? "" : ""; student = !TagList.Contains("teacher-only"); }
        public int Number { get; } public string Type { get; }
        public string Id => cell["id"]?.ToString() ?? "—";
        public bool CanEditPresentationType => cell["metadata"]?["teacherapp"] is null or JsonObject;
        public string Details => string.Join("\n\n", new[] { "Metadata:\n" + cell["metadata"]?.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), "Výstupy:\n" + (cell["outputs"]?.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }) ?? "—"), "Přílohy:\n" + (cell["attachments"]?.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }) ?? "—") });
        public string TypeLabel => Type switch { "markdown" => "Markdown", "code" => "Kód", _ => "Raw" };
        public string TypeIcon => Type switch { "markdown" => "\uE8A5", "code" => "\uE943", _ => "\uE7C3" };
        public string Source { get => source; set { if (source == value) return; source = value; sourceChanged = true; Changed(nameof(Source)); Changed(nameof(Preview)); } }
        public string Preview { get { var heading = Regex.Match(source, @"(?m)^\s{0,3}#{1,6}\s+(.+?)\s*#*\s*$"); var text = heading.Success ? heading.Groups[1].Value : Regex.Replace(source.Trim(), @"\s+", " "); return text.Length > 100 ? text[..100] + "…" : text; } }
        public string PresentationType { get => presentationType; set { if (presentationType == value) return; presentationType = value; presentationTypeChanged = true; Changed(nameof(PresentationType)); Changed(nameof(SlideColor)); } }
        public string SlideColor => presentationType switch { "section" => "#D7E4EF", "example" => "#EDF4F9", "practice" => "#F4EDF9", "exercise" => "#FFF5E3", "solution" => "#EDF7EF", "assignment" => "#E7EFF6", "summary" => "#E5ECF0", "trace" => "#DCECF5", _ => slide switch { "skip" => "#ECECEC", "notes" => "#FFF5E3", "fragment" => "#F4EDF9", "subslide" => "#E7EFF6", "slide" => "#DCECF5", _ => "#FFFFFF" } };
        public string StudentIcon => student ? "\uE716" : "\uE7BE";
        public string StudentColor => student ? "#C99700" : "#0878C9";
        public string StudentLabel => student ? "I pro studenty" : "Pouze pro vyučujícího";
        private string[] TagList => tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        public string Tags { get => tags; set { if (tags == value) return; tags = value; tagsChanged = true; student = !TagList.Contains("teacher-only"); Changed(nameof(Tags)); Changed(nameof(Student)); Changed(nameof(StudentIcon)); Changed(nameof(StudentColor)); Changed(nameof(StudentLabel)); } }
        public string Slide { get => slide; set { if (slide == value) return; slide = value; slideChanged = true; Changed(nameof(Slide)); Changed(nameof(SlideColor)); } }
        public bool Student { get => student; set { if (student == value) return; student = value; studentChanged = true; var list = TagList.Where(t => t != "teacher-only").ToList(); if (!student) list.Add("teacher-only"); tags = string.Join(", ", list); Changed(nameof(Tags)); Changed(nameof(Student)); Changed(nameof(StudentIcon)); Changed(nameof(StudentColor)); Changed(nameof(StudentLabel)); } }
        public string Warning => WarningFor(tags, slide);
        public static string WarningFor(string tags, string slide) { var list = tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); return list.Contains("teacher-only") && list.Contains("student-only") ? "Konflikt teacher/student-only" : list.Distinct(StringComparer.Ordinal).Count() != list.Length ? "Duplicitní tagy" : !Slides.Contains(slide) ? "Neznámý typ slide" : ""; }
        public void Apply() { if (sourceChanged) { if (cell["source"] is JsonArray) cell["source"] = new JsonArray(Regex.Matches(source, @"[^\n]*\n|[^\n]+$").Select(m => (JsonNode?)JsonValue.Create(m.Value)).ToArray()); else cell["source"] = source; } var meta = (JsonObject)cell["metadata"]!; if (tagsChanged || studentChanged) { var list = TagList.ToList(); if (studentChanged) { list.RemoveAll(t => t == "teacher-only"); if (!student) list.Add("teacher-only"); } meta["tags"] = new JsonArray(list.Select(t => (JsonNode?)JsonValue.Create(t)).ToArray()); } if (slideChanged) { if (meta["slideshow"] is not JsonObject) meta["slideshow"] = new JsonObject(); ((JsonObject)meta["slideshow"]!)["slide_type"] = slide; } if (presentationTypeChanged) { if (meta["teacherapp"] is not JsonObject) meta["teacherapp"] = new JsonObject(); if (string.IsNullOrWhiteSpace(presentationType)) ((JsonObject)meta["teacherapp"]!).Remove("type"); else ((JsonObject)meta["teacherapp"]!)["type"] = presentationType; } }
    }
}


public sealed class NotebookDialog : Window
{
    public NotebookDialog(string path, Func<ProcessStartInfo> code)
    {
        Title = "Metadata notebooku – " + System.IO.Path.GetFileName(path);
        Width = 1150; Height = 680; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var editor = new NotebookEditor(path, code); Content = editor;
        Closing += (_, e) => { if (!editor.CanLeave()) e.Cancel = true; };
    }
}





