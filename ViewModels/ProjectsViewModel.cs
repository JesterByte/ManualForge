using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ManualForge.Models;
using ManualForge.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ManualForge.ViewModels;

public sealed partial class ProjectsViewModel(
    IServiceScopeFactory scopeFactory,
    IDocumentGenerationService documentGenerationService,
    StoragePaths storagePaths
) : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly IDocumentGenerationService _documentGenerationService =
        documentGenerationService;
    private readonly StoragePaths _storagePaths = storagePaths;

    public ObservableCollection<Project> Projects { get; } = [];
    public ObservableCollection<Module> Modules { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateModuleCommand))]
    public partial Project? SelectedProject { get; set; }

    [ObservableProperty]
    public partial int? EditingProjectId { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveProjectCommand))]
    public partial string ProjectName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProjectDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProjectVersion { get; set; } = "1.0";

    [ObservableProperty]
    public partial string? PendingTemplatePath { get; set; }

    [ObservableProperty]
    public partial string CurrentTemplateLabel { get; set; } = "No template uploaded";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateModuleCommand))]
    public partial string NewModuleName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewModuleDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Ready.";

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; set; }

    public bool IsNotBusy => !IsBusy;

    partial void OnSelectedProjectChanged(Project? value)
    {
        ErrorMessage = null;

        if (value is null)
        {
            EditingProjectId = null;
            ProjectName = string.Empty;
            ProjectDescription = string.Empty;
            ProjectVersion = "1.0";
            PendingTemplatePath = null;
            CurrentTemplateLabel = "No template uploaded";
            Modules.Clear();
            return;
        }

        EditingProjectId = value.Id;
        ProjectName = value.Name;
        ProjectDescription = value.Description;
        ProjectVersion = value.Version;
        PendingTemplatePath = null;
        CurrentTemplateLabel = string.IsNullOrWhiteSpace(value.TemplateRelativePath)
            ? "No template uploaded"
            : $"Stored: {value.TemplateRelativePath}";

        _ = LoadModulesAsync(value.Id);
    }

    [RelayCommand]
    public async Task LoadProjectsAsync(CancellationToken ct = default)
    {
        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();
            var list = await workspace.GetProjectsAsync(ct);

            int? previouslySelectedId = SelectedProject?.Id;
            Projects.Clear();
            foreach (var item in list)
            {
                Projects.Add(item);
            }

            if (previouslySelectedId.HasValue)
            {
                SelectedProject = Projects.FirstOrDefault(p => p.Id == previouslySelectedId.Value)
                    ?? Projects.FirstOrDefault();
            }
            else if (Projects.Count > 0 && SelectedProject is null)
            {
                SelectedProject = Projects[0];
            }

            StatusMessage = $"Loaded {Projects.Count} project(s).";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void StartNewProject()
    {
        ErrorMessage = null;
        SelectedProject = null;
        EditingProjectId = null;
        ProjectName = string.Empty;
        ProjectDescription = string.Empty;
        ProjectVersion = "1.0";
        PendingTemplatePath = null;
        CurrentTemplateLabel = "No template uploaded";
        Modules.Clear();
        StatusMessage = "Creating a new project.";
    }

    public void SetPendingTemplate(string? filePath)
    {
        ErrorMessage = null;
        PendingTemplatePath = filePath;
        CurrentTemplateLabel = string.IsNullOrWhiteSpace(filePath)
            ? (
                SelectedProject?.TemplateRelativePath is not null
                    ? $"Stored: {SelectedProject.TemplateRelativePath}"
                    : "No template uploaded"
            )
            : $"Selected: {Path.GetFileName(filePath)}";
    }

    private bool CanSaveProject() => !IsBusy && !string.IsNullOrWhiteSpace(ProjectName);

    [RelayCommand(CanExecute = nameof(CanSaveProject))]
    public async Task SaveProjectAsync(CancellationToken ct = default)
    {
        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();

            Project saved;
            if (EditingProjectId.HasValue)
            {
                saved = await workspace.UpdateProjectAsync(
                    EditingProjectId.Value,
                    ProjectName,
                    ProjectDescription,
                    ProjectVersion,
                    PendingTemplatePath,
                    ct
                );
                StatusMessage = $"Updated project '{saved.Name}'.";
            }
            else
            {
                saved = await workspace.CreateProjectAsync(
                    ProjectName,
                    ProjectDescription,
                    ProjectVersion,
                    PendingTemplatePath,
                    ct
                );
                StatusMessage = $"Created project '{saved.Name}'.";
            }

            PendingTemplatePath = null;

            var list = await workspace.GetProjectsAsync(ct);
            Projects.Clear();
            foreach (var item in list)
            {
                Projects.Add(item);
            }

            SelectedProject = Projects.FirstOrDefault(p => p.Id == saved.Id);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanDeleteProject() => !IsBusy && EditingProjectId.HasValue;

    [RelayCommand(CanExecute = nameof(CanDeleteProject))]
    public async Task DeleteProjectAsync(CancellationToken ct = default)
    {
        if (!EditingProjectId.HasValue)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            int idToDelete = EditingProjectId.Value;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();

            await workspace.DeleteProjectAsync(idToDelete, ct);
            SelectedProject = null;

            var list = await workspace.GetProjectsAsync(ct);
            Projects.Clear();
            foreach (var item in list)
            {
                Projects.Add(item);
            }

            SelectedProject = Projects.FirstOrDefault();
            StatusMessage = "Project deleted.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoadModulesAsync(int projectId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();
            var list = await workspace.GetModulesAsync(projectId, ct);

            Modules.Clear();
            foreach (var mod in list)
            {
                Modules.Add(mod);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private bool CanCreateModule() =>
        !IsBusy && SelectedProject is not null && !string.IsNullOrWhiteSpace(NewModuleName);

    [RelayCommand(CanExecute = nameof(CanCreateModule))]
    public async Task CreateModuleAsync(CancellationToken ct = default)
    {
        if (SelectedProject is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();

            await workspace.CreateModuleAsync(
                SelectedProject.Id,
                NewModuleName,
                NewModuleDescription,
                ct
            );

            NewModuleName = string.Empty;
            NewModuleDescription = string.Empty;

            await LoadModulesAsync(SelectedProject.Id, ct);
            StatusMessage = "Module added.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task MoveModuleAsync(Module? module, CancellationToken ct = default)
    {
        if (module is null || SelectedProject is null)
        {
            return;
        }

        await MoveModuleInternalAsync(module.Id, moveUp: true, ct);
    }

    public async Task MoveModuleUpAsync(int moduleId, CancellationToken ct = default) =>
        await MoveModuleInternalAsync(moduleId, moveUp: true, ct);

    public async Task MoveModuleDownAsync(int moduleId, CancellationToken ct = default) =>
        await MoveModuleInternalAsync(moduleId, moveUp: false, ct);

    private async Task MoveModuleInternalAsync(int moduleId, bool moveUp, CancellationToken ct)
    {
        if (SelectedProject is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();
            await workspace.MoveModuleAsync(moduleId, moveUp, ct);
            await LoadModulesAsync(SelectedProject.Id, ct);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DeleteModuleAsync(int moduleId, CancellationToken ct = default)
    {
        if (SelectedProject is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var workspace = scope.ServiceProvider.GetRequiredService<ManualWorkspaceService>();
            await workspace.DeleteModuleAsync(moduleId, ct);
            await LoadModulesAsync(SelectedProject.Id, ct);
            StatusMessage = "Module deleted.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task GenerateManual(Module module)
    {
        if (SelectedProject is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string outputDirectory = Path.Combine(documentsPath, "ManualForge", "Manuals");
            Directory.CreateDirectory(outputDirectory);

            string outputFilePath = Path.Combine(outputDirectory, $"{module.Name}_Manual.docx");
            await _documentGenerationService.GenerateModuleManualAsync(module.Id, outputFilePath);

            StatusMessage = $"Manual generated for module '{module.Name}'.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public string GetProjectFolderDisplay(Project project) =>
        _storagePaths.GetProjectDirectory(project.Id, project.Name);
}
