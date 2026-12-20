using ManualForge.Core.Models;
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

    private void OpenScenarioOrder_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentProject is null || ViewModel.SelectedModule is null)
        {
            ViewModel.ErrorMessage = "Select a project and module before reordering scenarios.";
            return;
        }

        Frame.Navigate(
            typeof(ScenarioOrderPage),
            new ScenarioOrderNavigationArgs(ViewModel.CurrentProject, ViewModel.SelectedModule)
        );
    }

    private async void AttachTemplateStepScreenshot_Click(object sender, RoutedEventArgs e)
    {
        var file = await PickImageFileAsync();
        if (file is not null)
        {
            await ViewModel.AttachTemplateStepScreenshotAsync(file.Path);
        }
    }

    private void ClearStepScreenshot_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ClearStepScreenshot();

    private void ResetStepForm_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ResetStepDraft();

    private void ClearTemplateStepScreenshot_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ClearTemplateStepScreenshot();

    private void ResetTemplateStepForm_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ResetTemplateStepDraft();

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

    private void EditTemplateStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int stepId })
        {
            var step = ViewModel.TemplateSteps.FirstOrDefault(s => s.Id == stepId);
            if (step is not null)
            {
                ViewModel.BeginEditTemplateStep(step);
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

    private async void MoveTemplateStepUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveTemplateStepAsync(id, moveUp: true);
        }
    }

    private async void MoveTemplateStepDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.MoveTemplateStepAsync(id, moveUp: false);
        }
    }

    private async void DeleteTemplateStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id })
        {
            await ViewModel.DeleteTemplateStepAsync(id);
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

    private void NewScenarioTemplate_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.NewScenarioBaseTemplateId = (sender as ComboBox)?.SelectedItem is Scenario scenario
            ? scenario.Id
            : null;
    }

    private void ScenarioTemplate_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.ScenarioBaseTemplateId = (sender as ComboBox)?.SelectedItem is Scenario scenario
            ? scenario.Id
            : null;
    }

    private void ClearNewScenarioTemplate_Click(object sender, RoutedEventArgs e)
    {
        NewScenarioBaseTemplateComboBox.SelectedItem = null;
        ViewModel.NewScenarioBaseTemplateId = null;
    }

    private void ClearScenarioTemplate_Click(object sender, RoutedEventArgs e)
    {
        ScenarioBaseTemplateComboBox.SelectedItem = null;
        ViewModel.ScenarioBaseTemplateId = null;
    }

    private void ScenariosListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListView { SelectedItem: Scenario scenario })
        {
            ViewModel.SelectedScenario = scenario;
        }
    }

    private void TemplateScenariosListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListView { SelectedItem: Scenario scenario })
        {
            ViewModel.SelectedTemplateScenario = scenario;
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

    private void ScenarioTitle_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            ViewModel.ScenarioTitle = textBox.Text;
        }
    }

    private void ScenarioDescription_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            ViewModel.ScenarioDescription = textBox.Text;
        }
    }

    private void TemplateScenarioTitle_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            ViewModel.TemplateScenarioTitle = textBox.Text;
        }
    }

    private void TemplateScenarioDescription_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            ViewModel.TemplateScenarioDescription = textBox.Text;
        }
    }
}
