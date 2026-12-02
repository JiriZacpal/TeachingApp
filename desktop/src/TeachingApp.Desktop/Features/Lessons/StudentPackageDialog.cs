using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class StudentPackageDialog : Window
{
    public StudentPackageDialog(PublicationService service, Guid lessonId, string coursePath)
    {
        Title = "Studentský balíček"; Width = 1000; Height = 570; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(14) }; Content = panel;
        var info = new TextBlock { Text = "Zaškrtněte schválené soubory k zahrnutí. Ostatní řádky vysvětlují důvod vyloučení.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(info, Dock.Top); panel.Children.Add(info);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(status, Dock.Bottom); panel.Children.Add(status);
        var prepare = new Button { Content = "Připravit ZIP…", Padding = new Thickness(12, 5, 12, 5), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(prepare, Dock.Bottom); panel.Children.Add(prepare);
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false };
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Zahrnout", Binding = new System.Windows.Data.Binding(nameof(Row.Selected)) });
        void Column(string label, string property, bool star = false) => grid.Columns.Add(new DataGridTextColumn { Header = label, Binding = new System.Windows.Data.Binding(property), IsReadOnly = true, Width = star ? new DataGridLength(1, DataGridLengthUnitType.Star) : DataGridLength.Auto });
        Column("Název", "Item.Material.Title"); Column("Typ", "Item.Material.Kind"); Column("Soubor", "Item.Material.RelativePath", true); Column("Stav / důvod", "Item.Status"); Column("Revize zdroje SHA-256", "Item.Revision"); Column("Hash souboru", "Item.Hash");
        panel.Children.Add(grid);
        var rows = new List<Row>();
        Loaded += async (_, _) => { try { rows = (await service.InspectAsync(lessonId, coursePath)).Select(x => new Row(x)).ToList(); grid.ItemsSource = rows; status.Text = $"Zkontrolováno materiálů: {rows.Count}."; } catch (Exception ex) { status.Text = ex.Message; } };
        prepare.Click += async (_, _) =>
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true);
            var selected = rows.Where(r => r.Selected).Select(r => r.Item.Material.Id).ToArray();
            if (selected.Length == 0) { status.Text = "Vyberte schválené soubory."; return; }
            if (rows.Any(r => r.Selected && !r.Item.Eligible)) { status.Text = "Výběr obsahuje neschválený nebo vyloučený materiál."; return; }
            var dialog = new SaveFileDialog { Title = "Uložit studentský balíček", Filter = "ZIP balíček|*.zip", FileName = "studentske-materialy.zip", OverwritePrompt = false };
            if (dialog.ShowDialog(this) != true) return;
            prepare.IsEnabled = false; status.Text = "Ověřování a příprava…";
            try { await service.CreatePackageAsync(lessonId, coursePath, dialog.FileName, selected); status.Text = "Balíček vytvořen: " + dialog.FileName; }
            catch (Exception ex) { status.Text = "Balíček nebyl vytvořen: " + ex.Message; }
            finally { prepare.IsEnabled = true; }
        };
    }
    private sealed class Row(PublicationItem item) { public PublicationItem Item { get; } = item; public bool Selected { get; set; } }
}
