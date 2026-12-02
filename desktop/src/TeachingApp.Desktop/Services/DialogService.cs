using System.Windows;

namespace TeachingApp.Desktop.Services;

public sealed class DialogService : IDialogService
{
    public string? ChooseFolder(string title, string initialDirectory)
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = title, InitialDirectory = initialDirectory };
        return picker.ShowDialog(System.Windows.Application.Current.MainWindow) == true ? picker.FolderName : null;
    }
    public bool Confirm(string title, string message)
    {
        var owner = System.Windows.Application.Current.MainWindow;
        var dialog = new DialogWindow(title, message, DialogMode.Confirmation);
        dialog.Owner = owner;
        return dialog.ShowDialog() == true;
    }

    public void ShowError(string title, string message)
    {
        var owner = System.Windows.Application.Current.MainWindow;
        var dialog = new DialogWindow(title, message, DialogMode.Error);
        dialog.Owner = owner;
        dialog.ShowDialog();
    }

    public void ShowInformation(string title, string message)
    {
        var owner = System.Windows.Application.Current.MainWindow;
        var dialog = new DialogWindow(title, message, DialogMode.Information);
        dialog.Owner = owner;
        dialog.ShowDialog();
    }
}
