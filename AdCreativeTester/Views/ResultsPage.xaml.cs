using AdCreativeTester.Helpers;
using AdCreativeTester.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;

namespace AdCreativeTester.Views;

public sealed partial class ResultsPage : Page
{
    public ResultsViewModel ViewModel { get; } = new();

    public ResultsPage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is ResultsNavigationArgs { HistoryId: { Length: > 0 } id } args && args.Creatives.Count == 0)
        {
            await ViewModel.LoadFromHistoryAsync(id);
            return;
        }

        if (e.Parameter is ResultsNavigationArgs nav)
        {
            ViewModel.Load(nav);
            return;
        }

        if (e.Parameter is string historyId)
        {
            await ViewModel.LoadFromHistoryAsync(historyId);
        }
    }

    private void Details_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: RankedCreativeVm item })
        {
            ViewModel.ExpandCommand.Execute(item);
        }
    }

    private void Card_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // Ignore presses that started on the Details button (it has its own handler).
        if (e.OriginalSource is DependencyObject source)
        {
            var walk = source;
            while (walk is not null)
            {
                if (walk is Button)
                {
                    return;
                }

                walk = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(walk);
            }
        }

        if (sender is FrameworkElement { Tag: RankedCreativeVm item })
        {
            ViewModel.ExpandCommand.Execute(item);
            e.Handled = true;
        }
    }
}
