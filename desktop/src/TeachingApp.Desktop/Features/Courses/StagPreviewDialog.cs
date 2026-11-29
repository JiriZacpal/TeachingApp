using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;

namespace TeachingApp.Desktop.Features.Courses;

public sealed class StagPreviewDialog : Window
{
    public StagPreviewDialog(StagImportPreview preview)
    {
        Title = "Náhled testovacího importu"; Width = 850; Height = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(16) }; Content = panel;
        var notice = new TextBlock { Text = "TESTOVACÍ DATA – nejde o ověřený import ze STAGu UPOL. Potvrzení zapíše uvedené změny do místní databáze.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(notice, Dock.Top); panel.Children.Add(notice);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        var confirm = new Button { Content = "Potvrdit import", IsDefault = true, Padding = new Thickness(12, 4, 12, 4) };
        confirm.Click += (_, _) => DialogResult = true; buttons.Children.Add(confirm);
        buttons.Children.Add(new Button { Content = "Zrušit", IsCancel = true, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(12, 4, 12, 4) });
        var grid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, ItemsSource = preview.Rows };
        grid.Columns.Add(new DataGridTextColumn { Header = "Akce", Binding = new System.Windows.Data.Binding("Action") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Testovací ID", Binding = new System.Windows.Data.Binding("Incoming.ExternalId") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Původní katedra", Binding = new System.Windows.Data.Binding("Existing.Department") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Původní zkratka", Binding = new System.Windows.Data.Binding("Existing.Code") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Původní předmět", Binding = new System.Windows.Data.Binding("Existing.Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Katedra", Binding = new System.Windows.Data.Binding("Incoming.Department") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Zkratka", Binding = new System.Windows.Data.Binding("Incoming.Code") });
        grid.Columns.Add(new DataGridTextColumn { Header = "Nový název", Binding = new System.Windows.Data.Binding("Incoming.Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        panel.Children.Add(grid);
    }
}
