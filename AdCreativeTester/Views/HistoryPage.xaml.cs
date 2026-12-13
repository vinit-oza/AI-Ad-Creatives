using AdCreativeTester.Helpers;
using AdCreativeTester.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AdCreativeTester.Views;

public sealed partial class HistoryPage : Page
{
    public HistoryViewModel ViewModel { get; } = new();

    public HistoryPage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: HistoryCardVm item })
        {
            AppNavigation.GoToResults(new ResultsNavigationArgs
            {
                Score = new Models.ScoreResult(),
                Creatives = Array.Empty<CreativeDisplayItem>(),
                HistoryId = item.Id
            });
            await Task.CompletedTask;
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: HistoryCardVm item })
        {
            await ViewModel.DeleteCommand.ExecuteAsync(item);
        }
    }
}
