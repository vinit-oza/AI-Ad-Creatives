using AdCreativeTester.Helpers;
using AdCreativeTester.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AdCreativeTester;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        Title = "Ad Creative Tester";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        try
        {
            AppWindow.SetIcon("Assets/AppIcon.ico");
        }
        catch
        {
            // Icon optional in unpackaged debug runs.
        }

        AppNavigation.ContentFrame = ContentFrame;
        AppNavigation.NavView = NavView;

        RootGrid.KeyDown += RootGrid_KeyDown;
        NavigateTo("Test");
    }

    public void NavigateTo(string tag)
    {
        switch (tag)
        {
            case "History":
                AppNavigation.GoToHistory();
                break;
            case "Settings":
                AppNavigation.GoToSettings();
                break;
            case "Results":
                ContentFrame.Navigate(typeof(ResultsPage), null, AnimationHelper.CreatePageTransition());
                break;
            default:
                AppNavigation.GoToTest();
                break;
        }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: string tag })
        {
            NavigateTo(tag);
        }
    }

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        var ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (ctrl && e.Key == VirtualKey.O)
        {
            if (ContentFrame.Content is TestPage test)
            {
                test.BrowseForImages();
                e.Handled = true;
            }
        }
        else if (e.Key == VirtualKey.Enter)
        {
            if (ContentFrame.Content is TestPage { ViewModel.ScoreCommand: { } score } && score.CanExecute(null))
            {
                score.Execute(null);
                e.Handled = true;
            }
        }
        else if (e.Key == VirtualKey.Escape)
        {
            if (ContentFrame.Content is TestPage { ViewModel: var vm } && vm.CanCancel)
            {
                vm.CancelScoreCommand.Execute(null);
                e.Handled = true;
            }
            else if (ContentFrame.Content is ResultsPage)
            {
                AppNavigation.GoToTest();
                e.Handled = true;
            }
        }
    }
}
