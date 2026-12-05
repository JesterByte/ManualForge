using System;
using System.Linq;
using System.Threading.Tasks;
using ManualForge.Models;
using ManualForge.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ManualForge.Views;

public sealed record DocumentationNavigationArgs(Project Project, Module? Module = null);

public sealed partial class DocumentationEditorPage : Page
{
    public DocumentationEditorViewModel ViewModel { get; }

    public DocumentationEditorPage()
    {
        InitializeComponent();
        ViewModel = App.Services.GetRequiredService<DocumentationEditorViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is DocumentationNavigationArgs args)
        {
            await ViewModel.InitializeForProjectAsync(args.Project, args.Module);
        }
    }

    private static async Task<StorageFile?> PickImageFileAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");

        nint hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);
        return await picker.PickSingleFileAsync();
    }

    private async void AttachStepScreenshot_Click(object sender, RoutedEventArgs e)
    {
        var file = await PickImageFileAsync();
        if (file is not null)
        {
            await ViewModel.AttachStepScreenshotAsync(file.Path);
        }
    }

    private void ClearStepScreenshot_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ClearStepScreenshot();

    private void ResetStepForm_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ResetStepDraft();

    private void EditStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int stepId })
        {
            var step = ViewModel.ScenarioSteps.FirstOrDefault(s => s.Id == stepId);
            if (step is not null)
            {
                ViewModel.BeginEditStep(step);
            }
        }
    }

    private async void MoveScenarioUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveScenarioAsync(id, moveUp: true);
        }
    }

    private async void MoveScenarioDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveScenarioAsync(id, moveUp: false);
        }
    }

    private async void MoveStepUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveScenarioStepAsync(id, moveUp: true);
        }
    }

    private async void MoveStepDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveScenarioStepAsync(id, moveUp: false);
        }
    }

    private async void DeleteStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.DeleteScenarioStepAsync(id);
        }
    }

    private async void AttachProcStepScreenshot_Click(object sender, RoutedEventArgs e)
    {
        var file = await PickImageFileAsync();
        if (file is not null)
        {
            await ViewModel.AttachProcedureStepScreenshotAsync(file.Path);
        }
    }

    private async void MoveProcStepUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveProcedureStepAsync(id, moveUp: true);
        }
    }

    private async void MoveProcStepDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveProcedureStepAsync(id, moveUp: false);
        }
    }

    private async void DeleteProcStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.DeleteProcedureStepAsync(id);
        }
    }

    private void BackToProjects_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else
        {
            Frame.Navigate(typeof(ProjectsPage));
        }
    }

    private void GenerateManual_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentProject is null)
        {
            ViewModel.ErrorMessage = "Select a project first before generating a manual.";
            return;
        }

        var args = new GenerateManualNavigationArgs(
            ViewModel.CurrentProject,
            ViewModel.SelectedModule
        );

        Frame.Navigate(typeof(GenerateManualPage), args);
    }
}
