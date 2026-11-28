namespace TeachingApp.Desktop.Services;

public sealed class NavigationService : INavigationService
{
    public NavigationDestination CurrentDestination { get; private set; } =
        NavigationDestination.Dashboard;

    public event EventHandler<NavigationDestination>? DestinationChanged;

    public void NavigateTo(NavigationDestination destination)
    {
        if (CurrentDestination == destination)
        {
            return;
        }

        CurrentDestination = destination;
        DestinationChanged?.Invoke(this, destination);
    }
}
