using System.Windows;
using System.Windows.Controls;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Desktop.Features.Courses;

public sealed class SemesterDialog : Window
{
    private readonly ComboBox options = new() { DisplayMemberPath = "Label", SelectedValuePath = "Value", MinWidth = 220 };
    public SemesterType Semester => (SemesterType)options.SelectedValue;
    public SemesterDialog(SemesterType current)
    {
        Title = "Změnit semestr"; Width = 350; Height = 190; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(20) }; Content = panel;
        panel.Children.Add(new TextBlock { Text = "Semestr verze předmětu:", Margin = new Thickness(0, 0, 0, 8) });
        options.ItemsSource = new[] { new Option(SemesterType.Winter, "Zimní semestr"), new Option(SemesterType.Summer, "Letní semestr") };
        options.SelectedValue = current; panel.Children.Add(options);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var save = new Button { Content = "Uložit", IsDefault = true, Padding = new Thickness(10, 4, 10, 4) }; save.Click += (_, _) => DialogResult = true;
        buttons.Children.Add(save); buttons.Children.Add(new Button { Content = "Zrušit", IsCancel = true, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(10, 4, 10, 4) }); panel.Children.Add(buttons);
    }
    private sealed record Option(SemesterType Value, string Label);
}
