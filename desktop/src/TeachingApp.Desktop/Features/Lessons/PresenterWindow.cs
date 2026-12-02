using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Desktop.Features.Lessons;

public sealed class PresenterWindow : Window
{
    private readonly CancellationTokenSource cancellation = new();
    private PresenterSession? session;
    public PresenterWindow(string notebook, SettingsService settings)
    {
        Title = "TeachingPresenter"; Width = 590; Height = 300; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16) }; Content = panel;
        panel.Children.Add(new TextBlock { Text = "Živá prezentace otevře notebook v prohlížeči. Tlačítka v prezentaci mohou spouštět kód s vašimi oprávněními; používejte důvěryhodné notebooky.", TextWrapping = TextWrapping.Wrap });
        var edit = new CheckBox { Content = "Povolit úpravu spouštěných ukázek", Margin = new Thickness(0, 12, 0, 8) }; panel.Children.Add(edit);
        var bar = new StackPanel { Orientation = Orientation.Horizontal }; panel.Children.Add(bar);
        var start = new Button { Content = "Spustit prezentaci", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) }; bar.Children.Add(start);
        var open = new Button { Content = "Otevřít znovu v prohlížeči", Padding = new Thickness(12, 5, 12, 5), IsEnabled = false }; bar.Children.Add(open);
        var status = new TextBlock { Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap }; panel.Children.Add(status);
        void OpenBrowser() { if (session == null || session.HasExited) throw new InvalidOperationException("Server prezentace neběží."); Process.Start(new ProcessStartInfo(session.Address.AbsoluteUri) { UseShellExecute = true }); }
        open.Click += (_, _) => { try { OpenBrowser(); } catch (Exception ex) { status.Text = ex.Message; } };
        start.Click += async (_, _) =>
        {
            start.IsEnabled = false; edit.IsEnabled = false; status.Text = "Spouštění…";
            try
            {
                var script = Path.Combine(AppContext.BaseDirectory, "TeachingPresenter", "presenter.py");
                var started = await PresenterSession.StartAsync(settings.Current.PythonPath, script, notebook, edit.IsChecked == true, cancellation.Token);
                if (cancellation.IsCancellationRequested) { started.Dispose(); return; }
                session = started; open.IsEnabled = true; status.Text = "Prezentace běží. Zavřením tohoto okna ji ukončíte."; OpenBrowser();
            }
            catch (OperationCanceledException) { if (!cancellation.IsCancellationRequested) status.Text = "Spuštění překročilo časový limit."; }
            catch (Exception ex) { status.Text = "Prezentaci nelze spustit: " + ex.Message + "\nZkontrolujte Python a závislosti mistune a Pygments podle návodu."; start.IsEnabled = true; edit.IsEnabled = true; }
        };
        Closed += (_, _) => { cancellation.Cancel(); session?.Dispose(); };
    }
}
