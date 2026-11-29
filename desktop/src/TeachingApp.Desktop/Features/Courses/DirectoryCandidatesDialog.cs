using System.Windows;
using System.Windows.Controls;

namespace TeachingApp.Desktop.Features.Courses;

public sealed class DirectoryCandidatesDialog : Window
{
    private readonly ListBox list = new();
    public string SelectedPath => (string)list.SelectedItem;
    public DirectoryCandidatesDialog(IReadOnlyList<string> candidates)
    {
        Title = "Vyberte nalezený adresář"; Width = 500; Height = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(16) }; Content = panel;
        var label = new TextBlock { Text = candidates.Count == 1 ? "Nalezený adresář pro verzi:" : "Nalezeno více adresářů. Vyberte požadovaný:", Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        DockPanel.SetDock(label, Dock.Top); panel.Children.Add(label);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        var confirm = new Button { Content = "Přiřadit", IsDefault = true, Padding = new Thickness(12, 4, 12, 4) };
        confirm.Click += (_, _) => { if (list.SelectedItem != null) DialogResult = true; else MessageBox.Show(this, "Vyberte adresář.", "Mapování"); };
        buttons.Children.Add(confirm); buttons.Children.Add(new Button { Content = "Zrušit", IsCancel = true, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(12, 4, 12, 4) });
        list.ItemsSource = candidates; if (candidates.Count == 1) list.SelectedIndex = 0; panel.Children.Add(list);
    }
}
