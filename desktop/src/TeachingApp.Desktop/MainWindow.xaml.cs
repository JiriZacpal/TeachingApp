using System.Windows;

namespace TeachingApp.Desktop;

public partial class MainWindow : Window
{
    private bool navigationCollapsed;
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closing += (_, e) => { if (viewModel.CurrentView is Features.Lessons.CourseWorkspaceView workspace && !workspace.CanLeave()) e.Cancel = true; };
    }

    private void ToggleNavigation(object sender, RoutedEventArgs e)
    {
        navigationCollapsed = !navigationCollapsed;
        NavigationColumn.Width = new GridLength(navigationCollapsed ? 60 : 164);
        Tag = navigationCollapsed;
        var label = navigationCollapsed ? "Rozbalit navigaci" : "Sbalit navigaci";
        NavigationToggle.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(NavigationToggle, label);
        NavigationToggleIcon.Text = navigationCollapsed ? "\uE76C" : "\uE76B";
    }
}
