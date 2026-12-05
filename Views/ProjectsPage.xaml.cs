using System;
using System.Threading.Tasks;
using ManualForge.Models;
using ManualForge.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ManualForge.Views;

public sealed partial class ProjectsPage : Page
{
    public ProjectsViewModel ViewModel { get; }

    public ProjectsPage()
    {
        InitializeComponent();
        ViewModel = App.Services.GetRequiredService<ProjectsViewModel>();
        Loaded += ProjectsPage_Loaded;
    }

    private async void ProjectsPage_Loaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadProjectsCommand.ExecuteAsync(null);
    }

    private async void BrowseTemplate_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".docx");

        nint hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        StorageFile? file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.SetPendingTemplate(file.Path);
        }
    }

    private async void MoveModuleUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int moduleId })
        {
            await ViewModel.MoveModuleUpAsync(moduleId);
        }
    }

    private async void MoveModuleDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int moduleId })
        {
            await ViewModel.MoveModuleDownAsync(moduleId);
        }
    }

    private async void DeleteModule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int moduleId })
        {
            await ViewModel.DeleteModuleAsync(moduleId);
        }
    }

    private void ListView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (
            e.ClickedItem is Module selectedModule
            && ViewModel.SelectedProject is { } selectedProject
        )
        {
            var args = new DocumentationNavigationArgs(selectedProject, selectedModule);
            Frame.Navigate(typeof(DocumentationEditorPage), args);
        }
    }

    private void GenerateManual_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedProject is null)
        {
            ViewModel.ErrorMessage = "Select a project first before generating a manual.";
            return;
        }

        var args = new GenerateManualNavigationArgs(
            ViewModel.SelectedProject,
            ViewModel.Modules.FirstOrDefault()
        );

        Frame.Navigate(typeof(GenerateManualPage), args);
    }
}
