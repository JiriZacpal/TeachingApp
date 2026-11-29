using System.IO;
using Microsoft.Win32;
using TeachingApp.Infrastructure.Persistence;
using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;

namespace TeachingApp.Desktop.Features.Lessons;
public sealed class LessonDialog : Window
{
    private readonly TextBox title = new(), summary = new() { AcceptsReturn = true, Height = 75, VerticalContentAlignment = VerticalAlignment.Top, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, outline = new() { AcceptsReturn = true, Height = 210, VerticalContentAlignment = VerticalAlignment.Top, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, directory = new();
    private readonly TextBlock dirty = new() { Text = "" };
    public Func<Task>? SaveAsync { get; set; }
    public string LessonTitle => title.Text;
    public string Summary => summary.Text;
    public string Outline => outline.Text;
    public string? Directory => string.IsNullOrWhiteSpace(directory.Text) ? null : directory.Text.Trim();
    public LessonDialog(LessonDto? lesson, string? courseDirectory, CourseDirectoryService directories)
    {
        Title = lesson == null ? "Nová lekce" : "Detail lekce"; Width = 570; Height = 650; MinHeight = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var dock = new DockPanel { Margin = new Thickness(16) }; Content = dock;
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) }; DockPanel.SetDock(footer, Dock.Bottom); dock.Children.Add(footer);
        footer.Children.Add(dirty);
        var save = new Button { Content = "Uložit", IsDefault = true, Margin = new Thickness(12, 0, 8, 0), Padding = new Thickness(12, 4, 12, 4) };
        save.Click += async (_, _) => { if (string.IsNullOrWhiteSpace(LessonTitle)) { MessageBox.Show(this, "Vyplňte název lekce."); return; } save.IsEnabled = false; try { if (Directory != null) { if (courseDirectory == null) throw new InvalidOperationException("Nejprve přiřaďte složku verzi předmětu."); directories.ResolveLessonDirectory(courseDirectory, Directory); } if (SaveAsync != null) await SaveAsync(); DialogResult = true; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Uložení se nezdařilo"); } finally { save.IsEnabled = true; } };
        footer.Children.Add(save); footer.Children.Add(new Button { Content = "Zrušit", IsCancel = true, Padding = new Thickness(12, 4, 12, 4) });
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; dock.Children.Add(scroll); var panel = new StackPanel(); scroll.Content = panel;
        title.Text = lesson?.Title ?? ""; summary.Text = lesson?.Summary ?? ""; outline.Text = lesson?.Outline ?? ""; directory.Text = lesson?.RelativePath ?? "";
        Add("Název *", title); Add("Stručný obsah (Markdown)", summary); Add("Osnova (Markdown)", outline);
        panel.Children.Add(new TextBlock { Text = "Vlastní složka lekce (relativní cesta); prázdná hodnota znamená zdědění složky předmětu.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 2) });
        var directoryRow = new DockPanel();
        var browse = new Button { Content = "Vybrat složku…", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(browse, Dock.Right); directoryRow.Children.Add(browse); directoryRow.Children.Add(directory); panel.Children.Add(directoryRow);
        browse.Click += (_, _) =>
        {
            try
            {
                if (courseDirectory == null) throw new InvalidOperationException("Nejprve přiřaďte složku verzi předmětu.");
                var courseRoot = directories.Resolve(courseDirectory);
                var picker = new OpenFolderDialog { Title = "Vyberte složku lekce uvnitř složky předmětu", InitialDirectory = courseRoot };
                if (!string.IsNullOrWhiteSpace(directory.Text))
                {
                    try { picker.InitialDirectory = directories.ResolveLessonDirectory(courseDirectory, directory.Text); }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException) { }
                }
                if (picker.ShowDialog(this) != true) return;
                var relative = Path.GetRelativePath(courseRoot, picker.FolderName);
                if (relative == ".") { directory.Text = ""; return; }
                directories.ResolveLessonDirectory(courseDirectory, relative);
                directory.Text = relative.Replace('\\', '/');
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Výběr složky se nezdařil", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        panel.Children.Add(new TextBlock { Text = "Složka předmětu: " + (courseDirectory ?? "není přiřazena"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8) });
        foreach (var box in new[] { title, summary, outline, directory }) box.TextChanged += (_, _) => dirty.Text = "Neuložené změny";
        void Add(string label, TextBox box) { panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 6, 0, 2) }); panel.Children.Add(box); }
    }
}





