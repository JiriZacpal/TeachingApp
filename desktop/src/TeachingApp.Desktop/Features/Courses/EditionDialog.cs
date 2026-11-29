using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using TeachingApp.Application.DTOs;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Desktop.Features.Courses;

public sealed class EditionDialog : Window
{
    private readonly TextBox name = new();
    private readonly ComboBox year = new() { DisplayMemberPath = "Name", SelectedValuePath = "Id" };
    private readonly ComboBox semester = new() { DisplayMemberPath = "Label", SelectedValuePath = "Value" };
    private readonly ComboBox completion = new() { DisplayMemberPath = "Label", SelectedValuePath = "Value" };
    private readonly CheckBox archived = new() { Content = "Archivováno", Margin = new Thickness(0, 12, 0, 0) };
    public Func<Task>? SaveAsync { get; set; }
    public string EditionName => name.Text;
    public Guid AcademicYearId => (Guid)year.SelectedValue;
    public SemesterType Semester => (SemesterType)semester.SelectedValue;
    public CompletionType Completion => (CompletionType)completion.SelectedValue;
    public bool Archived => archived.IsChecked == true;

    public EditionDialog(IReadOnlyCollection<AcademicYearDto> years, CourseEditionDto? edition, Guid initialYear, SemesterType initialSemester, string initialName)
    {
        Title = edition == null ? "Nová verze předmětu" : "Upravit verzi předmětu";
        Width = 420; Height = 500; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var layout = new DockPanel(); Content = layout;
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal };
        var bar = new Border { Background = (Brush)new BrushConverter().ConvertFromString("#F4F5F6")!, BorderBrush = (Brush)new BrushConverter().ConvertFromString("#D9DEE3")!, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(10), Margin = new Thickness(12, 12, 12, 0), Child = toolbar };
        DockPanel.SetDock(bar, Dock.Top); layout.Children.Add(bar);
        var panel = new StackPanel { Margin = new Thickness(20) }; layout.Children.Add(panel);
        year.ItemsSource = years; year.SelectedValue = edition?.AcademicYearId ?? initialYear;
        semester.ItemsSource = new[] { new Option<SemesterType>(SemesterType.Winter, "Zimní semestr"), new Option<SemesterType>(SemesterType.Summer, "Letní semestr") };
        semester.SelectedValue = edition?.Semester ?? initialSemester;
        completion.ItemsSource = new[] { new Option<CompletionType>(CompletionType.None, "Neurčeno"), new Option<CompletionType>(CompletionType.Credit, "Zápočet"), new Option<CompletionType>(CompletionType.Exam, "Zkouška"), new Option<CompletionType>(CompletionType.CreditExam, "Zápočet a zkouška") };
        completion.SelectedValue = edition?.Completion ?? CompletionType.Credit;
        name.Text = edition?.Name ?? initialName; archived.IsChecked = edition?.Archived ?? false;
        Add("Název *", name); Add("Akademický rok *", year); Add("Semestr *", semester); Add("Zakončení", completion); panel.Children.Add(archived);
        var save = IconButton("\uE74E", "Uložit verzi", "#19863A"); save.IsDefault = true;
        save.Click += async (_, _) => { if (string.IsNullOrWhiteSpace(name.Text) || year.SelectedValue == null || semester.SelectedValue == null || completion.SelectedValue == null) { MessageBox.Show(this, "Vyplňte název a vyberte období a zakončení.", "Validace"); return; } save.IsEnabled = false; try { if (SaveAsync != null) await SaveAsync(); DialogResult = true; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Uložení se nezdařilo", MessageBoxButton.OK, MessageBoxImage.Error); } finally { save.IsEnabled = true; } };
        toolbar.Children.Add(save); var cancel = IconButton("\uE711", "Zrušit změny", "#D92E43"); cancel.IsCancel = true; toolbar.Children.Add(cancel);
        void Add(string label, Control control) { panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 2) }); panel.Children.Add(control); }
    }
    private Button IconButton(string glyph, string label, string color)
    {
        var button = new Button { Style = (Style)FindResource("ActionBarButton"), Background = (Brush)new BrushConverter().ConvertFromString(color)!, Content = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 19 }, ToolTip = label };
        AutomationProperties.SetName(button, label); return button;
    }
    private sealed record Option<T>(T Value, string Label);
}
