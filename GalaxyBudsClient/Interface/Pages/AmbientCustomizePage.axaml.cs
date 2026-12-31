using Avalonia.Interactivity;
using GalaxyBudsClient.Interface.ViewModels.Pages;

namespace GalaxyBudsClient.Interface.Pages;

public partial class AmbientCustomizePage : BasePage<AmbientCustomizePageViewModel>
{
    public AmbientCustomizePage()
    {
        InitializeComponent();
    }

    private async void OnRestoreAurisProfileClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AmbientCustomizePageViewModel vm)
            await vm.RestoreAurisProfileAsync();
    }
}
