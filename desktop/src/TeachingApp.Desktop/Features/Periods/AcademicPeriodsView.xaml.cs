using System.Windows;
using System.Windows.Controls;

namespace TeachingApp.Desktop.Features.Periods;

public partial class AcademicPeriodsView : UserControl
{
    public AcademicPeriodsView(AcademicPeriodsViewModel viewModel)
    {
        InitializeComponent(); DataContext = viewModel;
    }
    private async void OnLoaded(object sender, RoutedEventArgs e) => await ((AcademicPeriodsViewModel)DataContext).LoadAsync();
}
