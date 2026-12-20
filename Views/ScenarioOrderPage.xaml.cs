using System.ComponentModel;
using ManualForge.Core.Models;
using ManualForge.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ManualForge.Views;

public sealed record ScenarioOrderNavigationArgs(Project Project, Module Module);

public sealed partial class ScenarioOrderPage : Page
{
    public ScenarioOrderViewModel ViewModel { get; }

    public ScenarioOrderPage()
    {
        InitializeComponent();
        ViewModel = App.Services.GetRequiredService<ScenarioOrderViewModel>();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.ErrorMessage))
        {
            bool hasError = !string.IsNullOrWhiteSpace(ViewModel.ErrorMessage);
            ErrorInfoBar.IsOpen = hasError;
            ErrorInfoBar.Visibility = hasError ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is ScenarioOrderNavigationArgs args)
        {
            await ViewModel.InitializeAsync(args.Project, args.Module);
        }
    }

    private void MoveToTop_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            ViewModel.MoveItem(id, 0);
        }
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            int idx = FindIndexById(id);
            if (idx > 0)
            {
                ViewModel.MoveItem(id, idx - 1);
            }
        }
    }

    private void MoveDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            int idx = FindIndexById(id);
            if (idx >= 0 && idx < ViewModel.Scenarios.Count - 1)
            {
                ViewModel.MoveItem(id, idx + 1);
            }
        }
    }

    private void MoveToBottom_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id } && ViewModel.Scenarios.Count > 0)
        {
            ViewModel.MoveItem(id, ViewModel.Scenarios.Count - 1);
        }
    }

    private async void ResetOrder_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadScenariosAsync();
    }

    private void BackToEditor_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else if (ViewModel.CurrentProject is not null)
        {
            Frame.Navigate(
                typeof(DocumentationEditorPage),
                new DocumentationNavigationArgs(ViewModel.CurrentProject, ViewModel.CurrentModule)
            );
        }
    }

    private int FindIndexById(int id)
    {
        for (int i = 0; i < ViewModel.Scenarios.Count; i++)
        {
            if (ViewModel.Scenarios[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
