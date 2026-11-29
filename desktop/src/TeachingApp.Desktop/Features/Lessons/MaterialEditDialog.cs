using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TeachingApp.Application.DTOs;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class MaterialEditDialog : Window
{
    public MaterialEditDialog(Guid editionId, LessonDto lesson, IReadOnlyList<LessonDto> lessons, string coursePath, CourseDirectoryService directories, MaterialManagementService service, MaterialOverview? selected, bool solution)
    {
        Title = selected == null ? "Přidat materiál" : "Upravit materiál"; Width = 570; Height = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16) }; Content = panel;
        var name = new TextBox { Text = selected?.Material.Title ?? "" };
        var path = new TextBox { Text = selected?.Material.RelativePath ?? "", IsReadOnly = true };
        var type = new ComboBox { ItemsSource = new[] { "notebook", "slides_html", "slides_pdf", "handout_pdf", "example", "assignment", "other" }, SelectedItem = selected?.Material.Kind ?? "other" };
        var target = new ComboBox { ItemsSource = lessons, DisplayMemberPath = "Title", SelectedValuePath = "Id", SelectedValue = selected?.Material.LessonId ?? lesson.Id };
        var main = new CheckBox { Content = "Hlavní notebook", IsChecked = selected?.Material.IsMain ?? false, Margin = new Thickness(0, 8, 0, 0) };
        var isSolution = new CheckBox { Content = "Řešení (výchozí neveřejné)", IsChecked = solution, Margin = new Thickness(0, 8, 0, 0) };
        void Add(string label, Control control) { panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 2) }); panel.Children.Add(control); }
        Add("Název", name); Add("Typ", type); Add("Lekce", target); Add("Soubor vzhledem ke složce předmětu", path);
        var browse = new Button { Content = "Vybrat soubor…", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) }; panel.Children.Add(browse);
        panel.Children.Add(main); panel.Children.Add(isSolution);
        var save = new Button { Content = "Uložit", HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 12, 0, 0) }; panel.Children.Add(save);
        browse.Click += (_, _) =>
        {
            try
            {
                var root = directories.Resolve(coursePath); var picker = new OpenFileDialog { InitialDirectory = root, Title = "Vyberte existující soubor předmětu", CheckFileExists = true };
                if (picker.ShowDialog(this) != true) return;
                var relative = Path.GetRelativePath(root, picker.FileName).Replace('\\', '/'); directories.ResolveCourseFile(coursePath, relative);
                path.Text = relative; if (string.IsNullOrWhiteSpace(name.Text)) name.Text = Path.GetFileNameWithoutExtension(picker.FileName);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Výběr souboru", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        save.Click += async (_, _) =>
        {
            try
            {
                if (target.SelectedValue is not Guid targetId) throw new ArgumentException("Vyberte lekci.");
                if (type.SelectedItem is not string kind) throw new ArgumentException("Vyberte typ.");
                var full = directories.ResolveCourseFile(coursePath, path.Text);
                save.IsEnabled = false;
                await service.SaveAsync(editionId, targetId, selected?.Material.Id, kind, name.Text, coursePath, full, main.IsChecked == true, isSolution.IsChecked == true);
                DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Uložení materiálu", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { save.IsEnabled = true; }
        };
    }
}
