using System.Windows;
using System.Windows.Controls;

namespace TeachingApp.Desktop.Services;

public enum DialogMode
{
    Information,
    Confirmation,
    Error
}

public partial class DialogWindow : Window
{
    public DialogWindow(string title, string message, DialogMode mode)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;

        if (mode == DialogMode.Confirmation)
        {
            ButtonsPanel.Children.Add(CreateButton("Zrušit", false, true));
            ButtonsPanel.Children.Add(CreateButton("Potvrdit", true, false));
            return;
        }

        ButtonsPanel.Children.Add(CreateButton("OK", true, false));
    }

    private Button CreateButton(string text, bool dialogResult, bool isSecondary)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = 96,
            Margin = new Thickness(isSecondary ? 0 : 8, 0, 0, 0),
            Style = (Style)FindResource(isSecondary ? "SecondaryButton" : "PrimaryButton")
        };
        button.Click += (_, _) => DialogResult = dialogResult;
        return button;
    }
}
