namespace TeachingApp.Desktop.Services;

public interface INavigationService
{
    NavigationDestination CurrentDestination { get; }

    event EventHandler<NavigationDestination>? DestinationChanged;

    void NavigateTo(NavigationDestination destination);
}
