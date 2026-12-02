using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class NotebookExportDialog : Window
{
    private readonly CancellationTokenSource cancellation = new();
    private bool running;
    public event EventHandler? Completed;
    public NotebookExportDialog(NotebookExportService service, MaterialDto notebook, string coursePath)
    {
        Title = "Export notebooku"; Width = 590; Height = 470; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(16) }; Content = panel;
        var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); panel.Children.Add(top);
        top.Children.Add(new TextBlock { Text = "Vyberte výstupy. Kód buněk se nespouští.", TextWrapping = TextWrapping.Wrap });
        var options = new[] { ("teacher-html", "HTML prezentace vyučujícího"), ("student-handout-pdf", "PDF studijní text"), ("student-slides-pdf", "PDF prezentace pro studenty"), ("student-ipynb", "Studentský notebook") };
        var boxes = options.Select(o => new CheckBox { Content = o.Item2, IsChecked = true, Margin = new Thickness(0, 6, 0, 0) }).ToArray();
        foreach (var box in boxes) top.Children.Add(box);
        top.Children.Add(new TextBlock { Text = "Studentské výstupy zachovávají kód a uložené výstupy veřejných buněk. Před sdílením je zkontrolujte.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 10) });
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) }; top.Children.Add(bar);
        var start = new Button { Content = "Exportovat", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) }; var cancel = new Button { Content = "Zrušit", Padding = new Thickness(12, 5, 12, 5) }; bar.Children.Add(start); bar.Children.Add(cancel);
        var log = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, AcceptsReturn = true }; panel.Children.Add(log);
        cancel.Click += (_, _) => { if (running) cancellation.Cancel(); else Close(); };
        Closing += (_, e) => { if (running) { cancellation.Cancel(); e.Cancel = true; } };
        start.Click += async (_, _) =>
        {
            running = true; start.IsEnabled = false; foreach (var box in boxes) box.IsEnabled = false;
            try
            {
                for (var i = 0; i < options.Length; i++)
                {
                    if (boxes[i].IsChecked != true) continue;
                    cancellation.Token.ThrowIfCancellationRequested();
                    log.AppendText(options[i].Item2 + ": probíhá…\n");
                    try
                    {
                        var target = await service.GetDestinationAsync(notebook, coursePath, options[i].Item1, cancellation.Token);
                        var exists = System.IO.File.Exists(target);
                        if (exists && MessageBox.Show(this, $"Soubor již existuje:\n{target}\n\nNahradit jej novým exportem?", "Existující export", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                        { log.AppendText("Přeskočeno: existující export.\n"); continue; }
                        var path = await service.ExportAsync(notebook, coursePath, options[i].Item1, cancellation.Token, overwrite: exists);
                        log.AppendText("Hotovo: " + path + "\n");
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { log.AppendText("Chyba: " + ex.Message + "\n"); }
                }
            }
            catch (OperationCanceledException) { log.AppendText("Export zrušen.\n"); }
            finally { Completed?.Invoke(this, EventArgs.Empty); running = false; cancel.Content = "Zavřít"; }
        };
    }
}
