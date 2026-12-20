using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ManualForge.Core.Models;
using ManualForge.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ManualForge.ViewModels;

public sealed partial class DocumentationEditorViewModel(IServiceScopeFactory scopeFactory)
    : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;

    public ObservableCollection<Scenario> Scenarios { get; } = [];
    public ObservableCollection<Scenario> RegularScenarios { get; } = [];
    public ObservableCollection<Scenario> AvailableTemplateScenarios { get; } = [];
    public ObservableCollection<Step> ScenarioSteps { get; } = [];
    public ObservableCollection<Step> TemplateSteps { get; } = [];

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

    public bool CanSelectBaseTemplate => SelectedScenario is { IsTemplate: false };

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveTemplateScenarioCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteTemplateScenarioCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddTemplateStepCommand))]
    public partial Scenario? SelectedTemplateScenario { get; set; }

    // --- New Scenario Draft ---

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateScenarioCommand))]
    public partial string NewScenarioTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewScenarioDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int? NewScenarioBaseTemplateId { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateTemplateScenarioCommand))]
    public partial string NewTemplateTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewTemplateDescription { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveTemplateScenarioCommand))]
    public partial string TemplateScenarioTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TemplateScenarioDescription { get; set; } = string.Empty;

    // --- Selected Scenario Editor ---

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveScenarioCommand))]
    public partial string ScenarioTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ScenarioDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int? ScenarioBaseTemplateId { get; set; }

    // --- Scenario Step Editor ---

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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddTemplateStepCommand))]
    public partial string TemplateStepInstruction { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TemplateStepCaption { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int? TemplateStepScreenshotId { get; set; }

    [ObservableProperty]
    public partial string TemplateStepScreenshotLabel { get; set; } = "No screenshot attached";

    [ObservableProperty]
    public partial Step? EditingTemplateStep { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Select a project and module.";

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    partial void OnSelectedModuleChanged(Module? value)
    {
        SelectedScenario = null;
        SelectedTemplateScenario = null;
        ScenarioSteps.Clear();
        TemplateSteps.Clear();
        RegularScenarios.Clear();
        AvailableTemplateScenarios.Clear();
        NewScenarioBaseTemplateId = null;

        if (value is not null)
        {
            _ = LoadScenariosAsync(value.Id);
        }
        else
        {
            Scenarios.Clear();
            RegularScenarios.Clear();
            AvailableTemplateScenarios.Clear();
        }
    }

    partial void OnSelectedTemplateScenarioChanged(Scenario? value)
    {
        EditingTemplateStep = null;
        ResetTemplateStepDraft();
        TemplateSteps.Clear();

        if (value is null)
        {
            TemplateScenarioTitle = string.Empty;
            TemplateScenarioDescription = string.Empty;
            return;
        }

        TemplateScenarioTitle = value.Title;
        TemplateScenarioDescription = value.Description;
        _ = LoadTemplateStepsAsync(value.Id);
    }

    partial void OnSelectedScenarioChanged(Scenario? value)
    {
        OnPropertyChanged(nameof(CanSelectBaseTemplate));
        EditingStep = null;
        ResetStepDraft();

        if (value is null)
        {
            ScenarioTitle = string.Empty;
            ScenarioDescription = string.Empty;
            ScenarioBaseTemplateId = null;
            ScenarioSteps.Clear();
            return;
        }

        ScenarioTitle = value.Title;
        ScenarioDescription = value.Description;
        ScenarioBaseTemplateId = value.BaseTemplateScenarioId;
        _ = LoadScenarioStepsAsync(value.Id);
    }

    public async Task InitializeForProjectAsync(
        Project project,
        Module? initialModule = null,
        CancellationToken ct = default
    )
    {
        CurrentProject = project;
        ErrorMessage = null;

        if (initialModule is not null)
        {
            SelectedModule = initialModule;
        }

        if (SelectedModule is not null)
        {
            await LoadScenariosAsync(SelectedModule.Id, ct);
        }
    }

    public async Task LoadScenariosAsync(int moduleId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var list = await docService.GetScenariosAsync(moduleId, ct);

            int? previousScenarioId = SelectedScenario?.Id;
            int? previousTemplateId = SelectedTemplateScenario?.Id;
            Scenarios.Clear();
            RegularScenarios.Clear();
            AvailableTemplateScenarios.Clear();

            foreach (var s in list)
            {
                Scenarios.Add(s);
                if (s.IsTemplate)
                {
                    AvailableTemplateScenarios.Add(s);
                }
                else
                {
                    RegularScenarios.Add(s);
                }
            }

            SelectedScenario = previousScenarioId.HasValue
                ? RegularScenarios.FirstOrDefault(s => s.Id == previousScenarioId.Value)
                    ?? RegularScenarios.FirstOrDefault()
                : RegularScenarios.FirstOrDefault();

            SelectedTemplateScenario = previousTemplateId.HasValue
                ? AvailableTemplateScenarios.FirstOrDefault(s => s.Id == previousTemplateId.Value)
                    ?? AvailableTemplateScenarios.FirstOrDefault()
                : AvailableTemplateScenarios.FirstOrDefault();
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

    public async Task LoadTemplateStepsAsync(int templateId, CancellationToken ct = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            var steps = await docService.GetScenarioStepsAsync(templateId, ct);

            TemplateSteps.Clear();
            foreach (var step in steps)
            {
                TemplateSteps.Add(step);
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
                isTemplate: false,
                baseTemplateScenarioId: NewScenarioBaseTemplateId,
                ct
            );

            NewScenarioTitle = string.Empty;
            NewScenarioDescription = string.Empty;
            NewScenarioBaseTemplateId = null;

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

    private bool CanCreateTemplateScenario() =>
        !IsBusy && SelectedModule is not null && !string.IsNullOrWhiteSpace(NewTemplateTitle);

    [RelayCommand(CanExecute = nameof(CanCreateTemplateScenario))]
    public async Task CreateTemplateScenarioAsync(CancellationToken ct = default)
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
            Scenario created = await docService.CreateScenarioAsync(
                SelectedModule.Id,
                NewTemplateTitle,
                NewTemplateDescription,
                isTemplate: true,
                baseTemplateScenarioId: null,
                ct
            );

            NewTemplateTitle = string.Empty;
            NewTemplateDescription = string.Empty;

            await LoadScenariosAsync(SelectedModule.Id, ct);
            SelectedTemplateScenario = AvailableTemplateScenarios.FirstOrDefault(s => s.Id == created.Id);
            StatusMessage = $"Created template scenario '{created.Title}'.";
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

    private bool CanSaveTemplateScenario() =>
        !IsBusy && SelectedTemplateScenario is not null && !string.IsNullOrWhiteSpace(TemplateScenarioTitle);

    [RelayCommand(CanExecute = nameof(CanSaveTemplateScenario))]
    public async Task SaveTemplateScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedTemplateScenario is null || SelectedModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            int templateId = SelectedTemplateScenario.Id;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.UpdateScenarioAsync(
                templateId,
                TemplateScenarioTitle,
                TemplateScenarioDescription,
                isTemplate: true,
                baseTemplateScenarioId: null,
                ct
            );

            await LoadScenariosAsync(SelectedModule.Id, ct);
            SelectedTemplateScenario = AvailableTemplateScenarios.FirstOrDefault(t => t.Id == templateId);
            StatusMessage = "Template scenario saved.";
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

    private bool CanDeleteTemplateScenario() => !IsBusy && SelectedTemplateScenario is not null;

    [RelayCommand(CanExecute = nameof(CanDeleteTemplateScenario))]
    public async Task DeleteTemplateScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedTemplateScenario is null || SelectedModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.DeleteScenarioAsync(SelectedTemplateScenario.Id, ct);
            SelectedTemplateScenario = null;
            await LoadScenariosAsync(SelectedModule.Id, ct);
            StatusMessage = "Template scenario deleted.";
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
        !IsBusy && SelectedScenario is { IsTemplate: false } && !string.IsNullOrWhiteSpace(ScenarioTitle);

    [RelayCommand(CanExecute = nameof(CanSaveScenario))]
    public async Task SaveScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedScenario is not { IsTemplate: false } || SelectedModule is null)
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
                isTemplate: false,
                baseTemplateScenarioId: ScenarioBaseTemplateId,
                ct
            );

            await LoadScenariosAsync(SelectedModule.Id, ct);
            SelectedScenario = RegularScenarios.FirstOrDefault(s => s.Id == scenarioId);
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

    private bool CanDeleteScenario() => !IsBusy && SelectedScenario is { IsTemplate: false };

    [RelayCommand(CanExecute = nameof(CanDeleteScenario))]
    public async Task DeleteScenarioAsync(CancellationToken ct = default)
    {
        if (SelectedScenario is not { IsTemplate: false } || SelectedModule is null)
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

    public async Task SaveScenarioOrderAsync(
        IReadOnlyList<int> orderedScenarioIds,
        CancellationToken ct = default
    )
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
            await docService.ReorderScenariosAsync(SelectedModule.Id, orderedScenarioIds, ct);
            await LoadScenariosAsync(SelectedModule.Id, ct);
            StatusMessage = "Scenario order saved.";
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

    private bool CanAddScenarioStep() =>
        !IsBusy && SelectedScenario is { IsTemplate: false } && !string.IsNullOrWhiteSpace(StepInstruction);

    [RelayCommand(CanExecute = nameof(CanAddScenarioStep))]
    public async Task AddScenarioStepAsync(CancellationToken ct = default)
    {
        if (SelectedScenario is not { IsTemplate: false })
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
                await docService.UpdateScenarioStepAsync(
                    SelectedScenario.Id,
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

    private bool CanAddTemplateStep() =>
        !IsBusy && SelectedTemplateScenario is not null && !string.IsNullOrWhiteSpace(TemplateStepInstruction);

    [RelayCommand(CanExecute = nameof(CanAddTemplateStep))]
    public async Task AddTemplateStepAsync(CancellationToken ct = default)
    {
        if (SelectedTemplateScenario is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();

            if (EditingTemplateStep is not null)
            {
                await docService.UpdateTemplateStepAsync(
                    SelectedTemplateScenario.Id,
                    EditingTemplateStep.Id,
                    TemplateStepInstruction,
                    TemplateStepCaption,
                    TemplateStepScreenshotId,
                    ct
                );
                StatusMessage = "Template step updated.";
            }
            else
            {
                await docService.AddTemplateStepAsync(
                    SelectedTemplateScenario.Id,
                    TemplateStepInstruction,
                    TemplateStepCaption,
                    TemplateStepScreenshotId,
                    ct
                );
                StatusMessage = "Template step added.";
            }

            ResetTemplateStepDraft();
            await LoadTemplateStepsAsync(SelectedTemplateScenario.Id, ct);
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

    public void BeginEditTemplateStep(Step step)
    {
        EditingTemplateStep = step;
        TemplateStepInstruction = step.Instruction;
        TemplateStepCaption = step.Caption ?? string.Empty;
        TemplateStepScreenshotId = step.ScreenshotId;
        TemplateStepScreenshotLabel = step.Screenshot is not null
            ? $"Screenshot: {step.Screenshot.FileName}"
            : "No screenshot attached";
    }

    public void ClearTemplateStepScreenshot()
    {
        TemplateStepScreenshotId = null;
        TemplateStepScreenshotLabel = "No screenshot attached";
    }

    public void ResetTemplateStepDraft()
    {
        EditingTemplateStep = null;
        TemplateStepInstruction = string.Empty;
        TemplateStepCaption = string.Empty;
        TemplateStepScreenshotId = null;
        TemplateStepScreenshotLabel = "No screenshot attached";
    }

    public async Task AttachTemplateStepScreenshotAsync(string filePath, CancellationToken ct = default)
    {
        if (CurrentProject is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        Asset asset = await docService.ImportScreenshotAsync(CurrentProject.Id, filePath, ct);
        TemplateStepScreenshotId = asset.Id;
        TemplateStepScreenshotLabel = $"Screenshot: {asset.FileName}";
        StatusMessage = $"Uploaded '{asset.FileName}'.";
    }

    public async Task MoveTemplateStepAsync(int stepId, bool moveUp, CancellationToken ct = default)
    {
        if (SelectedTemplateScenario is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.MoveTemplateStepAsync(SelectedTemplateScenario.Id, stepId, moveUp, ct);
        await LoadTemplateStepsAsync(SelectedTemplateScenario.Id, ct);
    }

    public async Task DeleteTemplateStepAsync(int stepId, CancellationToken ct = default)
    {
        if (SelectedTemplateScenario is null)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.DeleteTemplateStepAsync(SelectedTemplateScenario.Id, stepId, ct);
        await LoadTemplateStepsAsync(SelectedTemplateScenario.Id, ct);
        StatusMessage = "Template step deleted.";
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
        if (SelectedScenario is not { IsTemplate: false })
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.DeleteScenarioStepAsync(SelectedScenario.Id, stepId, ct);
        await LoadScenarioStepsAsync(SelectedScenario.Id, ct);
        StatusMessage = "Step deleted.";
    }

    public async Task MoveScenarioStepAsync(int stepId, bool moveUp, CancellationToken ct = default)
    {
        if (SelectedScenario is not { IsTemplate: false })
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
        await docService.MoveScenarioStepAsync(SelectedScenario.Id, stepId, moveUp, ct);
        await LoadScenarioStepsAsync(SelectedScenario.Id, ct);
    }

}
