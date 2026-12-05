using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ManualForge.Models;
using ManualForge.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ManualForge.ViewModels;

public sealed partial class GenerateManualViewModel(
    IServiceScopeFactory scopeFactory,
    StoragePaths storagePaths
) : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly StoragePaths _storagePaths = storagePaths;

    public ObservableCollection<Module> Modules { get; } = [];

    [ObservableProperty]
    public partial Project? CurrentProject { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateManualCommand))]
    public partial Module? SelectedModule { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateManualCommand))]
    public partial string OutputFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenGeneratedFileCommand))]
    public partial string? LastGeneratedPath { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } =
        "Select a module to generate its user manual.";

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; set; }

    public bool IsNotBusy => !IsBusy;

    partial void OnSelectedModuleChanged(Module? value)
    {
        ErrorMessage = null;
        if (CurrentProject is not null && value is not null)
        {
            OutputFilePath = GetDefaultOutputPath(CurrentProject, value);
        }
    }

    public async Task InitializeAsync(
        Project project,
        Module? preselectedModule = null,
        CancellationToken ct = default
    )
    {
        CurrentProject = project;
        ErrorMessage = null;
        LastGeneratedPath = null;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();
        var list = await workspace.GetModulesAsync(project.Id, ct);

        Modules.Clear();
        foreach (var mod in list)
        {
            Modules.Add(mod);
        }

        SelectedModule = preselectedModule is not null
            ? Modules.FirstOrDefault(m => m.Id == preselectedModule.Id) ?? Modules.FirstOrDefault()
            : Modules.FirstOrDefault();

        if (SelectedModule is not null)
        {
            OutputFilePath = GetDefaultOutputPath(project, SelectedModule);
        }

        StatusMessage =
            Modules.Count > 0
                ? $"Project '{project.Name}' loaded ({Modules.Count} module(s))."
                : $"Project '{project.Name}' has no modules yet.";
    }

    public static string GetDefaultOutputPath(Project project, Module module)
    {
        string documentsDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string manualsRootDir = Path.Combine(documentsDir, "ManualForge", "Manuals");

        string safeProjectName = SanitizeSegment(project.Name, "Project");
        string safeVersion = SanitizeSegment(project.Version, "v1.0");
        string safeFileName = SanitizeSegment(module.Name, "Manual");

        return Path.Combine(manualsRootDir, safeProjectName, safeVersion, $"{safeFileName}.docx");
    }

    private static string SanitizeSegment(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        char[] invalidChars = Path.GetInvalidFileNameChars();
        string cleaned = string.Concat(raw.Where(c => !invalidChars.Contains(c)))
            .Trim()
            .TrimEnd('.');

        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    public string GetSuggestedFileName()
    {
        if (CurrentProject is null || SelectedModule is null)
        {
            return "Manual.docx";
        }

        return Path.GetFileName(GetDefaultOutputPath(CurrentProject, SelectedModule));
    }

    private bool CanGenerateManual() =>
        !IsBusy && SelectedModule is not null && !string.IsNullOrWhiteSpace(OutputFilePath);

    [RelayCommand(CanExecute = nameof(CanGenerateManual))]
    public async Task GenerateManualAsync(CancellationToken ct = default)
    {
        if (SelectedModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = $"Generating manual for '{SelectedModule.Name}'...";

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var generator = scope.ServiceProvider.GetRequiredService<IDocumentGenerationService>();

            string savedPath = await generator.GenerateModuleManualAsync(
                SelectedModule.Id,
                OutputFilePath,
                ct
            );

            OutputFilePath = savedPath;
            LastGeneratedPath = savedPath;
            StatusMessage = $"Generated DOCX: {savedPath}";
        }
        catch (IOException ex)
        {
            ErrorMessage = $"File access error (the target file may be open in Word): {ex.Message}";
            StatusMessage = "Generation failed.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            StatusMessage = "Generation failed.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanOpenGeneratedFile() =>
        !IsBusy && !string.IsNullOrWhiteSpace(LastGeneratedPath) && File.Exists(LastGeneratedPath);

    [RelayCommand(CanExecute = nameof(CanOpenGeneratedFile))]
    public async Task OpenGeneratedFileAsync()
    {
        if (string.IsNullOrWhiteSpace(LastGeneratedPath) || !File.Exists(LastGeneratedPath))
        {
            return;
        }

        await Windows.System.Launcher.LaunchUriAsync(new Uri(LastGeneratedPath));
    }
}
