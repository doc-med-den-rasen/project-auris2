using Avalonia.Controls;
using Avalonia.Interactivity;
using GalaxyBudsClient.Interface.Services;
using GalaxyBudsClient.Interface.ViewModels.Pages;

namespace GalaxyBudsClient.Interface.Pages;

public partial class FindMyBudsPage : BasePage<FindMyBudsPageViewModel>
{
    public FindMyBudsPage()
    {
        InitializeComponent();
#if AurisFoundation
        // Shows secret keys and can erase the SmartThings Find link.
        if (this.FindControl<Control>("SmartThingsFindData") is { } data)
            data.IsVisible = false;
#endif
    }

    private async void OnSmartThingsFindDataClicked(object? sender, RoutedEventArgs e)
    {
        if (await Utils.Interface.Dialogs.RequireFullVersion())
        {
            NavigationService.Instance.Navigate(typeof(FmmConfigPageViewModel));
        }
    }
}