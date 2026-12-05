using System;
using System.Collections.Generic;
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

public sealed record GenerateManualNavigationArgs(Project Project, Module? Module = null);

public sealed partial class GenerateManualPage : Page
{
    public GenerateManualViewModel ViewModel { get; }

    public GenerateManualPage()
    {
        InitializeComponent();
        ViewModel = App.Services.GetRequiredService<GenerateManualViewModel>();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(
        object? sender,
        System.ComponentModel.PropertyChangedEventArgs e
    )
    {
        if (e.PropertyName == nameof(ViewModel.ErrorMessage))
        {
            ErrorInfoBar.Message = ViewModel.ErrorMessage ?? string.Empty;
            ErrorInfoBar.IsOpen = !string.IsNullOrWhiteSpace(ViewModel.ErrorMessage);
        }
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is GenerateManualNavigationArgs args)
        {
            await ViewModel.InitializeAsync(args.Project, args.Module);
        }
    }

    private async void BrowseOutputPath_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = ViewModel.GetSuggestedFileName(),
        };
        picker.FileTypeChoices.Add("Word Document", new List<string> { ".docx" });

        nint hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        StorageFile? file = await picker.PickSaveFileAsync();
        if (file is not null)
        {
            ViewModel.OutputFilePath = file.Path;
        }
    }

    private void Back_Click(object sender, RoutedEventArgs e)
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
}
