using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using TeachingApp.Application.DTOs;

namespace TeachingApp.Desktop.Features.Courses;

public sealed class CourseDialog : Window
{
    private readonly TextBox department = new(), code = new(), name = new(), stag = new();
    private readonly CheckBox archived = new() { Content = "Archivováno", Margin = new Thickness(0, 10, 0, 0) };
    public Func<Task>? SaveAsync { get; set; }
    public bool Archived => archived.IsChecked == true;
    public string Department => department.Text;
    public string Code => code.Text;
    public string CourseName => name.Text;
    public string StagId => stag.Text;
    public CourseDialog(CourseDto? course)
    {
        Title = course == null ? "Nový předmět" : "Upravit předmět";
        Width = 420; Height = 450; WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.NoResize;
        var layout = new DockPanel(); Content = layout;
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal };
        var bar = new Border { Background = (Brush)new BrushConverter().ConvertFromString("#F4F5F6")!, BorderBrush = (Brush)new BrushConverter().ConvertFromString("#D9DEE3")!, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(10), Margin = new Thickness(12, 12, 12, 0), Child = toolbar };
        DockPanel.SetDock(bar, Dock.Top); layout.Children.Add(bar);
        var panel = new StackPanel { Margin = new Thickness(20) }; layout.Children.Add(panel);
        Add("Katedra *", department, course?.Department); Add("Zkratka *", code, course?.Code); Add("Název *", name, course?.Name); Add("Externí ID STAG", stag, course?.StagId);
        archived.IsChecked = course?.Archived ?? false; panel.Children.Add(archived);
        var save = IconButton("\uE74E", "Uložit předmět", "#19863A"); save.IsDefault = true;
        save.Click += async (_, _) => { if (string.IsNullOrWhiteSpace(Department) || string.IsNullOrWhiteSpace(Code) || string.IsNullOrWhiteSpace(CourseName)) { MessageBox.Show(this, "Vyplňte katedru, zkratku a název.", "Validace"); return; } save.IsEnabled = false; try { if (SaveAsync != null) await SaveAsync(); DialogResult = true; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Uložení se nezdařilo", MessageBoxButton.OK, MessageBoxImage.Error); } finally { save.IsEnabled = true; } };
        toolbar.Children.Add(save);
        var cancel = IconButton("\uE711", "Zrušit změny", "#D92E43"); cancel.IsCancel = true; toolbar.Children.Add(cancel);
        void Add(string label, TextBox box, string? value) { panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 2) }); box.Text = value ?? ""; panel.Children.Add(box); }
    }
    private Button IconButton(string glyph, string label, string color)
    {
        var button = new Button { Style = (Style)FindResource("ActionBarButton"), Background = (Brush)new BrushConverter().ConvertFromString(color)!, Content = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 19 }, ToolTip = label };
        AutomationProperties.SetName(button, label);
        return button;
    }
}
