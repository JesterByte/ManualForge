using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ManualForge.Core.Models;
using ManualForge.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ManualForge.ViewModels;

public sealed partial class ScenarioOrderItem(Scenario scenario, int displayOrder)
    : ObservableObject
{
    public int Id { get; } = scenario.Id;
    public string Title { get; } = scenario.Title;
    public string Description { get; } = scenario.Description;
    public bool IsTemplate { get; } = scenario.IsTemplate;
    public string? BaseTemplateTitle { get; } = scenario.BaseTemplateScenario?.Title;
    public int StepCount { get; } = scenario.Steps.Count;

    [ObservableProperty]
    public partial int DisplayOrder { get; set; } = displayOrder;

    public string RoleBadgeText => IsTemplate ? "Template" : "Scenario";

    public string TemplateSummaryText =>
        IsTemplate ? "Reusable starting sequence"
        : !string.IsNullOrWhiteSpace(BaseTemplateTitle) ? $"Starts with: {BaseTemplateTitle}"
        : "No base template";
}

public sealed partial class ScenarioOrderViewModel(IServiceScopeFactory scopeFactory)
    : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private bool _suppressChangeTracking;

    public ObservableCollection<ScenarioOrderItem> Scenarios { get; } = [];

    [ObservableProperty]
    public partial Project? CurrentProject { get; set; }

    [ObservableProperty]
    public partial Module? CurrentModule { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveOrderCommand))]
    public partial bool HasUnsavedChanges { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveOrderCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Drag scenarios to reorder them.";

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    public ScenarioOrderViewModel()
        : this(null!) { }

    public async Task InitializeAsync(
        Project project,
        Module module,
        CancellationToken ct = default
    )
    {
        CurrentProject = project;
        CurrentModule = module;
        ErrorMessage = null;

        Scenarios.CollectionChanged -= Scenarios_CollectionChanged;
        Scenarios.CollectionChanged += Scenarios_CollectionChanged;

        await LoadScenariosAsync(ct);
    }

    public async Task LoadScenariosAsync(CancellationToken ct = default)
    {
        if (CurrentModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            _suppressChangeTracking = true;

            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            List<Scenario> list = await docService.GetScenariosAsync(CurrentModule.Id, ct);

            Scenarios.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                Scenarios.Add(new ScenarioOrderItem(list[i], i + 1));
            }

            HasUnsavedChanges = false;
            StatusMessage = $"{Scenarios.Count} scenario(s) loaded for '{CurrentModule.Name}'.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            _suppressChangeTracking = false;
            IsBusy = false;
        }
    }

    private void Scenarios_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_suppressChangeTracking)
        {
            return;
        }

        RecalculateDisplayOrders();
        HasUnsavedChanges = true;
        StatusMessage = "Order updated in memory — click Save Order to persist.";
    }

    public void RecalculateDisplayOrders()
    {
        for (int i = 0; i < Scenarios.Count; i++)
        {
            Scenarios[i].DisplayOrder = i + 1;
        }
    }

    public void MoveItem(int itemId, int targetIndex)
    {
        int currentIndex = -1;
        for (int i = 0; i < Scenarios.Count; i++)
        {
            if (Scenarios[i].Id == itemId)
            {
                currentIndex = i;
                break;
            }
        }

        if (
            currentIndex < 0
            || targetIndex < 0
            || targetIndex >= Scenarios.Count
            || currentIndex == targetIndex
        )
        {
            return;
        }

        Scenarios.Move(currentIndex, targetIndex);
    }

    private bool CanSaveOrder() => !IsBusy && HasUnsavedChanges && CurrentModule is not null;

    [RelayCommand(CanExecute = nameof(CanSaveOrder))]
    public async Task SaveOrderAsync(CancellationToken ct = default)
    {
        if (CurrentModule is null)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            List<int> orderedIds = Scenarios.Select(s => s.Id).ToList();

            await using var scope = _scopeFactory.CreateAsyncScope();
            var docService = scope.ServiceProvider.GetRequiredService<DocumentationService>();
            await docService.ReorderScenariosAsync(CurrentModule.Id, orderedIds, ct);

            await LoadScenariosAsync(ct);
            HasUnsavedChanges = false;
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
}
