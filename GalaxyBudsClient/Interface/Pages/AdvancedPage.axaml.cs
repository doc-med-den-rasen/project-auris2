using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Xaml.Interactivity;
using FluentAvalonia.UI.Controls;
using GalaxyBudsClient.Interface.Services;
using GalaxyBudsClient.Interface.ViewModels.Pages;

namespace GalaxyBudsClient.Interface.Pages;

public partial class AdvancedPage : BasePage<AdvancedPageViewModel>
{
    private readonly string[] _restrictedItems = ["Rename"];
    
    public AdvancedPage()
    {
        InitializeComponent();
#if AurisFoundation
        if (this.FindControl<Control>("Rename") is { } rename)
        {
            // The feature behavior would make the item visible again.
            Interaction.GetBehaviors(rename).Clear();
            rename.IsVisible = false;
        }
#endif
        AddHandler(FASettingsExpanderItem.ClickEvent, OnSettingsItemClicked);
    }

    private async void OnSettingsItemClicked(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not FASettingsExpanderItem item)
            return;

#if AurisFoundation
        // Safety lock, independent of the item's IsEnabled state (rename needs the blocked alternative channel).
        if (_restrictedItems.Contains(item.Name))
            return;
#endif

        if (!_restrictedItems.Contains(item.Name) ||
            await Utils.Interface.Dialogs.RequireFullVersion())
        {
            NavigationService.Instance.Navigate(item.Name);
        }
    }
}