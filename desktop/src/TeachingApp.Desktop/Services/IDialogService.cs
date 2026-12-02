namespace TeachingApp.Desktop.Services;

public interface IDialogService
{
    bool Confirm(string title, string message);
    string? ChooseFolder(string title, string initialDirectory) => null;

    void ShowError(string title, string message);

    void ShowInformation(string title, string message);
}
