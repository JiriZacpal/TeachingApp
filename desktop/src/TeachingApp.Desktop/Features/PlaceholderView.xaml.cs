using System.Windows.Controls;

namespace TeachingApp.Desktop.Features;

public partial class PlaceholderView : UserControl
{
    public PlaceholderView(string title)
    {
        InitializeComponent();
        DataContext = new PlaceholderViewModel(title);
    }

    private sealed record PlaceholderViewModel(string Title);
}
