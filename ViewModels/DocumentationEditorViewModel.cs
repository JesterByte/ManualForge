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

public sealed partial class DocumentationEditorViewModel(IServiceScopeFactory scopeFactory)
    : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;

    public ObservableCollection<Scenario> Scenarios { get; } = [];
    public ObservableCollection<Step> ScenarioSteps { get; } = [];
    public ObservableCollection<Procedure> Procedures { get; } = [];
    public ObservableCollection<ProcedureStep> ProcedureSteps { get; } = [];

    [ObservableProperty]
    public partial Project? CurrentProject { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateScenarioCommand))]
    public partial Module? SelectedModule { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveScenarioCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteScenarioCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddScenarioStepCommand))]
    public partial Scenario? SelectedScenario { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateScenarioCommand))]
    public partial string NewScenarioTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewScenarioDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool NewScenarioIncludeLogin { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveScenarioCommand))]
    public partial string ScenarioTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ScenarioDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ScenarioIncludeLogin { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddScenarioStepCommand))]
    public partial string StepInstruction { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StepCaption { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int? StepScreenshotId { get; set; }

    [ObservableProperty]
    public partial string StepScreenshotLabel { get; set; } = "No screenshot attached";

    [ObservableProperty]
    public partial Step? EditingStep { get; set; }

    // --- Reusable Procedures ---

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveProcedureCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteProcedureCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddProcedureStepCommand))]
    public partial Procedure? SelectedProcedure { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveProcedureCommand))]
    public partial string ProcedureName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProcedureDescription { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddProcedureStepCommand))]
    public partial string ProcStepInstruction { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProcStepCaption { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int? ProcStepScreenshotId { get; set; }

    [ObservableProperty]
    public partial string ProcStepScreenshotLabel { get; set; } = "No screenshot attached";

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Select a project and module.";

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    partial void OnSelectedModuleChanged(Module? value)
    {
        SelectedScenario = null;
        ScenarioSteps.Clear();
        if (value is not null)
        {
            _ = LoadScenariosAsync(value.Id);
        }
        else
        {
            Scenarios.Clear();
        }
    }

    partial void OnSelectedScenarioChanged(Scenario? value)
    {
        EditingStep = null;
        ResetStepDraft();

        if (value is null)
        {
            ScenarioTitle = string.Empty;
            ScenarioDescription = string.Empty;
            ScenarioIncludeLogin = true;
            ScenarioSteps.Clear();
            return;
        }

        ScenarioTitle = value.Title;
        ScenarioDescription = value.Description;
        ScenarioIncludeLogin = value.IncludeLogin;
        _ = LoadScenarioStepsAsync(value.Id);
    }

    partial void OnSelectedProcedureChanged(Procedure? value)
    {
        ResetProcedureStepDraft();

        if (value is null)
        {
            ProcedureName = string.Empty;
            ProcedureDescription = string.Empty;
            ProcedureSteps.Clear();
            return;
        }

        ProcedureName = value.Name;
        ProcedureDescription = value.Description;
        _ = LoadProcedureStepsAsync(value.Id);
    }

    public async Task InitializeForProjectAsync(
        Project project,
        Module? initialModule = null,
        CancellationToken ct = default
    )
    {
        CurrentProject = project;
        ErrorMessage = null;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();

        // Ensure System Login exists for the project so users can immediately fill its steps
        await docService.GetOrCreateSystemLoginProcedureAsync(project.Id, ct);
        await LoadProceduresAsync(project.Id, ct);

        if (initialModule is not null)
        {
            SelectedModule = initialModule;
        }
    }

    public async Task LoadScenariosAsync(int moduleId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var list = await docService.GetScenariosAsync(moduleId, ct);

            int? prevId = SelectedScenario?.Id;
            Scenarios.Clear();
            foreach (var s in list)
            {
                Scenarios.Add(s);
            }

            SelectedScenario = prevId.HasValue
                ? Scenarios.FirstOrDefault(s => s.Id == prevId.Value)
                : Scenarios.FirstOrDefault();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task LoadScenarioStepsAsync(int scenarioId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var list = await docService.GetScenarioStepsAsync(scenarioId, ct);

            ScenarioSteps.Clear();
            foreach (var step in list)
            {
                ScenarioSteps.Add(step);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private bool CanCreateScenario() =>
        !IsBusy && SelectedModule is not null && !string.IsNullOrWhiteSpace(NewScenarioTitle);

    [RelayCommand(CanExecute = nameof(CanCreateScenario))]
    public async Task CreateScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var created = await docService.CreateScenarioAsync(
                SelectedModule.Id,
                NewScenarioTitle,
                NewScenarioDescription,
                NewScenarioIncludeLogin,
                ct
            );

            NewScenarioTitle = string.Empty;
            NewScenarioDescription = string.Empty;
            NewScenarioIncludeLogin = true;

            await LoadScenariosAsync(SelectedModule.Id, ct);
            SelectedScenario = Scenarios.FirstOrDefault(s => s.Id == created.Id);
            StatusMessage = $"Created scenario '{created.Title}'.";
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

    private bool CanSaveScenario() =>
        !IsBusy && SelectedScenario is not null && !string.IsNullOrWhiteSpace(ScenarioTitle);

    [RelayCommand(CanExecute = nameof(CanSaveScenario))]
    public async Task SaveScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedScenario is null || SelectedModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            int scenarioId = SelectedScenario.Id;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.UpdateScenarioAsync(
                scenarioId,
                ScenarioTitle,
                ScenarioDescription,
                ScenarioIncludeLogin,
                ct
            );

            await LoadScenariosAsync(SelectedModule.Id, ct);
            SelectedScenario = Scenarios.FirstOrDefault(s => s.Id == scenarioId);
            StatusMessage = "Scenario saved.";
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

    private bool CanDeleteScenario() => !IsBusy && SelectedScenario is not null;

    [RelayCommand(CanExecute = nameof(CanDeleteScenario))]
    public async Task DeleteScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedScenario is null || SelectedModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.DeleteScenarioAsync(SelectedScenario.Id, ct);
            SelectedScenario = null;
            await LoadScenariosAsync(SelectedModule.Id, ct);
            StatusMessage = "Scenario deleted.";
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

    public async Task MoveScenarioAsync(int scenarioId, bool moveUp, CancellationToken ct = default)
    {
        if (SelectedModule is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.MoveScenarioAsync(scenarioId, moveUp, ct);
        await LoadScenariosAsync(SelectedModule.Id, ct);
    }

    private bool CanAddScenarioStep() =>
        !IsBusy && SelectedScenario is not null && !string.IsNullOrWhiteSpace(StepInstruction);

    [RelayCommand(CanExecute = nameof(CanAddScenarioStep))]
    public async Task AddScenarioStepAsync(CancellationToken ct = default)
    {
        if (SelectedScenario is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();

            if (EditingStep is not null)
            {
                await docService.UpdateStepAsync(
                    EditingStep.Id,
                    StepInstruction,
                    StepCaption,
                    StepScreenshotId,
                    ct
                );
                StatusMessage = "Step updated.";
            }
            else
            {
                await docService.AddStepAsync(
                    SelectedScenario.Id,
                    StepInstruction,
                    StepCaption,
                    StepScreenshotId,
                    ct
                );
                StatusMessage = "Step added.";
            }

            EditingStep = null;
            ResetStepDraft();
            await LoadScenarioStepsAsync(SelectedScenario.Id, ct);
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

    public void BeginEditStep(Step step)
    {
        EditingStep = step;
        StepInstruction = step.Instruction;
        StepCaption = step.Caption ?? string.Empty;
        StepScreenshotId = step.ScreenshotId;
        StepScreenshotLabel = step.Screenshot is not null
            ? $"Screenshot: {step.Screenshot.FileName}"
            : "No screenshot attached";
    }

    public void ClearStepScreenshot()
    {
        StepScreenshotId = null;
        StepScreenshotLabel = "No screenshot attached";
    }

    public void ResetStepDraft()
    {
        EditingStep = null;
        StepInstruction = string.Empty;
        StepCaption = string.Empty;
        StepScreenshotId = null;
        StepScreenshotLabel = "No screenshot attached";
    }

    public async Task AttachStepScreenshotAsync(string filePath, CancellationToken ct = default)
    {
        if (CurrentProject is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        Asset asset = await docService.ImportScreenshotAsync(CurrentProject.Id, filePath, ct);
        StepScreenshotId = asset.Id;
        StepScreenshotLabel = $"Screenshot: {asset.FileName}";
        StatusMessage = $"Uploaded '{asset.FileName}'.";
    }

    public async Task DeleteScenarioStepAsync(int stepId, CancellationToken ct = default)
    {
        if (SelectedScenario is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.DeleteStepAsync(stepId, ct);
        await LoadScenarioStepsAsync(SelectedScenario.Id, ct);
        StatusMessage = "Step deleted.";
    }

    public async Task MoveScenarioStepAsync(int stepId, bool moveUp, CancellationToken ct = default)
    {
        if (SelectedScenario is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.MoveStepAsync(stepId, moveUp, ct);
        await LoadScenarioStepsAsync(SelectedScenario.Id, ct);
    }

    // --- Procedures ---

    public async Task LoadProceduresAsync(int projectId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var list = await docService.GetProceduresAsync(projectId, ct);

            int? prevId = SelectedProcedure?.Id;
            Procedures.Clear();
            foreach (var p in list)
            {
                Procedures.Add(p);
            }

            SelectedProcedure = prevId.HasValue
                ? Procedures.FirstOrDefault(p => p.Id == prevId.Value)
                : Procedures.FirstOrDefault();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task LoadProcedureStepsAsync(int procedureId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var list = await docService.GetProcedureStepsAsync(procedureId, ct);

            ProcedureSteps.Clear();
            foreach (var s in list)
            {
                ProcedureSteps.Add(s);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private bool CanSaveProcedure() =>
        !IsBusy && SelectedProcedure is not null && !string.IsNullOrWhiteSpace(ProcedureName);

    [RelayCommand(CanExecute = nameof(CanSaveProcedure))]
    public async Task SaveProcedureAsync(CancellationToken ct = default)
    {
        if (SelectedProcedure is null || CurrentProject is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            int procId = SelectedProcedure.Id;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.UpdateProcedureAsync(procId, ProcedureName, ProcedureDescription, ct);
            await LoadProceduresAsync(CurrentProject.Id, ct);
            SelectedProcedure = Procedures.FirstOrDefault(p => p.Id == procId);
            StatusMessage = "Procedure saved.";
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

    private bool CanDeleteProcedure() =>
        !IsBusy && SelectedProcedure is not null && SelectedProcedure.Name != "System Login";

    [RelayCommand(CanExecute = nameof(CanDeleteProcedure))]
    public async Task DeleteProcedureAsync(CancellationToken ct = default)
    {
        if (SelectedProcedure is null || CurrentProject is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.DeleteProcedureAsync(SelectedProcedure.Id, ct);
        SelectedProcedure = null;
        await LoadProceduresAsync(CurrentProject.Id, ct);
        StatusMessage = "Procedure deleted.";
    }

    private bool CanAddProcedureStep() =>
        !IsBusy && SelectedProcedure is not null && !string.IsNullOrWhiteSpace(ProcStepInstruction);

    [RelayCommand(CanExecute = nameof(CanAddProcedureStep))]
    public async Task AddProcedureStepAsync(CancellationToken ct = default)
    {
        if (SelectedProcedure is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.AddProcedureStepAsync(
                SelectedProcedure.Id,
                ProcStepInstruction,
                ProcStepCaption,
                ProcStepScreenshotId,
                ct
            );

            ResetProcedureStepDraft();
            await LoadProcedureStepsAsync(SelectedProcedure.Id, ct);
            StatusMessage = "Procedure step added.";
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

    public async Task AttachProcedureStepScreenshotAsync(
        string filePath,
        CancellationToken ct = default
    )
    {
        if (CurrentProject is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        Asset asset = await docService.ImportScreenshotAsync(CurrentProject.Id, filePath, ct);
        ProcStepScreenshotId = asset.Id;
        ProcStepScreenshotLabel = $"Screenshot: {asset.FileName}";
        StatusMessage = $"Uploaded '{asset.FileName}'.";
    }

    public void ResetProcedureStepDraft()
    {
        ProcStepInstruction = string.Empty;
        ProcStepCaption = string.Empty;
        ProcStepScreenshotId = null;
        ProcStepScreenshotLabel = "No screenshot attached";
    }

    public async Task DeleteProcedureStepAsync(int stepId, CancellationToken ct = default)
    {
        if (SelectedProcedure is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.DeleteProcedureStepAsync(stepId, ct);
        await LoadProcedureStepsAsync(SelectedProcedure.Id, ct);
        StatusMessage = "Procedure step deleted.";
    }

    public async Task MoveProcedureStepAsync(
        int stepId,
        bool moveUp,
        CancellationToken ct = default
    )
    {
        if (SelectedProcedure is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.MoveProcedureStepAsync(stepId, moveUp, ct);
        await LoadProcedureStepsAsync(SelectedProcedure.Id, ct);
    }
}
